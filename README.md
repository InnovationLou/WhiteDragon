<div align="center">

<img src="docs/images/companion.webp" width="240" height="240" alt="白龙娘在桌面上挥手、接星星和送爱心">

# 白龙娘 WhiteDragon

一只住在 Windows 桌面上的小白龙，也是一套能制作和分享新角色的离线桌宠工具。

**Windows x64**　·　**.NET 10**　·　**中文界面**　·　**代码采用 MIT**

[下载 Windows 版](https://github.com/InnovationLou/WhiteDragon/releases/latest)　·　[制作桌宠](docs/pet-packs.md)　·　[从源码构建](#从源码构建)　·　[更新日志](CHANGELOG.md)

</div>

![角色库和白龙娘预览，展示已导入的月芽兔](docs/images/studio.png)

## 开始使用

从 [Releases](https://github.com/InnovationLou/WhiteDragon/releases/latest) 选择一个 Windows x64 版本。两种版本都自带运行时，无需单独安装 .NET。升级前请先保存正在制作的角色，并在系统托盘里退出桌宠。

| 下载文件 | 使用方式 |
| --- | --- |
| **安装版** `WhiteDragon-版本号-win-x64-Setup.exe` | 按中文向导安装，无需管理员权限。桌面快捷方式默认勾选，开始菜单里还可以直接打开「角色与设置」。 |
| **便携版** `WhiteDragon-版本号-win-x64.zip` | 解压到固定目录，双击 `WhiteDragon.exe`。 |

当前使用项目自签名证书，Windows 可能提示未知发布者或阻止运行。请按[验证说明](docs/RELEASE.md#验证下载文件)核对文件，无须安装证书或调整系统安全设置。

右键角色或系统托盘图标，选择 **角色与设置…**。把程序目录中的 `MoonBun.petpack` 拖入「我的桌宠」，试着换成月芽兔。两个角色会分别记住你设置的大小、行为和台词。

| 操作 | 默认反应 |
| --- | --- |
| 移动鼠标 | 白龙娘朝对应方向看，原画支持 16 个方向 |
| 单击头部、在头顶来回移动 | 闭眼享受摸头，冒出爱心 |
| 单击身体 | 送出一颗爱心 |
| 双击角色、轻点脚部 | 跳起来接星星 |
| 按住拖动 | 移动到桌面其他位置，松手后短暂停留 |
| 右键 | 切换原地、跟随、漫步，调整大小或打开设置 |
| 左键单击托盘图标 | 暂时隐藏或恢复 |

透明部分和飘出的特效允许点击下方窗口。打开「鼠标穿透」后，连角色本身也不拦截点击。要恢复互动，请右键**托盘图标**取消穿透，或再次启动程序打开设置。

## 让每只桌宠各有个性

- **外观与声音**　高度可在 80 到 480 像素间调整。支持不透明度、镜像、特效、静音与独立音量。
- **行为与互动**　可调移动速度、视线跟随、待机动作间隔，分别绑定点击头部、点击身体和双击的反应。
- **气泡与提醒**　每行写一句待机台词，单独设置摸头、送爱心和接星星的回应。还可以设置 5 到 180 分钟的休息提醒。两项均默认关闭。
- **桌面与快捷键**　支持置顶、锁定拖动、全屏隐藏、帧率上限和找回角色。登录启动和全局快捷键只在你主动开启后生效。

想让她追着鼠标跑？右键角色，选择 **移动方式 → 追着鼠标跑**。角色会逐渐加速，转向后慢慢停在鼠标附近。**桌面与快捷键 → 动画帧率上限** 可选 15–120 FPS，新角色默认 90 FPS，升级时保留原设置。白龙娘静止时降至最多 24 FPS，隐藏时暂停绘制。自定义角色按自己的动作帧率播放，调高刷新率不会加快动作。

开启快捷键后，使用 `Ctrl + Alt + H` 显示或隐藏、`Ctrl + Alt + P` 切换鼠标穿透、`Ctrl + Alt + S` 打开设置。

## 制作与分享

只有一张透明 PNG 也能开始。将它拖入角色库，桌宠会使用这张图片配合基础动作和特效。导入 GIF 则会播放动画。JPEG 自带的背景将被保留，静态 WebP 需要相应的 Windows 图像解码器。

有多个动作时，在「制作桌宠」里给待机、跑动、摸头等动作分别添加图片，或导入等距图集。创建后点「导出」即可得到 `.petpack`，朋友可以直接拖入自己的角色库。角色包包含角色信息与 PNG 帧，个人设置和台词保留在本机。

<details>
<summary>查看制作页面</summary>

![逐帧制作桌宠](docs/images/creator.png)

</details>

[格式和导入指南](docs/pet-packs.md) · [月芽兔完整示例](examples/MoonBun/) · [示例清单](examples/MoonBun/pet.json)

## 数据与隐私

桌宠在本机运行，无须登录，不调用聊天服务。运行中读取鼠标位置以控制动作。程序不会上传桌面内容或个人台词。角色包只读取图片和清单，不加载插件代码。

设置文件在 `%LOCALAPPDATA%\WhiteDragon\preferences.json`，角色库在同目录的 `Pets` 文件夹。移除的角色包会移到 `Pets\Removed`。迁移电脑时，先退出程序，再复制整个数据文件夹。

默认安装位置为 `%LOCALAPPDATA%\Programs\WhiteDragon`。安装版和便携版共用角色库与设置。安装时会接管原来启用的白龙娘登录启动项，新用户默认关闭。

卸载安装版时，请在托盘退出桌宠，然后在 Windows「设置 → 应用」里卸载「白龙娘 WhiteDragon」。便携版可关闭登录启动、退出后删除解压目录。两种方式均保留个人数据。

## 从源码构建

在 Windows 上安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，进入仓库根目录，在 PowerShell 中运行以下命令。

```powershell
./scripts/build.ps1
dotnet run --project src/WhiteDragon -c Release -- --settings
```

`./scripts/build.ps1` 会编译解决方案、打包月芽兔并执行两套回归检查。运行 `./scripts/release.ps1` 生成 Windows x64 ZIP 及 SHA-256 校验文件。首次构建安装版先运行 `./scripts/prepare-installer.ps1` 准备 [Inno Setup](https://jrsoftware.org/inno-setup/)，再运行 `./scripts/release.ps1 -Installer`。产物位于 `dist/`。GitHub Actions 的 **Package Windows release** 用于测试构建和安装，不会自动公开发布。

[项目结构](docs/ARCHITECTURE.md) · [参与开发](CONTRIBUTING.md) · [发布流程](docs/RELEASE.md) · [设计参考](docs/REFERENCES.md) · [安全报告](SECURITY.md)

## 授权

程序代码及月芽兔示例采用 [MIT](LICENSE)。白龙娘角色、图标、配套音效及相关演示素材保留权利，允许随项目分发，详见[素材授权说明](ASSETS.md)。自行导入的角色遵循原作者的授权。

本项目由 InnovationLouke 独立开发，与 OpenAI 无隶属、赞助或官方合作关系。
