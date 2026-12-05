# 构建说明

## 环境

- Windows x64
- .NET 10 SDK（本次使用 10.0.404）
- NuGet 可访问（工程引用 Iced 1.21.0）

## 构建/发布

```powershell
dotnet publish .\src\AzerothTrainer.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o .\dist
```

## 源码来源

- 原始程序：AzerothTrainer v4.2.1（作者发布包）
- 通过 .NET 单文件 bundle 提取 `AzerothTrainer.dll`，再用 ILSpy 反编译为 C# 工程
- 修改点集中在 `src/AzerothTrainer.Core/GameSession.cs`：
  - 降级模式 `DegradedMode`
  - 0.148 固定字段偏移
  - RVA `0x5FD4440` 玩家捕获钩
- 0.148 字段/代码证据来自对游戏 EXE 的静态分析，未修改游戏 EXE。
