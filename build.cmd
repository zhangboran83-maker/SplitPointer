@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "csc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "opts=/nologo /codepage:65001 /warnaserror+ /platform:x64 /optimize+ /debug-"
if not exist bin mkdir bin
"%csc%" %opts% /target:winexe /out:bin\Receiver.exe Receiver.cs || exit /b 1
"%csc%" %opts% /target:winexe /out:bin\SplitPointer.exe Native.cs SplitPointer.cs || exit /b 1
"%csc%" %opts% /target:exe /out:bin\Tests.exe Native.cs Tests.cs || exit /b 1
bin\Tests.exe || exit /b 1
popd
echo Ready: bin\SplitPointer.exe
