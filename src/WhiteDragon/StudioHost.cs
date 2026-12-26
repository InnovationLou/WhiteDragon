using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Media;
using WhiteDragon.Studio;
using WhiteDragon.Packs;

namespace WhiteDragon;

internal sealed partial class DesktopPet
{
    StudioWindow? studio;
    public string AppName => Program.Title;
    public string CurrentId => library.Id;
    public PetOptions Options => opt.Copy();
    public IReadOnlyList<PetEntry> Pets => library.List();
    public event EventHandler? Changed;
    public bool IsHidden => hidden || suppressed;
    public ImageSource Preview(string action, double seconds)
    {
        // The built-in idle strip is one short blink. Leave time between blinks.
        if (library.IsDefault && action == "idle")
        {
            double t = seconds % 3.9;
            int frame = t < 3.60 ? 0 : t < 3.69 ? 1 : t < 3.79 ? 2 : 3;
            seconds = (frame + 0.5) / library.Active.Fps(action);
        }
        return library.Preview(action, seconds);
    }
    void Notify() => Changed?.Invoke(this, EventArgs.Empty);

    public void OpenStudio()
    {
        if (studio == null)
        {
            var window = new StudioWindow(this);
            window.Closed += (_, _) => studio = null;
            ElementHost.EnableModelessKeyboardInterop(window);
            studio = window;
            window.Show();
        }
        if (studio.WindowState == System.Windows.WindowState.Minimized)
            studio.WindowState = System.Windows.WindowState.Normal;
        studio.Activate();
    }

    PetOptions Profile()
    {
        var profile = prefs.Profiles.GetValueOrDefault(library.Id) ?? new PetOptions();
        var result = Preferences.Normalize(profile);
        result.Hotkeys = prefs.Hotkeys;
        result.AutoStart = DesktopServices.Startup;
        return result;
    }
    void SaveSettings()
    {
        prefs.Active = library.Id;
        prefs.Profiles[library.Id] = opt.Copy();
        prefs.X = feet.X;
        prefs.Y = feet.Y;
        prefs.Hotkeys = opt.Hotkeys;
        saveAfter = Now + .37;
    }
    void FlushSettings()
    {
        saveAfter = 0;
        try
        {
            prefs.Save(directory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notice("本次更改只对当前会话有效，无法写入设置文件。");
        }
    }
    void UpdatePet(PetOptions value)
    {
        bool changedMotion = value.Movement != opt.Movement;
        bool changedIdle = value.IdleSeconds != opt.IdleSeconds;
        if (value.RestMinutes != opt.RestMinutes || value.RestReminder != opt.RestReminder)
            reminderAt = Now + value.RestMinutes * 60;
        opt = value;
        Constrain(Screen.FromPoint(feet).WorkingArea);
        if (changedMotion)
        {
            motion.Reset();
            running = roaming = false;
            waitFollow = Now + .35;
            roamAfter = Now + .5;
        }
        if (changedIdle)
            nextIdle = Now + opt.IdleSeconds;
        if (pinned != TopMost)
        {
            Above(pinned);
            particles.Above(pinned);
            bubble.Above(pinned);
        }
        SetPassive(opt.ClickThrough);
        if (mute)
        {
            cue1 = cue2 = 0;
            audio.Stop();
        }
        checkScreen = 0;
    }
    public void Apply(PetOptions options)
    {
        var p = Preferences.Normalize(options);
        bool keys = p.Hotkeys != opt.Hotkeys;
        if (keys && !DesktopServices.BindKeys(Handle, p.Hotkeys))
            throw new InvalidOperationException("有快捷键已被占用，请关闭冲突的软件再试。");
        try
        {
            if (opt.AutoStart != p.AutoStart)
                DesktopServices.Startup = p.AutoStart;
        }
        catch
        {
            if (keys)
                DesktopServices.BindKeys(Handle, opt.Hotkeys);
            throw;
        }
        UpdatePet(p);
        SaveSettings();
    }
    public void ResetOptions()
    {
        Apply(new PetOptions { AutoStart = opt.AutoStart, Hotkeys = opt.Hotkeys });
        Notify();
    }
    void OnCharacterChanged()
    {
        bubble.Hide();
        bubbleEnd = 0;
        ScheduleRest();
        UpdatePet(Profile());
        SaveSettings();
        Wake();
        Notify();
    }
    public void Select(string id)
    {
        if (id == library.Id)
            return;
        SaveSettings();
        library.Select(id);
        OnCharacterChanged();
    }
    public void Remove(string id)
    {
        if (id == Preferences.DefaultId)
            throw new InvalidOperationException("内置角色不可移除。");
        if (id == library.Id)
            Select(Preferences.DefaultId);
        library.Remove(id);
        prefs.Profiles.Remove(id);
        SaveSettings();
        Notify();
    }
    void Install(PetPack pack, string? name = null, string? author = null, string? description = null)
    {
        using (pack)
        {
            SaveSettings();
            library.Install(pack, name, author, description);
            OnCharacterChanged();
        }
    }
    public void Import(string path) => Install(PetPack.Load(path));
    public void ImportGrid(string path, string name, int columns, int rows, double fps) =>
        Install(PetPack.FromGrid(name, path, columns, rows, fps));
    public void Create(string name, string author, string description, IReadOnlyDictionary<string, string[]> framesByAction, double fps) =>
        Install(PetPack.FromFrames(name, framesByAction, fps), name, author, description);
    public void Export(string id, string path) => library.Export(id, path);
    public void OpenLibraryFolder() => Process.Start(new ProcessStartInfo(library.Folder) { UseShellExecute = true });
    public void Home()
    {
        opt.Movement = 0;
        DockHome();
        Wake();
        SaveSettings();
        Notify();
    }
    public void TestAction(string action)
    {
        if (Array.IndexOf(Preferences.Actions, action) < 0)
            return;
        if (hidden)
        {
            Wake();
            Notify();
        }
        Act(action, true);
    }
    public void ToggleVisible()
    {
        if (!IsHidden)
        {
            hidden = true;
            running = pressed = dragging = false;
            particles.Hide();
            bubble.Hide();
            bubbleEnd = 0;
            Hide();
            audio.Stop();
            timer.Period = .240;
        }
        else
            Wake();
        Notify();
    }
    void Wake()
    {
        hidden = suppressed = false;
        Constrain(Screen.FromPoint(feet).WorkingArea);
        if (!Visible)
            Show();
        Above(pinned);
        if (!pinned)
            BringToFront();
        Act("wave", false);
        timer.Period = 1d / opt.Fps;
    }
    void Notice(string message) => tray.ShowBalloonTip(4000, AppName, message, ToolTipIcon.Info);
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && isReady && !closing)
        {
            switch (m.WParam.ToInt32())
            {
                case 100:
                    ToggleVisible();
                    break;
                case 101:
                    Quick(p => p.ClickThrough = !p.ClickThrough);
                    break;
                case 102:
                    OpenStudio();
                    break;
            }
            return;
        }
        base.WndProc(ref m);
    }
}
