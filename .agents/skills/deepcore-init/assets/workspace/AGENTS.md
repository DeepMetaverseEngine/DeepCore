# __Game__ 工程入口

从根目录运行 `.\Build.ps1 -Verify`，开发时也可以直接编译 `__Game__SLN/__Game__/__Game__.slnx`。战斗工厂在 `__Game__.Battle`，协议定义在 `__Game__.Protocol.Data`。生成器输出和两端共享的 codec 在 `__Game__.Gen.Shared/obj`。

`Data/GameEditor/GameEditor.bat` 启动项目的 WinForms 编辑器。策划数据在旁边的 `data` 和 `templates`，美术源文件放在 `Artist`，设计文档放在 `Docs`。通用开发指南见 [DeepCore](./__Game__SLN/DeepCore/AGENTS.md)。

运行 `dotnet run --project __Game__SLN/__Game__/__Game__.Server.Main` 启动本机七日签到样例。用 Unity 打开 `__Game__Unity`，打开 `Assets/Scenes/SevenDaySignIn.unity` 后进入 Play Mode，点击 Query 或 Claim。在组件里可设置演示角色 GUID，使用两个不同的 GUID 可验证角色隔离。
