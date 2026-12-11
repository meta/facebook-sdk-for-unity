#!/bin/bash
# Check every input/prerequisite from SPEC.md. Exit 1 if a required item is missing.
. "$(dirname "$0")/lib/common.sh"
fail=0; warn=0
ok()   { printf '  \033[32mOK\033[0m    %-28s %s\n' "$1" "$2"; }
bad()  { printf '  \033[31mMISS\033[0m  %-28s %s\n' "$1" "$2"; fail=1; }
soft() { printf '  \033[33mWARN\033[0m  %-28s %s\n' "$1" "$2"; warn=1; }

echo "config: $FBTEST_CONFIG $( [ -f "$FBTEST_CONFIG" ] && echo '(found)' || echo '(not found; using env/defaults)')"
echo "== inputs"
if [ "$FBTEST_PACKAGE_FROM_REPO" = 1 ]; then
  _rev="$(cd "$FBTEST_REPO" && sl log -r . -T '{node|short} {desc|firstline}' 2>/dev/null | cut -c1-70)"
  [ -f "$FBTEST_REPO/Facebook.sln" ] && ok FBTEST_UNITYPACKAGE "repo: build from $FBTEST_REPO (${_rev:-?}) -> $FBTEST_UNITYPACKAGE" || bad FBTEST_UNITYPACKAGE "repo: $FBTEST_REPO is not the Unity SDK repo"
else
  [ -f "${FBTEST_UNITYPACKAGE:-/nonexistent}" ] && ok FBTEST_UNITYPACKAGE "$FBTEST_UNITYPACKAGE ($(stat -f '%Sm' -t '%Y-%m-%d %H:%M' "$FBTEST_UNITYPACKAGE"))" || bad FBTEST_UNITYPACKAGE "no ~/Downloads/FacebookSDK*.unitypackage; set FBTEST_UNITYPACKAGE=/path/to/pkg (or =repo to build from this checkout)"
fi
[ "${FB_APP_ID:-}" = "$FBTEST_DEFAULT_APP_ID" ] && _appsrc="default: IOS SDK Hackbook" || _appsrc="custom"
[[ "${FB_APP_ID:-}" =~ ^[0-9]{5,}$ ]] && ok FB_APP_ID "$FB_APP_ID ($_appsrc)" || bad FB_APP_ID "numeric Facebook App ID"
[[ "${FB_CLIENT_TOKEN:-}" =~ ^[0-9a-f]{32}$ ]] && ok FB_CLIENT_TOKEN "set (${FB_CLIENT_TOKEN:0:4}…)" || bad FB_CLIENT_TOKEN "32-hex client token (Settings > Advanced)"
if [ -n "${FB_APP_ID:-}" ] && [ -n "${FB_CLIENT_TOKEN:-}" ]; then
  r=$(curl -s --max-time 20 "https://graph.facebook.com/v19.0/$FB_APP_ID?fields=app_events_feature_bitmask,name&sdk=android&access_token=$FB_APP_ID%7C$FB_CLIENT_TOKEN")
  if echo "$r" | grep -q app_events_feature_bitmask; then
    bm=$(echo "$r" | python3 -I -c 'import json,sys; print(json.load(sys.stdin).get("app_events_feature_bitmask",0))')
    ok "app settings reachable" "bitmask=$bm"
    if (( (bm & 8) && (bm & 16) )); then ok "Android IAP auto-logging" "enabled (bits 8+16)"
    else soft "Android IAP auto-logging" "OFF for this app (bits 8/16 unset) -> Android implicit purchase events will not fire"; fi
  else soft "app settings reachable" "$(echo "$r" | sed -E "s/${FB_CLIENT_TOKEN:-x}/<CT>/g" | cut -c1-120)"; fi
fi

echo "== tools"
if [ -x "$UNITY" ]; then
  [ "$FBTEST_UNITY_VERSION" = "$FBTEST_VALIDATED_UNITY" ] && ok Unity "$FBTEST_UNITY_VERSION (validated)" || soft Unity "$FBTEST_UNITY_VERSION (skill validated on $FBTEST_VALIDATED_UNITY; new failures may be Unity-version related)"
else bad Unity "no editor with Android+iOS modules under $FBTEST_UNITY_EDITORS_DIR (install $FBTEST_VALIDATED_UNITY via Unity Hub)"; fi
[ -d "$UNITY_EDITOR_DIR/PlaybackEngines/AndroidPlayer" ] && ok "Unity Android module" "" || bad "Unity Android module" "install Android Build Support"
[ -d "$UNITY_EDITOR_DIR/PlaybackEngines/iOSSupport" ] && ok "Unity iOS module" "" || bad "Unity iOS module" "install iOS Build Support"
[ -x "$UNITY_JDK/bin/java" ] && ok "JDK (Unity OpenJDK)" "$("$UNITY_JDK/bin/java" -version 2>&1 | head -1)" || soft "JDK 17" "Unity OpenJDK missing; needed for GPBL bridge build"
[ -n "${DEVELOPER_DIR:-}" ] && [ -x "$DEVELOPER_DIR/usr/bin/xcodebuild" ] && ok Xcode "$("$DEVELOPER_DIR/usr/bin/xcodebuild" -version | head -1) ($FBTEST_XCODE)" || bad Xcode "full Xcode required (set FBTEST_XCODE)"
[ -x "$ADB" ] && ok adb "$ADB" || bad adb "Android platform-tools missing"
[ -x "$FBTEST_ANDROID_SDK/emulator/emulator" ] && ok emulator "" || bad emulator "Android emulator missing"
if [ -n "$FBTEST_AVD" ] && "$FBTEST_ANDROID_SDK/emulator/emulator" -list-avds 2>/dev/null | grep -qx "$FBTEST_AVD"; then
  img=$(_avd_image "$FBTEST_AVD")
  [[ "$img" == *playstore* ]] && ok "AVD $FBTEST_AVD" "$img" || soft "AVD $FBTEST_AVD" "not a Google Play image ($img): Play Billing tests will fail"
else bad "AVD ${FBTEST_AVD:-<none>}" "no AVD found: create one with a Google Play system image (Android Studio > Device Manager)"; fi
command -v python3 >/dev/null && ok python3 "" || bad python3 ""
if [ "$FBTEST_PACKAGE_FROM_REPO" = 1 ]; then
  [ -x "$FBTEST_UNITY_EDITORS_DIR/$FBTEST_PACKAGE_UNITY_VERSION/Unity.app/Contents/MacOS/Unity" ] && ok "package build: Unity" "$FBTEST_PACKAGE_UNITY_VERSION" || bad "package build: Unity" "$FBTEST_PACKAGE_UNITY_VERSION not installed (CI builds the package with it; or set FBTEST_PACKAGE_UNITY_VERSION)"
  for _t in mono msbuild nuget; do command -v $_t >/dev/null && ok "package build: $_t" "" || bad "package build: $_t" "install Mono (mono-project.com)"; done
  /usr/libexec/java_home -v 11 >/dev/null 2>&1 && ok "package build: JDK 11" "$(/usr/libexec/java_home -v 11)" || bad "package build: JDK 11" "needed by the Android wrapper's Gradle 7.5 (brew install openjdk@11)"
fi

echo "== optional inputs"
[ -n "${FBTEST_TEST_USER_EMAIL:-}" ] && [ -f "${FBTEST_TEST_USER_PASSWORD_FILE:-/nonexistent}" ] && ok "test user" "$FBTEST_TEST_USER_EMAIL" || soft "test user" "none -> iOS login skipped. Ask the user for a test user of app $FB_APP_ID, then: scripts/set_test_user.sh <email>"
_in_repo="$FBTEST_REPO/UnitySDK/IAP-android-wrapper"
if [ -n "${FBTEST_IAP_BRIDGE_SRC:-}" ]; then
  [ -f "$FBTEST_IAP_BRIDGE_SRC/IAPUnity/build.gradle" ] && ok "GPBL bridge source" "override: $FBTEST_IAP_BRIDGE_SRC" || bad "GPBL bridge source" "FBTEST_IAP_BRIDGE_SRC has no IAPUnity module"
elif [ -f "$_in_repo/IAPUnity/build.gradle" ]; then ok "GPBL bridge source" "repo: $_in_repo"
elif [ -f "$SKILL_DIR/assets/iap_bridge/IAPUnity/build.gradle" ]; then ok "GPBL bridge source" "vendored copy"
else bad "GPBL bridge source" "not found: run the skill from xplat/unity-sdk or set FBTEST_IAP_BRIDGE_SRC"; fi
[ -n "$FBTEST_PROXY_HOST" ] && ok proxy "$FBTEST_PROXY_HOST:$FBTEST_PROXY_PORT" || ok proxy "none"

echo "== devices"
if "${A[@]}" get-state >/dev/null 2>&1; then
  c=$("${A[@]}" shell nproc 2>/dev/null | tr -d '\r')
  [ "${c:-1}" -ge 2 ] && ok "emulator $FBTEST_ADB_SERIAL" "running ($c cores)" \
    || soft "emulator $FBTEST_ADB_SERIAL" "running with ${c:-1} core: Chrome/system ANRs likely; stop it (adb emu kill) so 03_start_devices.sh boots it with $FBTEST_EMULATOR_CORES cores"
  n=$("${A[@]}" shell dumpsys account 2>/dev/null | grep -oE 'Account \{name=[^,]+, type=com.google\}' | sort -u | wc -l | tr -d ' ')
  [ "${n:-0}" -gt 0 ] && ok "Google account on emulator" "$n signed in (must be a license tester for purchases)" || soft "Google account on emulator" "none signed in -> Play Billing unavailable"
  if "${A[@]}" shell pm list packages 2>/dev/null | grep -qx "package:$FBTEST_ANDROID_PACKAGE"; then
    soft "existing $FBTEST_ANDROID_PACKAGE" "installed; if signed with another key it must be uninstalled (FBTEST_ALLOW_UNINSTALL=1)"
  fi
else soft "emulator" "not running (scripts/03_start_devices.sh boots it)"; fi
booted=$(xcrun simctl list devices booted 2>/dev/null | grep -c FBSDKUnityTest)
[ "${booted:-0}" -le 1 ] || soft "booted test simulators" "$booted are running (leftovers use CPU): scripts/99_stop_devices.sh ios"
[ -n "$(sim_udid)" ] && ok "iOS simulator" "$(sim_udid)" || ok "iOS simulator" "not created yet (03_start_devices.sh creates ${FBTEST_IOS_DEVICE_TYPE:-the newest iPhone N} on the newest supporting runtime)"

echo
[ $fail = 0 ] && echo "preflight: OK$( [ $warn = 1 ] && echo ' (with warnings)')" || echo "preflight: missing required items"
exit $fail
