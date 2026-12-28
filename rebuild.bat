@echo off
setlocal EnableExtensions

for %%I in ("%~dp0.") do set "ROOT=%%~fI"
cd /d "%ROOT%"

echo.
echo ========================================
echo          FmsToBlend One-Click Rebuild
echo ========================================
echo.

where dotnet >nul 2>nul
if errorlevel 1 (
    echo [ERROR] dotnet was not found.
    echo Please install the .NET 10 SDK.
    echo.
    pause
    exit /b 1
)

if not exist "%ROOT%\FmsToBlend.slnx" (
    echo [ERROR] FmsToBlend.slnx was not found.
    echo.
    pause
    exit /b 1
)

echo [1/5] Stopping Fms to 3D...
taskkill /f /im "Fms to 3D.exe" >nul 2>nul
:WAIT_FOR_EXIT
tasklist /fi "imagename eq Fms to 3D.exe" 2>nul | find /i "Fms to 3D.exe" >nul
if not errorlevel 1 (
    ping -n 2 127.0.0.1 >nul 2>nul
    goto WAIT_FOR_EXIT
)
echo        Stopped.
echo.

echo [2/5] Cleaning bin, obj, publish...
dotnet build-server shutdown >nul 2>nul
call :RemoveBuildDir "%ROOT%\bin" bin
if errorlevel 1 goto CLEAN_FAIL
call :RemoveBuildDir "%ROOT%\obj" obj
if errorlevel 1 goto CLEAN_FAIL
call :RemoveBuildDir "%ROOT%\publish" publish
if errorlevel 1 goto CLEAN_FAIL
for %%D in ("%ROOT%\App\*\bin" "%ROOT%\App\*\obj") do (
    if exist "%%~D" rmdir /s /q "%%~D" 2>nul
)
echo.

echo [3/5] Cleaning stale self-extract cache...
set "CACHE_LEFT="
for %%C in ("%LOCALAPPDATA%\Temp\.net\Fms to 3D" "%TEMP%\.net\Fms to 3D") do (
    if exist "%%~C" (
        rmdir /s /q "%%~C" 2>nul
        if exist "%%~C" set "CACHE_LEFT=1"
    )
)
if defined CACHE_LEFT (
    echo        [WARN] Some cache files are still in use.
) else (
    echo        Cleaned.
)
echo.

echo [4/5] Publishing Fms to 3D...
echo.
dotnet publish "%ROOT%\App\FmsToBlend.App\FmsToBlend.App.csproj" ^
    -c Release ^
    -r win-x64 ^
    --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:DebugType=none ^
    -p:DebugSymbols=false ^
    -o "%ROOT%\publish"

if errorlevel 1 (
    echo.
    echo [ERROR] Publish failed.
    echo.
    pause
    exit /b 1
)

if not exist "%ROOT%\publish\Fms to 3D.exe" (
    echo [ERROR] Fms to 3D.exe was not found after publishing.
    echo.
    pause
    exit /b 1
)
echo.

echo [5/5] Cleaning bin and obj...
dotnet build-server shutdown >nul 2>nul
call :RemoveBuildDir "%ROOT%\bin" bin
if errorlevel 1 goto CLEAN_FAIL
call :RemoveBuildDir "%ROOT%\obj" obj
if errorlevel 1 goto CLEAN_FAIL

for %%F in ("%ROOT%\publish\*.pdb") do (
    if exist "%%~F" del /f /q "%%~F" >nul 2>nul
)

echo.
echo ========================================
echo              Build Complete
echo ========================================
echo.
echo Output: %ROOT%\publish\Fms to 3D.exe
for %%P in ("%ROOT%\publish\Fms to 3D.exe") do echo Size:   %%~zP bytes
echo.

endlocal
exit /b 0

:CLEAN_FAIL
echo.
echo [ERROR] Failed to remove build directory.
echo Close Visual Studio / any running instance, then rerun rebuild.bat.
echo.
pause
exit /b 1

:RemoveBuildDir
setlocal EnableExtensions
if not exist "%~1" (
    endlocal & exit /b 0
)
set "TRY=0"
:RemoveBuildDir_Retry
set /a TRY+=1
rmdir /s /q "%~1" 2>nul
if not exist "%~1" (
    echo        %~2: removed.
    endlocal & exit /b 0
)
if %TRY% lss 5 (
    ping -n 2 127.0.0.1 >nul 2>nul
    goto RemoveBuildDir_Retry
)
echo        [WARN] Could not fully remove %~2.
echo        Path: %~1
endlocal & exit /b 1
