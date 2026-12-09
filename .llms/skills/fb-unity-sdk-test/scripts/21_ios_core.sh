#!/bin/bash
# iOS: FB.Init, app events (+upload), manual LogPurchase (precision + dedup-delayed upload).
. "$(dirname "$0")/lib/common.sh"
R=ios_core; reset_result $R
U="$(sim_udid)"; APP="$BUILD_DIR/ios_dd/Build/Products/Debug-iphonesimulator/FBSDKUnityTest.app"
[ -d "$APP" ] || die "build first (20_ios_build.sh)"
xcrun simctl install "$U" "$APP"; xcrun simctl terminate "$U" "$FBTEST_IOS_BUNDLE_ID" 2>/dev/null
O="$LOGS/ios_core.out"; E="$LOGS/ios_core.err"; rm -f "$O" "$E"
# "applink" mode would stop before events; use default mode (login prompt may appear and is ignored).
SIMCTL_CHILD_FBTEST_SKIP_ATT=1 xcrun simctl launch --stdout="$O" --stderr="$E" "$U" "$FBTEST_IOS_BUNDLE_ID" >/dev/null || die "launch failed"
log "waiting 100s (iOS holds manual purchase events ~60-90s for manual/implicit dedup before upload)"
sleep 100
xcrun simctl io "$U" screenshot "$LOGS/ios_core.png" >/dev/null 2>&1
xcrun simctl terminate "$U" "$FBTEST_IOS_BUNDLE_ID" 2>/dev/null
cat "$O" "$E" > "$LOGS/ios_core.log" 2>/dev/null; redact "$LOGS/ios_core.log"
python3 -I "$SKILL_DIR/scripts/lib/analyze.py" ios core "$LOGS/ios_core.log" | tee -a "$RESULTS/$R.result"
