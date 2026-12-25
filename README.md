# SplitPointer

**在同一个 Windows 桌面上，把物理鼠标交给虚拟光标 A，把系统光标 B 留给自动化程序。**

SplitPointer 是一个可以复现的双鼠标实验。两边在不同进程中接收点击，共用一个 Windows 会话。无需虚拟机、内核驱动、管理员权限或联网。界面为中文。

> **实验范围**　A 仅控制自带的绿色靶区，B 仅操作自带的两个 Windows 按钮。B 使用固定的本地自动路线。当前版本没有外部 AI 控制接口，也没有为任意应用、键盘、拖拽或滚轮提供隔离。请勿将测试通过解读为所有 Windows 软件都能独立操作。

## 运行

1. 在 Windows 11 x64 下载源代码压缩包并全部解压到可写目录。保留所有文件在原来的位置。
2. 双击 **run.cmd**。脚本使用系统自带的 .NET Framework 4.x 编译器构建，运行隐藏窗口测试，通过后打开实验。也可以单独执行 **build.cmd**，再运行 **bin\SplitPointer.exe**。请将 Receiver.exe 与主程序放在一起。
3. 如果有两块屏幕，请看非主屏。先结束其他拖动、点击或输入任务，确认两个区域都可见，再点 **开始测试**。
4. 在 20 秒内移动物理鼠标，用左侧紫色箭头交替点击绿色圆点。右侧系统光标会在两个按钮之间移动并点击。请在 B 移动时也移动 A，在 B 第一次和最后一次点击之间至少命中一次。
5. **Esc、鼠标右键或切换窗口可提前停止。** 屏幕显示本轮结果，汇总保存在本机 bin/result.txt。不要把个人桌面截图或原始日志发到公开 issue。

**注意**　启动实验后，会临时拦截当前桌面的鼠标输入，包括其他物理鼠标的输入。右键用于退出，滚轮、中键等在实验中被抑制。请勿在需要持续控制鼠标时启动。若有异常，按 Esc，必要时用 Alt+F4 关闭窗口。程序没有自启动项或后台服务。独立计时器会尝试在超时后卸载钩子。若检测到真实光标已被移走，程序不会强行将其拉回。

## 原理

~~~text
物理鼠标 ──► 低级鼠标钩子 ──► A 的独立坐标 ──► Receiver.exe
                                                  绿圆 / WM_MOUSE*
本地控制程序 ──► 带来源标记的 SendInput ──► 系统光标 B ──► Windows 按钮
~~~

- A 用低级鼠标事件中的候选位置减去当前系统光标位置，累加到自己的客户区坐标。钩子拦截物理事件，通过 PostMessage 投递移动、按下和抬起。未使用物理设备 ID。触摸、触控板、远程会话、其他注入程序及特殊 DPI 布局可能影响效果。
- B 每次点击前检查前台窗口、系统位置和按钮句柄。低级钩子检查注入标记，按钮检查位置和事件顺序，最后核对 Click 回调。标记用于区分输入来源，不能用于安全认证。
- 结束时先解除拦截，再检查鼠标是否回到原位置。通过排在 A 的鼠标消息之后的停止消息，等待子进程处理完队列，再比对坐标、错误数、点击数和按目标几何位置计算的命中数。只记录每轮统计和结束原因，不保存轨迹、键盘内容或截图。

## 怎么判断结果

| 指标 | 意义 |
| --- | --- |
| A 发送 / 收到 | 一次完整左键按下、抬起算一次。点在绿圆外也必须收到 |
| A 命中 | 按下和抬起均处于当前绿圆内。未命中不等于丢失 |
| B 发送 / 按钮响应 | 对照带标记的事件、按钮按下与抬起和实际回调 |
| 同时移动 | B 处于移动阶段时，A 坐标实际发生变化的采样数 |

完整通过要求正常结束、解除钩子并回位，A 计数及最终坐标一致且无接收错误，B 至少完成五次完整点击，A 至少命中两次，出现 B 点击、A 命中、B 再次点击的顺序，并有重叠移动。静止、提前退出或命中次数不足时，证据不足以判定通过。

一次 Windows 11 x64 真人测试中，A 发出并收到 25 次点击，其中 22 次命中，B 的 18 次点击全部触发按钮，检测到 658 次重叠移动采样，结束时已核实回位。这是一次受控实验，不能证明长期运行、任意应用兼容或系统级多焦点。

## 开发与测试

- **Native.cs** 包含 Win32 调用和 A 的坐标、按键及统计逻辑。
- **Receiver.cs** 是独立接收进程，使用自绘靶区处理 Windows 鼠标消息，不申请系统焦点或鼠标捕获。
- **SplitPointer.cs** 负责实验窗口、输入拦截、B 的固定路线和退出保护。
- **Tests.cs** 在独立的隐藏窗口测试输入顺序、边界、计数、复位、错误检测和三轮共 768 次模拟点击。测试不安装钩子，不操作系统指针。可单独运行 bin\Tests.exe。

修改代码后先关闭旧窗口，再执行 build.cmd。使用普通用户权限。在提出兼容性问题时，请说明 Windows 版本、显示缩放、输入设备类型和失败阶段。下一步需要分别验证原生应用的鼠标捕获、命中测试和焦点依赖。

## English

SplitPointer is a two-process Windows mouse-routing experiment. A person moves a virtual pointer with a physical mouse. A scripted controller uses the native Windows pointer on two real buttons. Both processes run on one desktop. No second Windows installation, kernel driver, network service or AI account is required.

On Windows 11 x64, extract the source and run **run.cmd**. It builds locally with the .NET Framework compiler and runs the hidden IPC tests. Click the bottom-left start button to opt in to a 20-second desktop-wide mouse hook. Move the purple arrow and click the alternating green targets while the system cursor operates the right-hand buttons. **Esc or right-click stops the trial.** Other mouse input is suppressed during the trial. Keep other apps idle. The program limits both pointers to its own test surfaces. It does not provide general-purpose dual input, keyboard isolation or a live agent integration.

MIT license. See [LICENSE](LICENSE).
