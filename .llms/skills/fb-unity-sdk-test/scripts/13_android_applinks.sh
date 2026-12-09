#!/bin/bash
# Android App Link URLs: plain URL + App Links protocol (al_applink_data Bundle extra), cold and warm start,
# plus FetchDeferredAppLinkData. The protocol cases use the helper app in assets/applink_sender because
# `adb am start` cannot attach a nested Bundle extra.
. "$(dirname "$0")/lib/common.sh"
R=android_applinks; reset_result $R
S="$FBTEST_APPLINK_SCHEME"; PKG="$FBTEST_ANDROID_PACKAGE"
SENDER_SRC="$FBTEST_WORKDIR/applink_sender"

# ---- build/install sender helper ----
if ! "${A[@]}" shell pm list packages | grep -qx 'package:com.fbsdktest.applinksender'; then
  rsync -a "$SKILL_DIR/assets/applink_sender/" "$SENDER_SRC/"
  sed -i '' "s#__TARGET_PACKAGE__#$PKG#" "$SENDER_SRC/app/src/main/AndroidManifest.xml"
  if [ -n "$FBTEST_PROXY_HOST" ]; then
    printf 'systemProp.http.proxyHost=%s\nsystemProp.http.proxyPort=%s\nsystemProp.https.proxyHost=%s\nsystemProp.https.proxyPort=%s\n' \
      "$FBTEST_PROXY_HOST" "$FBTEST_PROXY_PORT" "$FBTEST_PROXY_HOST" "$FBTEST_PROXY_PORT" >> "$SENDER_SRC/gradle.properties"
  fi
  ( cd "$SENDER_SRC" && chmod +x gradlew && JAVA_HOME="$UNITY_JDK" ANDROID_HOME="$FBTEST_ANDROID_SDK" ./gradlew --no-daemon -q :app:assembleDebug ) > "$LOGS/sender_gradle.log" 2>&1 \
    || { tail -15 "$LOGS/sender_gradle.log" >&2; die "sender build failed"; }
  "${A[@]}" install -r "$SENDER_SRC/app/build/outputs/apk/debug/app-debug.apk" >/dev/null && log "installed applink sender"
fi

android_install
lines() { "${A[@]}" logcat -d | grep -oE "\[FBTEST\] $1.*" | sed -E 's/EAA[A-Za-z0-9]{20,}/EAA_REDACTED/g'; }
check() { # check <case> <marker> <expected-url-substring> [expect-ref]
  local l; l="$(lines "$2" | tail -1)"
  echo "  $1: ${l:0:300}" >&2
  if [[ "$l" == *"PASS url=$S://$3"* ]]; then
    local d="url ok"
    if [ -n "${4:-}" ]; then [[ "$l" == *"ref=$4 "* ]] && d="$d; ref=$4 ok" || { result $R ANDROID "APPLINK_$1" FAIL "ref missing (expected $4): ${l:0:200}"; return; }
      [[ "$l" == *"extras=null"* && "$l" == *'"extras":"{'* ]] && result $R ANDROID "APPLINK_EXTRAS_$1" WARN "IAppLinkResult.Extras is null; native sent extras as a JSON *string* (only in RawResult)"; fi
    result $R ANDROID "APPLINK_$1" PASS "$d"
  else result $R ANDROID "APPLINK_$1" FAIL "${l:-no $2 line}"; fi
}
send_al() { "${A[@]}" shell am start -n com.fbsdktest.applinksender/.SendActivity --es pkg "$PKG" --es url "$1" \
  --es target_url "https://example.com/product/42?src=fb" --es fb_ref "$2" --es promo "$3" >/dev/null; }
view() { "${A[@]}" shell "am start -W -a android.intent.action.VIEW -c android.intent.category.BROWSABLE -d '$1' $PKG" >/dev/null; }

log "case: normal launch"
android_launch applink; android_wait_log 'APPLINK_DEFERRED' 60; sleep 2
l="$(lines APPLINK_LAUNCH | tail -1)"; [[ "$l" == *"INFO url= "* ]] && result $R ANDROID APPLINK_NO_LINK PASS "empty result" || result $R ANDROID APPLINK_NO_LINK FAIL "$l"
d="$(lines APPLINK_DEFERRED | tail -1)"; [ -n "$d" ] && result $R ANDROID APPLINK_DEFERRED_API PASS "FetchDeferredAppLinkData returned (${d:24:80})" || result $R ANDROID APPLINK_DEFERRED_API FAIL "no callback"

log "case: cold plain"
"${A[@]}" shell am force-stop $PKG; "${A[@]}" logcat -c; view "$S://product/42?utm_source=cold_plain"
android_wait_log 'APPLINK_DEFERRED' 60; sleep 2; check COLD_PLAIN APPLINK_LAUNCH "product/42?utm_source=cold_plain"

log "case: cold App Links protocol"
"${A[@]}" shell am force-stop $PKG; "${A[@]}" logcat -c; send_al "$S://product/42?utm_source=cold_al" unity_ref_cold spring
android_wait_log 'APPLINK_DEFERRED' 60; sleep 2; check COLD_PROTOCOL APPLINK_LAUNCH "product/42?utm_source=cold_al" unity_ref_cold

log "case: warm plain"
android_launch applink; android_wait_log 'APPLINK_DEFERRED' 60; sleep 3; "${A[@]}" logcat -c
view "$S://promo/spring?utm_source=warm_plain"; android_wait_log 'APPLINK_RESUME' 25; sleep 2; check WARM_PLAIN APPLINK_RESUME "promo/spring?utm_source=warm_plain"

log "case: warm App Links protocol"
"${A[@]}" logcat -c; send_al "$S://promo/summer?utm_source=warm_al" unity_ref_warm summer
android_wait_log 'APPLINK_RESUME' 25; sleep 2; check WARM_PROTOCOL APPLINK_RESUME "promo/summer?utm_source=warm_al" unity_ref_warm
android_dump android_applinks >/dev/null
