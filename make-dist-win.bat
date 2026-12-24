@echo off
cd /d "%~dp0"
cd UtaiteEncoder
set DOTNET=dotnet
if exist "C:\Program Files\dotnet\dotnet.exe" set DOTNET="C:\Program Files\dotnet\dotnet.exe"
%DOTNET% restore -r win-x64
if errorlevel 1 goto :fail
%DOTNET% publish --no-restore -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
if errorlevel 1 goto :fail
cd ..
if exist dist-win rmdir /s /q dist-win
mkdir dist-win\UtaiteEncoder
copy "UtaiteEncoder\bin\Release\net8.0\win-x64\publish\UtaiteEncoder.exe" dist-win\UtaiteEncoder\ >nul
if errorlevel 1 goto :fail
echo Downloading ffmpeg...
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; Invoke-WebRequest -UseBasicParsing https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.zip -OutFile ffmpeg.zip; if ((Get-FileHash ffmpeg.zip -Algorithm SHA256).Hash.ToLower() -ne 'b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd') { throw 'FFmpeg archive SHA-256 mismatch' }; Expand-Archive ffmpeg.zip -DestinationPath ffmpeg-tmp -Force"
if errorlevel 1 goto :fail
for /r ffmpeg-tmp %%f in (ffmpeg.exe ffprobe.exe) do copy "%%f" dist-win\UtaiteEncoder\ >nul
for /r ffmpeg-tmp %%f in (LICENSE) do copy "%%f" dist-win\UtaiteEncoder\FFMPEG-LICENSE.txt >nul
for /r ffmpeg-tmp %%f in (README.txt) do copy "%%f" dist-win\UtaiteEncoder\FFMPEG-README.txt >nul
copy "LICENSE-ffmpeg.txt" dist-win\UtaiteEncoder\ >nul
copy "GPL-3.0.txt" dist-win\UtaiteEncoder\ >nul
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; Get-ChildItem -LiteralPath . -Filter '*.txt' | Where-Object { $_.Name -notlike 'BOOTH*' -and $_.Name -notin @('LICENSE-ffmpeg.txt','GPL-3.0.txt') } | Copy-Item -Destination 'dist-win\UtaiteEncoder'"
if errorlevel 1 goto :fail
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $info=@('FFmpeg build information','========================','','Package: ffmpeg-9.1-essentials_build.zip','Package URL: https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.zip','Package SHA-256: b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd','FFmpeg source commit: 74e4393595','FFmpeg source: https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz','Build release: https://github.com/GyanD/codexffmpeg/releases/tag/9.1','','ffmpeg.exe SHA-256: ' + (Get-FileHash 'dist-win\UtaiteEncoder\ffmpeg.exe' -Algorithm SHA256).Hash.ToLower(),'ffprobe.exe SHA-256: ' + (Get-FileHash 'dist-win\UtaiteEncoder\ffprobe.exe' -Algorithm SHA256).Hash.ToLower(),'','ffmpeg -version:'); $info += (cmd /c "dist-win\UtaiteEncoder\ffmpeg.exe -version 2>&1"); $info += @('','ffmpeg -buildconf:'); $info += (cmd /c "dist-win\UtaiteEncoder\ffmpeg.exe -buildconf 2>&1"); Set-Content -LiteralPath 'dist-win\UtaiteEncoder\FFMPEG-BUILD-INFO.txt' -Value $info -Encoding UTF8"
if errorlevel 1 goto :fail
if not exist "dist-win\UtaiteEncoder\UtaiteEncoder.exe" goto :fail
if not exist "dist-win\UtaiteEncoder\ffmpeg.exe" goto :fail
if not exist "dist-win\UtaiteEncoder\ffprobe.exe" goto :fail
if not exist "dist-win\UtaiteEncoder\LICENSE-ffmpeg.txt" goto :fail
if not exist "dist-win\UtaiteEncoder\GPL-3.0.txt" goto :fail
if not exist "dist-win\UtaiteEncoder\FFMPEG-BUILD-INFO.txt" goto :fail
if not exist "dist-win\UtaiteEncoder\FFMPEG-LICENSE.txt" goto :fail
if not exist "dist-win\UtaiteEncoder\FFMPEG-README.txt" goto :fail
powershell -NoProfile -Command "if ((Get-ChildItem -LiteralPath 'dist-win\UtaiteEncoder' -Filter '*.txt').Count -lt 6) { exit 1 }"
if errorlevel 1 goto :fail
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; Compress-Archive -Path 'dist-win\UtaiteEncoder' -DestinationPath 'UtaiteEncoder-win.zip' -Force"
if errorlevel 1 goto :fail
rmdir /s /q ffmpeg-tmp
del ffmpeg.zip
echo Done: UtaiteEncoder-win.zip
pause
exit /b 0
:fail
echo FAILED: distribution ZIP was not created. Check the error above.
pause
exit /b 1
