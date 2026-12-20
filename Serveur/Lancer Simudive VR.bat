@echo off
rem Double-clic : demarre le serveur Simudive VR et ouvre la console du directeur de plongee.
cd /d "%~dp0"
title Serveur Simudive VR
set "PAGE=http://localhost:8080/simudiveVR.html"

curl -s -o nul --max-time 1 http://localhost:8080/state
if not errorlevel 1 (
  echo Le serveur tourne deja : ouverture de la console.
  start "" "%PAGE%"
  exit /b 0
)

set "PY="
py -3 --version >nul 2>&1
if not errorlevel 1 set "PY=py -3"
if defined PY goto lancer
python --version >nul 2>&1
if not errorlevel 1 set "PY=python"
if defined PY goto lancer

echo.
echo   Python 3 n'est pas installe sur ce PC.
echo   Installez-le depuis https://www.python.org/downloads/
echo   puis double-cliquez de nouveau sur ce fichier.
echo.
pause
exit /b 1

:lancer
start "" /min cmd /c "ping -n 3 127.0.0.1 >nul & start %PAGE%"
%PY% serveur.py
echo.
echo   Le serveur est arrete.
pause
