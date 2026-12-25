# 把 SplitPointer 接入本机助手

在同一个 Windows 11 x64 桌面中，你用紫色 A，助手用蓝圈 B。助手通过自己的视觉工具观察屏幕，通过本机命令操作 B。程序本身不采集截图、不处理聊天内容、不监听网络端口，也没有开机自启。助手自身如何处理画面取决于所用平台。

**启动会话后会拦截整个交互桌面的鼠标输入。按 Esc 紧急停止。** 会话最长 180 秒，手动版的 30 秒联测和自由模式仍可单独使用。启动助手模式前请关闭这些测试窗口。一次只允许一个对话控制 B。

## 安装

在解压后的项目目录打开 PowerShell，检查源码后运行以下命令。无需安装驱动或使用管理员账户。构建会执行离线检查，不会自动开启双鼠标。

```powershell
.\desktop-build.cmd
if ($LASTEXITCODE -eq 0) { .\install-agent.ps1 }
```

默认安装到当前用户目录。只装一端可指定 `-CodexOnly` 或 `-WorkBuddyOnly`。安装脚本不会修改助手的全局指令、授权设置或 PowerShell 执行策略。如果本机策略禁止脚本运行，请使用获准的 PowerShell 环境。

| 位置 | 内容 |
| --- | --- |
| `~\.splitpointer` | 两端共用的 spctl.exe、Desktop.exe 和安装清单 |
| `~\.agents\skills\splitpointer` | [Codex 用户技能](https://developers.openai.com/codex/skills/) |
| `~\.workbuddy\skills\splitpointer` | [WorkBuddy 自定义技能](https://www.codebuddy.cn/docs/workbuddy/From-Beginner-to-Expert-Guide/Practice-Cases/Practice-Eight) |

技能由助手按对话内容选择。若当前界面尚未刷新，重新打开对话或重启客户端，在技能列表查找 `splitpointer`。Codex 可直接指定 `$splitpointer`。WorkBuddy 已提供同一份技能，客户端能否发现和执行要在本机确认。仅适用于有视觉工具和本机交互桌面执行权限的会话。

## 试用

先在副屏打开一个普通网页，在同一对话中告诉助手“用副屏 Chrome，向下滚动一格，核对第一行内容就停”。准备好后说 **“现在开始操作”**。这两句话也可以合并。新对话需要提供任务目标。结束时右下角提示条与两个标记应消失。

助手应逐步核对画面。点击可能改变前台焦点，键盘仍然共享。用户按住按键、拖动、应用弹出菜单或窗口被挡住时，B 可能暂停。请勿在重要表单、支付、发送、删除或敏感信息场景做首次试验。不要同时使用其他模拟输入工具。

## 公共命令接口

设置 `$ctl = "$HOME\.splitpointer\spctl.exe"`，通过 `& $ctl status` 检查状态。所有命令输出一行 JSON。参数使用十进制。会话号只在本次对话使用，避免粘贴到聊天记录、截图或公开日志中。

| 命令参数 | 行为 |
| --- | --- |
| `status` | 全局 idle 或 busy。不会返回别人的会话号 |
| `windows chrome` | 按进程名查询可见窗口，无需扩展名 |
| `window HWND` / `at X Y` | 返回根窗口句柄、进程号、窗口和客户区边界，不返回窗口标题 |
| `start` | 立即启动分流并显示提示条，返回 session、进程号和时限 |
| `status SESSION` | 核实本次会话和剩余毫秒数 |
| `move SESSION HWND PID X Y` | 移到指定窗口的屏幕物理像素位置。副屏坐标可为负 |
| `click` / `double` / `right` / `up` / `down` | 参数同 move。左击、双击、右击、上滚或下滚一格 |
| `stop SESSION` | 请求停止并等待程序释放鼠标。Esc 也能停止 |

操作前和移动后检查实际落点及进程。窗口截图与网页视口的坐标原点可能不同。请先确认缩放和边界，不能直接套用网页 CSS 坐标。出现 BusyA 或 TargetChanged 时重新观察。Uncertain 表示结果不确定，应该停止并检查界面，不能重复点击碰运气。delivered 仅代表输入通过本程序的分流检查。弹出菜单、后台窗口和自绘控件还需逐个验证。

命令通过当前 Windows 会话的命名内存映射与同步对象传递。会话号防止合作助手串用，不能防御同账户下的恶意程序。本机程序也可直接调用 start，语言口令由助手判断。只向可信助手提供桌面执行权限。

## 复测和卸载

安装完成后，在有副屏且空闲的桌面上可以手动运行以下可选测试。它会短暂开启真实双鼠标，只向自测框移动、点击和滚动，并验证错进程、重复启动和过期指令被拒绝。按 Esc 可中断。

```powershell
.\bin\AgentSmoke.exe --test-own-window "$HOME\.splitpointer\spctl.exe"
```

关闭当前会话后执行 `.\install-agent.ps1 -Uninstall`。指定单端卸载时，只要另一端还在使用，共用程序就会保留。安装清单记录文件校验值，遇到用户自行修改的文件会停止，避免覆盖。
