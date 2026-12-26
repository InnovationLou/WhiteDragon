using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WhiteDragon.Studio;
using WhiteDragon.Packs;

namespace WhiteDragon;

internal sealed class PetLibrary : IDisposable
{
    public string Folder
    {
        get;
    }
    public string Id
    {
        get; private set;
    }
    public PetPack Active
    {
        get; private set;
    }
    public string Name => DisplayName(Id, Active);
    public bool IsDefault => Id == Preferences.DefaultId;
    public string? StartupWarning
    {
        get;
    }
    readonly Dictionary<string, PetEntry> items = new();
    readonly Dictionary<Bitmap, ImageSource> preview = new();
    readonly Dictionary<Bitmap, Bitmap> scaled = new();
    int displaySize;
    internal Bitmap Display(Bitmap source, int size)
    {
        if (displaySize != size)
        {
            ClearDisplayCache();
            displaySize = size;
        }
        int edge = (int)(size * 1.6);
        int longer = Math.Max(source.Width, source.Height);
        if (longer <= Math.Max(512, edge))
            return source;
        if (scaled.TryGetValue(source, out var hit))
            return hit;
        if (scaled.Count >= 16)
            ClearDisplayCache();
        var copy = new Bitmap(Math.Max(1, source.Width * edge / longer), Math.Max(1, source.Height * edge / longer), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(copy);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(source, new Rectangle(0, 0, copy.Width, copy.Height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
        scaled.Add(source, copy);
        return copy;
    }
    void ClearDisplayCache()
    {
        foreach (var frame in scaled.Values)
            frame.Dispose();
        scaled.Clear();
    }
    bool scanned;
    public PetLibrary(string directory, string selected)
    {
        Folder = Path.Combine(directory, "Pets");
        Directory.CreateDirectory(Folder);
        Id = selected;
        try
        {
            Active = Load(selected);
        }
        catch (Exception e) when (selected != Preferences.DefaultId && IsImportError(e))
        {
            StartupWarning = "上次的角色无法载入，已切回白龙娘。";
            Id = Preferences.DefaultId;
            Active = Load(Id);
        }
        items.Add(Id, Entry(Id, Active));
    }

    static string DisplayName(string id, PetPack pack)
    {
#if PERSONAL
        if(id==Preferences.DefaultId)return Program.Title;
#endif
        return pack.Name;
    }

    internal static bool IsImportError(Exception e) =>
        e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException
            or System.Text.Json.JsonException or NotSupportedException or System.Runtime.InteropServices.ExternalException;

    string FileFor(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _))
            throw new ArgumentException("角色 ID 无效。");
        return Path.Combine(Folder, id + ".petpack");
    }
    PetPack Load(string id)
    {
        if (id != Preferences.DefaultId)
            return PetPack.Load(FileFor(id));
        using var stream = typeof(PetLibrary).Assembly.GetManifestResourceStream("WhiteDragon.petpack")
            ?? throw new InvalidDataException("缺少内置角色。");
        return PetPack.Load(stream);
    }

    public IReadOnlyList<PetEntry> List()
    {
        if (!scanned)
        {
            var ids = Directory.EnumerateFiles(Folder, "*.petpack").Select(path => Path.GetFileNameWithoutExtension(path))
                .Where(x => Guid.TryParseExact(x, "N", out _)).Prepend(Preferences.DefaultId);
            foreach (var id in ids)
            {
                if (items.ContainsKey(id))
                    continue;
                try
                {
                    using var pack = Load(id);
                    items.Add(id, Entry(id, pack));
                }
                catch (Exception e) when (IsImportError(e)) { /* Keep the original file available for recovery. */ }
            }
            scanned = true;
        }
        return items.Values.OrderByDescending(x => x.IsBuiltIn).ThenBy(x => x.Name).ToArray();
    }
    static PetEntry Entry(string id, PetPack pack) =>
        new(id, DisplayName(id, pack), pack.Author, pack.Description, id == Preferences.DefaultId, Convert(pack.Frame("idle", 0), 138));

    static BitmapSource Convert(Bitmap b, int maxSide)
    {
        double scale = Math.Min(1, maxSide / (double)Math.Max(b.Width, b.Height));
        int w = Math.Max(1, (int)(scale * b.Width)), h = Math.Max(1, (int)(scale * b.Height));
        using var normalized = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(normalized))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
        }
        var bits = normalized.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try
        {
            var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, bits.Scan0, bits.Stride * h, bits.Stride);
            src.Freeze();
            return src;
        }
        finally { normalized.UnlockBits(bits); }
    }

    public ImageSource Preview(string action, double t)
    {
        int index = (int)(Math.Max(t, 0) * Active.Fps(action));
        var b = Active.Frame(action, index);
        if (!preview.TryGetValue(b, out var image))
        {
            if (preview.Count >= 48)
                preview.Clear();
            image = Convert(b, 388);
            preview[b] = image;
        }
        return image;
    }
    public void Select(string id)
    {
        if (Id == id)
            return;
        var candidate = Load(id);
        try
        {
            items[id] = Entry(id, candidate);
        }
        catch { candidate.Dispose(); throw; }
        ClearDisplayCache();
        Active.Dispose();
        Active = candidate;
        Id = id;
        preview.Clear();
    }
    public string Install(PetPack pack, string? name = null, string? author = null, string? description = null)
    {
        string id = Guid.NewGuid().ToString("N");
        string file = FileFor(id);
        pack.Save(file, name, author, description);
        try
        {
            Select(id);
        }
        catch { File.Delete(file); throw; }
        return id;
    }
    public void Export(string id, string target)
    {
        string path = Path.GetFullPath(target);
        if (!Path.GetExtension(path).Equals(".petpack", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请使用 .petpack 扩展名。");
        if (path.StartsWith(Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请选择角色库以外的位置，以免覆盖已安装的角色。");
        if (id == Id)
            Active.Save(path);
        else
        {
            using var pack = Load(id);
            pack.Save(path);
        }
    }
    public void Remove(string id)
    {
        if (Id == id || id == Preferences.DefaultId)
            throw new InvalidOperationException("请先切换到其他角色，内置角色不可删除。");
        var src = FileFor(id);
        if (File.Exists(src))
        {
            string retired = Path.Combine(Folder, "Removed");
            Directory.CreateDirectory(retired);
            File.Move(src, Path.Combine(retired, id + ".petpack"));
        }
        items.Remove(id);
    }
    public void Dispose()
    {
        ClearDisplayCache();
        preview.Clear();
        items.Clear();
        Active.Dispose();
    }
}
