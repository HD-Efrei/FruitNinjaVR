@echo off
setlocal
cd /d "%~dp0"
echo Fruit Ninja VR
echo.
echo 1. Windows - menu clavier/souris ou casque PCVR
echo 2. Android - clavier/souris sur ce PC
echo 3. Quest - installer et lancer sur le casque branche
echo 4. Quitter
echo.
choice /c 1234 /n /m "Votre choix : "
if errorlevel 4 exit /b 0
if errorlevel 3 (
    call "%~dp0LancerAndroid.cmd" -Quest
    exit /b
)
if errorlevel 2 (
    call "%~dp0LancerAndroid.cmd"
    exit /b
)
call "%~dp0LancerWindows.cmd"
endlocal
