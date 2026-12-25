#!/bin/bash
cd "$(dirname "$0")/UtaiteEncoder"
ARCH=$(uname -m)
if [ "$ARCH" = "arm64" ]; then RID=osx-arm64; else RID=osx-x64; fi
dotnet restore -r $RID
dotnet publish --no-restore -c Release -r $RID --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
echo "Output: bin/Release/net10.0/$RID/publish/UtaiteEncoder"
