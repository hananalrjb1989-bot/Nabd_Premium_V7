@echo off
cd /d "%~dp0.."
dotnet test Backend\Nabd.Tests\Nabd.Tests.csproj --logger "console;verbosity=normal" --logger "trx;LogFileName=auto-tests.trx"
set RESULT=%ERRORLEVEL%
echo Test exit code: %RESULT%
pause
exit /b %RESULT%
