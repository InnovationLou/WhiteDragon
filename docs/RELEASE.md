# 发布一个 Windows 版本

## 本地验证

先在主项目 `src/WhiteDragon/WhiteDragon.csproj` 中更新版本号和 [CHANGELOG](../CHANGELOG.md)，然后从仓库根目录执行以下命令。

```powershell
./scripts/release.ps1
Get-ChildItem dist
```

将 `dist/WhiteDragon-版本号-win-x64.zip` 解压到空文件夹，启动其中的程序。检查托盘退出、鼠标穿透、角色切换和关闭设置后的行为。导入 `MoonBun.petpack`，调整尺寸、导出，再重启检查设置。最后将 ZIP 的 `Get-FileHash -Algorithm SHA256` 结果与同名 `.sha256` 首行核对。

## GitHub

1. 新建空仓库，选择希望的公开范围。推送已审查的源代码和提交记录。不要把 `dist/`、`work/`、`artifacts/`、本机偏好设置或未获授权的个人角色提交到版本库。
2. 在 **Actions** 确认 Windows 构建和测试通过。在 **Package Windows release** 手动运行打包，或推送与项目版本对应的标签，如 `v1.0.0`。打包工作流只读仓库并上传构建产物。
3. 解压工作流产物。通过 **Releases → Draft a new release** 选择匹配的标签，将更新日志、支持平台、未签名说明和素材授权摘要写入发行说明。
4. 将发行 ZIP、对应的 SHA-256 校验文件和独立的月芽兔示例包一起上传。使用同一次构建的三个文件，避免校验值与文件不匹配。
5. 检查 ZIP 内包含程序、示例、快速开始、代码与素材授权、运行时声明。确认无误后再发布。

公开发行版名为「白龙娘 WhiteDragon」。本项目默认不配置代码签名证书，程序和角色包不会请求管理员权限。请勿把私有证书或密码提交到仓库。
