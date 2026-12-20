@echo off
rem Deletes the server's saved progress (players, streaks, badges, today's team goal).
set FILE=%USERPROFILE%\AppData\LocalLow\DefaultCompany\Step Plaza\stepplaza-progress.json
if exist "%FILE%" (
    del "%FILE%"
    echo Saved progress deleted.
) else (
    echo No saved progress found.
)
pause
