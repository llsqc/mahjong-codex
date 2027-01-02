@echo off
setlocal
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%~dp0migration\package\Prepare.ps1"
if errorlevel 1 echo Build failed. Check the first error and migration\package\Build.md 1>&2
exit /b %errorlevel%
