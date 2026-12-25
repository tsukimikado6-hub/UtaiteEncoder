@echo off
rem Experimental: Mac distribution is currently paused. Unverified on real Mac hardware.
cd /d "%~dp0UtaiteEncoder"
set DOTNET=dotnet
if exist "C:\Program Files\dotnet\dotnet.exe" set DOTNET="C:\Program Files\dotnet\dotnet.exe"
echo Building for Mac (Apple Silicon)...
%DOTNET% restore -r osx-arm64
%DOTNET% publish --no-restore -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
echo.
echo Output:
echo   bin\Release\net10.0\osx-arm64\publish\UtaiteEncoder  (Apple Silicon)
pause
