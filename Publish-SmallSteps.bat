@echo off
setlocal
title SmallSteps - Publish Release

REM Place this file beside the SmallSteps.Desktop folder.
set "ROOT=%~dp0"
set "PROJECT=%ROOT%SmallSteps.Desktop\SmallSteps.Desktop.csproj"
set "OUTPUT=%ROOT%artifacts\publish\win-x64"

echo.
echo ========================================
echo       SmallSteps - Windows Release
echo ========================================
echo.

if not exist "%PROJECT%" (
    echo ERROR: Could not find:
    echo "%PROJECT%"
    echo.
    echo Put this BAT file in the solution root, beside the SmallSteps.Desktop folder.
    echo.
    pause
    exit /b 1
)

where dotnet >nul 2>&1
if errorlevel 1 (
    echo ERROR: The .NET SDK was not found.
    echo Install the .NET SDK to build SmallSteps.
    echo.
    pause
    exit /b 1
)

REM This is a generated output folder. Remove its previous contents for a clean release.
if exist "%OUTPUT%" rmdir /s /q "%OUTPUT%"
if not exist "%ROOT%artifacts\publish" mkdir "%ROOT%artifacts\publish"

echo Publishing SmallSteps.Desktop for Windows x64...
echo The .NET runtime will be bundled; the Console project is not the publish target.
echo.

dotnet publish "%PROJECT%" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o "%OUTPUT%"
set "PUBLISH_EXIT=%ERRORLEVEL%"

if not "%PUBLISH_EXIT%"=="0" goto :publish_failed

if not exist "%OUTPUT%\*.exe" goto :exe_missing

echo.
echo ========================================
echo       PUBLISH SUCCEEDED!
echo ========================================
echo Output folder:
echo "%OUTPUT%"
echo.
echo Opening the publish folder...
start "" explorer.exe "%OUTPUT%"
echo.
echo The app can be run without installing the .NET runtime.
echo The BAT window will close when you press a key.
pause >nul
exit /b 0

:publish_failed
echo.
echo ERROR: Publish failed with exit code %PUBLISH_EXIT%.
echo Review the errors above, then press a key to close this window.
pause >nul
exit /b %PUBLISH_EXIT%

:exe_missing
echo.
echo ERROR: Publish completed but no EXE was found in:
echo "%OUTPUT%"
echo Check the project output and publish settings.
echo.
pause
exit /b 1
