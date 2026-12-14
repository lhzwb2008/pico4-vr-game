#!/bin/sh
cd /root/unity-work
U=/root/unity-work/editors/6000.0.85f2/Editor/Unity
rm -rf /root/unity-work/export/AbyssalGlow-android; mkdir -p /root/unity-work/export
OB_EXPORT_DIR=/root/unity-work/export/AbyssalGlow-android timeout 3000 $U -batchmode -nographics -quit -projectPath /root/unity-work/OrbBlaster -buildTarget Android -executeMethod AndroidBuild.ExportGradle -logFile /root/unity-work/export.log
echo "EXIT=$?"
