using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace WhiteDragon.Studio;

public sealed record PetEntry(string Id, string Name, string Author, string Description, bool IsBuiltIn, ImageSource Thumbnail);
public sealed class PetOptions
{
    public int Size { get; set; } = 224; // 80..480
    public int Opacity { get; set; } = 100; // 25..100
    public int Volume { get; set; } = 60; // 0..100
    public bool Muted
    {
        get; set;
    }
    public bool Effects { get; set; } = true;
    public bool Mirror
    {
        get; set;
    }
    public bool TrackCursor { get; set; } = true;
    public bool HoverPat { get; set; } = true;
    public bool IdleActions { get; set; } = true;
    public int IdleSeconds { get; set; } = 22; // 5..180
    public int Movement
    {
        get; set;
    } // 0 stay, 1 chase cursor, 2 wander
    public int Speed { get; set; } = 100; // 25..200 %
    public const int MinFps = 15, MaxFps = 120;
    public int Fps { get; set; } = 90;
    public bool Pinned { get; set; } = true;
    public bool ClickThrough
    {
        get; set;
    }
    public bool Locked
    {
        get; set;
    }
    public bool HideFullscreen
    {
        get; set;
    }
    public bool AutoStart
    {
        get; set;
    }
    public bool Hotkeys
    {
        get; set;
    } // off by default
    public string HeadAction { get; set; } = "pat";
    public string BodyAction { get; set; } = "love";
    public string DoubleAction { get; set; } = "jump";
    public bool Speech
    {
        get; set;
    }
    public string IdleLines { get; set; } = "一起歇一下吧。\n今天也要记得喝水哦。\n我在这里陪你。";
    public string PatLine { get; set; } = "再摸一下嘛～";
    public string LoveLine { get; set; } = "这颗心送给你！";
    public string JumpLine { get; set; } = "接到星星啦！";
    public bool RestReminder
    {
        get; set;
    }
    public int RestMinutes { get; set; } = 45;
    public string ReminderText { get; set; } = "伸个懒腰，看看远处吧。";
    public PetOptions Copy() => (PetOptions)MemberwiseClone();
}
public interface IStudio
{
    string AppName
    {
        get;
    }
    IReadOnlyList<PetEntry> Pets
    {
        get;
    }
    string CurrentId
    {
        get;
    }
    PetOptions Options
    {
        get;
    } // copy; UI can edit and pass to Apply. Each character has its own settings.
    event EventHandler? Changed; // fired after external changes or library changes, not Apply
    void Apply(PetOptions options); // immediate, host throttles save
    void ResetOptions();
    void Select(string id);
    void Remove(string id); // user confirms in UI
    void Import(string path); // .petpack .zip .png .gif .jpg .webp
    void ImportGrid(string path, string name, int columns, int rows, double fps);
    void Create(string name, string author, string description, IReadOnlyDictionary<string, string[]> framesByAction, double fps);
    void Export(string id, string path); // .petpack
    void TestAction(string action); // pat, love, jump, wave, bow, think
    void TestBubble(string text);
    ImageSource Preview(string action, double seconds); // The host caches source frames.
    void Home();
    void OpenLibraryFolder();
    void ToggleVisible();
    bool IsHidden
    {
        get;
    }
}
