@echo off
rem Drag a Player.log or server.log onto this file to summarize it.
if "%~1"=="" (
  echo Drag a log file onto this file, or run: SummarizeLog.bat path\to\Player.log
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Summarize-Log.ps1" "%~1"
pause
