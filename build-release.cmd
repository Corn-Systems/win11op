@echo off
setlocal EnableExtensions
rem -------------------------------------------------------------------------
rem build-release.cmd - builds the Win11 Optimizer release files into buildwinop\release\:
rem   release\Win11Optimizer-Portable.exe
rem   release\Win11Optimizer-Setup.exe
rem   release\SHA256SUMS.txt
rem Needs the .NET 10 SDK and Inno Setup 7. Double-click it, or run it from any folder.
rem
rem Every Corn Systems C# app has this same script, based on win11op's. Only the names and folders
rem (and the versioned installer name) differ, so copy any other change to every repo.
rem
rem Code signing (optional, see docs\SIGNING.md). Set ONE of these before running:
rem   SIGN_CERT_SHA1       thumbprint of a code-signing certificate in your certificate store
rem                        (also works for a hardware token / cloud HSM that exposes one)
rem   SIGN_PFX             path to a .pfx file, with SIGN_PFX_PASSWORD
rem Optional: SIGN_TIMESTAMP (default http://timestamp.digicert.com)
rem With neither set, everything is built unsigned, the same as before.
rem -------------------------------------------------------------------------

cd /d "%~dp0buildwinop" || goto :fail

if not defined SIGN_TIMESTAMP set "SIGN_TIMESTAMP=http://timestamp.digicert.com"
set "SIGNING="
if defined SIGN_CERT_SHA1 set "SIGNING=1"
if defined SIGN_PFX set "SIGNING=1"

if defined SIGNING call :findSigntool || goto :fail

echo.
echo [1/4] Publishing the portable single-file exe...
if exist publish rmdir /s /q publish
dotnet publish Win11Optimizer.csproj -c Release -o publish || goto :fail

if defined SIGNING (
    echo.
    echo [2/4] Signing Win11Optimizer.exe...
    call :sign "publish\Win11Optimizer.exe" || goto :fail
) else (
    echo.
    echo [2/4] Skipping code signing - no certificate configured ^(see docs\SIGNING.md^).
)

set "ISCC="
if exist "%LOCALAPPDATA%\Programs\Inno Setup 7\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 7\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 7\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 7\ISCC.exe"
if not defined ISCC (
    echo.
    echo Inno Setup 7 not found - get it from https://jrsoftware.org/isinfo.php
    goto :fail
)

echo.
echo [3/4] Compiling the installer...
if exist installer_output rmdir /s /q installer_output
if defined SIGNING (
    rem Inno signs Setup.exe and the uninstaller it embeds; $q is Inno's quote, $f the file to sign
    "%ISCC%" /Q /DSIGN "/Ssigntool=$q%SIGNTOOL%$q %ISS_SIGN_ARGS% $f" Win11Optimizer.iss || goto :fail
) else (
    "%ISCC%" /Q Win11Optimizer.iss || goto :fail
)

echo.
echo [4/4] Collecting release files and checksums...
if exist release rmdir /s /q release
mkdir release || goto :fail
copy /y "publish\Win11Optimizer.exe" "release\Win11Optimizer-Portable.exe" >nul || goto :fail
copy /y "installer_output\Win11Optimizer-Setup.exe" "release\Win11Optimizer-Setup.exe" >nul || goto :fail
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "Get-ChildItem release -Filter *.exe | Sort-Object Name | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower(), $_.Name } | Set-Content -Encoding ascii release\SHA256SUMS.txt" || goto :fail

if defined SIGNING (
    "%SIGNTOOL%" verify /pa /q "release\Win11Optimizer-Portable.exe" || goto :fail
    "%SIGNTOOL%" verify /pa /q "release\Win11Optimizer-Setup.exe" || goto :fail
    echo Signatures verified.
)

echo.
echo Done:
echo   %CD%\release\Win11Optimizer-Portable.exe
echo   %CD%\release\Win11Optimizer-Setup.exe
echo   %CD%\release\SHA256SUMS.txt
start "" explorer.exe "%CD%\release"
echo.
pause
exit /b 0

rem ── helpers ────────────────────────────────────────────────────────────────

:findSigntool
rem signtool ships with the Windows SDK; take the newest x64 copy, or one already on PATH
set "SIGNTOOL="
for /f "delims=" %%i in ('where signtool.exe 2^>nul') do if not defined SIGNTOOL set "SIGNTOOL=%%i"
if not defined SIGNTOOL for /f "delims=" %%i in ('dir /b /s /o:n "%ProgramFiles(x86)%\Windows Kits\10\bin\*signtool.exe" 2^>nul ^| findstr /i "\\x64\\"') do set "SIGNTOOL=%%i"
if not defined SIGNTOOL (
    echo.
    echo A signing certificate is configured but signtool.exe wasn't found.
    echo Install the Windows SDK ^(Signing Tools^) or add signtool.exe to PATH.
    exit /b 1
)
rem The same arguments twice: once for cmd ("), once for Inno's /S ($q)
if defined SIGN_CERT_SHA1 (
    set "SIGN_ARGS=sign /fd sha256 /tr "%SIGN_TIMESTAMP%" /td sha256 /sha1 %SIGN_CERT_SHA1%"
    set "ISS_SIGN_ARGS=sign /fd sha256 /tr $q%SIGN_TIMESTAMP%$q /td sha256 /sha1 %SIGN_CERT_SHA1%"
) else (
    set "SIGN_ARGS=sign /fd sha256 /tr "%SIGN_TIMESTAMP%" /td sha256 /f "%SIGN_PFX%" /p "%SIGN_PFX_PASSWORD%""
    set "ISS_SIGN_ARGS=sign /fd sha256 /tr $q%SIGN_TIMESTAMP%$q /td sha256 /f $q%SIGN_PFX%$q /p $q%SIGN_PFX_PASSWORD%$q"
)
echo Signing with: %SIGNTOOL%
exit /b 0

:sign
"%SIGNTOOL%" %SIGN_ARGS% %1 || exit /b 1
exit /b 0

:fail
echo.
echo Build failed - see the messages above.
pause
exit /b 1
