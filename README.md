# AzerothTrainer 0.148 临时适配备份

这是个人私有备份，不是完整适配版，也不是原作者发布版。

## 目标游戏

- 游戏：Azeroth Survivors / 艾泽拉斯幸存者
- 版本：0.148.0（构建 `0dfe3204e`，2026-12-02）
- 游戏 EXE SHA256：`62C626F5192890443973B09ABBDF545A6CABD8A139618CE6E2F23D4DA8FEA420`

## 本备份做了什么

基于 AzerothTrainer v4.2.1 的 .NET 单文件包解包、反编译出的 C# 工程，做了 0.148 的临时适配：

- 保留存档编辑；
- 局内助手改为直接写玩家结构字段：
  - 金币 `+0x248`
  - 重抽 `+0x2FC`
  - 放逐 `+0x124C`
- 在游戏 RVA `0x5FD4440`（重抽处理函数）安装临时捕获钩，捕获玩家指针；
- 其余 16 项实时属性仍不可用（0.148 的 RT05/RT06 代码链未完成适配）。

## 发布包

- `dist/AzerothTrainer.exe`：自包含单文件，双击即可运行；SHA256 `3F1F386466FFFC5BF8C7F751C4AD7369056925F2BD749F2332A6032A7F3490A5`
- `dist/AzerothSpeed64.dll`：原修改器倍速组件
- `dist/使用说明_0.148临时版.md`：给使用者看的步骤

## 使用步骤

1. 启动游戏，进入一局冒险；
2. 保持游戏窗口，**不要最小化**（窗口模式可以，最小化会让客户区变成 0×0）；
3. 打开 `dist/AzerothTrainer.exe`；
4. 选择实际游戏 EXE，点“附加游戏”；
5. 等升级出现选牌时，在游戏里**按一次 R 重抽**，让修改器捕获玩家指针；
6. 回到“局内助手”，打开金币锁定 / 无限重抽 / 无限放逐。

如果状态一直显示“等待玩家数据”，说明还没按 R 捕获到玩家；再等一次升级选牌按 R。

## 构建

需要 .NET 10 SDK。工程在 `src/AzerothTrainer.csproj`。

```powershell
dotnet publish .\src\AzerothTrainer.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o .\dist
```

## 目录

```text
dist/       发布包
src/        修改后的 C# 源码工程
licenses/   原包附带的第三方许可证/说明
docs/       游戏设置与窗口说明
```

## 限制与安全

- 不修改磁盘上的游戏 EXE；捕获钩只写游戏进程内存，正常关闭修改器会恢复原指令。
- 游戏更新导致 SHA 变化后，本版会拒绝安装捕获钩。
- 只备份修改器工程和发布包，不包含游戏本体（EXE/Data/MPQ）或用户存档。
- 原修改器、Iced、MinHook、OpenSpeedy 等第三方的权利归原作者；详见 `licenses/`。
## 许可证

本适配版新增修改按 MIT 许可证发布（见 `LICENSE`；范围说明见 `LICENSE-SCOPE.md`）。

MIT 仅覆盖本适配版的原创修改；原 AzerothTrainer、Iced、MinHook、OpenSpeedy 等第三方仍遵循各自作者/原包许可证，详见 `THIRD_PARTY_NOTICES.md` 和 `licenses/`。

## 修复记录

- 修复 `ConnPill.OnPaint` 反编译产生的非法元组强转：状态变为“已连接”触发重绘时会抛 `IndexOutOfRangeException`。

- 修复“启动游戏/附加游戏”异常直接弹 .NET 未处理异常的问题：现在会显示可读错误提示，不会直接崩溃。
- 如果游戏已在运行，点“启动游戏”会自动改为附加当前进程。