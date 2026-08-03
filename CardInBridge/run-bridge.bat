@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo dotnet is not installed / not on PATH.
    exit /b 1
)

echo Building CardInBridge (Release)...
dotnet build CardInBridge.csproj -c Release --nologo -v q >nul
if errorlevel 1 (
    echo Build failed.
    exit /b 1
)

echo Starting bridge (tap a card to card-in; Ctrl+C to stop)...
bin\Release\net10.0-windows\CardInBridge.exe --start %*