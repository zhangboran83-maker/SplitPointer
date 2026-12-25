@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "csc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "opts=/nologo /codepage:65001 /warnaserror+ /platform:x64 /optimize+ /debug-"
if not exist bin mkdir bin
"%csc%" %opts% /lib:"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /target:winexe /out:bin\Desktop.exe Page.cs Native.cs Desktop.cs Desk.cs DesktopMath.cs Marker.cs SignalGate.cs WindowMath.cs TitleMove.cs TitlePair.cs InputPump.cs Buttons.cs DesktopAgent.cs AgentLink.cs AgentTarget.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\spctl.exe AgentCli.cs AgentLink.cs AgentTarget.cs Desk.cs Native.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\AgentTargetTests.exe AgentTargetTests.cs AgentTarget.cs Desk.cs Native.cs || exit /b 1
bin\AgentTargetTests.exe || exit /b 1
"%csc%" %opts% /target:exe /out:bin\AgentLinkTests.exe AgentLinkTests.cs AgentLink.cs || exit /b 1
bin\AgentLinkTests.exe || exit /b 1
rem Build only. Never run the interactive smoke test automatically.
"%csc%" %opts% /target:exe /r:System.Web.Extensions.dll /out:bin\AgentSmoke.exe AgentSmoke.cs Native.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\B.exe Native.cs Desk.cs B.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\DesktopTests.exe DesktopMath.cs DesktopTests.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\SignalGateTests.exe SignalGate.cs SignalGateTests.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\WindowMathTests.exe WindowMath.cs WindowMathTests.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\TitlePairTests.exe TitlePair.cs TitlePairTests.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\ButtonTests.exe Buttons.cs ButtonTests.cs || exit /b 1
bin\ButtonTests.exe || exit /b 1
bin\TitlePairTests.exe || exit /b 1
bin\DesktopTests.exe || exit /b 1
bin\SignalGateTests.exe || exit /b 1
bin\WindowMathTests.exe || exit /b 1
popd
