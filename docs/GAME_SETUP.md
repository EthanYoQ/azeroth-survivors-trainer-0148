# 游戏设置与窗口说明

## 启动后端

游戏必须用 DX12 后端启动，否则会崩在 AMD OpenGL 驱动 `atio6axx.dll`：

```powershell
cd "<游戏目录>\AzerothSurvivors"
$env:WGPU_BACKEND = "dx12"
.\AzerothSurvivors.exe
```

## 窗口模式

- 窗口模式可以正常用，不需要全屏。
- **不要最小化**：最小化后窗口会变成 160×28、客户区 0×0，恢复时可能触发 `ResizeBuffers 0x887A0001` / `Invalid surface`。
- 如果已经最小化，先恢复窗口再操作修改器。

## 当前画质设置（参考）

- 渲染比例 100%
- 多重采样 4×
- 各向异性过滤 16×
- 环境细节 高
- 地形距离 400
- 草地细节 48
- 天气 全部
- 小物体剔除 0.01

对应 `benilla-config/config.toml`，具体值以游戏内设置为准。
