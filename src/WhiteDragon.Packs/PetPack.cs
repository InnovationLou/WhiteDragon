using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace WhiteDragon.Packs;

/// <summary>
/// A detached, data-only set of animation frames. The pack owns all returned bitmaps.
/// Callers must neither dispose nor mutate individual frames.
/// </summary>
public sealed partial class PetPack : IDisposable
{
    internal const int MaxFrames = 320, MaxActions = 64;
    internal const int MaxFrameBytes = 16 * 1024 * 1024;
    internal const int MaxTotalBytes = 64 * 1024 * 1024;
    internal const int MaxPixels = 32 * 1024 * 1024;
    private const int MaxManifestBytes = 128 * 1024;
    private static readonly string[] StandardRows =
        ["idle", "runRight", "runLeft", "wave", "jump", "bow", "love", "think", "pat", "look", "lookRight", "lookLeft"];

    private sealed record Animation(double Fps, List<Bitmap> Frames);
    private readonly Dictionary<string, Animation> _animations = new(StringComparer.OrdinalIgnoreCase);
    private int _pixels, _frameCount, _inputBytes;
    private bool _disposed;

    public string Name
    {
        get;
    }
    public string Author
    {
        get;
    }
    public string Description
    {
        get;
    }
    public IReadOnlyCollection<string> Actions => _animations.Keys;

    private PetPack(string name, string author = "", string description = "")
    {
        Name = Text(name, "名称", 100, required: true);
        Author = Text(author, "作者", 100);
        Description = Text(description, "简介", 2000, multiline: true);
    }

    private static string Text(string? value, string field, int limit, bool required = false, bool multiline = false)
    {
        value = value?.Trim() ?? "";
        if (required && value.Length == 0)
            throw new InvalidDataException($"桌宠{field}不能为空。");
        if (value.Length > limit || value.Any(c => char.IsControl(c) && !(multiline && c is '\r' or '\n' or '\t')))
            throw new InvalidDataException($"桌宠{field}含有控制字符，或超过 {limit} 个字符。");
        return value;
    }

    private Animation Resolve(string action)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _animations.TryGetValue(action, out var result) ? result : _animations["idle"];
    }

    /// <summary>Returns a borrowed PArgb bitmap. Indices wrap in either direction; unknown actions use idle.</summary>
    public Bitmap Frame(string action, int index)
    {
        var frames = Resolve(action).Frames;
        int i = index % frames.Count;
        return frames[i < 0 ? i + frames.Count : i];
    }

    public int Count(string action) => Resolve(action).Frames.Count;
    public double Fps(string action) => Resolve(action).Fps;

    private static void CheckFps(double fps)
    {
        if (!double.IsFinite(fps) || fps < 0.1 || fps > 60)
            throw new InvalidDataException("帧率必须在 0.1 到 60 之间。");
    }

    private List<Bitmap> AddAction(string key, double fps)
    {
        CheckFps(fps);
        if (string.IsNullOrEmpty(key) || key.Length > 48 ||
            !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
            throw new InvalidDataException("动作名只能包含英文字母、数字、下划线或连字符，最多 48 个字符。");
        if (_animations.Count >= MaxActions)
            throw new InvalidDataException($"动作数量不能超过 {MaxActions}。");
        var animation = new Animation(fps, []);
        if (!_animations.TryAdd(key, animation))
            throw new InvalidDataException($"动作名重复：{key}。");
        return animation.Frames;
    }

    // Register the empty list before decoding so partial imports are always disposable.
    private PetPack Build(Action<PetPack> load)
    {
        try
        {
            load(this);
            if (!_animations.ContainsKey("idle"))
                throw new InvalidDataException("需要至少一个 idle 待机动作。");
            foreach (var pair in _animations)
                if (pair.Value.Frames.Count == 0)
                    throw new InvalidDataException($"动作 {pair.Key} 至少需要一帧。");
            return this;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Reserve(int width, int height, int count)
    {
        if (count > MaxFrames - _frameCount)
            throw new InvalidDataException($"全部动作合计不能超过 {MaxFrames} 帧。");
        long pixels = (long)width * height * count;
        if (pixels > MaxPixels - _pixels)
            throw new InvalidDataException("全部动画解码后像素过多，请减小尺寸或帧数。");
        _pixels += (int)pixels;
        _frameCount += count;
    }

    /// <summary>Loads a .petpack / .zip or an ordinary image. Exact Codex atlas dimensions are auto-detected.</summary>
    public static PetPack Load(string path)
    {
        var ext = Path.GetExtension(path);
        if (ext.Equals(".petpack", StringComparison.OrdinalIgnoreCase) || ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            using var input = File.OpenRead(path);
            return Load(input);
        }

        var pack = new PetPack(Path.GetFileNameWithoutExtension(path));
        return pack.Build(p =>
        {
            using var image = p.ReadImage(path);
            if (image.IsAtlas)
                p.LoadGrid(image, 8, image.Height / 208, 10);
            else
                p.Append(p.AddAction("idle", image.Fps), image);
        });
    }

    /// <summary>Imports complete images in the order supplied, expanding GIFs. Uses the given uniform frame rate.</summary>
    public static PetPack FromFrames(string name, IReadOnlyDictionary<string, string[]> pathsByAction, double fps = 10)
    {
        ArgumentNullException.ThrowIfNull(pathsByAction);
        CheckFps(fps);
        return new PetPack(name).Build(p =>
        {
            foreach (var (action, paths) in pathsByAction)
            {
                var frames = p.AddAction(action, fps);
                if (paths is null || paths.Length == 0)
                    throw new InvalidDataException($"动作 {action} 至少需要一个图片文件。");
                foreach (string path in paths)
                {
                    using var image = p.ReadImage(path);
                    p.Append(frames, image);
                }
            }
        });
    }

    /// <summary>Splits a regular sheet into actions by row, skipping transparent cells.</summary>
    public static PetPack FromGrid(string name, string path, int columns, int rows, double fps = 10)
    {
        CheckFps(fps);
        return new PetPack(name).Build(p =>
        {
            using var image = p.ReadImage(path);
            p.LoadGrid(image, columns, rows, fps);
        });
    }

    private void LoadGrid(DecodedImage image, int columns, int rows, double fps)
    {
        if (columns < 1 || rows is < 1 or > MaxActions || (long)columns * rows > MaxFrames ||
            image.Width % columns != 0 || image.Height % rows != 0)
            throw new InvalidDataException($"网格需整除图片尺寸，最多 {MaxActions} 行、{MaxFrames} 格。");
        if (image.Count != 1)
            throw new InvalidDataException("请使用静态图片作为精灵图。");

        int width = image.Width / columns, height = image.Height / rows;
        for (int row = 0; row < rows; row++)
        {
            // Codex's 11-row atlas stores the two directional sweeps directly after pat.
            int position = rows == 11 && row >= 9 ? row + 1 : row;
            string action = position < StandardRows.Length ? StandardRows[position] : $"row{row + 1}";
            List<Bitmap>? frames = null;
            for (int col = 0; col < columns; col++)
            {
                var rect = new Rectangle(col * width, row * height, width, height);
                var frame = image.Copy(0, rect);
                try
                {
                    if (!HasVisiblePixel(frame))
                        continue;
                    Reserve(width, height, 1);
                    frames ??= AddAction(action, fps);
                    frames.Add(frame);
                    frame = null;
                }
                finally { frame?.Dispose(); }
            }
        }
    }

    private static bool HasVisiblePixel(Bitmap bitmap)
    {
        var region = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var bits = bitmap.LockBits(region, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            byte[] line = new byte[bitmap.Width * 4];
            for (int y = 0; y < bitmap.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(bits.Scan0 + bits.Stride * y, line, 0, line.Length);
                for (int x = 3; x < line.Length; x += 4)
                    if (line[x] != 0)
                        return true;
            }
            return false;
        }
        finally { bitmap.UnlockBits(bits); }
    }

    private DecodedImage ReadImage(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidDataException("图片路径不能为空。");
        using var stream = File.OpenRead(path);
        long length = stream.Length;
        if (length is < 1 or > MaxFrameBytes || length > MaxTotalBytes - _inputBytes)
            throw new InvalidDataException("单张图片须在 16 MiB 以内，所有图片合计不能超过 64 MiB。");
        _inputBytes += (int)length;
        byte[] bytes = new byte[(int)length];
        stream.ReadExactly(bytes);
        return DecodedImage.Open(bytes, pngOnly: false);
    }

    private void Append(List<Bitmap> destination, DecodedImage image)
    {
        Reserve(image.Width, image.Height, image.Count);
        var bounds = new Rectangle(0, 0, image.Width, image.Height);
        for (int i = 0; i < image.Count; i++)
            destination.Add(image.Copy(i, bounds));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (var animation in _animations.Values)
            foreach (var frame in animation.Frames)
                frame.Dispose();
        _animations.Clear();
    }
}
