@echo off
setlocal
python "%~dp0card_art.py"
if errorlevel 1 (
    echo.
    echo Card art conversion failed. Python and Pillow are required.
    pause
)
