@echo off
setlocal
cd /d "%~dp0" || exit /b 1
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo Missing .NET Framework C# compiler. 1>&2
    exit /b 1
)
if not exist build mkdir build
if not exist build exit /b 1
set "COMMON=/nologo /optimize+ /codepage:65001 /r:System.Drawing.dll"
set "CORE=src\Vision.cs src\Feedback.cs"
if exist src\Tracking.cs set "CORE=%CORE% src\Tracking.cs"

"%CSC%" %COMMON% /target:winexe /win32icon:assets\center.ico /r:System.Windows.Forms.dll /out:build\JumpCenter.exe %CORE% src\Desktop.cs src\Assistant.cs
if not "%errorlevel%"=="0" exit /b 1
"%CSC%" %COMMON% /out:build\Checks.exe %CORE% tests\Checks.cs
if not "%errorlevel%"=="0" exit /b 1
"%CSC%" %COMMON% /out:build\Probe.exe %CORE% tools\Probe.cs
if not "%errorlevel%"=="0" exit /b 1
"%CSC%" %COMMON% /out:build\MakeIcon.exe tools\MakeIcon.cs
if not "%errorlevel%"=="0" exit /b 1

build\Checks.exe
if not "%errorlevel%"=="0" exit /b 1
echo Built build\JumpCenter.exe and offline tools.
