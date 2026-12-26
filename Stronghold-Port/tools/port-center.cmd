@echo off
setlocal
pushd "%~dp0..\..\Port-DevCenter" || exit /b 1
node center.mjs --open
set "rc=%errorlevel%"
popd
if not "%rc%"=="0" pause
exit /b %rc%
