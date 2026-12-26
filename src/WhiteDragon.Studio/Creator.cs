using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace WhiteDragon.Studio;

public partial class StudioWindow
{
    // Retain an unfinished pack while the user navigates or the tray menu changes state.
    private string draftName = "", draftAuthor = "", draftDescription = "", atlas = "";
    private string columns = "8", rows = "11", rate = "10";
    private int layout;
    private readonly Dictionary<string, string[]> draft = new();
    private static readonly (string id, string text)[] Slots =
    [
        ("idle","待机"), ("runRight","向右跑"), ("runLeft","向左跑"), ("wave","挥手"), ("jump","接星星"),
        ("bow","鞠躬"), ("love","送爱心"), ("think","思考"), ("pat","摸摸头"), ("look","四向观察"),
        ("lookRight","向右看"), ("lookLeft","向左看")
    ];

    private void Creator()
    {
        var info = Group();
        var format = Choice(["逐帧图片", "精灵图集"], layout, i => { layout = i; Render(); });
        Row(info, "素材类型", "单张图片或 GIF 也可直接从桌宠库导入", format);
        Row(info, "角色名称", null, Field(draftName, v => draftName = v, 44));
        if (layout == 0)
        {
            Row(info, "作者", "选填", Field(draftAuthor, v => draftAuthor = v, 50));
            Row(info, "角色简介", "选填", Field(draftDescription, v => draftDescription = v, 180));
        }
        Row(info, "播放帧率", "每秒播放的图片数量", Field(rate, v => rate = v, 2, 72));
        var create = ButtonFor("创建并添加到角色库", CreatePack, "Primary");
        create.HorizontalAlignment = HorizontalAlignment.Right;
        create.Margin = new Thickness(0, 0, 0, 17);
        Panel.Children.Add(create);

        if (layout == 1)
        {
            var grid = Group("等距图集");
            Row(grid, "图集文件", string.IsNullOrEmpty(atlas) ? "选择一张等宽、等高分格的图片" : Path.GetFileName(atlas),
                ButtonFor("选择图片", () =>
                {
                    var files = Images(false);
                    if (files.Length == 0)
                        return;
                    atlas = files[0];
                    if (draftName.Length == 0)
                        draftName = Path.GetFileNameWithoutExtension(atlas);
                    Render();
                }));
            Row(grid, "每行列数", null, Field(columns, v => columns = v, 2, 72));
            Row(grid, "动作行数", null, Field(rows, v => rows = v, 2, 72));
            var hint = Label("图集按行读取动作，每行从左到右播放。标准 11 行依次为待机、向右跑、向左跑、挥手、接星星、鞠躬、送爱心、思考、摸摸头、向右看、向左看。12 行图集在第 10 行插入四向观察。", 12, false, "#706985");
            hint.TextWrapping = TextWrapping.Wrap;
            Panel.Children.Add(hint);
            return;
        }

        var framesByAction = Group("动作序列");
        foreach (var (id, label) in Slots)
        {
            var files = draft.GetValueOrDefault(id, []);
            var controls = Horizontal();
            if (files.Length > 0)
                controls.Children.Add(ButtonFor("清空", () => { draft.Remove(id); Render(); }, "Plain"));
            controls.Children.Add(ButtonFor(files.Length > 0 ? "重新选择" : "选择图片", () =>
            {
                var batch = Images(true);
                if (batch.Length == 0)
                    return;
                draft[id] = batch;
                if (id == "idle" && draftName.Length == 0)
                    draftName = Path.GetFileNameWithoutExtension(batch[0]);
                Render();
            }));
            string help = files.Length > 0
                ? $"{files.Length} 帧  ·  {Path.GetFileName(files[0])}"
                : id == "idle" ? "必选。建议按 01、02、03 命名后多选图片。" : "选填";
            if (files.Length > 0)
                controls.ToolTip = string.Join(Environment.NewLine, files.Select(Path.GetFileName));
            Row(framesByAction, label, help, controls);
        }
    }

    private static TextBox Field(string initial, Action<string> update, int max, int width = 270)
    {
        var field = new TextBox { Text = initial, MaxLength = max, Width = width };
        field.TextChanged += (_, _) => update(field.Text);
        return field;
    }

    private string[] Images(bool multi)
    {
        var dialog = new OpenFileDialog
        {
            Title = multi ? "选择同一动作的图片，按文件名排序" : "选择精灵图集",
            Multiselect = multi,
            Filter = "图片|*.png;*.jpg;*.jpeg;*.webp"
        };
        return dialog.ShowDialog(this) == true
            ? dialog.FileNames.OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToArray() : [];
    }

    private void CreatePack()
    {
        if (string.IsNullOrWhiteSpace(draftName))
            throw new InvalidOperationException("请填写角色名称。");
        if (!int.TryParse(rate, out int fps) || fps is < 1 or > 60)
            throw new InvalidOperationException("请填写 1 到 60 之间的整数帧率。");
        if (layout == 1)
        {
            if (atlas.Length == 0)
                throw new InvalidOperationException("请先选择一张精灵图集。");
            if (!int.TryParse(columns, out int x) || x <= 0 || !int.TryParse(rows, out int y) || y <= 0)
                throw new InvalidOperationException("请填写正确的行数和列数。");
            host.ImportGrid(atlas, draftName.Trim(), x, y, fps);
        }
        else
        {
            if (!draft.ContainsKey("idle"))
                throw new InvalidOperationException("请为待机动作选择至少一张图片。");
            host.Create(draftName.Trim(), draftAuthor.Trim(), draftDescription.Trim(), draft, fps);
        }
        draft.Clear();
        draftName = draftAuthor = draftDescription = atlas = "";
        LibraryNav.IsChecked = true;
        Notify("角色已添加，可以在角色库中导出分享");
    }
}
