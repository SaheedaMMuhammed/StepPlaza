@echo off
rem Starts a headless Step Plaza server on port 7777. Close this window to stop it.
rem Extra args are passed on, e.g. StartServer.bat -devtools to allow the F9 demo time skip.
cd /d "%~dp0Windows"
StepPlaza.exe -server -batchmode -nographics -logFile - %*
