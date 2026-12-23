#!/bin/bash
set -e
cd "$(dirname "$0")"
ARCH=$(uname -m)
if [ "$ARCH" = "arm64" ]; then RID=osx-arm64; FFBASE=https://ffmpeg.martin-riedl.de/download/macos/arm64/1795207104_9.1; else RID=osx-x64; FFBASE=https://ffmpeg.martin-riedl.de/download/macos/amd64/1795212433_9.1; fi
./build-mac.command
rm -rf dist-mac
mkdir -p dist-mac/UtaiteEncoder
cp "UtaiteEncoder/bin/Release/net8.0/$RID/publish/UtaiteEncoder" dist-mac/UtaiteEncoder/
echo "Downloading ffmpeg..."
curl -fL -o /tmp/ffmpeg.zip "$FFBASE/ffmpeg.zip"
curl -fL -o /tmp/ffprobe.zip "$FFBASE/ffprobe.zip"
curl -fL -o /tmp/ffmpeg-versions.txt "$FFBASE/versions.txt"
grep -q "ffmpeg version 9.1-" /tmp/ffmpeg-versions.txt
if grep -q -- "--enable-nonfree" /tmp/ffmpeg-versions.txt; then echo "FFmpeg build is nonfree and must not be redistributed" >&2; exit 1; fi
unzip -o /tmp/ffmpeg.zip -d dist-mac/UtaiteEncoder/ >/dev/null
unzip -o /tmp/ffprobe.zip -d dist-mac/UtaiteEncoder/ >/dev/null
chmod +x dist-mac/UtaiteEncoder/UtaiteEncoder dist-mac/UtaiteEncoder/ffmpeg dist-mac/UtaiteEncoder/ffprobe
cp 使い方.txt LICENSE-ffmpeg.txt GPL-3.0.txt dist-mac/UtaiteEncoder/
{
  echo "FFmpeg build information"
  echo "========================"
  echo
  echo "Build directory: $FFBASE"
  echo "FFmpeg source: https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz"
  echo "Build scripts: https://git.martin-riedl.de/ffmpeg/build-script"
  echo
  echo "ffmpeg.zip SHA-256: $(shasum -a 256 /tmp/ffmpeg.zip | awk '{print $1}')"
  echo "ffprobe.zip SHA-256: $(shasum -a 256 /tmp/ffprobe.zip | awk '{print $1}')"
  echo "ffmpeg SHA-256: $(shasum -a 256 dist-mac/UtaiteEncoder/ffmpeg | awk '{print $1}')"
  echo "ffprobe SHA-256: $(shasum -a 256 dist-mac/UtaiteEncoder/ffprobe | awk '{print $1}')"
  echo
  echo "versions.txt:"
  echo
  cat /tmp/ffmpeg-versions.txt
} > dist-mac/UtaiteEncoder/FFMPEG-BUILD-INFO.txt
cd dist-mac && zip -r ../UtaiteEncoder-mac.zip UtaiteEncoder >/dev/null && cd ..
echo "Done: UtaiteEncoder-mac.zip"
