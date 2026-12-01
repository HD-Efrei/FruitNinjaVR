@echo off
setlocal
set "Game=%~dp0Builds\Distribution\Windows\FruitNinjaVR.exe"
if exist "%~dp0Windows\FruitNinjaVR.exe" set "Game=%~dp0Windows\FruitNinjaVR.exe"

if not exist "%Game%" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0GenererLivrables.ps1" -Cible Windows
    if errorlevel 1 (
        pause
        exit /b 1
    )
)

start "" "%Game%" --fruitninja-vr=keyboard -screen-fullscreen 0
endlocal
