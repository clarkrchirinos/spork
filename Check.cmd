@echo off
rem Runs checks: Check.cmd CheckStars CheckFlight
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Tools\check.ps1" %*
exit /b %errorlevel%
