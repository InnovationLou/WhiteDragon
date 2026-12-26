# 为 Microsoft Store 构建白龙娘

在 Windows x64 上使用 PowerShell 7、.NET 10 SDK 和包含 MakeAppx 的 Windows SDK。仓库里的测试身份只用于本地检查。脚本只写本地文件，不安装应用、导入证书、上传或送审。

## 检查构建

在仓库根目录执行以下命令。

```powershell
./scripts/build.ps1
./scripts/store.ps1 -Preview
```

第一条命令构建普通版并运行回归测试。第二条命令编译商店版，验证 MSIX 清单，解包并比对每个文件的 SHA-256，再针对解包后的程序集运行相同的回归测试。标有 `PREVIEW` 的包只放在 `artifacts/preview/`，不要上传给商店或发给用户安装。

## 生成应用程序包

1. 在 Partner Center 的“应用和游戏”中选 **MSIX 或 PWA 应用**，预留“白龙娘 WhiteDragon”。确认产品列表里确实出现该应用。如果只看到名称不可用，先[核实预留情况](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/msix/manage-app-name-reservations)。
2. 打开对应产品的 **产品管理 → 产品标识**。[微软的字段说明](https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details)列出了三个需要准确复制的值。不要把商店 ID、包系列名称或个人登录邮箱填到这三个字段中。
3. 运行下面的命令，依次粘贴三个标识。完整保留发布者字段中的 `CN=`。无需提供密码或签名证书。

```powershell
$identity = @{
    PackageName = Read-Host 'Package/Identity/Name'
    Publisher = Read-Host 'Package/Identity/Publisher'
    PublisherDisplayName = Read-Host 'Package/Properties/PublisherDisplayName'
}
./scripts/store.ps1 @identity
Get-ChildItem ./dist/store
```

脚本在 `dist/store/` 生成 x64 的 `.msix` 和配套的 `.sha256`。它从主项目读取三段版本号，补上末尾的 0。应用面向 Windows 桌面，最低系统版本为 10.0.19041.0，自带 .NET 运行时。微软在[通过认证后的发布流程中签名](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements)。此处的文件尚未获得微软签名。

在对应产品的提交草稿中打开“程序包”，选择本次生成的 MSIX。等待处理结束，核对名称、发布者、架构和版本，保存草稿。保存草稿与提交认证是两个独立操作。

## 商店版的运行方式

- 桌宠使用透明分层窗口、托盘、鼠标跟随、可选快捷键和本地文件选择，清单声明 `runFullTrust`。程序以当前用户权限运行，无需管理员权限。
- 默认关闭登录启动。用户在“桌面与快捷键”中更改选项时，商店版使用 [Windows StartupTask](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.startuptask) 管理 `WhiteDragonStartup`。若用户从 Windows 设置中禁用，需在系统中重新启用。
- 设置和自制角色保存在应用专属的 `LocalState\WhiteDragon`。从其他版本迁移时，先导出自制角色并从托盘退出原版，再在商店版导入 `.petpack`。个人台词与偏好需重新设置。两个版本仅需开启一处登录启动。
- 卸载或重置应用前，把要保留的角色导出到应用数据目录以外。不要依赖系统为你保留卸载后的数据。

## 送审前

在测试环境完成全新安装、启动、托盘退出、导入导出、全屏隐藏、穿透恢复、登录启动开关、更新和卸载测试，检查旧版本的数据仍能使用。运行 Windows 应用认证工具包。按[商店就绪清单](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist)核对截图、受限权限说明、年龄分级、市场和发布选项。此桌面应用即使离线运行也需要公开的隐私政策链接。
