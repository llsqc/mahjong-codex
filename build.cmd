@echo off
setlocal
where.exe pwsh.exe >nul 2>&1
if errorlevel 1 (
    echo PowerShell 7.2+ x64 required. See migration\package\Build.md 1>&2
    exit /b 1
)
pwsh.exe -NoLogo -NoProfile -NonInteractive -File "%~dp0migration\package\Bootstrap.ps1"
exit /b %errorlevel%
