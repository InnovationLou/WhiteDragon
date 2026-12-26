# 设计参考

开发白龙娘 WhiteDragon 时，以下开源项目帮助我们思考桌宠的交互和角色管理方式。

| 参考项目 | 关注的问题 | 白龙娘中的设计 |
| --- | --- | --- |
| [VPet](https://github.com/LorisYounger/VPet) | 怎样用动作回应用户操作？ | 让点击和悬停触发角色动作，结合姿势、特效与音效提供反馈。 |
| [DyberPet](https://github.com/ChaozhongLiu/DyberPet) | 如何把角色素材与程序逻辑分开？ | 用清单和逐帧 PNG 描述角色，让同一套桌面交互逻辑服务多个角色。 |
| [Shijima-Qt](https://github.com/pixelomer/Shijima-Qt) | 用户如何导入和管理不同的桌宠？ | 在设置界面集中提供导入、预览、切换和导出。 |

白龙娘独立实现这些功能，未复制上述项目的代码或素材。项目间的角色包格式可能不同。制作白龙娘角色时可参考[月芽兔示例](../examples/MoonBun/pet.json)和[项目结构](ARCHITECTURE.md)。
