# SplitPointer

**桌面实验版 0.6.0 · Windows 11 x64**　[下载 ZIP](https://github.com/zhangboran83-maker/SplitPointer/archive/refs/heads/main.zip) · [助手接入](ASSISTANT.md) · [详细说明](DESKTOP.md) · [English](#english)

你在主屏拖动窗口，程序在副屏滚动网页。两边共用一个 Windows 桌面。移动手里的鼠标，紫色箭头 **A** 跟着你走。蓝圈 **B** 标出程序控制的系统光标。

> **开始后会临时拦截整个桌面的鼠标输入。手动测试最长 30 秒，助手会话最长 180 秒。按 Esc 紧急停止。右键保留普通用途。** 第一次请选普通窗口试用，避免编辑、发送、删除或付款。

## 在对话里使用

按[安装指南](ASSISTANT.md)给 Codex 或 WorkBuddy 安装技能。先告诉助手要做什么，再说 **“现在开始操作”**。助手沿用原来的视觉工具看窗口，通过本机程序控制 B。每次只接入一个对话。需要本机可用的视觉工具和桌面执行权限。WorkBuddy 已提供技能文件，自然语言触发仍需在客户端验证。

## 试一次网页和拖窗联测

1. [下载源码 ZIP](https://github.com/zhangboran83-maker/SplitPointer/archive/refs/heads/main.zip)，全部解压，打开里面的 **SplitPointer-main** 文件夹。
2. 在副屏 Chrome 打开[本项目首页](https://github.com/zhangboran83-maker/SplitPointer)，滚到顶部，保持该标签页可见。主屏打开一个普通窗口，例如记事本。
3. 双击 **desktop-run.cmd**。脚本会在本机编译并自测。控制台打开后，点蓝色的 **开始网页任务和拖窗测试**，再点一下主屏窗口的内容区并松手。
4. 看到 A 和 B 后，用 A 按住主屏窗口顶部中间的空白处，缓慢拖动 3 秒再松手。观察 B 是否在副屏找到下方表格、核对四行并滚回页首。
5. 试着用 A 双击标题栏空白处切换最大化和还原。双击仍是实验功能，采用自绘标题栏的应用需要分别验证。

## 怎么判断结果

下表是 B 在本页寻找的目标。四项指标对应随项目保留的绿圆实验。

| 指标 | 看什么 |
| --- | --- |
| A 发送 / 收到 | 一次按下和抬起算一次。点在圆外也应收到 |
| A 命中 | 按下和抬起均落在当前绿圆内才计入 |
| B 发送 / 按钮响应 | 对照程序发出的点击与按钮实际触发的次数 |
| 同时移动 | B 移动期间，A 的坐标也发生变化的采样次数 |

**桌面联测请看控制台和本机的 `bin/desktop-result.txt`。** 可以分三步核对结果。

- **窗口是否跟手**　看“拖窗”的成功次数和尝试次数。若显示 0/0，本轮没有识别到拖窗。
- **网页是否完成任务**　比较 B 的滚动次数与已确认的页面位移次数，再看表格是否为 4/4、是否回顶。
- **两边是否有重叠**　`scrollWhileDragging` 大于 0 表示拖窗期间 B 发出了滚动指令。结合实际页面变化判断是否生效。普通点击只统计消息投递，仍需观察应用响应。

## 还有两种试法

**仅自由模式**　使用同一个桌面版控制台。B 会等待本机程序通过 `B.exe` 发出命令，可以指定其他窗口。此模式不会自动查表。用法和限制见[桌面版说明](DESKTOP.md)。

**旧版绿圆实验**　关闭桌面版后，双击 **run.cmd**，再点“开始测试”。在 20 秒内用 A 点击左侧绿圆，B 会交替点击右侧两个 Windows 按钮。结束后查看 `bin/result.txt`。这项实验可以离线运行。

## 适用范围

查看[鼠标动作与自测清单](GESTURES.md)，分别验证标题栏双击、内容区选词、拖动和滚轮。

- 不需要第二套 Windows、管理员权限或驱动。构建使用 Windows 自带的 .NET Framework 编译器。需要重新编译时，先关闭正在运行的实验窗口。
- 桌面联测需要 Chrome 能访问 GitHub，且 Windows 已允许悬停滚动非活动窗口。程序不会替你修改系统设置。请让副屏网页保持可见，避免 A 的窗口挡住 B。
- A 和 B 按输入来源分流。程序不能按设备区分两只物理鼠标，键盘和前台焦点仍由系统共享。应用可能忽略后台鼠标消息。触屏、远程桌面和高权限窗口的兼容性有待验证。
- 反馈问题时请说明 Windows 版本、显示缩放、输入设备和未生效的操作。请勿公开私人桌面截图或原始日志。

## English

**SplitPointer 0.6.0** is an experimental two-pointer tool for a single Windows desktop. Your physical mouse drives the purple pointer A. A local program drives the native cursor B, marked by a blue ring. The interface is in Chinese. Optional [assistant sessions](ASSISTANT.md) last up to 180 seconds and require local desktop access.

1. On Windows 11 x64, [download the source ZIP](https://github.com/zhangboran83-maker/SplitPointer/archive/refs/heads/main.zip) and extract it. Open [this repository](https://github.com/zhangboran83-maker/SplitPointer) at the top of the page in Chrome on the second display. Keep the tab visible.
2. Run **desktop-run.cmd** to build and test locally. Click the blue button, then click inside an ordinary window on the main display.
3. Drag the window by an empty part of its title bar as B scrolls to the table and back. Double-clicking the title bar to maximize or restore is experimental.

**The trial intercepts desktop mouse input for up to 30 seconds. Press Esc to stop. Right-click is routed to the application.** Keyboard focus is shared. Application behavior varies. Free mode waits for local commands. For the original 20-second offline target test, close the desktop version and run **run.cmd**.

[MIT license](LICENSE)
