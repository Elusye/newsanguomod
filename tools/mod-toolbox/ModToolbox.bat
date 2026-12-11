@echo off
setlocal
python "%~dp0toolbox.py"
if errorlevel 1 pause
