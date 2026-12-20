@echo off
rem One click demo: starts a dedicated server window and two player windows (Alice and Bob).
rem The server allows the F9 demo time skip, so the daily / weekly awards can be shown.
cd /d "%~dp0"
start "Step Plaza Server" cmd /c StartServer.bat -devtools
timeout /t 3 /nobreak >nul
call StartClient.bat Alice 127.0.0.1
timeout /t 2 /nobreak >nul
call StartClient.bat Bob 127.0.0.1
