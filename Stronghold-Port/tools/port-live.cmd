@echo off
setlocal
pushd "%~dp0..\..\Port-Live-Diagnostics" || exit /b 1
set "SP_COMBAT=server"
set "Logging__LogLevel__Microsoft=Warning"
node build.mjs || goto fail
dotnet bin\Debug\net9.0\Stronghold.Server.dll --fixture || goto fail
echo Monitor: http://127.0.0.1:3186/__frames
echo Client:  http://127.0.0.1:3186/
dotnet bin\Debug\net9.0\Stronghold.Server.dll --host 127.0.0.1 --port 3186
set "rc=%errorlevel%"
popd
exit /b %rc%
:fail
popd
pause
exit /b 1

