#!/bin/bash
# Shared setup for fb-unity-sdk-test scripts. Source it: . "$(dirname "$0")/lib/common.sh"
# Variables defined here are used by the scripts that source this file.
# shellcheck disable=SC2034
set -u

SKILL_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"   # -P: resolve symlinked installs to the repo
FBTEST_CONFIG="${FBTEST_CONFIG:-$HOME/.config/fb-unity-sdk-test/config.env}"
if [ -f "$FBTEST_CONFIG" ]; then
  _saved="$(env | grep -E '^(FBTEST_|FB_APP_ID=|FB_CLIENT_TOKEN=)' | sed 's/^/export /; s/=/="/; s/$/"/')"
  set -a
  # shellcheck source=/dev/null
  . "$FBTEST_CONFIG"
  set +a
  eval "$_saved"   # caller-provided env overrides config values
  unset _saved
fi

# ---- defaults (every input is optional; see SPEC.md) ----
# Default app: the shared "IOS SDK Hackbook" test app. Its client token is not a secret (it ships in every app
# binary built for the app). Override both together to test with another app.
FBTEST_DEFAULT_APP_ID="421415891237674"
FBTEST_DEFAULT_CLIENT_TOKEN="73a6ae93869886362007649824bf98f8"
if [ -z "${FB_APP_ID:-}" ]; then
  [ -n "${FB_CLIENT_TOKEN:-}" ] && { echo "[fbtest] ERROR: FB_CLIENT_TOKEN set without FB_APP_ID" >&2; exit 1; }
  FB_APP_ID="$FBTEST_DEFAULT_APP_ID"; FB_CLIENT_TOKEN="$FBTEST_DEFAULT_CLIENT_TOKEN"
elif [ -z "${FB_CLIENT_TOKEN:-}" ] && [ "$FB_APP_ID" = "$FBTEST_DEFAULT_APP_ID" ]; then
  FB_CLIENT_TOKEN="$FBTEST_DEFAULT_CLIENT_TOKEN"
fi

: "${FBTEST_WORKDIR:=$HOME/FBSDKTest}"
FBTEST_REPO="$(cd "$SKILL_DIR/../../.." 2>/dev/null && pwd -P)"   # <repo>/.llms/skills/<skill>

# Package under test: newest FacebookSDK*.unitypackage in ~/Downloads. FBTEST_UNITYPACKAGE=repo builds it from this
# checkout instead (build_unitypackage.sh), with the Unity version CI builds packages with.
# The flag is exported because steps run by run_all.sh inherit FBTEST_UNITYPACKAGE already rewritten to the path.
if [ "${FBTEST_UNITYPACKAGE:-}" = "repo" ] || [ "${FBTEST_PACKAGE_FROM_REPO:-0}" = 1 ]; then
  export FBTEST_PACKAGE_FROM_REPO=1
  FBTEST_UNITYPACKAGE="$FBTEST_WORKDIR/package/facebook-unity-sdk.unitypackage"
else
  FBTEST_PACKAGE_FROM_REPO=0
  [ -n "${FBTEST_UNITYPACKAGE:-}" ] || FBTEST_UNITYPACKAGE="$(ls -t "$HOME"/Downloads/FacebookSDK*.unitypackage 2>/dev/null | head -1)"
fi
: "${FBTEST_PACKAGE_UNITY_VERSION:=2021.3.33f1}"
: "${FBTEST_UNITY_EDITORS_DIR:=/Applications/Unity/Hub/Editor}"
# Unity: the validated version if installed, else the newest final (fN) release with Android + iOS modules.
FBTEST_VALIDATED_UNITY="6000.3.29f1"
if [ -z "${FBTEST_UNITY_VERSION:-}" ]; then
  _has_mods() { [ -d "$FBTEST_UNITY_EDITORS_DIR/$1/PlaybackEngines/AndroidPlayer" ] && [ -d "$FBTEST_UNITY_EDITORS_DIR/$1/PlaybackEngines/iOSSupport" ]; }
  if _has_mods "$FBTEST_VALIDATED_UNITY"; then FBTEST_UNITY_VERSION="$FBTEST_VALIDATED_UNITY"
  else
    for _v in $(for _d in "$FBTEST_UNITY_EDITORS_DIR"/*; do _b="${_d##*/}"; [[ "$_b" =~ ^[0-9.]+f[0-9]+$ ]] && echo "$_b"; done | sort -V -r); do
      _has_mods "$_v" && { FBTEST_UNITY_VERSION="$_v"; break; }
    done
  fi
  : "${FBTEST_UNITY_VERSION:=$FBTEST_VALIDATED_UNITY}"   # preflight reports it missing
  unset -f _has_mods; unset _v _d _b
fi

: "${FBTEST_ANDROID_SDK:=$HOME/Library/Android/sdk}"
# AVD: first one with a Google Play image (needed for Play Billing), else the first AVD.
_avd_image() {
  local d; d=$(grep -E '^path=' "$HOME/.android/avd/$1.ini" 2>/dev/null | cut -d= -f2-); d="${d:-$HOME/.android/avd/$1.avd}"
  grep -E '^image.sysdir' "$d/config.ini" 2>/dev/null | cut -d= -f2 | tr -d ' '
}
if [ -z "${FBTEST_AVD:-}" ]; then
  _avds="$("$FBTEST_ANDROID_SDK/emulator/emulator" -list-avds 2>/dev/null | grep -v '^INFO')"
  for _a in $_avds; do [[ "$(_avd_image "$_a")" == *playstore* ]] && { FBTEST_AVD="$_a"; break; }; done
  : "${FBTEST_AVD:=$(echo "$_avds" | head -1)}"
  unset _avds _a
fi
# adb serial: the first running emulator, else the default first-emulator serial.
if [ -z "${FBTEST_ADB_SERIAL:-}" ]; then
  FBTEST_ADB_SERIAL="$("$FBTEST_ANDROID_SDK/platform-tools/adb" devices 2>/dev/null | awk '$1 ~ /^emulator-/ && $2 == "device" {print $1; exit}')"
  : "${FBTEST_ADB_SERIAL:=emulator-5554}"
fi
# iOS device type: empty = auto (03_start_devices.sh picks the newest plain "iPhone N" an installed runtime supports).
: "${FBTEST_IOS_DEVICE_TYPE:=}"
: "${FBTEST_ANDROID_PACKAGE:=com.facebook.adssdk.coffeeshop}"
: "${FBTEST_APPLINK_SCHEME:=fbunitytest}"
: "${FBTEST_ENABLE_ATT:=1}"
: "${FBTEST_SK_INCLUDE_CONSUMABLES:=1}"
: "${FBTEST_STRIP_FB_CONTENT_PROVIDER:=1}"
: "${FBTEST_ALLOW_UNINSTALL:=0}"
: "${FBTEST_ALLOW_PLAY_TEST_PURCHASE:=0}"
FBTEST_IOS_BUNDLE_ID="com.fbsdk.unitytest"   # harness constant (FBTestBuild.cs + XCUITests)

PROJECT="$FBTEST_WORKDIR/FBUnityTestApp"
BUILD_DIR="$FBTEST_WORKDIR/build"
RESULTS="$FBTEST_WORKDIR/results"
LOGS="$FBTEST_WORKDIR/logs"
mkdir -p "$FBTEST_WORKDIR" "$RESULTS" "$LOGS"

UNITY_EDITOR_DIR="$FBTEST_UNITY_EDITORS_DIR/$FBTEST_UNITY_VERSION"
UNITY="$UNITY_EDITOR_DIR/Unity.app/Contents/MacOS/Unity"
UNITY_JDK="$UNITY_EDITOR_DIR/PlaybackEngines/AndroidPlayer/OpenJDK"

# Xcode: xcode-select may point at CommandLineTools even when full Xcode is installed.
if [ -z "${FBTEST_XCODE:-}" ]; then
  FBTEST_XCODE="$(ls -d /Applications/Xcode*.app 2>/dev/null | sort -V | tail -1)"
fi
[ -n "$FBTEST_XCODE" ] && export DEVELOPER_DIR="$FBTEST_XCODE/Contents/Developer"

ADB="$FBTEST_ANDROID_SDK/platform-tools/adb"
AAPT="$(ls -d "$FBTEST_ANDROID_SDK"/build-tools/*/aapt 2>/dev/null | sort -V | tail -1)"
A=("$ADB" -s "$FBTEST_ADB_SERIAL")

# Proxy: derive from HTTPS_PROXY if not configured.
if [ -z "${FBTEST_PROXY_HOST:-}" ] && [ -n "${HTTPS_PROXY:-${https_proxy:-}}" ]; then
  _p="${HTTPS_PROXY:-${https_proxy:-}}"; _p="${_p#*://}"; _p="${_p%%/*}"
  FBTEST_PROXY_HOST="${_p%%:*}"; FBTEST_PROXY_PORT="${_p##*:}"
fi
export FBTEST_PROXY_HOST="${FBTEST_PROXY_HOST:-}" FBTEST_PROXY_PORT="${FBTEST_PROXY_PORT:-}"
export FB_APP_ID="${FB_APP_ID:-}" FB_CLIENT_TOKEN="${FB_CLIENT_TOKEN:-}"
export FBTEST_ANDROID_PACKAGE FBTEST_APPLINK_SCHEME FBTEST_ENABLE_ATT FBTEST_STRIP_FB_CONTENT_PROVIDER
[ "$FBTEST_SK_INCLUDE_CONSUMABLES" = "1" ] && export FBTEST_SK_INCLUDE_CONSUMABLES=1 || unset FBTEST_SK_INCLUDE_CONSUMABLES

XCB_FLAGS=(-derivedDataPath "$BUILD_DIR/ios_dd" -IDEPackageSupportDisableManifestSandbox=YES -IDEPackageSupportDisablePluginExecutionSandbox=YES)
XCB_SIGN=(CODE_SIGN_IDENTITY=- CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM= PROVISIONING_PROFILE_SPECIFIER= ARCHS=arm64)
XCPROJ="$BUILD_DIR/ios/Unity-iPhone.xcodeproj"

# ---- helpers ----
log()  { printf '\033[1m[fbtest]\033[0m %s\n' "$*" >&2; }
die()  { log "ERROR: $*"; exit 1; }
need() { for v in "$@"; do [ -n "${!v:-}" ] || die "missing required config: $v (see SPEC.md)"; done; }

# result <file> <PLATFORM> <AREA> <STATUS> <detail...>
result() { local f="$RESULTS/$1.result"; shift; local line="$1 $2 $3 ${*:4}"; echo "$line" >> "$f"; echo "  -> $line" >&2; }
reset_result() { : > "$RESULTS/$1.result"; }

# Redact secrets from a log file in place.
redact() {
  local f="$1" pw=""
  [ -n "${FBTEST_TEST_USER_PASSWORD_FILE:-}" ] && [ -f "$FBTEST_TEST_USER_PASSWORD_FILE" ] && pw="$(cat "$FBTEST_TEST_USER_PASSWORD_FILE")"
  python3 -I - "$f" "${FB_CLIENT_TOKEN:-}" "$pw" <<'PY'
import re, sys
f, ct, pw = sys.argv[1], sys.argv[2], sys.argv[3]
s = open(f, errors="replace").read()
s = re.sub(r"EAA[A-Za-z0-9]{20,}", "EAA_REDACTED", s)
if ct: s = s.replace(ct, "<CLIENT_TOKEN>")
if pw: s = s.replace(pw, "<PASSWORD>")
s = re.sub(r"[A-Za-z0-9._%+-]+@gmail\.com", "***@gmail.com", s)
s = re.sub(r"(purchaseToken|purchase_token|token )[A-Za-z0-9._-]{20,}", r"\1<TOKEN>", s)
open(f, "w").write(s)
PY
}

unity_batch() { # unity_batch <buildTarget> <method> <logname>
  "$UNITY" -batchmode -quit -projectPath "$PROJECT" -buildTarget "$1" -executeMethod "$2" -logFile "$LOGS/$3.log"
  local rc=$?
  grep -E '\[FBTESTBUILD\]|error CS' "$LOGS/$3.log" | sort -u >&2
  return $rc
}

sim_udid() { cat "$FBTEST_WORKDIR/sim_udid" 2>/dev/null; }

# Android: tap the first UI node whose text/content-desc matches a regex (uses uiautomator dump).
android_tap_text() {
  local rx="$1" tmp xy
  tmp="$(mktemp)"
  "${A[@]}" exec-out uiautomator dump /dev/tty > "$tmp" 2>/dev/null
  xy="$(python3 -I - "$rx" "$tmp" <<'PY'
import re, sys
rx = re.compile(sys.argv[1], re.I)
xml = open(sys.argv[2], errors="replace").read()
for m in re.finditer(r'<node [^>]*>', xml):
    n = m.group(0)
    t = re.search(r'text="([^"]*)"', n); d = re.search(r'content-desc="([^"]*)"', n)
    label = (t.group(1) if t else "") or (d.group(1) if d else "")
    if label and rx.search(label):
        b = re.search(r'bounds="\[(\d+),(\d+)\]\[(\d+),(\d+)\]"', n)
        if b:
            x1, y1, x2, y2 = map(int, b.groups()); print((x1 + x2) // 2, (y1 + y2) // 2); break
PY
)"
  rm -f "$tmp"
  [ -n "$xy" ] || return 1
  "${A[@]}" shell input tap $xy; log "tapped '$rx' at $xy"; return 0
}

android_wait_tap_text() { # android_wait_tap_text <regex> <timeout_s>
  for _ in $(seq 1 "${2:-20}"); do android_tap_text "$1" && return 0; sleep 1; done; return 1
}

# Install the test APK, handling the failure modes seen in practice.
android_install() {
  local out
  "$ADB" start-server >/dev/null 2>&1; "${A[@]}" wait-for-device
  out="$("${A[@]}" install -r "$BUILD_DIR/fbtest.apk" 2>&1)"
  if echo "$out" | grep -qE 'daemon not running|device offline|no devices'; then
    sleep 3; "${A[@]}" wait-for-device; out="$("${A[@]}" install -r "$BUILD_DIR/fbtest.apk" 2>&1)"
  fi
  if echo "$out" | grep -qE 'INSTALL_FAILED_UPDATE_INCOMPATIBLE|signatures do not match'; then
    [ "$FBTEST_ALLOW_UNINSTALL" = "1" ] || die "$FBTEST_ANDROID_PACKAGE is installed with a different signing key. Re-run with FBTEST_ALLOW_UNINSTALL=1 (after the user agrees) to replace it."
    log "uninstalling existing $FBTEST_ANDROID_PACKAGE (different signature)"; "${A[@]}" uninstall "$FBTEST_ANDROID_PACKAGE" >/dev/null
    out="$("${A[@]}" install -r "$BUILD_DIR/fbtest.apk" 2>&1)"
  fi
  if echo "$out" | grep -q CONFLICTING_PROVIDER; then
    die "provider authority clash with another app using the same App ID: rebuild with FBTEST_STRIP_FB_CONTENT_PROVIDER=1. ($out)"
  fi
  echo "$out" | grep -q Success || die "install failed: $out"
  log "installed $FBTEST_ANDROID_PACKAGE"
}

android_launch() { # android_launch [fbtest_mode]
  "${A[@]}" shell am force-stop "$FBTEST_ANDROID_PACKAGE"
  "${A[@]}" logcat -c
  if [ -n "${1:-}" ]; then "${A[@]}" shell am start -n "$FBTEST_ANDROID_PACKAGE/com.unity3d.player.UnityPlayerActivity" --es fbtest_mode "$1" >/dev/null
  else "${A[@]}" shell am start -n "$FBTEST_ANDROID_PACKAGE/com.unity3d.player.UnityPlayerActivity" >/dev/null; fi
}
android_wait_log() { for _ in $(seq 1 "${2:-60}"); do "${A[@]}" logcat -d | grep -qE "$1" && return 0; sleep 1; done; return 1; }
android_dump() { "${A[@]}" logcat -d > "$LOGS/$1.logcat"; redact "$LOGS/$1.logcat"; echo "$LOGS/$1.logcat"; }
