# RDP 屏幕墙

一款面向 Windows 的轻量级 **RDP 多主机实时屏幕墙** 客户端：把多台 Windows 虚拟机 / 服务器的远程桌面嵌在同一张网格里，集中连接、集中查看。

程序使用 Windows 自带的远程桌面 ActiveX 控件（`mstscax.dll`）承载会话，不依赖外部 RDP 客户端。

> **当前版本：v1.4.17**　·　[更新日志](CHANGELOG.md)　·　[软件描述](DESCRIPTION.md)　·　[版本文件](VERSION)
>
> GitHub 仓库：https://github.com/kuyue16-code/RdpScreenWall　·　下载：[Releases](https://github.com/kuyue16-code/RdpScreenWall/releases)

![主界面](docs/screenshots/main.png)

## 功能

- **单个添加 / 编辑 / 删除主机**
  - 名称
  - 主机 IP / 主机名
  - 端口（默认 `3389`）
  - 用户名
  - 密码
  - **快速填入**：在添加窗口粘贴 `名称 IP地址 用户名 密码`，点击「填入」即可自动拆分填充
- **批量添加**
  - 直接粘贴多行主机信息
  - 支持 CSV 文件导入
  - 自动识别逗号、Tab、分号、竖线分隔
  - 首行表头自动忽略；支持带引号的字段
  - 实时解析预览、错误行标记
  - 可选择跳过重复主机
- **屏幕墙排布**
  - 每行显示数量：`1 - 20`
  - 窗口比例：`16:9` / `4:3`
  - 改变设置后立即重排，布局随窗口尺寸自适应
  - 行数超出可视区域时自动适度缩放，尽量一次展示完整
  - 左侧菜单可拖动分隔条调整宽度（`200 - 600`），也可点击侧栏底部按钮隐藏；隐藏后点击窗口左边缘细条恢复
- **放大查看**
  - 双击屏幕标题栏、未连接画面或已连接的远程桌面画面，放大单台主机
  - 点击左侧主机列表，直接放大对应屏幕
  - 放大状态下点击列表可快速切换主机；`F11` 放大/返回
  - 顶部「返回屏幕墙」或 `Esc` 退出（远程桌面未持有键盘焦点时）
- **显示设置（单台主机）**
  - 屏幕大小模式：动态分辨率（默认）/ 拉伸 / 滚动条
  - 远程桌面分辨率：常见预设（1024×768、1280×720、1920×1080、2560×1440、3840×2160 等）+ 自定义宽高；默认为 `1920×1080`
  - 动态分辨率模式下：屏幕墙小窗口保持配置的分辨率（默认 `1920×1080`）并自动缩放适配；双击放大后远程分辨率改为放大界面的实际像素尺寸，并随窗口缩放 / 最大化同步调整
  - 颜色深度：32 位 / 24 位 / 16 位
  - 其他：显示顶部连接栏、启动时自动放大查看
- **高级设置**：设置菜单 →「高级设置…」，可开关低带宽模式、断线自动重连、位图缓存，降低多台主机常驻时的网络占用
- **连接管理与错误详情**
  - 单台连接 / 断开（右上角电源按钮或右键菜单）
  - 全部连接 / 全部断开
  - 连接状态实时显示：未连接、连接中、已连接、异常
  - 连接失败时显示错误码、错误说明、连接耗时和排查建议；可打开详细报告并复制
  - 批量连接使用队列逐个发起，避免瞬时资源峰值
- **数据安全**
  - 配置优先保存在 `%AppData%\RdpScreenWall`；不可写时自动回退到程序目录的 `RdpScreenWallData`
  - 密码使用 Windows DPAPI（当前用户）加密，不以明文落盘
  - 自动维护 `data.json.bak`，读取失败时可恢复
  - 添加/编辑/删除后立即保存，重启软件自动恢复

## 快速开始

1. 确认系统为 Windows 10 / Windows 11（Pro 或 Enterprise 推荐），并且 `C:\Windows\System32\mstscax.dll` 存在。
2. 双击运行 `RdpScreenWall.exe`（源码构建输出位于 `dist\RdpScreenWall.exe`）。
3. 点击左下角 **单个添加**，填写名称、主机 IP、端口（默认 3389）、用户名、密码。
4. 选择每行数量与窗口比例，点击 **全部连接**。

程序无需安装，直接运行 exe 即可。首次启动会优先在 `%AppData%\RdpScreenWall` 创建配置；如果该目录不可写，会在程序目录下创建 `RdpScreenWallData` 保存配置，点击左下角 **打开配置目录** 可直达实际目录。

## 批量导入格式

每行一台主机，字段顺序：

```text
名称,主机,端口,用户名,密码
财务-VM01,192.168.10.21,3389,Administrator,ChangeMe!
研发-VM02,192.168.10.22,3389,Administrator,ChangeMe!
```

说明：

- 端口留空时默认 `3389`。
- 也支持四字段写法：`主机,端口,用户名,密码`（名称自动使用主机地址）。
- 分隔符支持逗号、Tab、分号、竖线。
- 含逗号或引号的字段可用双引号包裹，例如 `"测试,主机",10.0.0.1,3389,user,pass`。
- 示例文件：[samples/hosts.example.csv](samples/hosts.example.csv)

批量导入窗口支持选择 `.csv` / `.txt` 文件，也支持直接将表格内容粘贴到文本框中；右侧会实时显示解析预览，错误行以红色标记。

## 界面预览

| 单个添加 | 批量导入 |
| --- | --- |
| ![单个添加](docs/screenshots/add-host.png) | ![批量导入](docs/screenshots/bulk-import.png) |

窗口比例切换为 `4:3` 时的 12 台主机屏幕墙：

![4:3 屏幕墙](docs/screenshots/layout-4x3.png)

点击左侧主机列表或双击窗口，可进入单台放大查看：

![放大查看](docs/screenshots/focus-view.png)

添加或编辑主机时，显示设置已直接内嵌在同一个对话框右侧，可同时完成主机信息和显示参数配置：

![添加远程主机](docs/screenshots/add-host.png)

连接失败时可查看详细错误码、说明和排查建议：

![连接失败详情](docs/screenshots/error-details.png)

## 界面与操作

| 操作 | 方式 |
| --- | --- |
| 单个添加 | 左下角 **单个添加** / `Ctrl+N` |
| 批量导入 | 左下角 **批量导入** / `Ctrl+Shift+N` |
| 连接全部 | 右上角 **全部连接** / `Ctrl+Enter` |
| 断开全部 | 右上角 **全部断开** / `Ctrl+Shift+D` |
| 放大查看单台 | 双击窗口标题栏/未连接画面/远程画面，或点击左侧列表，或 `F11` |
| 返回屏幕墙 | 放大页左上角 **返回屏幕墙**，或 `Esc`（远程桌面未持有键盘焦点时） |
| 切换放大主机 | 放大状态下点击左侧列表其他主机 |
| 连接 / 断开单台 | 窗口右上角电源按钮，或右键菜单 |
| 显示设置 | 添加/编辑主机窗口右侧内嵌区域 |
| 查看连接失败详情 | 错误窗口的 **查看详情**，或右键菜单 **查看连接失败详情** |
| 编辑 / 删除 / 复制地址 | 右键主机窗口或左侧主机列表 |
| 打开配置目录 | 左下角 **打开配置目录**，或齿轮菜单 |
| 更多设置 | 右上角齿轮按钮 |

批量导入窗口内：`Ctrl+Enter` 导入、`Ctrl+O` 选择 CSV 文件、`F5` 重新解析。

## 系统要求

- Windows 10 / Windows 11（64 位或 32 位均可）
- .NET Framework 4.8（Windows 10 1903+ / Windows 11 通常已内置）
- 系统已注册 Microsoft Remote Desktop ActiveX 控件（`mstscax.dll`）
- 目标主机已启用远程桌面，且账号有远程登录权限

> 本软件是 RDP **客户端管理工具**，不提供远程桌面服务端，也不会绕过目标主机的登录策略、许可证或网络访问控制。

## 构建

构建脚本使用 Roslyn C# 编译器（Visual Studio 2022 Build Tools 或 Visual Studio 2022 自带）。在项目根目录执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

构建产物：

```text
dist/
  RdpScreenWall.exe
  RdpScreenWall.exe.config
```

构建脚本同时运行核心测试（密码加密、JSON 持久化、批量解析、重复检查等）：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# 或者
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SkipTests
```

## 项目结构

```text
src/
  Program.cs              启动入口、演示模式
  AppInfo.cs              版本号信息
  Models.cs               主机配置 / 应用设置模型
  Storage.cs              JSON 持久化、DPAPI 密码加密、日志
  CsvImport.cs            批量导入解析与校验
  RdpClientHost.cs        RDP ActiveX 宿主与会话状态
  Controls.cs             暗色主题控件（按钮、输入框、步进器等）
  MenuAndList.cs          右键菜单、主机列表
  Theme.cs                配色、图标绘制、Win32 外观适配
  Views/
    MainForm.cs           主界面、放大查看
    RdpTile.cs            单个屏幕墙窗口
    ShellControls.cs      工具栏、状态栏、空状态、放大标题栏
  Dialogs/
    ConnectionDialog.cs   单个添加 / 编辑（内嵌显示设置、快速填入）
    ConnectionErrorDialog.cs  连接失败详情
    ConfigFolderDialog.cs 配置目录详情（资源管理器不可用时）
    BulkImportDialog.cs   批量导入
    ConfirmDialog.cs      确认与提示
    DialogBase.cs         对话框基类
tests/
  CoreTests.cs            核心功能测试
samples/
  hosts.example.csv       批量导入示例
VERSION                   当前版本号
CHANGELOG.md              更新日志
DESCRIPTION.md            软件描述
build.ps1                 构建脚本
```

## 安全与注意事项

- 密码使用 **Windows DPAPI（CurrentUser）** 加密。配置文件复制到另一台电脑或另一个 Windows 用户后，原密码无法解密，需要重新输入。
- 配置目录不可写时程序会自动回退到 `RdpScreenWallData`；仍建议将程序放在普通用户可写目录，避免把配置保存在只读位置。
- 默认会自动接受远程桌面服务端证书警告（可在齿轮菜单关闭），适合受控局域网 / 虚拟化环境；对公网主机建议关闭该选项并配置受信任证书。
- 同时连接多台远程桌面会消耗较多 CPU、内存和带宽。首次使用建议从 4-8 台开始，确认目标主机允许并发会话。
- 屏幕墙窗口内的键盘和鼠标会发送给远程主机，请避免在远程桌面内误触本机快捷键。
- 本工具仅用于已授权的远程桌面访问。

## 演示模式

想快速查看界面，可以运行：

```powershell
.\dist\RdpScreenWall.exe --demo
```

（发布包中直接运行 `.\RdpScreenWall.exe --demo`。）

演示模式会使用临时数据目录和 12 台示例主机，不连接真实服务器。使用 `--data-dir <目录>` 可以指定配置文件目录，便于测试或制作便携版。
