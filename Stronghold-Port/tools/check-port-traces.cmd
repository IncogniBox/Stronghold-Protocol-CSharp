@echo off
setlocal
pushd "%~dp0..\..\Port-AUE-Audit" || exit /b 1
call verify.cmd && node golden.mjs && node version-check.mjs
set "rc=%errorlevel%"
if "%rc%"=="0" echo Report: "%CD%\v042.html"
popd
exit /b %rc%

