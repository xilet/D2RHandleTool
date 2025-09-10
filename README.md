## D2RHandleTool 使用说明与实现原理

### 项目概述

D2RHandleTool 是一个面向《暗黑破坏神 II: 重制版》的多实例辅助工具，目标：
- 自动清理与战网/游戏相关的残留进程，避免“已在运行”阻塞。
- 一键从指定游戏目录启动官方启动器（每个目录对应一个“账号/会话”）。
- 在启动后的窗口创建阶段内，自动尝试关闭多开检测相关的句柄（基于 Sysinternals Handle 工具族）。
- 为每个目录/账号设置自定义窗口标题，便于区分多个实例。
- 基于浏览器配置（本项目实现为 Firefox Profile）辅助账号切换，降低频繁短信验证码的干扰（短期有效）。


### 运行原理（高层）

- **进程与句柄处理（多开检测关闭）**
  - 借助微软 Sysinternals 的 `handle.exe/handle64.exe/handle64a.exe` 枚举并关闭特定进程的句柄，来规避多开检测。
  - 工具会在你点击“启动”之后的 3 分钟窗口内监视刚创建的游戏进程，一旦检测到进程已就绪，立即尝试关闭检测相关句柄。

- **浏览器账号会话辅助（短期免验证码思路）**
  - 思路来自社区：通过切换浏览器“用户配置/账号”以复用最近一次的网页登录态，从而在短期有效期内减少短信验证码触发。
  - 本项目中，为了自动化与可控性，采用了 **Firefox Profile** 方案：
    - 根据每个游戏目录的“自定义标题”创建/发现对应的 Firefox Profile。
    - 将该 Profile 标记为默认，必要时写入 `profiles.ini / installs.ini`。
    - 可选地写入 `user.js` 与 `userChrome.css`，在 Firefox 顶部显示 Profile 名称，便于识别当前会话。
  - 注意：这只是在“成功完成常规多开登录”的基础上，帮助你在短期内减少验证码提示；登录有效期过后仍可能需要验证码。


### 本项目的实现方式（代码要点）

- `MainForm`
  - 维护一个 `DataGridView` 展示配置中的目录列表与当前运行状态。
  - 操作按钮：刷新、启动、结束、关闭检测、结束全部、结束 Firefox、打开配置。
  - 启动流程：
    1) 结束已存在的 `Battle.net Launcher`/`Battle.net`/`Diablo II Resurrected Launcher`。
    2) 启动当前行目录下的官方启动器。
    3) 后台等待游戏进程出现后，尝试关闭检测句柄，并将窗口标题改为“自定义标题”。

- `ConfigForm`
  - 可视化编辑：
    - “目录”：游戏目录根路径（建议为不同账号复制多份的 D2R 目录）。
    - “自定义标题”：将作为窗口标题，也作为 Firefox Profile 的显示名。
    - `handle64.exe` 路径：指向 Sysinternals Handle 工具（64 位）。
  - 保存后写入 `config.json`（位于程序目录）。
  - 保存逻辑会：
    - 针对每条目录记录，创建/发现对应 Firefox Profile（名称 = 自定义标题或目录名）。
    - 尝试写入 `user.js`（启用 `userChrome.css`）和 `userChrome.css`（顶部提示条显示 Profile 名）。

- `BrowserHelper`
  - 查找 Firefox 可执行文件，创建/设置 Profile 为默认；必要时启动一次无界面实例以写入配置。
  - 更新 `profiles.ini` 与 `installs.ini` 的 `Default` 与 `Locked` 字段，确保默认 Profile 生效。

- `HandleHelper`
  - 调用配置中的 `handle64.exe`，匹配并关闭与多开检测相关的句柄。


### 环境与依赖

- 运行时：.NET 6 桌面（`net6.0-windows`）。
- 必需工具：
  - 微软 Sysinternals Handle 工具族（从官方渠道下载其中任意一个，推荐 `handle64.exe`）。
  - Firefox（本项目默认使用 Firefox Profile 路线；若你偏好 Edge 多用户，也可手动使用，该部分逻辑可独立于本工具）。


### 使用步骤（建议）

1) 复制多份游戏目录（打算几开就复制几份），并改成不同的名字，例如：
   - `C:\Games\CN\D2R-A`
   - `C:\Games\CN\D2R-B`

2) 准备 Sysinternals Handle：
   - 从官方页面下载 `handle.exe / handle64.exe / handle64a.exe` 之一：
     `https://learn.microsoft.com/en-us/sysinternals/downloads/handle`

3) 打开 `D2RHandleTool.exe`（主程序未设置图标属正常）。

4) 打开“配置编辑”：
   - “目录”填写游戏目录路径。
   - “自定义标题”填写你希望显示在窗口标题栏的名字（也将作为 Firefox Profile 名）。
   - “handle64.exe 路径”选择你下载的 Sysinternals Handle 可执行文件路径。
   - 保存。注意:在保存环节调用了firefox自带的命令创建 firefox Profile,所以必须要先安装好firefox浏览器.

5) 在主界面点击“启动”：
   - 工具会结束已打开的 `Battle.net Launcher`、`Battle.net`、`Diablo II Resurrected Launcher`。
   - 自动从该行目录启动官方启动器，稍候战网弹出后手动完成登录并启动游戏。由于处理不完善可能还残留隐藏界面的firefox导致无法打开页面,那么需要点击主界面的 `结束Firefox`结束浏览器进程,再重试一次.
   - 若 3 分钟内启动了游戏，工具会自动尝试关闭多开检测。
   - 当窗口标题修改成功（显示为“自定义标题”）即表示该实例处理完成。
   - 然后可继续启动下一个目录的实例。

6) 关于验证码与浏览器账号切换（思路）：
   - 参考社区经验，使用浏览器的“多用户/多账户”可在短期内减少验证码触发。
   - 本工具实现了 Firefox Profile 路线；若你更习惯 Edge 的“用户配置”，可结合社区步骤手动使用。


### 文件与配置位置

- `D2RHandleTool/config.json`：程序同目录，保存你的目录列表、自定义标题与 `handle64.exe` 路径等。
- Firefox Profile 的 `profiles.ini / installs.ini`：位于 `%APPDATA%\Mozilla\Firefox`。


### 常见问题（节选）
- 依赖的 `handle64.exe` 不在？
  - 请在“配置编辑”中指向有效路径；否则“关闭检测”不会执行。

- 验证码仍然会出现？
  - 该方法只降低频率，登录有效期过后仍可能要求验证码。


### 风险与免责声明

- 本工具通过自动化脚本与系统工具（Handle）在本地终止/关闭部分进程与句柄，存在一定风险，使用者须自行评估。
- 本工具不修改游戏文件，不提供破解或绕过官方认证的功能；仅辅助你管理本地实例与浏览器会话。
- 所有商标与产品名归其各自所有者。


### 参考与致谢

- 微软 Sysinternals Handle（官方）
  - `https://learn.microsoft.com/en-us/sysinternals/downloads/handle`

- 社区思路与操作流程（凯恩之角论坛）：
  - “基于浏览器帐户切换的国服多开免验证码方法”（作者 SpoonCuber）https://bbs.d.163.com/forum.php?mod=viewthread&tid=175145943
  - 其他常规多开与步骤帖（“米空道人”、“云邪”等）
  - 注：本项目以 Firefox Profile 自动化作为工程实现，论坛帖主要以 Edge 多用户为例，二者理念一致、实现不同。


### 构建与运行

- 环境：Visual Studio 2022+ / .NET 6 SDK
- 工程：打开解决方案，直接编译 `D2RHandleTool`；运行生成的 `D2RHandleTool.exe`。


### 截图预览

> 以下为应用的关键界面与步骤示意（存放于 `Images/` 目录）：

![截图1](Images/1.png)
![截图2](Images/2.png)
![截图3](Images/3.png)
![截图4](Images/4.png)
![截图5](Images/5.png)
![截图6](Images/6.png)
![截图7](Images/7.png)
![截图8](Images/8.png)


