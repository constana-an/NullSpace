@echo off
setlocal
if "%~2"=="" (
    echo Usage: retest.cmd "C:\path\NullSpace.exe" 1920x1080 [probe^|base^|controls^|action^|lines^|all]
    exit /b 2
)
set "phase=%~3"
if "%phase%"=="" set "phase=probe"
py -3 -B "%~dp0retest.py" "%~f1" "%~2" "%phase%"
exit /b %errorlevel%
