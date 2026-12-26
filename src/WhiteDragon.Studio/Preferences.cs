using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace WhiteDragon.Studio;

public partial class StudioWindow
{
    private void Settings()
    {
        var options = host.Options;
        var intro = Caption($"当前角色   {Active.Name}      ·      更改会自动保存", 13, false, "#756F88");
        intro.Margin = new Thickness(1, 0, 0, 18);
        Panel.Children.Add(intro);
        if (page == 2)
        {
            var appearance = Group("角色外观");
            Range(appearance, "角色高度", options.Size, 80, 480, " px", (o, v) => o.Size = v);
            Range(appearance, "不透明度", options.Opacity, 25, 100, "%", (o, v) => o.Opacity = v);
            Toggle(appearance, "水平翻转", options.Mirror, (o, v) => o.Mirror = v);
            Toggle(appearance, "互动特效", options.Effects, (o, v) => o.Effects = v, "显示爱心、星星与奔跑时的星尘");
            var sound = Group("动作音效");
            Toggle(sound, "静音", options.Muted, (o, v) => o.Muted = v);
            Range(sound, "音量", options.Volume, 0, 100, "%", (o, v) => o.Volume = v);
            Row(sound, "试听", "仅调整桌宠音量", ButtonFor("播放音效", () => host.TestAction("jump")));
        }
        else if (page == 3)
        {
            var motion = Group("移动与待机");
            Row(motion, "移动方式", null, Choice(["原地陪伴", "跟随鼠标", "自由漫步"], options.Movement, i => Apply(o => o.Movement = i)));
            Range(motion, "移动速度", options.Speed, 25, 200, "%", (o, v) => o.Speed = v);
            Toggle(motion, "视线跟随", options.TrackCursor, (o, v) => o.TrackCursor = v, "角色需要提供对应方向的动作帧");
            Toggle(motion, "随机待机动作", options.IdleActions, (o, v) => o.IdleActions = v);
            Range(motion, "待机间隔", options.IdleSeconds, 5, 180, " 秒", (o, v) => o.IdleSeconds = v);
            var reactions = Group("鼠标互动");
            Toggle(reactions, "悬停摸头", options.HoverPat, (o, v) => o.HoverPat = v, "鼠标在角色头顶来回移动时触发");
            ActionChoice(reactions, "单击头部", options.HeadAction, (o, v) => o.HeadAction = v);
            ActionChoice(reactions, "单击身体", options.BodyAction, (o, v) => o.BodyAction = v);
            ActionChoice(reactions, "双击角色", options.DoubleAction, (o, v) => o.DoubleAction = v);
        }
        else if (page == 4)
        {
            var speech = Group("角色台词");
            Toggle(speech, "显示对话气泡", options.Speech, (o, v) => o.Speech = v, "在桌宠身边显示短句。清空某项台词可单独关闭。");
            BubbleField(speech, "待机", options.IdleLines, (o, v) => o.IdleLines = v, true);
            BubbleField(speech, "摸摸头", options.PatLine, (o, v) => o.PatLine = v);
            BubbleField(speech, "送爱心", options.LoveLine, (o, v) => o.LoveLine = v);
            BubbleField(speech, "接星星", options.JumpLine, (o, v) => o.JumpLine = v);
            var reminder = Group("定时提醒");
            Toggle(reminder, "休息提醒", options.RestReminder, (o, v) => o.RestReminder = v, "定时弹出一条提示，关闭角色台词后仍可使用。");
            Range(reminder, "提醒间隔", options.RestMinutes, 5, 180, " 分钟", (o, v) => o.RestMinutes = v);
            BubbleField(reminder, "提醒内容", options.ReminderText, (o, v) => o.ReminderText = v);
        }
        else
        {
            var desktop = Group("桌面显示");
            Toggle(desktop, "总在最前", options.Pinned, (o, v) => o.Pinned = v);
            Toggle(desktop, "锁定位置", options.Locked, (o, v) => o.Locked = v, "防止意外拖动桌宠");
            Toggle(desktop, "鼠标穿透", options.ClickThrough, (o, v) => o.ClickThrough = v, "所有点击都会传到下方窗口。可以从系统托盘关闭此选项。");
            Toggle(desktop, "全屏时隐藏", options.HideFullscreen, (o, v) => o.HideFullscreen = v);
            Range(desktop, "动画帧率上限", options.Fps, PetOptions.MinFps, PetOptions.MaxFps, " FPS", (o, v) => o.Fps = v,
                "互动时提高刷新率，静止和隐藏时自动降频");
            Row(desktop, "找回桌宠", "将桌宠移回主屏幕", ButtonFor("回到右下角", host.Home));
            var system = Group("所有角色共用");
            Toggle(system, "开机启动", options.AutoStart, (o, v) => o.AutoStart = v, "登录 Windows 后自动启动");
            Toggle(system, "全局快捷键", options.Hotkeys, (o, v) => o.Hotkeys = v);
            foreach (var (action, key) in new[] { ("显示或隐藏桌宠", "H"), ("切换鼠标穿透", "P"), ("打开设置", "S") })
                Row(system, action, null, Label("Ctrl   +   Alt   +   " + key, 13, true, "#6745AE"));
        }
    }

    private void BubbleField(StackPanel group, string title, string text, Action<PetOptions, string> setter, bool multiple = false)
    {
        var controls = Horizontal();
        var box = Field(text, v => Apply(o => setter(o, v.ReplaceLineEndings("\n"))), multiple ? 900 : 54, 292);
        AutomationProperties.SetName(box, title + "内容");
        if (multiple)
        {
            box.AcceptsReturn = true;
            box.TextWrapping = TextWrapping.Wrap;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            box.VerticalContentAlignment = VerticalAlignment.Top;
            box.Height = 84;
        }
        controls.Children.Add(box);
        var preview = ButtonFor("预览", () =>
        {
            var lines = box.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (lines.Length > 0)
                host.TestBubble(lines[Random.Shared.Next(lines.Length)]);
        }, "Plain");
        AutomationProperties.SetName(preview, "预览" + title + "气泡");
        preview.Margin = new Thickness(6, 0, 0, 0);
        preview.IsEnabled = !string.IsNullOrWhiteSpace(text);
        box.TextChanged += (_, _) => preview.IsEnabled = !string.IsNullOrWhiteSpace(box.Text);
        controls.Children.Add(preview);
        var note = multiple ? "每行一句，随机显示。\n最多 900 字。" : title == "提醒内容" ? "留空使用默认提示" : null;
        Row(group, title, note, controls);
    }

    private void Apply(Action<PetOptions> change)
    {
        var options = host.Options;
        change(options);
        try
        {
            host.Apply(options);
        }
        catch (Exception ex)
        {
            HostChanged(this, EventArgs.Empty);
            MessageBox.Show(this, ex.Message, "设置未生效", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Toggle(StackPanel group, string name, bool value, Action<PetOptions, bool> setter, string? help = null)
    {
        var check = new CheckBox { Style = Theme("Switch"), IsChecked = value };
        check.Click += (_, _) => Apply(o => setter(o, check.IsChecked == true));
        Row(group, name, help, check);
    }

    private void Range(StackPanel group, string name, int value, int min, int max, string unit, Action<PetOptions, int> setter, string? help = null)
    {
        var controls = Horizontal();
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            Width = 196,
            SmallChange = 1,
            LargeChange = 5
        };
        AutomationProperties.SetName(slider, name);
        var readout = Label(value + unit, 13, true, "#6B43BB");
        readout.Width = 69;
        readout.TextAlignment = TextAlignment.Right;
        slider.ValueChanged += (_, _) =>
        {
            int v = (int)Math.Round(slider.Value);
            readout.Text = v + unit;
            Apply(o => setter(o, v));
        };
        controls.Children.Add(slider);
        controls.Children.Add(readout);
        Row(group, name, help, controls);
    }

    private static ComboBox Choice(string[] labels, int initial, Action<int> update)
    {
        var choice = new ComboBox { Width = 162, ItemsSource = labels, SelectedIndex = initial };
        choice.SelectionChanged += (_, _) => { if (choice.SelectedIndex >= 0) update(choice.SelectedIndex); };
        return choice;
    }

    private void ActionChoice(StackPanel group, string name, string current, Action<PetOptions, string> setter)
    {
        var controls = Horizontal();
        var names = Actions.Keys.ToList();
        var choice = Choice(Actions.Values.ToArray(), names.IndexOf(current), i => Apply(o => setter(o, names[i])));
        AutomationProperties.SetName(choice, name + "动作");
        controls.Children.Add(choice);
        var test = ButtonFor("试试", () =>
        {
            if (choice.SelectedIndex >= 0)
                host.TestAction(names[choice.SelectedIndex]);
        }, "Plain");
        test.Margin = new Thickness(10, 0, 0, 0);
        controls.Children.Add(test);
        Row(group, name, null, controls);
    }
}
