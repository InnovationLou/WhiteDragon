using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Threading;
using Timer = System.Windows.Forms.Timer;
using WhiteDragon.Studio;
using WhiteDragon.Packs;

namespace WhiteDragon;

internal sealed partial class DesktopPet : AlphaWindow, IStudio
{
    readonly Audio audio = new();
    readonly AlphaWindow particles = new(true);
    readonly PetLibrary library;
    readonly Preferences prefs;
    readonly string directory;
    PetOptions opt;
    int pixels => opt.Size;
    bool mute => opt.Muted || opt.Volume == 0;
    bool follow => opt.Movement == 1;
    bool pinned => opt.Pinned;
    bool hidden, closing, suppressed;
    double checkScreen, saveAfter, roamAfter;
    int roamDest;
    bool roaming;
    void Sound(string id) => audio.Play(id, opt.Volume);
    readonly EventWaitHandle reopen;
    readonly Timer timer = new Timer();
    readonly Stopwatch watch = Stopwatch.StartNew();
    readonly Random random = new Random();
    readonly Icon appIcon;
    readonly NotifyIcon tray;
    readonly ContextMenuStrip popup;
    Point feet, downMouse, downFeet, oldMouse;
    bool pressed, dragging, doubleTap;
    double visualHeight, visualLift;
    double pressAt, lastMove = -10, lastTick, blinkAt = 2.6, nextIdle = 15, nextDraw, hoverRest;
    int side = 1, heading = 1;
    string state = "idle", downAction = "pat";
    double poseScale = 1;
    double stateAt, until, cue1, cue2, gazeX, gazeY, lastPatAt = -10, hoverPath, runAt;
    bool running, autoPose;
    double nextClamp = 2, waitFollow;
    bool isReady;
    double Now
    {
        get
        {
            return watch.Elapsed.TotalSeconds;
        }
    }
    internal DesktopPet(EventWaitHandle evt, string folder) : base(false)
    {
        reopen = evt;
        directory = folder;
        prefs = Preferences.Load(directory);
        library = new PetLibrary(directory, prefs.Active);
        prefs.Active = library.Id;
        opt = Profile();
        appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        Icon = appIcon;
        Cursor = Cursors.Hand;
        DockHome();
        if (prefs.X is int x && prefs.Y is int y && Screen.FromPoint(new Point(x, y)).Bounds.Contains(x, y))
            feet = new Point(x, y);
        Constrain(Screen.FromPoint(feet).WorkingArea);
        TopMost = pinned;
        SetPassive(opt.ClickThrough);
        popup = BuildMenu();
        tray = new NotifyIcon { Icon = appIcon, Text = Program.Title + " · 左键显示或隐藏，右键打开设置", ContextMenuStrip = popup };
        tray.MouseClick += delegate (object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                ToggleVisible();
        };
        timer.Tick += delegate
        {
            TickFrame();
        };
        timer.Interval = 22;
        oldMouse = Cursor.Position;
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (isReady)
            return;
        isReady = true;
        ScheduleRest();
        tray.Visible = true;
        Above(pinned);
        particles.TopMost = pinned;
        if (opt.Hotkeys && !DesktopServices.BindKeys(Handle, true))
        {
            prefs.Hotkeys = opt.Hotkeys = false;
            Notice("快捷键被其他软件占用，已关闭全局快捷键。");
        }
        if (library.StartupWarning != null)
            Notice(library.StartupWarning);
        Act("wave", false);
        TickFrame();
        timer.Start();
    }
    void DockHome()
    {
        Rectangle r = (Screen.PrimaryScreen ?? Screen.FromPoint(Point.Empty)).WorkingArea;
        feet = new Point(r.Right - (int)(.79 * pixels), r.Bottom - (int)(.20 * pixels));
        Constrain(r);
    }
    static int Limit(int n, int lo, int hi)
    {
        return Math.Max(lo, Math.Min(hi, n));
    }
    void Constrain(Rectangle r)
    {
        int margin = (int)(pixels * .64) + 3;
        feet.X = Limit(feet.X, r.Left + margin, r.Right - margin);
        feet.Y = Limit(feet.Y, r.Top + (int)(pixels * 1.08) + 4, r.Bottom - 5);
    }
    void Act(string name, bool sound)
    {
        double now = Now;
        state = name;
        stateAt = now;
        roaming = running = autoPose = false;
        nextDraw = 0;
        cue1 = cue2 = 0;
        double natural = (name == "pat" ? 1.8 : name == "love" ? 2.30 : name == "jump" ? 1.55 : name == "think" ? 2.55 : name == "bow" ? 1.25 : name == "idle" ? 0 : 1.5);
        double duration = natural;
        if (natural > 0 && !library.IsDefault && library.Active.Count(name) > 1 &&
           System.Linq.Enumerable.Contains(library.Active.Actions, name, StringComparer.OrdinalIgnoreCase))
        {
            duration = Math.Clamp(library.Active.Count(name) / library.Active.Fps(name), .65, 20);
        }
        poseScale = duration > 0 ? natural / duration : 1;
        until = now + duration;
        nextIdle = now + opt.IdleSeconds * (.82 + random.NextDouble() * .36);
        Rectangle r = Screen.FromPoint(feet).WorkingArea;
        side = feet.X > r.Left + r.Width / 2 ? -1 : 1;
        if (name == "pat")
        {
            lastPatAt = now;
            hoverPath = 0;
        }
        if (sound || name == "pat")
            ActionLine(name);
        if (sound && !mute)
        {
            if (name == "pat" || name == "jump" || name == "love")
                Sound(name);
            if (name == "jump")
                cue1 = now + .61 / poseScale;
            if (name == "love")
            {
                cue1 = now + .43 / poseScale;
                cue2 = now + 1.17 / poseScale;
            }
            if (name == "pat")
                cue1 = now + .62 / poseScale;
        }
    }
    void TickFrame()
    {
        if (closing)
            return;
        if (reopen.WaitOne(0))
        {
            Wake();
            OpenStudio();
            return;
        }
        if (saveAfter > 0 && Now > saveAfter)
            FlushSettings();
        if (!hidden && Now > checkScreen)
        {
            checkScreen = Now + .45;
            bool shouldHide = opt.HideFullscreen && !pressed && DesktopServices.Fullscreen(feet);
            if (shouldHide != suppressed)
            {
                suppressed = shouldHide;
                if (suppressed)
                {
                    particles.Hide();
                    bubble.Hide();
                    Hide();
                    audio.Stop();
                }
                else
                {
                    Show();
                    EnsurePin(pinned);
                    Act("idle", false);
                }
                Notify();
            }
        }
        UpdateSpeech();
        if (hidden || suppressed)
        {
            SetPeriod(240);
            return;
        }
        double now = Now, dt = Math.Max(.001, Math.Min(.09, now - lastTick));
        lastTick = now;
        Point mouse = Cursor.Position;
        if (popup.Visible)
        {
            oldMouse = mouse;
            lastMove = now;
            SetPeriod(70);
            return;
        }
        if (now > nextClamp)
        {
            if (!dragging)
                Constrain(Screen.FromPoint(feet).WorkingArea);
            nextClamp = now + 2;
        }
        double dx = mouse.X - oldMouse.X, dy = mouse.Y - oldMouse.Y;
        oldMouse = mouse;
        if (dx != 0 || dy != 0)
            lastMove = now;
        if (pressed)
            UpdateDrag(mouse);
        if (!mute)
        {
            if (cue1 > 0 && now >= cue1)
            {
                if (now - cue1 < .16)
                    Sound(state == "jump" ? "star" : "pat");
                cue1 = 0;
            }
            if (cue2 > 0 && now >= cue2)
            {
                if (now - cue2 < .16)
                    Sound("star");
                cue2 = 0;
            }
        }
        if (now >= until && state != "idle")
        {
            state = "idle";
            stateAt = now;
            nextDraw = 0;
        }
        if (autoPose && now - lastMove < .08)
            Act("idle", false);
        if (opt.IdleActions && state == "idle" && !pressed && !running && now > nextIdle && now - lastMove > 3.7)
        {
            Act(new string[] { "think", "wave", "bow" }[random.Next(3)], false);
            autoPose = true;
            ActionLine(state);
        }
        if (now > blinkAt + .23)
            blinkAt = now + 2.6 + random.NextDouble() * 3.1;
        bool blink = now >= blinkAt;
        double relX = (mouse.X - feet.X) / (double)pixels;
        double relY = (mouse.Y - feet.Y + visualLift) / Math.Max(1, visualHeight) + .62;
        double dist = Math.Sqrt(relX * relX + relY * relY);
        if (opt.HoverPat && !opt.ClickThrough && !pressed && state == "idle" && !running && Math.Abs(relX) < .245 && relY < .025 && relY > -.33 && now - lastPatAt > 2.1)
        {
            if (now - hoverRest > .35)
                hoverPath = 0;
            if (dx != 0 || dy != 0)
            {
                hoverPath += Math.Min(20, Math.Abs(dx));
                hoverRest = now;
            }
            if (hoverPath > pixels * .46)
                Act("pat", false);
        }
        else
            hoverPath = 0;
        bool moving = !pressed && state == "idle" && now > waitFollow &&
            (follow && Follow(mouse, now, dt) || opt.Movement == 2 && Wander(now, dt));
        if (!moving)
            running = false;
        double a = 1 - Math.Exp(-dt * 18);
        double m = opt.TrackCursor && dist > .16 && now - lastMove < 4.2 ? 1 / Math.Max(.5, dist) : 0;
        gazeX += (relX * m - gazeX) * a;
        gazeY += (relY * m - gazeY) * a;
        if (now - lastMove >= 4.2)
        {
            gazeX = gazeY = 0;
        }
        string mode = dragging ? "drag" : running ? "run" : state;
        double d = now - (running ? runAt : stateAt);
        bool quick = mode != "idle" || blink || pressed || (opt.TrackCursor && now - lastMove < .23);
        int ms = 1000 / opt.Fps;
        SetPeriod(quick ? ms : !library.IsDefault && library.Active.Count("idle") > 1 ?
            Math.Max(ms, Math.Min(70, (int)(1000 / library.Active.Fps("idle")))) : now - lastMove < 4.5 ? Math.Max(ms, 37) : 68);
        if (!quick && now < nextDraw)
            return;
        nextDraw = now + (quick || !library.IsDefault ? 0 : .073);
        int mirror = opt.Mirror ? -1 : 1;
        double poseTime = mode == state ? d * poseScale : d;
        Pose p = Pose.Pick(mode, poseTime, now, (running ? heading : side) * mirror, gazeX * mirror, gazeY, blink, now - blinkAt);
        DrawFrame(p, mode, poseTime, running ? heading : side, d);
    }
    void SetPeriod(int ms)
    {
        if (timer.Interval != ms)
            timer.Interval = ms;
    }
    bool Follow(Point mouse, double now, double dt)
    {
        double vx = mouse.X - feet.X, vy = mouse.Y - (feet.Y - .55 * pixels);
        double len = Math.Sqrt(vx * vx + vy * vy);
        double gap = pixels * .81;
        if (len < gap + (running ? 3 : pixels * .24) || now - lastMove > 5)
            return false;
        Rectangle zone = Screen.FromPoint(mouse).WorkingArea;
        double speed = opt.Speed * .01 * Math.Max(2.48 * pixels, Math.Min(len * 2.7, 1540));
        double stride = Math.Min(speed * dt, len - gap);
        Point prev = feet;
        feet.Offset((int)Math.Round(stride * vx / len), (int)Math.Round(stride * vy / len));
        if (!zone.Contains(prev) && !zone.Contains(feet))
        {
            feet = new Point(mouse.X + (vx > 0 ? -1 : 1) * (int)(1.6 * pixels), mouse.Y + (int)(.55 * pixels));
        }
        Constrain(zone);
        if (feet == prev)
            return false;
        if (!running)
            runAt = now;
        running = true;
        if (Math.Abs(vx) > 5)
            heading = vx > 0 ? 1 : -1;
        return true;
    }
    bool Wander(double now, double dt)
    {
        if (now < roamAfter)
            return false;
        if (!roaming)
        {
            var rect = Screen.FromPoint(feet).WorkingArea;
            int margin = (int)(pixels * .65) + 5;
            if (rect.Width <= margin * 2)
                return false;
            roamDest = random.Next(rect.Left + margin, rect.Right - margin);
            heading = roamDest >= feet.X ? 1 : -1;
            runAt = now;
            roaming = true;
        }
        int distance = roamDest - feet.X;
        int stride = Math.Max(1, (int)(pixels * 1.35 * dt * opt.Speed / 100));
        feet.X += Math.Clamp(distance, -stride, stride);
        if (Math.Abs(distance) <= stride)
        {
            roaming = false;
            roamAfter = now + 3 + random.NextDouble() * 6;
        }
        return running = roaming;
    }
    void DrawFrame(Pose p, string mode, double d, int direction, double age)
    {
        float scale = pixels / 616f;
        int lowerStar = 0;
        if (mode == "jump" || mode == "run" || mode == "wave")
        {
            int free = feet.Y - Screen.FromPoint(feet).WorkingArea.Top - 5;
            double ideal = p.Lift;
            p.Lift = Math.Min(ideal, Math.Max(0, free / scale - p.H - 6));
            if (mode == "jump")
                lowerStar = (int)Math.Round((ideal - p.Lift) * scale);
        }
        int center = (int)Math.Ceiling(427 * scale), baseLine = (int)Math.Ceiling(854 * scale);
        int left = feet.X - center, top = feet.Y - baseLine;
        Graphics g = Begin(center * 2, baseLine + (int)(28 * scale) + 2);
        var frame = p.Resolve(library.Active, library.IsDefault, Now, age, mode);
        visualHeight = p.H * scale * Math.Min(1, 772.0 * frame.Height / (p.H * p.W * frame.Width));
        visualLift = p.Lift * scale;
        p.Paint(g, library.Display(frame, pixels), scale, center, baseLine, opt.Mirror);
        SendPixels(left, top, opt.Opacity);
        if (opt.Effects && mode is "love" or "pat" or "wave" or "jump" or "run")
        {
            int mid = (int)Math.Ceiling(540 * scale), anchor = (int)Math.Ceiling(980 * scale);
            Graphics f = particles.Begin(mid * 2, anchor + (int)(60 * scale));
            f.TranslateTransform(mid, anchor + lowerStar);
            f.ScaleTransform(scale, scale);
            if (opt.Mirror && mode == "wave")
                f.ScaleTransform(-1, 1);
            Effects.Draw(f, mode, d, direction);
            particles.SendPixels(feet.X - mid, feet.Y - anchor, opt.Opacity);
            if (!particles.Visible)
            {
                particles.Show(this);
                EnsurePin(pinned);
            }
        }
        else if (particles.Visible)
            particles.Hide();
    }
    void UpdateDrag(Point mouse)
    {
        if (!pressed || opt.Locked)
            return;
        int x = mouse.X - downMouse.X, y = mouse.Y - downMouse.Y;
        if (!dragging && Math.Abs(x) + Math.Abs(y) > 6)
        {
            dragging = true;
            running = false;
            Act("idle", false);
            Cursor = Cursors.SizeAll;
        }
        if (dragging)
        {
            feet = new Point(downFeet.X + x, downFeet.Y + y);
            Constrain(Screen.FromPoint(mouse).WorkingArea);
            nextDraw = 0;
        }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        pressed = true;
        doubleTap = e.Clicks > 1;
        Capture = true;
        pressAt = Now;
        downFeet = feet;
        downMouse = PointToScreen(e.Location);
        double position = (feet.Y - downMouse.Y - visualLift) / Math.Max(1, visualHeight);
        downAction = position > .515 ? opt.HeadAction : position < .18 ? "jump" : opt.BodyAction;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (pressed)
            UpdateDrag(PointToScreen(e.Location));
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right)
        {
            if (!pressed)
            {
                running = false;
                waitFollow = Now + 1;
                popup.Show(Cursor.Position);
            }
            return;
        }
        if (e.Button != MouseButtons.Left || !pressed)
            return;
        ReleaseAt(PointToScreen(e.Location));
    }
    void ReleaseAt(Point mouse)
    {
        UpdateDrag(mouse);
        bool moved = dragging;
        pressed = dragging = false;
        Capture = false;
        Cursor = Cursors.Hand;
        if (moved)
        {
            SaveSettings();
            Act("idle", false);
            waitFollow = Now + 2.5;
        }
        else
            Act(doubleTap ? opt.DoubleAction : Now - pressAt > .65 ? "pat" : downAction, true);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (pressed && !Capture)
        {
            BeginInvoke(new Action(delegate
            {
                if (pressed && !Capture && !closing)
                {
                    pressed = dragging = false;
                    Cursor = Cursors.Hand;
                }
            }));
        }
    }
}
