#!/bin/sh
set -e
AP=/root/unity-work/editors/6000.0.85f2/Editor/Data/PlaybackEngines/AndroidPlayer
export JAVA_HOME=$AP/OpenJDK ANDROID_HOME=$AP/SDK ANDROID_SDK_ROOT=$AP/SDK
G="$JAVA_HOME/bin/java -cp $(ls $AP/Tools/gradle/lib/gradle-gradle-cli-main-*.jar $AP/Tools/gradle/lib/gradle-launcher-*.jar 2>/dev/null | head -1) org.gradle.launcher.GradleMain"
ls $AP/Tools/gradle/lib | grep -iE "launcher|cli-main" | head -3
S=/root/unity-work/export/staging
rm -rf $S; cp -a /root/unity-work/export/AbyssalGlow-android $S
cd $S
$G --no-daemon -q :unityLibrary:buildIl2Cpp --rerun 2>&1 | tail -15
ls -la unityLibrary/src/main/jniLibs/arm64-v8a/libil2cpp.so
echo PRECOMPILE_DONE
