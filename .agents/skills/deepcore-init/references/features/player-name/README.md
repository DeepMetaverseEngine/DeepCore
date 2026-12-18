# player-name

首次生成传入 --feature player-name。此选项只安装成对的 Common 源码。使用前先定义对外协议，分别在 Client 与 Service.Logic 注册适配模块，绑定身份和存储。持久化模型由服务端生成器登记。不要直接将通用存储对象作为回包。

[输入和注册声明](feature.json)。SLN 目录相对游戏解决方案，Unity 和 Data 分别相对两个同级工程。
