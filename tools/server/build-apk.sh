#!/bin/sh
cd /root/unity-work
U=/root/unity-work/editors/6000.0.85f2/Editor/Unity
rm -rf OrbBlaster/Builds/Android
timeout 3000 $U -batchmode -nographics -quit -projectPath /root/unity-work/OrbBlaster -buildTarget Android -executeMethod AndroidBuild.BuildApk -logFile /root/unity-work/build-apk.log
echo "EXIT=$?"
ls -la OrbBlaster/Builds/Android 2>/dev/null
