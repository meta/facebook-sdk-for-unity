#!/bin/bash
# Android IAP: GPBL bridge init, Play product query, consumable test purchase, FB manual + automatic purchase logging.
# Needs: bridge AAR (02_build_iap_bridge.sh), FBTEST_ANDROID_PACKAGE whose Play listing has the bridge products,
# license-tester account on the emulator. Purchases are Play *test* orders (no charge).
. "$(dirname "$0")/lib/common.sh"
P=com.android.vending   # the Play purchase sheet; taps are limited to it
play_tap() { for _ in $(seq 1 "$2"); do android_tap_in $P "$1" && return 0; sleep 1; done; return 1; }
R=android_iap; reset_result $R
android_install
android_launch iap
android_wait_log 'FBTEST\] IAP_PURCHASE' 60 || log "IAP flow did not reach purchase step"
if [ "$FBTEST_ALLOW_PLAY_TEST_PURCHASE" = "1" ]; then
  if play_tap '^(1-tap buy|Buy|Subscribe)$' 25; then
    "${A[@]}" exec-out screencap -p > "$LOGS/android_iap_sheet_after_buy.png"
    android_wait_log 'Successfully consumed purchase|Payment successful' 40 || true
    play_tap '^(Not now|No thanks|OK|Done)$' 10 || true   # dismiss Play Points upsell etc.
  else
    log "Play purchase sheet not found (not a license tester? product missing?)"
  fi
else
  log "FBTEST_ALLOW_PLAY_TEST_PURCHASE!=1: not confirming the purchase sheet"
  android_tap_in $P '^(Cancel|Close)$' || "${A[@]}" shell input keyevent KEYCODE_BACK
fi
android_wait_log 'Successfully consumed purchase' 20 || true
# Automatic purchase logging (if enabled server-side) tends to show up on lifecycle changes / after dedup windows.
"${A[@]}" shell input keyevent KEYCODE_HOME; sleep 5
"${A[@]}" shell am start -n "$FBTEST_ANDROID_PACKAGE/com.unity3d.player.UnityPlayerActivity" >/dev/null; sleep 70
F="$(android_dump android_iap)"
python3 -I "$SKILL_DIR/scripts/lib/analyze.py" android iap "$F" | tee -a "$RESULTS/$R.result"
