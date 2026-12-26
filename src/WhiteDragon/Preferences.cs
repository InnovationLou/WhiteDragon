using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using WhiteDragon.Studio;

namespace WhiteDragon;

internal sealed class Preferences
{
    public const string DefaultId = "white-dragon";
    public string Active { get; set; } = DefaultId;
    public Dictionary<string, PetOptions> Profiles { get; set; } = new();
    public int? X
    {
        get; set;
    }
    public int? Y
    {
        get; set;
    }
    public bool Hotkeys
    {
        get; set;
    }
    public static string[] Actions { get; } = ["pat", "love", "jump", "wave", "bow", "think"];

    public static PetOptions Normalize(PetOptions source)
    {
        var p = source.Copy();
        p.Size = Math.Clamp(p.Size, 80, 480);
        p.Opacity = Math.Clamp(p.Opacity, 25, 100);
        p.Volume = Math.Clamp(p.Volume, 0, 100);
        p.IdleSeconds = Math.Clamp(p.IdleSeconds, 5, 180);
        p.Movement = Math.Clamp(p.Movement, 0, 2);
        p.Speed = Math.Clamp(p.Speed, 25, 200);
        p.Fps = Math.Clamp(p.Fps, PetOptions.MinFps, PetOptions.MaxFps);
        p.RestMinutes = Math.Clamp(p.RestMinutes, 5, 180);
        static string Text(string? value, int max = 54)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "";
            int n = Math.Min(value.Length, max);
            if (char.IsHighSurrogate(value[n - 1]))
                n--;
            return value[..n];
        }
        p.PatLine = Text(p.PatLine);
        p.LoveLine = Text(p.LoveLine);
        p.JumpLine = Text(p.JumpLine);
        p.IdleLines = Text(p.IdleLines, 900);
        p.ReminderText = Text(p.ReminderText);
        if (Array.IndexOf(Actions, p.HeadAction) < 0)
            p.HeadAction = "pat";
        if (Array.IndexOf(Actions, p.BodyAction) < 0)
            p.BodyAction = "love";
        if (Array.IndexOf(Actions, p.DoubleAction) < 0)
            p.DoubleAction = "jump";
        return p;
    }
    public static Preferences Load(string directory)
    {
        var path = Path.Combine(directory, "preferences.json");
        try
        {
            if (!File.Exists(path))
                return new();
            if (new FileInfo(path).Length > 4 * 1024 * 1024)
                throw new JsonException();
            var data = JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(path)) ?? throw new JsonException();
            if (data.Profiles == null)
                throw new JsonException();
            if (!Guid.TryParseExact(data.Active, "N", out _))
                data.Active = DefaultId;
            return data;
        }
        catch (JsonException)
        {
            File.Move(path, path + ".invalid-" + Guid.NewGuid().ToString("N"));
            return new();
        }
    }
    public void Save(string folder)
    {
        var file = Path.Combine(folder, "preferences.json");
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, file, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
