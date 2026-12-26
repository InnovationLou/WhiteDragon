using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text;
using WhiteDragon.Packs;

// Framework-only smoke and regression tests. Optional arguments are real packs or loose images.
int passed = 0;
void Check(bool condition, string label)
{
    if (!condition)
        throw new Exception("FAILED: " + label);
    passed++;
}
void Reject(Func<PetPack> load, string label)
{
    try
    {
        using var unexpected = load();
    }
    catch (InvalidDataException) { passed++; return; }
    throw new Exception("Unexpectedly accepted: " + label);
}
static MemoryStream Package(string manifest, params (string Key, byte[] Bytes)[] files)
{
    var stream = new MemoryStream();
    using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
    {
        static void Put(ZipArchive archive, string name, byte[] bytes)
        {
            using var output = archive.CreateEntry(name).Open();
            output.Write(bytes);
        }
        Put(zip, "pet.json", Encoding.UTF8.GetBytes(manifest));
        foreach (var (key, bytes) in files)
            Put(zip, key, bytes);
    }
    stream.Position = 0;
    return stream;
}

var root = Directory.CreateTempSubdirectory("WhiteDragon-Packs-");
string Local(string name) => Path.Combine(root.FullName, name);
try
{
    string red = Local("红.png"), blue = Local("蓝.png"), jpg = Local("photo.jpg");
    using (var image = new Bitmap(20, 32))
    {
        image.SetPixel(8, 13, Color.FromArgb(190, 245, 0, 0));
        image.Save(red, ImageFormat.Png);
        image.SetPixel(8, 13, Color.Blue);
        image.Save(blue, ImageFormat.Png);
        image.Save(jpg, ImageFormat.Jpeg);
        image.Save(Local("still.gif"), ImageFormat.Gif);
    }
    using (var still = PetPack.Load(Local("still.gif")))
        Check(still.Count("idle") == 1, "single-frame GIF");
    using (var photo = PetPack.Load(jpg))
        Check(photo.Frame("jump", 999).Size == new Size(20, 32), "JPEG dimensions");
    using (var single = PetPack.Load(red))
    {
        Check(single.Name == "红", "default name");
        Check(single.Count("idle") == 1 && single.Count("missing") == 1, "single PNG");
        Check(single.Frame("jump", -1).GetPixel(8, 13).A == 190, "translucent pixels");
        Check(single.Frame("idle", 0).GetPixel(0, 0).A == 0, "alpha channel");
    }

    // Two independent one-pixel GIF frames, red then blue, delayed by 100 and 300 ms.
    string gif = Local("blink.gif");
    File.WriteAllBytes(gif, Convert.FromHexString(
        "47494638396101000100800000FF00000000FF" +
        "21F904000A0000002C0000000001000100000202440100" +
        "21F904001E0000002C00000000010001000002024C01003B"));
    using (var blink = PetPack.Load(gif))
    {
        Check(blink.Count("idle") == 2 && blink.Fps("idle") == 5, "GIF frame count and mean delay");
        Check(blink.Frame("idle", 0).GetPixel(0, 0).R == 255, "GIF first frame");
        Check(blink.Frame("idle", 1).GetPixel(0, 0).B == 255, "GIF second frame");
    }

    string path = Local("demo.petpack");
    var actions = new Dictionary<string, string[]> { ["idle"] = [red, blue], ["glanceLeft"] = [gif], ["look01"] = [red] };
    using (var original = PetPack.FromFrames("手作", actions, 12.5))
    {
        original.Save(path, "雪团", "花园", "两帧\n动画");
        Check(original.Name == "手作", "metadata overrides do not mutate source");
        Check(original.Count("GLANCELEFT") == 2 && original.Fps("glanceLeft") == 12.5, "GIF builder expansion");
        Check(ReferenceEquals(original.Frame("idle", -1), original.Frame("unknown", 3)), "wrapped fallback lookup");
        Check(original.Frame("look01", int.MinValue).PixelFormat == PixelFormat.Format32bppPArgb, "PArgb cache");
        var bytes = File.ReadAllBytes(path);
        try
        {
            original.Save(path, " ");
            throw new Exception("Expected blank name rejection");
        }
        catch (InvalidDataException) { }
        Check(bytes.SequenceEqual(File.ReadAllBytes(path)), "invalid export preserves destination");
    }
    var reloaded = PetPack.Load(path);
    Check(reloaded.Name == "雪团" && reloaded.Author == "花园" && reloaded.Description == "两帧\n动画", "UTF-8 round trip");
    Check(reloaded.Count("idle") == 2 && reloaded.Fps("jump") == 12.5, "FPS round trip");
    Check(reloaded.Frame("idle", -1).GetPixel(8, 13).B == 255, "frame order");
    Check(reloaded.Frame("idle", 2).GetPixel(8, 13).A == 190, "saved alpha");
    reloaded.Save(path);
    reloaded.Dispose();
    reloaded.Dispose();
    try
    {
        reloaded.Frame("idle", 0);
        throw new Exception("Use after dispose");
    }
    catch (ObjectDisposedException) { passed++; }

    using (var stream = File.OpenRead(path))
    {
        using var pack = PetPack.Load(stream);
        Check(stream.CanRead && pack.Actions.Contains("look01"), "caller owns the stream");
    }
    using (var stream = new MemoryStream())
    {
        stream.WriteByte(0);
        stream.Write(File.ReadAllBytes(path));
        stream.Position = 1;
        using var pack = PetPack.Load(stream);
        Check(pack.Actions.Count == 3, "stream starting at an offset");
    }

    foreach (int rowCount in new[] { 9, 11, 12 })
    {
        int w = rowCount == 12 ? 8 : 192, h = rowCount == 12 ? 10 : 208;
        string sheet = Local($"grid-{rowCount}.png");
        using (var atlas = new Bitmap(w * 8, h * rowCount))
        {
            for (int y = 0; y < rowCount; y++)
            {
                atlas.SetPixel(1, h * y + 1, Color.Red);
                atlas.SetPixel(w * 7 + 1, h * y + 1, Color.Blue);
            }
            atlas.Save(sheet, ImageFormat.Png);
        }
        using var pack = rowCount == 12 ? PetPack.FromGrid("custom", sheet, 8, 12) : PetPack.Load(sheet);
        Check(pack.Actions.Count == rowCount && pack.Count("idle") == 2, "atlas rows + empty cells");
        Check(pack.Frame("pat", 1).Size == new Size(w, h), "preserve cell origin");
        Check(pack.Frame("idle", 1).GetPixel(1, 1).B == 255, "cell coordinates");
        Check(pack.Actions.Contains("look") == (rowCount == 12), "look row mapping");
        Check(pack.Actions.Contains("lookRight") == (rowCount >= 11), "direction row mapping");
    }

    Reject(() => PetPack.FromFrames("x", new Dictionary<string, string[]> { ["jump"] = [red] }), "missing idle");
    Reject(() => PetPack.FromFrames("x", actions, double.NaN), "invalid FPS");
    Reject(() => PetPack.FromGrid("x", blue, 3, 5), "non-integer cell size");
    Reject(() => PetPack.FromGrid("x", blue, int.MaxValue, 3), "excessive cell count");
    Reject(() => PetPack.FromFrames("x", new Dictionary<string, string[]> { ["idle"] = [red], ["IDLE"] = [blue] }), "case collision");

    byte[] png = File.ReadAllBytes(red);
    const string manifest = """
        {"formatVersion":1,"name":"测试","animations":{"idle":{"fps":9,"frames":["idle/0.png"]}}}
        """;
    using (var archive = Package("\ufeff" + manifest, ("idle/", []), ("idle/0.png", png)))
    using (var minimal = PetPack.Load(archive))
        Check(minimal.Author == "" && minimal.Fps("jump") == 9, "BOM, safe directories, optional metadata");
    foreach (string bad in new[] { "../bad.png", "a/../bad.png", "/abs.png", @"a\b.png", "C:/a.png",
        "a//b.png", "NUL.png", "F:ads.png", "a/./b.png", "%2e%2e/b.png", "bin.exe", "PET.JSON", "Idle/0.PNG" })
    {
        using var z = Package(manifest, ("idle/0.png", png), (bad, png));
        Reject(() => PetPack.Load(z), "unsafe or duplicate entry " + bad);
    }
    foreach (string bad in new[] { "../p.png", "a/../p.png", "/p.png", @"a\b.png", "C:/p.png", "PRN.png", "bad:ads.png" })
    {
        string changed = manifest.Replace("\"idle/0.png\"", System.Text.Json.JsonSerializer.Serialize(bad));
        using var z = Package(changed, (bad, png));
        Reject(() => PetPack.Load(z), "unsafe referenced path " + bad);
    }
    using (var z = Package(manifest, ("idle/0.png", png), ("é.png", png), ("e\u0301.png", png)))
        Reject(() => PetPack.Load(z), "normalized duplicate");
    foreach (string badJson in new[] {
        manifest.Replace("idle/0.png", "../0.png"),
        manifest.Replace("idle/0.png", "missing.png"),
        manifest.Replace("idle", "jump"),
        manifest.Replace("\"fps\":9", "\"fps\":9,\"fps\":12"),
        manifest.Replace("\"fps\":9", "\"fps\":0"),
        manifest.Replace("\"fps\":9", "\"fps\":1e400"),
        manifest.Replace("Version\":1", "Version\":2"),
        manifest.Replace("\"idle/0.png\"", "\"idle/0.png\",\"idle/0.png\""),
        manifest.Replace("\"idle/0.png\"", ""),
        "{"
    })
    {
        using var z = Package(badJson, ("idle/0.png", png));
        Reject(() => PetPack.Load(z), "bad manifest");
    }
    using (var z = Package(manifest, ("idle/0.png", File.ReadAllBytes(jpg))))
        Reject(() => PetPack.Load(z), "non-PNG frame");
    using (var z = Package(manifest, Enumerable.Range(0, 400).Select(i => ($"img/{i}.png", png)).ToArray()))
        Reject(() => PetPack.Load(z), "entry count");
    using (var z = Package(manifest, ("idle/0.png", new byte[16 * 1024 * 1024 + 1])))
        Reject(() => PetPack.Load(z), "large decompressed size");
    var huge = png.ToArray();
    BinaryPrimitives.WriteUInt32BigEndian(huge.AsSpan(16), 100000);
    using (var z = Package(manifest, ("idle/0.png", huge)))
        Reject(() => PetPack.Load(z), "oversize image header");
    using (var z = Package(manifest, ("idle/0.png", png)))
    {
        using (var archive = new ZipArchive(z, ZipArchiveMode.Update, true))
            archive.GetEntry("idle/0.png")!.ExternalAttributes = unchecked((int)0xa1ff0000);
        z.Position = 0;
        Reject(() => PetPack.Load(z), "symbolic link");
    }
    using (var z = new MemoryStream([1, 2, 3]))
        Reject(() => PetPack.Load(z), "truncated archive");

    foreach (var extra in args)
    {
        using var pack = PetPack.Load(extra);
        Console.WriteLine($"{pack.Name} | {pack.Actions.Count} actions | {pack.Actions.Sum(pack.Count)} frames");
        Check(pack.Count("idle") > 0, extra);
        pack.Save(Local("export.zip"));
        using var again = PetPack.Load(Local("export.zip"));
        Check(again.Actions.Sum(again.Count) == pack.Actions.Sum(pack.Count), "extra package export");
    }
    Console.WriteLine($"PASS: {passed} checks");
}
finally
{
    foreach (var file in root.EnumerateFiles())
        file.Delete();
    root.Delete();
}
