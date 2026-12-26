using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media.Imaging;
using WhiteDragon.Packs;
using WhiteDragon.Studio;

namespace WhiteDragon.Tests;

// Deliberately headless. Do not create DesktopPet, start message loops, play sounds,
// query startup settings, or touch the real profile. WPF thumbnails are frozen in memory.
internal static class Program
{
    private static int checks;

    [STAThread]
    public static void Main()
    {
        // All files, including recovery copies and removed packs, stay in this unique test folder.
        var sandbox = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, $"test-{Guid.NewGuid():N}"));
        try
        {
            CheckPreferences(sandbox.FullName);
            MotionChecks.Run(Check);
            CheckLibrary(sandbox.FullName);
            CheckSoundResources();
            Console.WriteLine($"PASS: {checks} application checks");
        }
        finally
        {
            foreach (var file in sandbox.EnumerateFiles("*", SearchOption.AllDirectories))
                file.Delete();
            foreach (var directory in sandbox.EnumerateDirectories("*", SearchOption.AllDirectories)
                         .OrderByDescending(item => item.FullName.Length))
                directory.Delete();
            sandbox.Delete();
        }
    }

    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException("FAILED: " + message);
        checks++;
    }

    private static void Reject<T>(Action action, string message) where T : Exception
    {
        try
        {
            action();
        }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("Unexpectedly accepted: " + message);
    }

    private static void CheckPreferences(string folder)
    {
        var defaults = Preferences.Load(folder);
        Check(defaults.Active == Preferences.DefaultId && defaults.Profiles.Count == 0, "new user defaults");
        Check(new PetOptions().Fps == 90, "fresh profiles use 90 FPS");
        Check(Preferences.Normalize(new PetOptions { Fps = 120 }).Fps == 120, "high refresh rate allowed");
        var bad = new PetOptions
        {
            Size = int.MinValue,
            Opacity = -1,
            Volume = -20,
            IdleSeconds = -5,
            Movement = -2,
            Speed = 0,
            Fps = -200,
            HeadAction = "oops",
            BodyAction = "",
            DoubleAction = null!,
            RestMinutes = 0,
            PatLine = null!,
            LoveLine = "  ",
            JumpLine = new string('星', 113),
            IdleLines = new string('好', 1000),
            ReminderText = null!
        };
        var low = Preferences.Normalize(bad);
        Check(low is { Size: 80, Opacity: 25, Volume: 0, IdleSeconds: 5, Movement: 0, Speed: 25, Fps: 15 },
            "lower bounds");
        Check(low is { HeadAction: "pat", BodyAction: "love", DoubleAction: "jump" }, "action fallback");
        Check(low.RestMinutes == 5 && low.PatLine == "" && low.LoveLine == "" && low.ReminderText == "",
            "speech handles blank or missing settings");
        Check(low.IdleLines.Length == 900 && low.JumpLine.Length == 54, "speech length limits");
        Check(bad.Size == int.MinValue && bad.HeadAction == "oops", "normalization is side-effect free");
        var high = Preferences.Normalize(new PetOptions
        {
            Size = int.MaxValue,
            Opacity = 101,
            Volume = 102,
            IdleSeconds = 500,
            Movement = 3,
            Speed = 300,
            Fps = 300,
            HeadAction = "think",
            BodyAction = "wave",
            DoubleAction = "bow",
            RestMinutes = 190,
            RestReminder = true,
            Speech = true,
            IdleLines = "你好～\n再见！",
            ReminderText = "喝水啦"
        });
        Check(high is { Size: 480, Opacity: 100, Volume: 100, IdleSeconds: 180, Movement: 2, Speed: 200, Fps: 120 },
            "upper bounds");
        Check(high is { HeadAction: "think", BodyAction: "wave", DoubleAction: "bow" }, "custom actions preserved");

        string id = Guid.NewGuid().ToString("N");
        var data = new Preferences { Active = id, X = -950, Y = 444, Hotkeys = true };
        data.Profiles.Add(id, high);
        data.Profiles.Add(Preferences.DefaultId, low);
        data.Save(folder);
        data.Y = 557;
        data.Save(folder);
        var restored = Preferences.Load(folder);
        Check(restored.Active == id && restored.X == -950 && restored.Y == 557 && restored.Hotkeys,
            "save, replace and reload a second-monitor position");
        Check(restored.Profiles.Count == 2 && restored.Profiles[id].Size == 480 &&
              restored.Profiles[Preferences.DefaultId].Volume == 0, "distinct profiles");
        Check(restored.Profiles[id] is
        {
            Speech: true, RestReminder: true, RestMinutes: 180,
            IdleLines: "你好～\n再见！", ReminderText: "喝水啦"
        }, "speech and reminder round trip");
        Check(!Directory.EnumerateFiles(folder, "*.tmp").Any(), "no temporary settings left");

        string path = Path.Combine(folder, "preferences.json");
        File.WriteAllText(path, """{"Active":"../not-an-id","Profiles":{}}""");
        Check(Preferences.Load(folder).Active == Preferences.DefaultId, "invalid active identifier reset");
        foreach (string broken in new[] { "{broken", """{"Profiles":null}""", "null", new string(' ', 4 * 1024 * 1024 + 1) })
        {
            File.WriteAllText(path, broken);
            var recovered = Preferences.Load(folder);
            Check(recovered.Active == Preferences.DefaultId && recovered.Profiles.Count == 0 && !File.Exists(path),
                "corrupt settings do not block startup");
            Check(Directory.EnumerateFiles(folder, "preferences.json.invalid-*").Any(file => File.ReadAllText(file) == broken),
                "verbatim recovery copy");
        }
        defaults.Save(folder);
        Check(Preferences.Load(folder).Active == Preferences.DefaultId, "save after recovery");
    }

    private static void CheckLibrary(string folder)
    {
        string png = Path.Combine(folder, "sample.png"), target = Path.Combine(folder, "export.petpack");
        using (var image = new Bitmap(64, 80))
        {
            using var g = Graphics.FromImage(image);
            g.FillEllipse(Brushes.Indigo, 2, 8, 60, 62);
            image.Save(png, ImageFormat.Png);
        }

        string installed;
        using (var library = new PetLibrary(folder, Preferences.DefaultId))
        {
            Check(library.IsDefault && library.StartupWarning == null && library.Name.Length > 0, "built-in startup");
            var entry = library.List().Single();
            Check(entry.IsBuiltIn && entry.Thumbnail is BitmapSource { IsFrozen: true, PixelHeight: <= 138 },
                "built-in thumbnail");
            var first = library.Preview("idle", 0);
            Check(first is BitmapSource { IsFrozen: true, PixelHeight: <= 388 } &&
                ReferenceEquals(first, library.Preview("idle", -1)), "negative preview time clamps to cached first frame");
            Check(!ReferenceEquals(first, library.Preview("idle", 1.1 / library.Active.Fps("idle"))), "preview advances");
            Check(ReferenceEquals(first, library.Preview("missing", 0)), "missing preview action reuses idle");
            CheckRendering(library.Active);
            CheckAtlasGaze(folder);

            using (var custom = PetPack.Load(png))
                installed = library.Install(custom, "雪团", "测试", "临时角色");
            File.Delete(png);
            Check(Guid.TryParseExact(installed, "N", out _) && library.Id == installed && !library.IsDefault,
                "installed character becomes active");
            Check(library.List().Count == 2 && library.List()[0].IsBuiltIn, "list updates after install");
            Check(library.Name == "雪团" && library.Active.Author == "测试" && library.Active.Description == "临时角色",
                "install metadata");
            Check(library.Preview("jump", .4) is BitmapSource { PixelWidth: 64, PixelHeight: 80 },
                "custom preview is independent of previous cache");
            var pose = Pose.Pick("jump", .6, 2, 1, 0, 0, false, 0);
            Check(ReferenceEquals(pose.Resolve(library.Active, false, 2, .6, "jump"),
                library.Active.Frame("idle", 0)), "custom missing pose uses idle");
            Reject<InvalidOperationException>(() => library.Remove(installed), "remove active character");
            Reject<InvalidOperationException>(() => library.Remove(Preferences.DefaultId), "remove built-in character");
            Reject<ArgumentException>(() => library.Select("../sample"), "select bad identifier");
            Check(library.Id == installed && library.Active.Name == "雪团", "failed switch leaves current character intact");
            Reject<InvalidDataException>(() => library.Export(installed, Path.Combine(library.Folder, "bad.petpack")),
                "export into live library");
            Reject<InvalidDataException>(() => library.Export(installed, target + ".txt"), "export wrong extension");
            library.Export(installed, target);
            using var reloaded = PetPack.Load(target);
            Check(reloaded.Name == "雪团" && reloaded.Frame("idle", 0).GetPixel(30, 32).A == 255,
                "export to standalone file");
        }
        string corruptId = Guid.NewGuid().ToString("N");
        string corrupt = Path.Combine(folder, "Pets", corruptId + ".petpack");
        File.WriteAllText(corrupt, "invalid");
        using (var next = new PetLibrary(folder, installed))
        {
            Check(next.Id == installed && next.StartupWarning == null, "reopen installed character");
            Check(next.List().Count == 2 && File.ReadAllText(corrupt) == "invalid", "scan skips corrupt files without removal");
            Reject<InvalidDataException>(() => next.Select(corruptId), "corrupt selection");
            Check(next.Id == installed && next.Name == "雪团", "failed read does not dispose previous pack");
            next.Select(Preferences.DefaultId);
            next.Export(installed, target);
            next.Remove(installed);
            Check(next.IsDefault && next.List().Count == 1, "switch and remove");
            string retired = Path.Combine(next.Folder, "Removed", installed + ".petpack");
            Check(File.Exists(retired) && !File.Exists(Path.Combine(next.Folder, installed + ".petpack")),
                "removed character can be recovered");
            using var backup = PetPack.Load(retired);
            Check(backup.Name == "雪团", "removed backup still decodes");
        }
        using var fallback = new PetLibrary(folder, corruptId);
        Check(fallback.IsDefault && !string.IsNullOrWhiteSpace(fallback.StartupWarning), "startup recovery");
        Check(fallback.List().Single().IsBuiltIn, "retired characters remain out of library");
    }

    private static void CheckAtlasGaze(string folder)
    {
        // The 11-row layout has two gaze strips and no explicit cardinal-direction strip.
        string sheet = Path.Combine(folder, "sheet.png");
        using (var atlas = new Bitmap(8 * 12, 11 * 16))
        {
            using var g = Graphics.FromImage(atlas);
            g.Clear(Color.Coral);
            atlas.Save(sheet, ImageFormat.Png);
        }
        using var pack = PetPack.FromGrid("atlas", sheet, 8, 11);
        for (int i = 0; i < 16; i++)
        {
            double angle = i * Math.PI / 8;
            var pose = Pose.Pick("idle", 0, 1, 1, Math.Sin(angle), -Math.Cos(angle), false, 0);
            var expected = pack.Frame(i < 8 ? "lookRight" : "lookLeft", i % 8);
            Check(ReferenceEquals(pose.Resolve(pack, false, 1, 0, "idle"), expected),
                $"11-row gaze direction {i}");
        }
    }

    private static void CheckRendering(PetPack pack)
    {
        string[] names = ["idle", "runRight", "runLeft", "wave", "jump", "bow",
            "love", "think", "pat", "look", "lookRight", "lookLeft"];
        foreach (string key in names)
            Check(pack.Actions.Contains(key) && pack.Count(key) > 0, $"built-in action {key}");

        using var bitmap = new Bitmap(360, 336, PixelFormat.Format32bppPArgb);
        const float scale = .31f;
        const int x = 180, y = 308;

        void Draw(Pose pose, string state, double age, bool mirror)
        {
            Bitmap frame = pose.Resolve(pack, true, 3 + age, age, state);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                pose.Paint(g, frame, scale, x, y, mirror);
            }
            var body = Coverage(bitmap);
            Check(body.Visible > 1000 && !body.Clipped, $"{state} at {age} mirror={mirror} must fit");
        }

        foreach (int side in new[] { -1, 1 })
        {
            foreach (var (state, times) in new Dictionary<string, double[]>
            {
                ["idle"] = [0, .78],
                ["drag"] = [.2, .9],
                ["pat"] = [.02, .18, .83, 1.55],
                ["love"] = [.2, .58, 1.24, 1.72, 2.22],
                ["jump"] = [.07, .19, .61, .94, 1.14, 1.43],
                ["wave"] = [.04, .33, .72, 1.41],
                ["run"] = [.02, .19, .34, .58],
                ["think"] = [.2, .7, 1.6, 2],
                ["bow"] = [.04, .67, 1.19]
            })
            {
                bool emitted = false;
                foreach (double age in times)
                {
                    var pose = Pose.Pick(state, age, 3 + age, side, 0, 0, false, 0);
                    Draw(pose, state, age, side < 0);
                    using (var g = Graphics.FromImage(bitmap))
                    {
                        g.Clear(Color.Transparent);
                        g.TranslateTransform(x, y);
                        g.ScaleTransform(scale, scale);
                        var before = g.Transform.Elements;
                        Effects.Draw(g, state, age, side);
                        Check(before.SequenceEqual(g.Transform.Elements), "effect restores transform");
                    }
                    var effect = Coverage(bitmap);
                    emitted |= effect.Visible > 0;
                    Check(!effect.Clipped, $"{state} effect at {age} must fit");
                }
                if (state is "pat" or "love" or "jump" or "wave" or "run")
                    Check(emitted, $"{state} must paint a visible effect");
            }
        }
        var directions = new HashSet<Bitmap>();
        for (int i = 0; i < 16; i++)
        {
            double angle = i * Math.PI / 8;
            var pose = Pose.Pick("idle", 0, 1, 1, Math.Sin(angle), -Math.Cos(angle), false, 0);
            Draw(pose, "idle", 0, false);
            directions.Add(pose.Resolve(pack, true, 1, 0, "idle"));
        }
        Check(directions.Count == 16, "sixteen discrete gaze directions");
        var blink = Pose.Pick("idle", 0, 1, 1, 1, 0, true, .08);
        Check(ReferenceEquals(blink.Resolve(pack, true, 1, 0, "idle"), pack.Frame("idle", 2)),
            "blink takes priority over gaze");
        var jump = Pose.Pick("jump", .61, 1, 1, 0, 0, false, 0);
        Check(jump.Lift > 180, "jump reaches apex");
    }

    private static (int Visible, bool Clipped) Coverage(Bitmap image)
    {
        var bits = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly,
            PixelFormat.Format32bppPArgb);
        try
        {
            byte[] row = new byte[bits.Width * 4];
            int count = 0;
            bool clipped = false;
            for (int y = 0; y < bits.Height; y++)
            {
                Marshal.Copy(bits.Scan0 + bits.Stride * y, row, 0, row.Length);
                for (int x = 0; x < bits.Width; x++)
                {
                    if (row[x * 4 + 3] < 10)
                        continue;
                    count++;
                    if (x == 0 || x == bits.Width - 1 || y == 0 || y == bits.Height - 1)
                        clipped = true;
                }
            }
            return (count, clipped);
        }
        finally { image.UnlockBits(bits); }
    }

    private static void CheckSoundResources()
    {
        // Validate the assumptions of Audio's sample-volume loop without starting playback.
        foreach (string cue in new[] { "pat", "love", "jump", "star" })
        {
            using var stream = typeof(Audio).Assembly.GetManifestResourceStream("Sound." + cue)
                ?? throw new InvalidOperationException($"Missing sound {cue}");
            using var reader = new BinaryReader(stream);
            string Tag() => Encoding.ASCII.GetString(reader.ReadBytes(4));
            Check(Tag() == "RIFF" && reader.ReadUInt32() == stream.Length - 8 && Tag() == "WAVE", $"{cue} RIFF");
            Check(Tag() == "fmt " && reader.ReadUInt32() == 16 && reader.ReadUInt16() == 1, $"{cue} PCM");
            int channels = reader.ReadUInt16(), rate = reader.ReadInt32(), bytesPerSecond = reader.ReadInt32();
            int alignment = reader.ReadUInt16(), depth = reader.ReadUInt16();
            Check(channels is 1 or 2 && rate > 0 && bytesPerSecond == rate * alignment &&
                depth == 16 && alignment == channels * 2, $"{cue} signed samples");
            Check(Tag() == "data" && reader.ReadUInt32() == stream.Length - 44 &&
                stream.Position == 44 && (stream.Length - 44) % alignment == 0, $"{cue} PCM size");
            int peak = 0;
            while (stream.Position < stream.Length)
                peak = Math.Max(peak, Math.Abs((int)reader.ReadInt16()));
            Check(peak is > 0 and < 32767, $"{cue} has non-silent unclipped samples");
        }
    }
}
