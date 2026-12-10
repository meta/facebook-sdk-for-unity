#!/bin/bash
# Build the .unitypackage from this checkout, uncommitted changes included, the way CI does
# (tools/skycastle/workflows2/unity_sdk/build_sdk_phab.sky): configure.sh, NuGet + DLLs, the patched External
# Dependency Manager, the Android wrapper (Gradle), then FacebookConsoleEndpoint.ExportPackage.
# Works in a scratch copy under $FBTEST_WORKDIR/package so the checkout stays clean. run_all.sh calls it when
# FBTEST_UNITYPACKAGE=repo. Doesn't use the repo's scripts/setup.sh: its EDM import passes -projectPath=<path>,
# which Unity ignores, so it opens the last-used project instead.
. "$(dirname "$0")/lib/common.sh"
[ -f "$FBTEST_REPO/Facebook.sln" ] || die "$FBTEST_REPO is not the Unity SDK repo; run the skill from xplat/unity-sdk"
PU="$FBTEST_UNITY_EDITORS_DIR/$FBTEST_PACKAGE_UNITY_VERSION/Unity.app/Contents/MacOS/Unity"
[ -x "$PU" ] || die "Unity $FBTEST_PACKAGE_UNITY_VERSION not installed (set FBTEST_PACKAGE_UNITY_VERSION)"
for t in mono msbuild nuget; do command -v "$t" >/dev/null || die "$t not found (install Mono)"; done
JAVA11="$(/usr/libexec/java_home -v 11 2>/dev/null)" || die "JDK 11 not found (Gradle 7.5 for the Android wrapper)"

PKG_DIR="$FBTEST_WORKDIR/package"; R="$PKG_DIR/unity-sdk"
rm -rf "$PKG_DIR"; mkdir -p "$PKG_DIR"
log "copying $FBTEST_REPO -> $R"
rsync -a --exclude '/.llms' --exclude '/internal' --exclude '/out' --exclude '/UnitySDK/Library' --exclude '/UnitySDK/Temp' \
  "$FBTEST_REPO/" "$R/" || die "copy failed"
( cd "$FBTEST_REPO" && sl log -r . -T '{node|short} {desc|firstline}\n' 2>/dev/null
  echo "uncommitted files (outside .llms): $(sl status -mard . -X .llms 2>/dev/null | wc -l | tr -d ' ')" ) > "$PKG_DIR/BUILD_INFO"
cd "$R" || die "no $R"

log "configure.sh $FBTEST_PACKAGE_UNITY_VERSION"
./configure.sh "$FBTEST_PACKAGE_UNITY_VERSION" > "$LOGS/pkg_configure.log" 2>&1 || die "configure failed (see $LOGS/pkg_configure.log)"

log "NuGet restore + DLLs (msbuild)"
nuget restore "$R" > "$LOGS/pkg_nuget.log" 2>&1 || die "nuget restore failed (see $LOGS/pkg_nuget.log)"
(cd scripts && ./build.sh) > "$LOGS/pkg_dlls.log" 2>&1 || die "DLL build failed (see $LOGS/pkg_dlls.log)"

EDM_VERSION="$(sed -n "s/^UNITY_JAR_RESOLVER_VERSION='\(.*\)'/\1/p" scripts/common.sh)"
log "External Dependency Manager $EDM_VERSION (patched iOS resolver)"
mkdir -p "$PKG_DIR/edm"
curl -fsSL "https://github.com/googlesamples/unity-jar-resolver/archive/v$EDM_VERSION.zip" -o "$PKG_DIR/edm/resolver.zip" \
  || die "EDM download failed"
python3 scripts/patch_ios_resolver.py "$PKG_DIR/edm/resolver.zip" "${PU%/Contents/MacOS/Unity}" "$PKG_DIR/edm/patched.unitypackage" \
  > "$LOGS/pkg_edm_patch.log" 2>&1 || die "EDM patch failed (see $LOGS/pkg_edm_patch.log)"
"$PU" -batchmode -quit -nographics -projectPath "$R/UnitySDK" -importPackage "$PKG_DIR/edm/patched.unitypackage" \
  -logFile "$LOGS/pkg_edm_import.log" || die "EDM import failed (see $LOGS/pkg_edm_import.log)"

log "Android wrapper (Gradle, JDK 11)"
if [ -n "$FBTEST_PROXY_HOST" ]; then
  printf '\nsystemProp.http.proxyHost=%s\nsystemProp.http.proxyPort=%s\nsystemProp.https.proxyHost=%s\nsystemProp.https.proxyPort=%s\n' \
    "$FBTEST_PROXY_HOST" "$FBTEST_PROXY_PORT" "$FBTEST_PROXY_HOST" "$FBTEST_PROXY_PORT" >> facebook-android-wrapper/gradle.properties
fi
(cd facebook-android-wrapper && JAVA_HOME="$JAVA11" ./gradlew assemble -Pskycastle=false) > "$LOGS/pkg_android.log" 2>&1 \
  || die "Android wrapper build failed (see $LOGS/pkg_android.log)"
SDK_VERSION="$(sed -n 's/.*"\(.*\)\";/\1/p' Facebook.Unity/FacebookSdkVersion.cs | tr -d '\r')"
LIBS=UnitySDK/Assets/FacebookSDK/Plugins/Android/libs
mkdir -p "$LIBS"; rm -f "$LIBS"/*.aar "$LIBS"/*.jar "$LIBS"/*.meta
cp facebook-android-wrapper/build/outputs/aar/facebook-android-wrapper-release.aar "$LIBS/facebook-android-wrapper-$SDK_VERSION.aar" \
  || die "wrapper AAR missing"

log "exporting the package"
"$PU" -batchmode -quit -nographics -projectPath "$R/UnitySDK" -executeMethod FacebookConsoleEndpoint.ExportPackage \
  -logFile "$LOGS/pkg_export.log" || die "export failed (see $LOGS/pkg_export.log)"
OUT="$(ls -t "$R"/out/*.unitypackage 2>/dev/null | head -1)"
[ -f "$OUT" ] || die "no package in $R/out (see $LOGS/pkg_export.log)"
cp "$OUT" "$FBTEST_UNITYPACKAGE"
log "package: $FBTEST_UNITYPACKAGE ($(basename "$OUT"), from $(head -1 "$PKG_DIR/BUILD_INFO"))"
