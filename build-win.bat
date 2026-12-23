@echo off
cd /d "%~dp0UtaiteEncoder"
set DOTNET=dotnet
if exist "C:\Program Files\dotnet\dotnet.exe" set DOTNET="C:\Program Files\dotnet\dotnet.exe"
%DOTNET% publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
echo.
echo Output: UtaiteEncoder\bin\Release\net8.0\win-x64\publish\UtaiteEncoder.exe
pause
