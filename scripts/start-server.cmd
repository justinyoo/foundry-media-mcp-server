@echo off
rem Starts the MCP server of the plugin on Windows. See start-server for the reasons behind the order.
setlocal

set "version=1.0.0-preview.20261230-01"

cd /d "%USERPROFILE%" || cd /d "%SystemDrive%\"

set "installed="
set "other="
for %%I in (foundry-media.exe foundry-media.cmd) do call :check "%%~$PATH:I"
for %%I in (exe cmd) do call :check "%USERPROFILE%\.dotnet\tools\foundry-media.%%I"
call :check "%USERPROFILE%\.foundry-media\bin\foundry-media.exe"
if defined installed goto start_installed

where /q dnx && goto start_dnx
where /q npx && goto start_npx
if defined other goto start_other

echo foundry-media: Install the .NET SDK 10+ or Node.js 22+, and then restart the MCP client. 1>&2
exit /b 1

:start_installed
call "%installed%"
exit /b %errorlevel%

:start_dnx
call dnx "foundry-media@%version%" --yes --verbosity quiet
exit /b %errorlevel%

:start_npx
call npx -y "foundry-media@%version%"
exit /b %errorlevel%

:start_other
echo foundry-media: Starting %other%, which is not version %version% of the plugin. Update it, or install the .NET SDK 10+ or Node.js 22+. 1>&2
call "%other%"
exit /b %errorlevel%

:check
if "%~1"=="" exit /b
if not exist "%~1" exit /b
if defined installed exit /b
set "found="
for /f "usebackq delims=" %%V in (`call "%~1" --version ^<nul 2^>nul`) do set "found=%%V"
if "%found%"=="%version%" (set "installed=%~1") else if not defined other set "other=%~1"
exit /b
