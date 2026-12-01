@echo off
setlocal
rem -------------------------------------------------------------------------
rem build-release.cmd - builds both Win11 Optimizer release files:
rem   portable:   buildwinop\publish\Win11Optimizer.exe
rem   installer:  buildwinop\installer_output\Win11Optimizer-Setup.exe
rem Needs the .NET 10 SDK and Inno Setup 6. Double-click it, or run it from any folder.
rem -------------------------------------------------------------------------

cd /d "%~dp0buildwinop" || goto :fail

echo.
echo [1/2] Publishing the portable single-file exe...
if exist publish rmdir /s /q publish
dotnet publish Win11Optimizer.csproj -c Release -o publish || goto :fail

set "ISCC="
if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not defined ISCC (
    echo.
    echo Inno Setup 6 not found - get it from https://jrsoftware.org/isinfo.php
    goto :fail
)

echo.
echo [2/2] Compiling the installer...
"%ISCC%" /Q Win11Optimizer.iss || goto :fail

echo.
echo Done:
echo   Portable:  %CD%\publish\Win11Optimizer.exe
echo   Installer: %CD%\installer_output\Win11Optimizer-Setup.exe
start "" explorer.exe "%CD%\installer_output"
echo.
pause
exit /b 0

:fail
echo.
echo Build failed - see the messages above.
pause
exit /b 1
