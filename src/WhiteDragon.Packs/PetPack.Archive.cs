using System.IO;
using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace WhiteDragon.Packs;

public sealed partial class PetPack
{
    private const int MaxEntries = MaxFrames + MaxActions + 1;

    /// <summary>Reads a ZIP-format pet package from the current stream position and leaves the stream open.</summary>
    public static PetPack Load(Stream package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!package.CanRead)
            throw new InvalidDataException("宠物包数据流不可读。");
        if (package.CanSeek && package.Position == 0)
        {
            if (package.Length > MaxTotalBytes)
                throw new InvalidDataException("宠物包不能超过 64 MiB。");
            return ReadArchive(package);
        }
        using var copy = new MemoryStream();
        byte[] buffer = new byte[81920];
        int n;
        while ((n = package.Read(buffer)) != 0)
        {
            if (n > MaxTotalBytes - copy.Length)
                throw new InvalidDataException("宠物包不能超过 64 MiB。");
            copy.Write(buffer, 0, n);
        }
        copy.Position = 0;
        return ReadArchive(copy);
    }

    // Limit the ZIP directory itself before ZipArchive allocates an object for each record.
    private static void CheckDirectory(Stream input)
    {
        int size = (int)Math.Min(input.Length, 65535 + 22);
        byte[] end = new byte[size];
        input.Position = input.Length - size;
        input.ReadExactly(end);
        input.Position = 0;
        for (int offset = size - 22; offset >= 0; offset--)
        {
            var tail = end.AsSpan(offset);
            if (!tail.StartsWith("PK\u0005\u0006"u8) || BinaryPrimitives.ReadUInt16LittleEndian(tail[20..]) + 22 != tail.Length)
                continue;
            int entries = BinaryPrimitives.ReadUInt16LittleEndian(tail[10..]);
            long directorySize = BinaryPrimitives.ReadUInt32LittleEndian(tail[12..]);
            long start = BinaryPrimitives.ReadUInt32LittleEndian(tail[16..]);
            if (BinaryPrimitives.ReadUInt32LittleEndian(tail[4..]) != 0 ||
                BinaryPrimitives.ReadUInt16LittleEndian(tail[8..]) != entries ||
                entries > MaxEntries || directorySize > 1024 * 1024 || start + directorySize != input.Length - tail.Length)
                throw new InvalidDataException($"宠物包目录无效，最多 {MaxEntries} 项，不支持分卷或 ZIP64。");
            return;
        }
        throw new InvalidDataException("宠物包不是完整的 ZIP 文件。");
    }

    private static PetPack ReadArchive(Stream input)
    {
        CheckDirectory(input);
        try
        {
            using var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: Encoding.UTF8);
            if (zip.Entries.Count > MaxEntries)
                throw new InvalidDataException("宠物包文件数量过多。");
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            long sum = 0;
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                bool directory = entry.FullName.EndsWith('/');
                string name = SafePath(directory ? entry.FullName[..^1] : entry.FullName);
                if (!entries.TryAdd(name, entry))
                    throw new InvalidDataException($"宠物包中有重名的路径：{name}。");
                if (((entry.ExternalAttributes >> 16) & 0xf000) == 0xa000 ||
                    (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("宠物包不允许包含链接。");
                if (directory)
                {
                    if (entry.Length != 0)
                        throw new InvalidDataException("宠物包包含异常目录。");
                    continue;
                }
                bool manifest = name.Equals("pet.json", StringComparison.OrdinalIgnoreCase);
                if (!manifest && !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("宠物包只能包含根目录 pet.json 和逐帧 PNG。");
                if (entry.Length < 1 || entry.Length > (manifest ? MaxManifestBytes : MaxFrameBytes) ||
                    (sum += entry.Length) > MaxTotalBytes)
                    throw new InvalidDataException("宠物包文件为空或过大。清单上限 128 KiB，单帧 16 MiB，合计 64 MiB。");
            }

            if (!entries.TryGetValue("pet.json", out var json) || json.FullName.EndsWith('/'))
                throw new InvalidDataException("宠物包根目录缺少 pet.json。");
            byte[] bytes = ReadEntry(json);
            int start = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? 3 : 0;
            using var doc = JsonDocument.Parse(bytes.AsMemory(start), new JsonDocumentOptions { MaxDepth = 8 });
            var root = doc.RootElement;
            CheckMembers(root, "formatVersion", "name", "description", "author", "animations");
            var version = Required(root, "formatVersion", JsonValueKind.Number);
            if (!version.TryGetInt32(out int format) || format != 1)
                throw new InvalidDataException("暂时只支持 formatVersion 为 1 的宠物包。");
            string Optional(string key) => root.TryGetProperty(key, out _)
                ? Required(root, key, JsonValueKind.String).GetString()! : "";
            var pack = new PetPack(Required(root, "name", JsonValueKind.String).GetString()!, Optional("author"), Optional("description"));

            return pack.Build(p =>
            {
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var animations = Required(root, "animations", JsonValueKind.Object);
                foreach (var item in animations.EnumerateObject())
                {
                    CheckMembers(item.Value, "fps", "frames");
                    double fps = Required(item.Value, "fps", JsonValueKind.Number).GetDouble();
                    var frames = p.AddAction(item.Name, fps);
                    foreach (var reference in Required(item.Value, "frames", JsonValueKind.Array).EnumerateArray())
                    {
                        if (reference.ValueKind != JsonValueKind.String)
                            throw new InvalidDataException("每个动作帧必须写成 PNG 的相对路径。");
                        string key = SafePath(reference.GetString()!);
                        if (!key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                            !entries.TryGetValue(key, out var file) || file.FullName.EndsWith('/'))
                            throw new InvalidDataException($"未找到 PNG 动画帧：{key}。");
                        if (!used.Add(key))
                            throw new InvalidDataException($"动画帧路径重复：{key}。");
                        using var image = DecodedImage.Open(ReadEntry(file), pngOnly: true);
                        p.Append(frames, image);
                    }
                }
                if (entries.Any(pair => !pair.Value.FullName.EndsWith('/') &&
                    pair.Value != json && !used.Contains(pair.Key)))
                    throw new InvalidDataException("宠物包内有未在清单中引用的图片。");
            });
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"pet.json 格式错误，请检查第 {(ex.LineNumber ?? 0) + 1} 行。", ex);
        }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or InvalidOperationException or EndOfStreamException)
        {
            throw new InvalidDataException("宠物包已损坏，或使用了不支持的压缩方式。", ex);
        }
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        byte[] data = new byte[(int)entry.Length];
        stream.ReadExactly(data);
        if (stream.ReadByte() != -1)
            throw new InvalidDataException("解压后文件长度与清单不一致。");
        return data;
    }

    private static string SafePath(string value)
    {
        // These keys are for in-memory lookup only. No archive path ever reaches a filesystem API.
        if (value.Length is < 1 or > 180 || value.Any(c => char.IsControl(c) || c is '\\' or ':' or '?' or '*' or '"' or '<' or '>' or '|' or '%' or '\ufffd'))
            throw new InvalidDataException("包内路径不合法，请使用相对路径和正斜线。");
        string normalized = value.Normalize(NormalizationForm.FormC);
        foreach (string part in normalized.Split('/'))
        {
            if (part.Length == 0 || part.Trim() != part || part.EndsWith('.'))
                throw new InvalidDataException("包内路径不允许绝对路径、空目录名或上级目录。");
            string stem = part.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (stem is "CON" or "AUX" or "PRN" or "NUL" or "CONIN$" or "CONOUT$" ||
                (stem.Length == 4 && stem[..3] is "COM" or "LPT" && "0123456789¹²³".Contains(stem[3])))
                throw new InvalidDataException("包内路径不能使用系统设备名称。");
        }
        return normalized;
    }

    private static JsonElement Required(JsonElement element, string key, JsonValueKind kind)
    {
        if (!element.TryGetProperty(key, out var value) || value.ValueKind != kind)
            throw new InvalidDataException($"pet.json 缺少 {key} 或类型不正确。");
        return value;
    }

    private static void CheckMembers(JsonElement element, params string[] allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("pet.json 需要使用对象结构。");
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in element.EnumerateObject())
            if (!allowed.Contains(property.Name) || !keys.Add(property.Name))
                throw new InvalidDataException($"pet.json 包含不支持或重复的字段：{property.Name}。");
    }

    /// <summary>Exports canonical PNG frames and a v1 manifest. Replaces an existing target only after success.</summary>
    public void Save(string path, string? name = null, string? author = null, string? description = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        string destination = Path.GetFullPath(path);
        string temp = Path.Combine(Path.GetDirectoryName(destination)!, $".{Guid.NewGuid():N}.tmp");
        using var metadata = new PetPack(name ?? Name, author ?? Author, description ?? Description);
        using var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: Encoding.UTF8))
                WriteArchive(archive, metadata);
            if (file.Length > MaxTotalBytes)
                throw new InvalidDataException("导出的宠物包超过 64 MiB。");
            file.Flush(flushToDisk: true);
            file.Close();
            File.Move(temp, destination, overwrite: true);
        }
        catch
        {
            file.Close();
            File.Delete(temp);
            throw;
        }
    }

    private void WriteArchive(ZipArchive archive, PetPack metadata)
    {
        using var manifest = new MemoryStream();
        using var writer = new Utf8JsonWriter(manifest, new()
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        writer.WriteStartObject();
        writer.WriteNumber("formatVersion", 1);
        writer.WriteString("name", metadata.Name);
        writer.WriteString("author", metadata.Author);
        writer.WriteString("description", metadata.Description);
        writer.WriteStartObject("animations");
        long total = 0;
        int folder = 0;
        using var data = new MemoryStream();
        foreach (var (action, animation) in _animations)
        {
            writer.WriteStartObject(action);
            writer.WriteNumber("fps", animation.Fps);
            writer.WriteStartArray("frames");
            for (int i = 0; i < animation.Frames.Count; i++)
            {
                string key = $"frames/{folder:D2}/{i:D3}.png";
                data.SetLength(0);
                animation.Frames[i].Save(data, ImageFormat.Png);
                if (data.Length > MaxFrameBytes || (total += data.Length) > MaxTotalBytes)
                    throw new InvalidDataException("导出图片过大，单帧上限为 16 MiB，总计 64 MiB。");
                using var entry = archive.CreateEntry(key, CompressionLevel.NoCompression).Open();
                data.WriteTo(entry);
                writer.WriteStringValue(key);
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
            folder++;
        }
        writer.WriteEndObject();
        writer.WriteEndObject();
        writer.Flush();
        if (manifest.Length > MaxManifestBytes || total + manifest.Length > MaxTotalBytes)
            throw new InvalidDataException("导出清单或宠物包过大。");
        using var json = archive.CreateEntry("pet.json", CompressionLevel.Optimal).Open();
        manifest.WriteTo(json);
    }
}
