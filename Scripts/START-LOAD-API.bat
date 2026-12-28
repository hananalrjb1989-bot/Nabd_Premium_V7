@echo off
cd /d "%~dp0.."
set ASPNETCORE_ENVIRONMENT=Development
set LoadTestEnabled=true
dotnet run --project Backend/Nabd.API --urls http://localhost:5080
pause
