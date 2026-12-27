@echo off
echo Building AsanakSmsPanel (Release)...
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" "%~dp0AsanakSmsPanel.sln" /p:Configuration=Release /m
if %ERRORLEVEL% NEQ 0 (
    echo Build failed!
    pause
    exit /b 1
)
echo Build succeeded: "%~dp0AsanakSmsPanel\bin\Release\AsanakSmsPanel.exe"
pause
