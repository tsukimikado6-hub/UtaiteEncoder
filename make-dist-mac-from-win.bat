@echo off
cd /d "%~dp0"
echo Building for Mac (Apple Silicon and Intel)...
cd UtaiteEncoder
set DOTNET=dotnet
if exist "C:\Program Files\dotnet\dotnet.exe" set DOTNET="C:\Program Files\dotnet\dotnet.exe"
%DOTNET% restore -r osx-arm64
if errorlevel 1 goto :fail
%DOTNET% publish --no-restore -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
if errorlevel 1 goto :fail
%DOTNET% restore -r osx-x64
if errorlevel 1 goto :fail
%DOTNET% publish --no-restore -c Release -r osx-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
if errorlevel 1 goto :fail
cd ..
echo Downloading ffmpeg for Mac (arm64)...
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; Invoke-WebRequest -UseBasicParsing https://ffmpeg.martin-riedl.de/download/macos/arm64/1795207104_9.1/ffmpeg.zip -OutFile ffmpeg-arm64.zip; Invoke-WebRequest -UseBasicParsing https://ffmpeg.martin-riedl.de/download/macos/arm64/1795207104_9.1/ffprobe.zip -OutFile ffprobe-arm64.zip; if ((Get-FileHash ffmpeg-arm64.zip -Algorithm SHA256).Hash.ToLower() -ne '1f66e9a690a7f1c9e60b012379f8869c11818d1797f45b21dbb2f2564ba61ae1') { throw 'FFmpeg arm64 SHA-256 mismatch' }; if ((Get-FileHash ffprobe-arm64.zip -Algorithm SHA256).Hash.ToLower() -ne '6ef2df5f575042923a28537ab37adf936f28bf3e7b85de23a1447ed447ec1dbd') { throw 'FFprobe arm64 SHA-256 mismatch' }"
if errorlevel 1 goto :fail
echo Downloading ffmpeg for Mac (x64)...
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; Invoke-WebRequest -UseBasicParsing https://ffmpeg.martin-riedl.de/download/macos/amd64/1795212433_9.1/ffmpeg.zip -OutFile ffmpeg-x64.zip; Invoke-WebRequest -UseBasicParsing https://ffmpeg.martin-riedl.de/download/macos/amd64/1795212433_9.1/ffprobe.zip -OutFile ffprobe-x64.zip; if ((Get-FileHash ffmpeg-x64.zip -Algorithm SHA256).Hash.ToLower() -ne '35b3d82cccc2c1d644d49d15f5e57eb913a08ef68f798042c90eecec62c51f1e') { throw 'FFmpeg x64 SHA-256 mismatch' }; if ((Get-FileHash ffprobe-x64.zip -Algorithm SHA256).Hash.ToLower() -ne '41ca7b7cba7992e33f1da3f1bf54db8ec103a4d387b1bfac3162062e8b1074ad') { throw 'FFprobe x64 SHA-256 mismatch' }"
if errorlevel 1 goto :fail
call :pack osx-arm64 arm64 https://ffmpeg.martin-riedl.de/download/macos/arm64/1795207104_9.1
if errorlevel 1 goto :fail
call :pack osx-x64 x64 https://ffmpeg.martin-riedl.de/download/macos/amd64/1795212433_9.1
if errorlevel 1 goto :fail
del ffmpeg-arm64.zip ffprobe-arm64.zip ffmpeg-x64.zip ffprobe-x64.zip
echo Done: UtaiteEncoder-osx-arm64.zip / UtaiteEncoder-osx-x64.zip
pause
exit /b 0
:fail
echo FAILED: distribution ZIP was not created. Check the error above.
pause
exit /b 1
:pack
if exist dist-%1 rmdir /s /q dist-%1
mkdir dist-%1\UtaiteEncoder
copy "UtaiteEncoder\bin\Release\net10.0\%1\publish\UtaiteEncoder" dist-%1\UtaiteEncoder\ >nul
if errorlevel 1 exit /b 1
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; Expand-Archive ffmpeg-%2.zip -DestinationPath dist-%1\UtaiteEncoder -Force; Expand-Archive ffprobe-%2.zip -DestinationPath dist-%1\UtaiteEncoder -Force"
if errorlevel 1 exit /b 1
copy "LICENSE-ffmpeg.txt" dist-%1\UtaiteEncoder\ >nul
copy "GPL-3.0.txt" dist-%1\UtaiteEncoder\ >nul
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $howto=([char]0x4F7F).ToString()+[char]0x3044+[char]0x65B9+'.txt'; Copy-Item -LiteralPath $howto -Destination 'dist-%1\UtaiteEncoder'"
if errorlevel 1 exit /b 1
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $versions=(Invoke-WebRequest -UseBasicParsing '%3/versions.txt').Content; if ($versions -notmatch 'ffmpeg version 9\.1-') { throw 'Unexpected FFmpeg version' }; if ($versions -match '--enable-nonfree') { throw 'FFmpeg build is nonfree and must not be redistributed' }; $info=@('FFmpeg build information','========================','','Build directory: %3','FFmpeg source: https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz','Build scripts: https://git.martin-riedl.de/ffmpeg/build-script','','ffmpeg.zip SHA-256: ' + (Get-FileHash 'ffmpeg-%2.zip' -Algorithm SHA256).Hash.ToLower(),'ffprobe.zip SHA-256: ' + (Get-FileHash 'ffprobe-%2.zip' -Algorithm SHA256).Hash.ToLower(),'ffmpeg SHA-256: ' + (Get-FileHash 'dist-%1\UtaiteEncoder\ffmpeg' -Algorithm SHA256).Hash.ToLower(),'ffprobe SHA-256: ' + (Get-FileHash 'dist-%1\UtaiteEncoder\ffprobe' -Algorithm SHA256).Hash.ToLower(),'','versions.txt:',''); $info += $versions; Set-Content -LiteralPath 'dist-%1\UtaiteEncoder\FFMPEG-BUILD-INFO.txt' -Value $info -Encoding UTF8"
if errorlevel 1 exit /b 1
if not exist "dist-%1\UtaiteEncoder\UtaiteEncoder" exit /b 1
if not exist "dist-%1\UtaiteEncoder\ffmpeg" exit /b 1
if not exist "dist-%1\UtaiteEncoder\ffprobe" exit /b 1
if not exist "dist-%1\UtaiteEncoder\LICENSE-ffmpeg.txt" exit /b 1
if not exist "dist-%1\UtaiteEncoder\GPL-3.0.txt" exit /b 1
if not exist "dist-%1\UtaiteEncoder\FFMPEG-BUILD-INFO.txt" exit /b 1
powershell -NoProfile -Command "if ((Get-ChildItem -LiteralPath 'dist-%1\UtaiteEncoder' -Filter '*.txt').Count -lt 4) { exit 1 }"
if errorlevel 1 exit /b 1
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; Compress-Archive -Path 'dist-%1\UtaiteEncoder' -DestinationPath 'UtaiteEncoder-%1.zip' -Force"
if errorlevel 1 exit /b 1
exit /b 0
