@echo off
rem Double-click: starts the server and everything the game needs, then opens the browser.
title THOTH and MA'AT - leave this window open
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Website\tools\start.ps1" %*
if errorlevel 1 pause
