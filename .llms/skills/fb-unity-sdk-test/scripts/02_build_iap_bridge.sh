#!/bin/bash
# Build the Android GPBL IAP bridge (com.facebook.unity.gpbl.iapunity.*), which the .unitypackage does NOT ship,
# and drop IAPUnity-release.aar into the test project (the FBSDK Onboarding doc's manual step).
# Source, in order: FBTEST_IAP_BRIDGE_SRC (a checkout's UnitySDK/IAP-android-wrapper, e.g. to test an unmerged change),
# the Unity SDK repo this skill lives in (xplat/unity-sdk/UnitySDK/IAP-android-wrapper), or a vendored copy in
# assets/iap_bridge (only in copies of the skill made outside the repo). The build runs in a scratch copy.
. "$(dirname "$0")/lib/common.sh"
IN_REPO="$(cd "$SKILL_DIR/../../.." 2>/dev/null && pwd -P)/UnitySDK/IAP-android-wrapper"   # <repo>/.llms/skills/<skill>
if [ -n "${FBTEST_IAP_BRIDGE_SRC:-}" ]; then SRC="$FBTEST_IAP_BRIDGE_SRC"; log "bridge source: $SRC (override)"
elif [ -f "$IN_REPO/IAPUnity/build.gradle" ]; then SRC="$IN_REPO"; log "bridge source: $SRC (repo)"
elif [ -f "$SKILL_DIR/assets/iap_bridge/IAPUnity/build.gradle" ]; then SRC="$SKILL_DIR/assets/iap_bridge"; log "bridge source: vendored copy"
else die "GPBL bridge source not found: run from the Unity SDK repo (xplat/unity-sdk) or set FBTEST_IAP_BRIDGE_SRC=<checkout>/UnitySDK/IAP-android-wrapper"; fi
[ -f "$SRC/IAPUnity/build.gradle" ] || die "no IAPUnity module under $SRC"

WORK="$FBTEST_WORKDIR/iap_bridge_build"
rsync -a --delete --exclude build --exclude .gradle --exclude app "$SRC/" "$WORK/"
grep -q "include ':app'" "$WORK/settings.gradle" && sed -i '' "/include ':app'/d" "$WORK/settings.gradle"   # checkout copies include the sample app
chmod +x "$WORK/gradlew"

export JAVA_HOME="$UNITY_JDK" ANDROID_HOME="$FBTEST_ANDROID_SDK"
PROXY_ARGS=()
if [ -n "$FBTEST_PROXY_HOST" ]; then
  # NB: no '|' characters in GRADLE_OPTS (gradlew evals it).
  export GRADLE_OPTS="-Dhttp.proxyHost=$FBTEST_PROXY_HOST -Dhttp.proxyPort=$FBTEST_PROXY_PORT -Dhttps.proxyHost=$FBTEST_PROXY_HOST -Dhttps.proxyPort=$FBTEST_PROXY_PORT"
  PROXY_ARGS=(-Dhttp.proxyHost="$FBTEST_PROXY_HOST" -Dhttp.proxyPort="$FBTEST_PROXY_PORT" -Dhttps.proxyHost="$FBTEST_PROXY_HOST" -Dhttps.proxyPort="$FBTEST_PROXY_PORT")
fi
log "building IAPUnity AAR with $("$JAVA_HOME/bin/java" -version 2>&1 | head -1)"
( cd "$WORK" && ./gradlew --no-daemon "${PROXY_ARGS[@]}" :IAPUnity:assembleRelease ) > "$LOGS/iapunity_gradle.log" 2>&1 \
  || { tail -20 "$LOGS/iapunity_gradle.log" >&2; die "bridge build failed (see $LOGS/iapunity_gradle.log)"; }
AAR="$WORK/IAPUnity/build/outputs/aar/IAPUnity-release.aar"
[ -f "$AAR" ] || die "AAR not produced"
unzip -p "$AAR" classes.jar > "$WORK/classes.jar" && unzip -l "$WORK/classes.jar" | grep -q 'gpbl/iapunity/IAPUnityInterface' || die "AAR lacks IAPUnityInterface"
mkdir -p "$PROJECT/Assets/Plugins/Android"
cp "$AAR" "$PROJECT/Assets/Plugins/Android/"
BV=$(grep -h 'billing_version = ' "$WORK/IAPUnity/build.gradle" | grep -oE '[0-9.]+')
PV=$(grep -oE 'billing:[0-9.]+' "$SKILL_DIR/assets/unity/FBTest/Editor/FBTestBillingDependencies.xml" | cut -d: -f2)
[ "$BV" = "$PV" ] && log "Play Billing $BV (bridge) == $PV (harness dependency)" || log "WARN: bridge compiles against Play Billing $BV but harness adds $PV — update FBTestBillingDependencies.xml"
log "copied IAPUnity-release.aar into $PROJECT/Assets/Plugins/Android"
