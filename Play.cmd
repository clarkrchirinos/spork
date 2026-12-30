@echo off
rem Double-click: makes the Windows game if needed, then starts it.
rem "Play.cmd editor" opens the project in Unity instead.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Tools\play.ps1" %*
if errorlevel 1 pause
