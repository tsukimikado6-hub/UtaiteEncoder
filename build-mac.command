#!/bin/bash
# Experimental: Mac distribution is currently paused. Unverified on real Mac hardware.
set -e
cd "$(dirname "$0")/UtaiteEncoder"
ARCH=$(uname -m)
if [ "$ARCH" != "arm64" ]; then echo "Intel Mac is not supported. Apple Silicon only." >&2; exit 1; fi
dotnet restore -r osx-arm64
dotnet publish --no-restore -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
echo "Output: bin/Release/net10.0/osx-arm64/publish/UtaiteEncoder"
