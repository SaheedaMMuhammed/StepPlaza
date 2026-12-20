@echo off
rem Opens a Step Plaza player window that joins the server on this PC.
rem Usage: StartClient.bat [name] [server-ip]   e.g.  StartClient.bat Sam 127.0.0.1
set NAME=%~1
set IP=%~2
if "%NAME%"=="" set /p NAME=Your player name:
if "%IP%"=="" set IP=127.0.0.1
start "" "%~dp0Windows\StepPlaza.exe" -client -name "%NAME%" -ip %IP%
