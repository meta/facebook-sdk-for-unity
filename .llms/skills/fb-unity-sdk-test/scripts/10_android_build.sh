#!/bin/bash
# Build the Android test APK (IL2CPP, arm64) with the configured package name and App Link scheme.
. "$(dirname "$0")/lib/common.sh"
need FB_APP_ID FB_CLIENT_TOKEN
rsync -a "$SKILL_DIR/assets/unity/FBTest/" "$PROJECT/Assets/FBTest/"   # keep project harness == skill harness
unity_batch Android FBTestBuild.Build build_android || die "Android build failed: see $LOGS/build_android.log (Gradle errors: grep 'What went wrong')"
APK="$BUILD_DIR/fbtest.apk"
[ -f "$APK" ] || die "no APK"
"$AAPT" dump badging "$APK" | grep -E "^package:" | cut -c1-120 >&2
M="$("$AAPT" dump xmltree "$APK" AndroidManifest.xml)"
echo "$M" | grep -q "fb$FB_APP_ID" && log "manifest: ApplicationId fb$FB_APP_ID" || log "WARN: App ID not in manifest"
echo "$M" | grep -qE "android:scheme(\\(0x[0-9a-f]+\\))?=\"$FBTEST_APPLINK_SCHEME\"" && log "manifest: app-link scheme $FBTEST_APPLINK_SCHEME registered" || log "WARN: app-link scheme missing"
echo "$M" | grep -q ProxyBillingActivity && log "manifest: Play Billing present" || log "WARN: Play Billing missing"
for d in $(unzip -l "$APK" | awk '{print $4}' | grep -E '^classes[0-9]*\.dex$'); do
  unzip -p "$APK" "$d" | grep -qa 'gpbl/iapunity/IAPUnityInterface' && { log "dex: GPBL bridge present"; break; }
done
