@echo off
cd /d "%~dp0UtaiteEncoder"
set DOTNET=dotnet
if exist "C:\Program Files\dotnet\dotnet.exe" set DOTNET="C:\Program Files\dotnet\dotnet.exe"
echo Building for Mac (Apple Silicon)...
%DOTNET% restore -r osx-arm64
%DOTNET% publish --no-restore -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
echo Building for Mac (Intel)...
%DOTNET% restore -r osx-x64
%DOTNET% publish --no-restore -c Release -r osx-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
echo.
echo Output:
echo   bin\Release\net10.0\osx-arm64\publish\UtaiteEncoder  (Apple Silicon)
echo   bin\Release\net10.0\osx-x64\publish\UtaiteEncoder    (Intel)
pause
