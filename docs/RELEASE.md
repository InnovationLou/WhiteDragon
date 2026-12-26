# 发布一个 Windows 版本

## 验证下载文件

在 [GitHub Releases](https://github.com/InnovationLou/WhiteDragon/releases) 下载 Windows ZIP 和同名 `.sha256`，进入下载目录运行以下命令。请把版本号换成你下载的版本。

```powershell
$base = 'WhiteDragon-1.1.0-win-x64'
$expected = ((Get-Content "$base.sha256" -First 1) -split '\s+')[0]
if ((Get-FileHash "$base.zip" -Algorithm SHA256).Hash -ne $expected) { throw 'ZIP checksum mismatch' }
```

使用已登录 GitHub 的 [GitHub CLI](https://cli.github.com/) 还可以核验发布工作流签署的附件证明。这个证明记录对应标签的发行文件和摘要。程序在 Windows 本地构建和签名，工作流只核对附件。

```powershell
gh attestation verify "$base.zip" --repo InnovationLou/WhiteDragon --signer-workflow InnovationLou/WhiteDragon/.github/workflows/attest.yml --predicate-type https://github.com/InnovationLou/WhiteDragon/release/v1
```

v1.1.0 发行包中的 `WhiteDragon.exe` 使用项目自签名证书和 RFC 3161 时间戳。Windows 默认不信任该证书，可能提示未知发布者。请勿将自签名证书加入受信任根。若文件校验失败，请停止运行并核对下载来源。

## 本地验证

更新 `src/WhiteDragon/WhiteDragon.csproj`、`app.manifest`、快速开始和 [CHANGELOG](../CHANGELOG.md) 中的版本号。从仓库根目录运行以下命令可生成未签名的测试包。

```powershell
./scripts/release.ps1
Get-ChildItem dist
```

正式打包时在 Windows SDK 中安装 SignTool，选择当前用户个人证书库内的代码签名证书。脚本在压缩前签署 EXE 并验证时间戳，失败会停止。默认使用 DigiCert 时间戳服务，可通过 `-TimestampUrl` 指定其他 RFC 3161 服务。

```powershell
Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Select-Object Subject, Thumbprint, NotAfter
./scripts/release.ps1 -SigningThumbprint '替换为选定证书指纹'
```

如果有意使用项目自签名证书，需额外指定 `-AllowSelfSigned` 并在发行说明标明信任限制。不要上传私钥、证书密码或个人设置。

将 `dist/WhiteDragon-版本号-win-x64.zip` 解压到空文件夹，启动其中的程序。检查托盘退出、鼠标穿透、角色切换和关闭设置后的行为。导入 `MoonBun.petpack`，调整尺寸、导出，再重启检查设置。最后将 ZIP 的 `Get-FileHash -Algorithm SHA256` 结果与同名 `.sha256` 首行核对。

## GitHub

1. 新建空仓库，选择希望的公开范围。推送已审查的源代码和提交记录。不要把 `dist/`、`work/`、`artifacts/`、本机偏好设置或未获授权的个人角色提交到版本库。
2. 在 **Actions** 确认 Windows 构建和测试通过。推送与项目版本对应的标签，如 `v1.1.0`。**Package Windows release** 产生未签名的测试包，私钥仅留在发布机。
3. 通过 **Releases → Draft a new release** 选择匹配的标签，将更新日志、支持平台、签名方式和素材授权摘要写入发行说明。
4. 将发行 ZIP、对应的 SHA-256 校验文件和独立的月芽兔示例包一起上传。使用同一次构建的三个文件，避免校验值与文件不匹配。
5. 检查 ZIP 内包含程序、示例、快速开始、代码与素材授权、运行时声明。确认无误后再发布。

6. 发布后确认 **Attest release assets** 成功，再用上面的命令验证下载件。
