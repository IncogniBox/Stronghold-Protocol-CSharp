@echo off
setlocal
pushd "%~dp0..\..\Port-AUE-Audit" || exit /b 1
dotnet build Audit.csproj -v:q && node monitor.mjs --open
set "rc=%errorlevel%"
popd
if not "%rc%"=="0" pause
exit /b %rc%
