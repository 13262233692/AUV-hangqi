# AUV 模拟系统

本项目实现了一个完整的 AUV（自主水下航行器）模拟系统，包含两部分：

1. **C++ CLI 终端** - 模拟 AUV 底层固件，解析 NMEA 0183 格式的声纳电文
2. **Unity (C#) 模拟器** - 作为环境物理引擎，生成海底地形并通过 UDP Socket 发送虚拟回波报文

## 目录结构

```
AUV-hangqi/
├── auv_firmware/              # C++ 底层固件模拟器
│   ├── CMakeLists.txt
│   ├── include/
│   │   ├── nmea_parser.h      # NMEA 0183 解析器头文件
│   │   ├── udp_receiver.h     # UDP 接收器头文件
│   │   └── auv_firmware.h     # 固件主类头文件
│   ├── src/
│   │   ├── main.cpp           # 程序入口
│   │   ├── nmea_parser.cpp    # NMEA 0183 解析实现
│   │   ├── udp_receiver.cpp   # UDP 接收器实现
│   │   └── auv_firmware.cpp   # 固件主类实现
│   └── build/                 # 编译输出目录
└── unity_simulator/           # Unity 模拟器
    └── Assets/
        ├── Scripts/
        │   ├── SeabedTerrainGenerator.cs  # 海底地形生成器
        │   ├── NMEAGenerator.cs           # NMEA 报文生成器
        │   ├── UDPSender.cs               # UDP 发送器
        │   ├── AUVController.cs           # AUV 控制器
        │   ├── CameraController.cs        # 相机控制器
        │   ├── SceneSetup.cs              # 场景设置
        │   └── SimulationUI.cs            # 模拟 UI
        └── Editor/
            └── SimulationMenu.cs          # Unity 编辑器菜单
```

## 快速开始

### 1. 编译 C++ 固件模拟器

```bash
cd auv_firmware
mkdir -p build && cd build
cmake ..
make
```

### 2. 运行 C++ 固件模拟器

```bash
./auv_firmware [端口号]
# 默认端口: 8888
```

### 3. Unity 模拟器设置

1. 打开 Unity，创建一个新的 3D 项目
2. 将 `unity_simulator/Assets/` 目录下的所有文件复制到 Unity 项目的 Assets 目录
3. 在 Unity 编辑器中，点击菜单 `AUV Simulation > Setup Scene` 自动配置场景

## 使用说明

### C++ CLI 命令

运行固件后，可使用以下命令：

| 命令 | 说明 |
|------|------|
| `status` / `st` | 显示当前状态 |
| `help` / `h` | 显示帮助信息 |
| `logs` / `log` | 显示最近日志 |
| `clear` / `cls` | 清屏 |
| `quit` / `exit` / `q` | 退出程序 |

### Unity 模拟器控制

| 按键 | 功能 |
|------|------|
| W / ↑ | 前进 |
| S / ↓ | 后退 |
| A / ← | 左转 |
| D / → | 右转 |
| Q / PageUp | 上浮 |
| E / PageDown | 下潜 |
| Space | 切换相机模式（跟随/自由） |
| 右键拖动 | 自由模式下旋转视角 |

## NMEA 0183 支持的报文格式

### DBT - 深度（米/英尺/英寻）

```
$SDDBT,depth_feet,f,depth_meters,M,depth_fathoms,F*checksum
```

示例：
```
$SDDBT,49.21,f,15.00,M,8.20,F*2C
```

### DPT - 深度

```
$SDDPT,depth_meters,offset*checksum
```

示例：
```
$SDDPT,15.00,0.0*2A
```

### GGA - 定位信息

```
$GPGGA,time,lat,lat_dir,lon,lon_dir,quality,satellites,hdop,alt,alt_unit,geoid,geoid_unit,dgps,dgps_id*checksum
```

示例：
```
$GPGGA,123456.78,3113.8240,N,12128.4220,E,1,08,1.0,10.0,M,0.0,M,,*5F
```

### HDT - 航向

```
$HEHDT,heading,T*checksum
```

示例：
```
$HEHDT,90.0,T*1D
```

## 技术特点

### C++ 固件模拟器

- **跨平台支持**: Windows / macOS / Linux
- **高性能 UDP 接收**: 后台线程处理
- **完整的 NMEA 解析**: 校验和验证、字段提取
- **交互式 CLI**: 命令行界面，状态监控
- **线程安全**: 互斥锁保护共享数据

### Unity 模拟器

- **程序化地形生成**: 使用 Perlin 噪声生成真实海底地形
- **物理运动模拟**: 六自由度 AUV 运动
- **实时数据发送**: 10Hz UDP 数据发送
- **可选噪声模拟**: 模拟真实传感器噪声
- **相机控制**: 跟随模式 / 自由观察模式
- **编辑器集成**: 一键场景设置菜单

## 架构说明

```
┌─────────────────────────────────────────────────────────────────┐
│                      Unity (C#) 模拟器                           │
│  ┌─────────────────┐   ┌─────────────────┐   ┌─────────────────┐│
│  │  地形生成器     │──▶│  AUV 控制器     │──▶│  NMEA 生成器    ││
│  └─────────────────┘   └─────────────────┘   └─────────────────┘│
│                                                          │        │
│                                                          ▼        │
│                                                    ┌────────────┐│
│                                                    │ UDP 发送器 ││
│                                                    └──────┬─────┘│
└───────────────────────────────────────────────────────────┼──────┘
                                                            │
                                                  UDP Socket:8888
                                                            │
┌───────────────────────────────────────────────────────────┼──────┐
│                    C++ 固件模拟器                          │      │
│  ┌────────────┐                                           │      │
│  │ CLI 交互   │◀──┐                                       │      │
│  └────────────┘   │                                       │      │
│                   ▼                                       ▼      │
│  ┌────────────┐   ┌─────────────────┐   ┌─────────────────┐      │
│  │ 状态管理   │◀──│  NMEA 解析器     │◀──│  UDP 接收器     │      │
│  └────────────┘   └─────────────────┘   └─────────────────┘      │
└──────────────────────────────────────────────────────────────────┘
```

## 系统要求

### C++ 部分

- C++17 兼容编译器
- CMake 3.15 或更高
- macOS / Linux / Windows

### Unity 部分

- Unity 2020.3 或更高版本
- .NET Framework 4.x

## 许可证

本项目仅供学习和研究使用。
