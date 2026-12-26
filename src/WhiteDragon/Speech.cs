using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace WhiteDragon;

// A separate non-activating, click-through surface. Its text never leaves the machine.
internal sealed partial class DesktopPet
{
    readonly AlphaWindow bubble = new(true);
    double reminderAt, bubbleStart, bubbleEnd;
    int bubbleW, bubbleH;
    Point bubbleAt;

    void ScheduleRest() => reminderAt = Now + opt.RestMinutes * 60;
    public void TestBubble(string text)
    {
        if (hidden)
        {
            Wake();
            Notify();
        }
        Speak(string.IsNullOrWhiteSpace(text) ? "你好呀！" : text);
    }
    void ActionLine(string action)
    {
        if (!opt.Speech || hidden || suppressed)
            return;
        string line = action switch
        {
            "pat" => opt.PatLine,
            "love" => opt.LoveLine,
            "jump" => opt.JumpLine,
            _ => ""
        };
        if (action is "think" or "wave" or "bow")
        {
            var lines = opt.IdleLines.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (lines.Length > 0)
                line = lines[random.Next(lines.Length)];
        }
        if (!string.IsNullOrWhiteSpace(line))
            Speak(line);
    }
    void Speak(string text)
    {
        float s = Math.Clamp(DeviceDpi / 96f, 1f, 2.5f);
        int padding = (int)(15 * s), radius = (int)(14 * s);
        using var font = new Font("Microsoft YaHei UI", 14 * s, FontStyle.Regular, GraphicsUnit.Pixel);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.LineLimit
        };
        using var measure = Graphics.FromHwnd(IntPtr.Zero);
        var size = measure.MeasureString(text, font, (int)(224 * s), format);
        bubbleW = (int)Math.Ceiling(size.Width) + 2 * padding + 8;
        bubbleH = (int)Math.Ceiling(Math.Min(99 * s, size.Height)) + padding + 10;
        var g = bubble.Begin(bubbleW, bubbleH);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var box = new Rectangle(2, 2, bubbleW - 5, bubbleH - 6);
        int a = Math.Min(radius * 2, box.Height - 2);
        using var p = new GraphicsPath();
        p.AddArc(box.Left, box.Top, a, a, 180, 90);
        p.AddArc(box.Right - a, box.Top, a, a, 270, 90);
        p.AddArc(box.Right - a, box.Bottom - a, a, a, 0, 90);
        p.AddArc(box.Left, box.Bottom - a, a, a, 90, 90);
        p.CloseFigure();
        using var ink = new SolidBrush(Color.FromArgb(62, 43, 93));
        using var bg = new LinearGradientBrush(box, Color.White, Color.FromArgb(247, 240, 255), 90f);
        using var rim = new Pen(Color.FromArgb(189, 169, 221), 1.2f * s);
        g.FillPath(bg, p);
        g.DrawPath(rim, p);
        g.DrawString(text, font, ink, new RectangleF(padding, 2, bubbleW - padding * 2, bubbleH - 6), format);
        bubbleStart = Now;
        bubbleEnd = Now + Math.Clamp(2.7 + text.Length * .09, 3.2, 8);
        bubbleAt = Point.Empty;
        ShowBubble();
    }
    void ShowBubble()
    {
        double t = Now;
        if (t >= bubbleEnd || hidden || suppressed)
        {
            bubbleEnd = 0;
            if (bubble.Visible)
                bubble.Hide();
            return;
        }
        var region = Screen.FromPoint(feet).WorkingArea;
        int left = feet.X - bubbleW / 2;
        int top = feet.Y - (int)(pixels * (state == "jump" ? 1.39 : 1.06)) - bubbleH;
        if (top < region.Top + 4)
        {
            int edge = feet.X > (region.Left + region.Right) / 2 ? -1 : 1;
            left = feet.X + (int)(edge * .39 * pixels) - (edge < 0 ? bubbleW : 0);
            top = feet.Y - (int)(pixels * .8);
        }
        var pos = new Point(Limit(left, region.Left + 3, region.Right - bubbleW - 3),
            Limit(top, region.Top + 3, region.Bottom - bubbleH - 3));
        double fade = Math.Min(1, Math.Min((t - bubbleStart + .04) / .19, (bubbleEnd - t) / .32));
        if (pos == bubbleAt && t - bubbleStart > .32 && bubbleEnd - t > .37)
            return;
        bubbleAt = pos;
        bubble.SendPixels(pos.X, pos.Y, (int)(fade * opt.Opacity));
        if (!bubble.Visible)
        {
            bubble.TopMost = pinned;
            bubble.Show(this);
            EnsurePin(pinned);
        }
    }
    void UpdateSpeech()
    {
        if (opt.RestReminder && Now >= reminderAt)
        {
            ScheduleRest();
            if (!hidden && !suppressed)
                Speak(string.IsNullOrWhiteSpace(opt.ReminderText) ? "休息一下吧。" : opt.ReminderText);
        }
        if (bubbleEnd != 0)
            ShowBubble();
    }
}
