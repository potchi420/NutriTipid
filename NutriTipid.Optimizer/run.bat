@echo off
rem Starts the NutriTipid optimizer on http://127.0.0.1:5001
rem The first run makes a virtual environment and installs the packages.
cd /d "%~dp0"
if not exist ".venv\Scripts\python.exe" (
  echo Setting up, this takes a few minutes the first time...
  py -3 -m venv .venv 2>nul || python -m venv .venv
  if not exist ".venv\Scripts\python.exe" (
    echo Python 3.10 or newer is needed. Get it from https://www.python.org/downloads/ and tick "Add python.exe to PATH".
    pause
    exit /b 1
  )
)
if not exist ".venv\installed.txt" (
  ".venv\Scripts\python.exe" -m pip install --disable-pip-version-check -r requirements.txt
  if errorlevel 1 (
    echo The packages did not install. Check the internet connection and run this again.
    pause
    exit /b 1
  )
  echo done> ".venv\installed.txt"
)
".venv\Scripts\python.exe" app.py
pause
