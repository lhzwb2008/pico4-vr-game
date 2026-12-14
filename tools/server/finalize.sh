#!/bin/sh
set -e
AP=/root/unity-work/editors/6000.0.85f2/Editor/Data/PlaybackEngines/AndroidPlayer
export JAVA_HOME=$AP/OpenJDK ANDROID_HOME=$AP/SDK ANDROID_SDK_ROOT=$AP/SDK
G="$JAVA_HOME/bin/java -cp $AP/Tools/gradle/lib/gradle-gradle-cli-main-9.3.1.jar org.gradle.launcher.GradleMain"
S=/root/unity-work/export/staging
cd $S
ls -la unityLibrary/src/main/jniLibs/arm64-v8a/ | awk "{print \$5, \$9}"
rm -f unityLibrary/src/main/jniLibs/arm64-v8a/libil2cpp.sym.so unityLibrary/src/main/jniLibs/arm64-v8a/libil2cpp.dbg.so
grep -q "buildIl2Cpp.*enabled = false" unityLibrary/build.gradle || printf "\n// IL2CPP is precompiled (libil2cpp.so in jniLibs); the Vibe Lab cloud packager does not run Unity tools.\ntasks.named(\x27buildIl2Cpp\x27).configure { enabled = false }\n" >> unityLibrary/build.gradle
tail -3 unityLibrary/build.gradle
rm -rf unityLibrary/src/main/Il2CppOutputProject unityLibrary/build launcher/build build .gradle local.properties
find . -name "*_BurstDebugInformation_DoNotShip" -prune -exec rm -rf {} + 
$G --no-daemon -q :launcher:assembleRelease 2>&1 | grep -vE "^w: |warning" | tail -12
find launcher/build/outputs -name "*.apk" -exec ls -la {} \;
echo FINAL_DONE
