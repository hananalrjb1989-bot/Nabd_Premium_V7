@echo off
cd /d "%~dp0"
start "Nabd API" cmd /k "dotnet run --project Backend/Nabd.API --urls http://localhost:5080"
cd Frontend
call npm install
if errorlevel 1 (
  pause
  exit /b 1
)
start "Nabd Angular" cmd /k "npm start"
