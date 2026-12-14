#!/bin/sh
set -e
cd /root/unity-work
./build-apk.sh
./export.sh
./precompile.sh
./finalize.sh
cd export/staging && rm -rf launcher/build unityLibrary/build build .gradle unityLibrary/xrmanifest.androidlib/build local.properties unityLibrary/symbols
echo REBUILD_DONE
