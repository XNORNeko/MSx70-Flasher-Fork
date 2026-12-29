@echo off
rem Builds with the MSBuild that is part of Windows. Nothing to install.
cd /d "%~dp0"
for %%f in (*.sln) do %WINDIR%\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe "%%f" /p:Configuration=Release /v:m /nologo
if not "%1"=="nopause" pause
