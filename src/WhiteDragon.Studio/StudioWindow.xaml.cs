using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WhiteDragon.Studio;

public partial class StudioWindow : Window
{
    private readonly IStudio host;
    private readonly DispatcherTimer frames = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer notifications = new() { Interval = TimeSpan.FromSeconds(2.7) };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly RadioButton[] navigation;
    private readonly string[] titles = ["我的桌宠", "制作桌宠", "外观与声音", "行为与互动", "气泡与提醒", "桌面与快捷键"];
    private static readonly Dictionary<string, string> Actions = new()
    {
        ["pat"] = "摸摸头",
        ["love"] = "送爱心",
        ["jump"] = "接星星",
        ["wave"] = "挥手",
        ["bow"] = "鞠躬",
        ["think"] = "思考"
    };
    private int page;
    private bool refreshPending, closed;
    private string animation = "idle";
    private string? previewId;
    private PetEntry Active => host.Pets.First(p => p.Id == host.CurrentId);

    public StudioWindow(IStudio host)
    {
        this.host = host;
        InitializeComponent();
        Title = host.AppName;
        var words = Title.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        Brand.Text = words[0];
        BrandSub.Text = words.Length > 1 ? words[1] : "桌宠工作室";
        Logo.Source = host.Pets.FirstOrDefault(p => p.IsBuiltIn)?.Thumbnail ?? Active.Thumbnail;
        var avail = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, avail.Width);
        MinHeight = Math.Min(MinHeight, avail.Height);
        Width = Math.Min(Width, avail.Width);
        Height = Math.Min(Height, avail.Height);
        navigation = Navigation.Children.OfType<RadioButton>().ToArray();
        foreach (var item in navigation)
            item.Checked += (_, _) => { page = Array.IndexOf(navigation, item); Render(true); };
        HeaderButton.Click += (_, _) =>
        {
            if (page == 0)
                ImportDialog();
            else if (page == 1)
                LibraryNav.IsChecked = true;
            else if (Confirm("恢复默认设置", "要重置当前角色的设置吗？已导入的角色和图片会保留。"))
                Try(() => { host.ResetOptions(); Render(); }, "已恢复默认设置");
        };
        foreach (var (key, label) in Actions.Take(4))
        {
            var button = ButtonFor(label, () => Play(key), "SceneButton");
            button.Margin = new Thickness(0, 0, 8, 4);
            ActionBar.Children.Add(button);
        }
        host.Changed += HostChanged;
        frames.Tick += (_, _) => Animate();
        notifications.Tick += (_, _) => { notifications.Stop(); Toast.Visibility = Visibility.Collapsed; };
        Closed += (_, _) =>
        {
            closed = true;
            host.Changed -= HostChanged;
            frames.Stop();
            notifications.Stop();
        };
        LibraryNav.IsChecked = true;
    }

    private void HostChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.InvokeAsync(() => HostChanged(sender, e));
            return;
        }
        if (closed || refreshPending)
            return;
        refreshPending = true;
        Dispatcher.InvokeAsync(() =>
        {
            refreshPending = false;
            if (!closed)
                Render();
        });
    }

    private void Render(bool scrollTop = false)
    {
        var offset = scrollTop ? 0 : ContentScroll.VerticalOffset;
        PageTitle.Text = titles[page];
        HeaderButton.Style = Theme(page == 0 ? "Primary" : "Plain");
        HeaderButton.Content = page switch
        {
            0 => "＋  导入桌宠",
            1 => "返回桌宠库",
            _ => "恢复默认设置"
        };
        VisibilityLabel.Text = host.IsHidden ? "桌宠已隐藏" : "桌宠正在显示";
        VisibilityIndicator.Fill = BrushOf(host.IsHidden ? "#AAA1BE" : "#39AF93");
        VisibilityButton.Content = host.IsHidden ? "显示桌宠" : "隐藏桌宠";
        Scene.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
        frames.Stop();
        Panel.Children.Clear();
        switch (page)
        {
            case 0:
                Library();
                break;
            case 1:
                Creator();
                break;
            default:
                Settings();
                break;
        }
        ContentScroll.ScrollToVerticalOffset(offset);
    }

    private void Library()
    {
        var active = Active;
        ActiveName.Text = active.Name;
        ActiveName.ToolTip = active.Name;
        ActiveDetails.Text = string.IsNullOrWhiteSpace(active.Description)
            ? "试试下方的动作，或直接在桌面上点击角色。" : active.Description;
        ActiveDetails.ToolTip = ActiveDetails.Text;
        if (previewId != active.Id || !IsVisible || clock.Elapsed.TotalSeconds > 2.25)
        {
            previewId = active.Id;
            animation = "idle";
            clock.Restart();
        }
        Preview.Source = host.Preview("idle", 0);
        Preview.RenderTransformOrigin = new Point(.5, .5);
        Preview.RenderTransform = new ScaleTransform(host.Options.Mirror ? -1 : 1, 1);
        frames.Start();

        var tools = new DockPanel { Margin = new Thickness(0, 16, 0, 9) };
        var folder = ButtonFor("打开角色文件夹", host.OpenLibraryFolder, "Plain");
        DockPanel.SetDock(folder, Dock.Right);
        tools.Children.Add(folder);
        tools.Children.Add(Label($"角色库  ·  {host.Pets.Count}", 16, true));
        Panel.Children.Add(tools);
        var list = Group();
        foreach (var pet in host.Pets.OrderByDescending(p => p.Id == active.Id))
        {
            var row = new DockPanel { Margin = new Thickness(0, 11, 0, 11) };
            var thumb = new Border
            {
                Width = 55,
                Height = 55,
                Margin = new Thickness(0, 0, 14, 0),
                Background = BrushOf("#F2EDFC"),
                CornerRadius = new CornerRadius(12),
                Child = new Image { Source = pet.Thumbnail, Margin = new Thickness(3) }
            };
            RenderOptions.SetBitmapScalingMode(thumb, BitmapScalingMode.HighQuality);
            row.Children.Add(thumb);
            var actions = Horizontal();
            if (pet.Id == active.Id)
            {
                var selected = Label("使用中", 13, true, "#7047C1");
                selected.Margin = new Thickness(8, 0, 16, 0);
                actions.Children.Add(selected);
            }
            else
                actions.Children.Add(ButtonFor("使用", () => host.Select(pet.Id), "Plain"));
            actions.Children.Add(ButtonFor("导出", () => Export(pet)));
            if (!pet.IsBuiltIn)
            {
                var delete = ButtonFor("删除", () =>
                {
                    if (Confirm("删除角色", $"要从角色库删除「{pet.Name}」吗？如需保留，请先导出角色包。"))
                        Try(() => host.Remove(pet.Id), "已从角色库删除");
                }, "Plain");
                delete.Foreground = BrushOf("#AA3F5B");
                actions.Children.Add(delete);
            }
            DockPanel.SetDock(actions, Dock.Right);
            row.Children.Add(actions);
            var details = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            details.Children.Add(Caption(pet.Name, 14, true));
            var credit = pet.IsBuiltIn ? "内置角色" : "导入角色";
            if (!string.IsNullOrWhiteSpace(pet.Author))
                credit += "  ·  " + pet.Author;
            details.Children.Add(Caption(credit, 12, false, "#77708B"));
            row.Children.Add(details);
            AddItem(list, row);
        }
        var upload = ButtonFor("拖入文件，或点击这里导入桌宠", ImportDialog, "Upload");
        upload.ToolTip = "WebP 支持取决于 Windows 已安装的图像解码器";
        Panel.Children.Add(upload);
    }

    private void Animate()
    {
        if (!IsVisible || WindowState == WindowState.Minimized || page != 0)
            return;
        if (animation != "idle" && clock.Elapsed.TotalSeconds > 2.25)
        {
            animation = "idle";
            clock.Restart();
        }
        try
        {
            Preview.Source = host.Preview(animation, clock.Elapsed.TotalSeconds);
        }
        catch (Exception e) { frames.Stop(); Notify("预览暂停，" + e.Message); }
    }

    private void Play(string action)
    {
        host.TestAction(action);
        animation = action;
        clock.Restart();
    }

    private void ImportDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = "导入桌宠",
            Filter = "角色包与图片|*.petpack;*.zip;*.png;*.gif;*.jpg;*.jpeg;*.webp|角色包|*.petpack;*.zip|图片|*.png;*.gif;*.jpg;*.jpeg;*.webp"
        };
        if (dialog.ShowDialog(this) == true)
            Import(dialog.FileName);
    }

    private void Import(string file)
    {
        Try(() => { host.Import(file); LibraryNav.IsChecked = true; }, "已导入角色库");
    }

    private void Export(PetEntry pet)
    {
        var fileName = string.Concat(pet.Name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
        var dialog = new SaveFileDialog
        {
            Title = "导出桌宠",
            Filter = "桌宠角色包|*.petpack",
            DefaultExt = ".petpack",
            FileName = string.IsNullOrWhiteSpace(fileName) ? "pet" : fileName,
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) == true)
            Try(() => host.Export(pet.Id, dialog.FileName), "已导出角色包");
    }

    private void DragOverWindow(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 }
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Dropped(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } paths)
            Import(paths[0]);
    }

    private static SolidColorBrush BrushOf(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
    private Style Theme(string key) => (Style)FindResource(key);
    private static StackPanel Horizontal() => new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private static TextBlock Label(string text, double size = 14, bool bold = false, string color = "#282441") => new()
    {
        Text = text,
        FontSize = size,
        Foreground = BrushOf(color),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        VerticalAlignment = VerticalAlignment.Center
    };
    private static TextBlock Caption(string text, double size, bool bold, string color = "#282441")
    {
        var label = Label(text, size, bold, color);
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.ToolTip = text;
        return label;
    }
    private Button ButtonFor(string label, Action action, string style = "BaseButton")
    {
        var button = new Button { Content = label, Style = Theme(style), VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => Try(action);
        return button;
    }
    private StackPanel Group(string? title = null)
    {
        if (title != null)
        {
            var text = Label(title, 16, true);
            text.Margin = new Thickness(2, 3, 0, 11);
            Panel.Children.Add(text);
        }
        var group = new StackPanel();
        Panel.Children.Add(new Border { Style = Theme("Card"), Child = group });
        return group;
    }
    private static void AddItem(StackPanel group, FrameworkElement item)
    {
        if (group.Children.Count > 0)
            group.Children.Add(new Border { Height = 1, Background = BrushOf("#EFECF5") });
        group.Children.Add(item);
    }
    private static void Row(StackPanel group, string title, string? info, FrameworkElement control)
    {
        var row = new DockPanel { Margin = new Thickness(0, 13, 0, 13) };
        AutomationProperties.SetName(control, title);
        DockPanel.SetDock(control, Dock.Right);
        control.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(control);
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        label.Children.Add(Label(title));
        if (!string.IsNullOrEmpty(info))
        {
            var help = Label(info, 12, false, "#746E87");
            help.Margin = new Thickness(0, 4, 0, 0);
            help.TextWrapping = TextWrapping.Wrap;
            label.Children.Add(help);
        }
        row.Children.Add(label);
        AddItem(group, row);
    }
    private bool Confirm(string title, string message) =>
        MessageBox.Show(this, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    private void Try(Action action, string? success = null)
    {
        try
        {
            action();
            if (success != null)
                Notify(success);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "暂时无法完成操作", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void Notify(string message)
    {
        notifications.Stop();
        ToastText.Text = message;
        Toast.Visibility = Visibility.Visible;
        notifications.Start();
    }
    private void TogglePet(object sender, RoutedEventArgs e) => Try(() => { host.ToggleVisible(); Render(); });
    private void CloseStudio(object sender, RoutedEventArgs e) => Close();
    private void MinimizeStudio(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeStudio(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void WindowChanged(object? sender, EventArgs e)
    {
        if (Root == null)
            return;
        Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 8 : 0);
        MaxButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
    }
}
