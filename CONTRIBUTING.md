# 参与白龙娘 WhiteDragon

欢迎提交复现步骤、改进交互、制作角色或完善文档。涉及安全问题时，请先阅读[安全报告指引](SECURITY.md)。

## 在本机运行

在 Windows 上安装 .NET 10 SDK，在仓库根目录打开 PowerShell。可以先阅读[项目结构](docs/ARCHITECTURE.md)，再运行以下命令。

```powershell
./scripts/build.ps1
dotnet run --project src/WhiteDragon -c Release -- --settings
```

应用在同一 Windows 会话中只运行一个实例。如果已经启动发行版，请先从托盘退出，再运行开发版，以免操作落到已有实例上。

## 选择合适的验证方式

两个测试项目都是控制台程序。修改角色包读写或图片解码时，先运行第一条。修改桌面交互或跨模块行为时，建议两条都运行。

```powershell
dotnet run --project tests/WhiteDragon.Packs.Tests -c Release
dotnet run --project tests/WhiteDragon.Tests -c Release
```

| 改动 | 建议手动检查 |
| --- | --- |
| 透明窗口和鼠标交互 | 点击透明区域下方的控件，拖动角色，在屏幕边缘触发跳跃，再试一次隐藏和恢复。 |
| 角色包和导入 | 用下方示例完成导入、预览、导出和重新导入。试一次缺少图片的包，确认原角色仍可用。 |
| 设置面板 | 更改一个角色的大小或动作，切换角色再切回，重启后核对保存结果。 |

制作角色可从[月芽兔的清单](examples/MoonBun/pet.json)入手。运行 `./examples/Pack-Example.ps1` 会把示例打包到 `dist/MoonBun.petpack`。需要生成应用发行包时再运行 `./scripts/release.ps1`。

## 提交改动

尽量让一次拉取请求解决一个问题。写清原有行为、改动后的效果和实际验证结果。界面变化可附截图，提交前请遮住用户名、文件路径和其他应用的内容。

新增图片、音效或字体时，请说明来源和再分发权限。将用于构建的素材与生成的发行包分开，避免提交本机配置、签名密钥和构建缓存。
