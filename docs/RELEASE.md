# 发布一个 Windows 版本

本页介绍 GitHub 便携版和 Inno Setup 安装版。商店版的身份、数据和登录启动方式见 [Microsoft Store 打包指南](MICROSOFT-STORE.md)。

## 验证下载文件

在 [GitHub Releases](https://github.com/InnovationLou/WhiteDragon/releases) 下载安装版和 `.sha256` 文件，进入下载目录运行以下命令。请把版本号换成你下载的版本。验证便携版时改用 `$file = "$base.zip"`。

```powershell
$base = 'WhiteDragon-1.1.1-win-x64'
$file = "$base-Setup.exe"
$line = Get-Content "$base.sha256" | Where-Object { ($_ -split '\s+',2)[1] -eq $file }
if (!$line -or (Get-FileHash $file -Algorithm SHA256).Hash -ne ($line -split '\s+')[0]) { throw 'Checksum mismatch' }
```

使用已登录 GitHub 的 [GitHub CLI](https://cli.github.com/) 还可以核验发布工作流签署的附件证明。这个证明记录对应标签的发行文件和摘要。程序在 Windows 本地构建和签名，工作流只核对附件。

```powershell
gh attestation verify $file --repo InnovationLou/WhiteDragon --signer-workflow InnovationLou/WhiteDragon/.github/workflows/attest.yml --predicate-type https://github.com/InnovationLou/WhiteDragon/release/v1
```

v1.1.1 的主程序、安装程序和卸载程序使用项目自签名证书和 RFC 3161 时间戳。Windows 默认不信任该证书，可能提示未知发布者。请勿将自签名证书加入受信任根。若文件校验失败，请停止运行并核对下载来源。

## 本地验证

更新 `src/WhiteDragon/WhiteDragon.csproj`、`app.manifest`、快速开始和 [CHANGELOG](../CHANGELOG.md) 中的版本号。从仓库根目录运行以下命令可生成未签名的测试包。

```powershell
./scripts/prepare-installer.ps1
./scripts/release.ps1 -Installer
Get-ChildItem dist
```

正式打包时在 Windows SDK 中安装 SignTool，选择当前用户个人证书库内的代码签名证书。脚本在压缩前签署 EXE 并验证时间戳，失败会停止。默认使用 DigiCert 时间戳服务，可通过 `-TimestampUrl` 指定其他 RFC 3161 服务。

```powershell
Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Select-Object Subject, Thumbprint, NotAfter
./scripts/release.ps1 -Installer -SigningThumbprint '替换为选定证书指纹'
```

如果有意使用项目自签名证书，需额外指定 `-AllowSelfSigned` 并在发行说明标明信任限制。不要上传私钥、证书密码或个人设置。

将 `dist/WhiteDragon-版本号-win-x64.zip` 解压到空文件夹，启动其中的程序。检查托盘退出、鼠标穿透、角色切换和关闭设置后的行为。导入 `MoonBun.petpack`，调整尺寸、导出，再重启检查设置。最后将 ZIP 的 `Get-FileHash -Algorithm SHA256` 结果与同名 `.sha256` 首行核对。

## GitHub

1. 新建空仓库，选择希望的公开范围。推送已审查的源代码和提交记录。不要把 `dist/`、`work/`、`artifacts/`、本机偏好设置或未获授权的个人角色提交到版本库。
2. 在 **Actions** 确认 Windows 构建和测试通过。推送与项目版本对应的标签，如 `v1.1.0`。**Package Windows release** 产生未签名的测试包，私钥仅留在发布机。
3. 通过 **Releases → Draft a new release** 选择匹配的标签，将更新日志、支持平台、签名方式和素材授权摘要写入发行说明。
4. 将安装程序、发行 ZIP、SHA-256 校验文件和独立的月芽兔示例包一起上传。使用同一次构建的四个文件，避免校验值与文件不匹配。
5. 检查 ZIP 内包含程序、示例、快速开始、代码与素材授权、运行时声明。确认无误后再发布。
6. 发布后确认 **Attest release assets** 成功，再用上面的命令验证下载件。
