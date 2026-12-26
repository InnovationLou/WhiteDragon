# 项目结构

白龙娘 WhiteDragon 是运行在 Windows 上的 .NET 10 桌面应用。WinForms 负责桌面窗口和消息循环，WPF 提供设置与角色管理界面。

| 项目 | 职责 | 阅读入口 |
| --- | --- | --- |
| [WhiteDragon](../src/WhiteDragon/) | 启动、桌宠状态、鼠标交互、透明绘制、音效和偏好设置 | [Program.cs](../src/WhiteDragon/Program.cs) |
| [WhiteDragon.Studio](../src/WhiteDragon.Studio/) | 角色列表、动作预览、设置和导入导出界面 | [Contract.cs](../src/WhiteDragon.Studio/Contract.cs) |
| [WhiteDragon.Packs](../src/WhiteDragon.Packs/) | 加载和保存角色包、读取图片、拆分网格、管理帧资源 | [PetPack.cs](../src/WhiteDragon.Packs/PetPack.cs) |

主程序引用两个类库。设置窗口通过 `IStudio` 请求主程序执行操作，因此界面无需了解桌面窗口的句柄或角色包的存储位置。

## 从输入到画面

1. [启动入口](../src/WhiteDragon/Program.cs)为每台显示器启用独立的 DPI 缩放，使用命名事件识别同一会话中的已有实例，由 `Application.Run` 启动消息循环。
2. 主程序根据鼠标位置、点击、拖动、计时和角色设置选择动作。[Poses.cs](../src/WhiteDragon/Poses.cs) 决定帧和姿势，[Effects.cs](../src/WhiteDragon/Effects.cs) 绘制爱心、星星等效果。
3. [Layer.cs](../src/WhiteDragon/Layer.cs) 用带预乘透明度的 32 位位图和 `UpdateLayeredWindow` 提交画面。角色和特效使用独立窗口，特效层忽略鼠标输入，避免飘过的爱心挡住桌面控件。
4. [Audio.cs](../src/WhiteDragon/Audio.cs) 从嵌入的 WAV 资源读取采样，按应用音量播放。静音和音量设置不修改系统混音器。

### 动画时序

[FrameClock](../src/WhiteDragon/FrameClock.cs) 使用 Windows 单次等待计时器，按目标时间调度下一帧。计时在线程池等待，绘制仍在 UI 线程完成。慢帧会跳过错过的刷新机会，避免连续补画。选择 15–120 FPS 的上限只影响刷新频率。角色包按自己的帧率和实际经过的时间选帧。

[PetMotion](../src/WhiteDragon/PetMotion.cs) 保留小数位置和二维速度，在靠近鼠标时减速，只有提交窗口位置时才取整。[Gaze](../src/WhiteDragon/Gaze.cs) 沿最短方向转头，在两个观察方向的交界处留出缓冲，避免手部轻微抖动造成反复切换。普通待机限制为 24 FPS 或用户指定的更低上限，较快的自定义待机动画可按需提高刷新频率。隐藏时只保留约 240 毫秒一次的状态检查。

## 从素材到角色

内置角色随程序嵌入。自定义角色可以从图片、网格或角色包导入。[图片解码器](../src/WhiteDragon.Packs/DecodedImage.cs)检查尺寸和帧数，[归档读写器](../src/WhiteDragon.Packs/PetPack.Archive.cs)校验清单、条目路径和资源大小。角色包在内存中解析。

`PetPack` 持有解码后的位图。调用者从 `Frame` 借用帧，不能改写或单独释放位图。用完角色包后由拥有者调用 `Dispose`。所有角色至少要有 `idle`，缺失动作会回退到待机帧。可对照[月芽兔清单](../examples/MoonBun/pet.json)了解动作与帧路径的对应关系。

[PetLibrary.cs](../src/WhiteDragon/PetLibrary.cs) 把导入的角色保存到 `%LOCALAPPDATA%\WhiteDragon\Pets`，文件名使用独立的角色 ID。切换角色时先加载新包，再释放旧包并清空预览缓存。移除的角色包会移入 `Pets\Removed`。

## 设置如何生效

设置面板编辑 `PetOptions` 的副本，调用 `IStudio.Apply` 交给主程序。界面之外的更改通过 `Changed` 事件通知面板刷新。[Preferences.cs](../src/WhiteDragon/Preferences.cs) 负责参数范围、角色配置和位置的持久化。应用在 `%LOCALAPPDATA%\WhiteDragon` 下保存 `preferences.json`，写入时先生成临时文件再替换目标文件。

[DesktopServices.cs](../src/WhiteDragon/DesktopServices.cs) 集中处理系统交互，包括判断前台窗口是否覆盖角色所在屏幕、注册快捷键和管理当前用户的登录启动项。快捷键和登录启动默认关闭。

修改项目后可按[贡献指南](../CONTRIBUTING.md)选择相应的自动化和手动检查。
