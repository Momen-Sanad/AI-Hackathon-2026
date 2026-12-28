@echo off
rem Double-click: stops everything that START-GAME.cmd started.
title THOTH and MA'AT - stop
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Website\tools\stop.ps1"
timeout /t 4 >nul
