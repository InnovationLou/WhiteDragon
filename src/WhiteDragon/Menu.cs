using System;
using System.Drawing;
using System.Windows.Forms;

using WhiteDragon.Studio;
namespace WhiteDragon;

internal sealed partial class DesktopPet
{
    readonly Font menuFont = new Font("Microsoft YaHei UI", 9.4f);
    readonly Font headerFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
    sealed class Lavender : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground
        {
            get
            {
                return Color.FromArgb(253, 250, 255);
            }
        }
        public override Color ImageMarginGradientBegin
        {
            get
            {
                return ToolStripDropDownBackground;
            }
        }
        public override Color ImageMarginGradientMiddle
        {
            get
            {
                return ToolStripDropDownBackground;
            }
        }
        public override Color ImageMarginGradientEnd
        {
            get
            {
                return ToolStripDropDownBackground;
            }
        }
        public override Color MenuItemSelected
        {
            get
            {
                return Color.FromArgb(236, 227, 255);
            }
        }
        public override Color MenuItemBorder
        {
            get
            {
                return Color.FromArgb(218, 201, 249);
            }
        }
        public override Color MenuBorder
        {
            get
            {
                return Color.FromArgb(201, 184, 226);
            }
        }
        public override Color CheckBackground
        {
            get
            {
                return Color.FromArgb(224, 208, 255);
            }
        }
        public override Color CheckPressedBackground
        {
            get
            {
                return CheckBackground;
            }
        }
        public override Color CheckSelectedBackground
        {
            get
            {
                return CheckBackground;
            }
        }
        public override Color SeparatorDark
        {
            get
            {
                return Color.FromArgb(229, 221, 237);
            }
        }
    }
    ToolStripMenuItem Entry(string label, Action? click)
    {
        ToolStripMenuItem v = new ToolStripMenuItem(label);
        v.Padding = new Padding(3, 5, 10, 5);
        v.ForeColor = Color.FromArgb(52, 38, 74);
        if (click != null)
            v.Click += delegate
            {
                click();
            };
        return v;
    }
    ContextMenuStrip BuildMenu()
    {
        var m = new ContextMenuStrip { Font = menuFont, ShowImageMargin = true, Renderer = new ToolStripProfessionalRenderer(new Lavender()) };

        var head = Entry("角色与设置…", OpenStudio);
        head.Image = appIcon.ToBitmap();
        head.Font = headerFont;
        head.ForeColor = Color.FromArgb(113, 65, 172);
        m.Items.Add(head);
        var play = Entry("互动", null);
        string[] titles = { "摸摸头", "送爱心", "接星星", "挥手", "鞠躬", "思考" };
        for (int i = 0; i < titles.Length; i++)
        {
            string key = Preferences.Actions[i];
            play.DropDownItems.Add(Entry(titles[i], () => TestAction(key)));
        }
        m.Items.Add(play);
        m.Items.Add(new ToolStripSeparator());
        var walk = Entry("移动方式", null);
        string[] moves = { "留在原地", "追着鼠标跑", "自由散步" };
        for (int i = 0; i < moves.Length; i++)
        {
            int index = i;
            walk.DropDownItems.Add(Entry(moves[i], () => Quick(p => p.Movement = index)));
        }
        m.Items.Add(walk);
        var size = Entry("角色大小", null);
        int[] sizes = { 112, 160, 224, 288, 360, 448 };
        foreach (int value in sizes)
            size.DropDownItems.Add(Entry(value + " px", () => Quick(p => p.Size = value)));
        m.Items.Add(size);
        var top = Entry("总在最前", () => Quick(p => p.Pinned = !p.Pinned));
        var silent = Entry("静音", () => Quick(p => p.Muted = !p.Muted));
        var pass = Entry("鼠标穿透", () =>
        {
            Quick(p => p.ClickThrough = !p.ClickThrough);
            if (opt.ClickThrough)
                Notice("已穿透鼠标。右键托盘图标或重新打开程序即可恢复互动。");
        });
        m.Items.Add(top);
        m.Items.Add(silent);
        m.Items.Add(pass);
        m.Items.Add(new ToolStripSeparator());
        var hide = Entry("暂时隐藏", ToggleVisible);
        m.Items.Add(hide);
        m.Items.Add(Entry("回到右下角", Home));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(Entry("退出桌宠", Close));
        m.Opening += delegate
        {
            if (closing)
                return;
            top.Checked = pinned;
            silent.Checked = opt.Muted;
            pass.Checked = opt.ClickThrough;
            hide.Text = IsHidden ? "显示桌宠" : "暂时隐藏";
            for (int i = 0; i < moves.Length; i++)
                ((ToolStripMenuItem)walk.DropDownItems[i]).Checked = opt.Movement == i;
            for (int i = 0; i < sizes.Length; i++)
                ((ToolStripMenuItem)size.DropDownItems[i]).Checked = sizes[i] == pixels;
        };
        m.Closed += delegate
        {
            motion.Reset();
            waitFollow = Now + .52;
        };
        return m;
    }
    void Quick(Action<PetOptions> change)
    {
        var next = Options;
        change(next);
        Apply(next);
        Notify();
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        closing = true;
        timer.Stop();
        if (opt.Hotkeys)
            DesktopServices.BindKeys(Handle, false);
        studio?.Close();
        SaveSettings();
        FlushSettings();
        if (tray != null)
            tray.Visible = false;
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            if (timer != null)
            {
                timer.Stop();
                timer.Dispose();
            }
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }
            if (popup != null)
                popup.Dispose();
            if (particles != null && !particles.IsDisposed)
                particles.Dispose();
            if (!bubble.IsDisposed)
                bubble.Dispose();
            audio.Dispose();
            library.Dispose();
            if (appIcon != null)
                appIcon.Dispose();
            if (menuFont != null)
                menuFont.Dispose();
            if (headerFont != null)
                headerFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
