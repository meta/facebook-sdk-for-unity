#!/bin/bash
# Android: FB.Init, app events (+upload), manual LogPurchase, Login (browser/Custom Tab) + /me.
. "$(dirname "$0")/lib/common.sh"
R=android_core; reset_result $R; reset_result android_login
android_install
android_launch ""
android_wait_log 'FBTEST\] INIT (PASS|FAIL)' 60 || log "no INIT result yet"
android_wait_log 'FBTEST\] LOGIN INFO calling' 60 || log "login did not start"
sleep 6

# Login dialog (Chrome Custom Tab). Existing FB web session -> "Continue as <name>". Otherwise fill test-user creds.
if ! android_wait_tap_text '^Continue as ' 20; then
  if [ -n "${FBTEST_TEST_USER_EMAIL:-}" ] && [ -f "${FBTEST_TEST_USER_PASSWORD_FILE:-/nonexistent}" ]; then
    log "no FB web session; filling test-user credentials"
    if android_tap_text '(mobile number|email|phone)'; then
      "${A[@]}" shell input text "$(printf '%s' "$FBTEST_TEST_USER_EMAIL" | sed 's/@/\\@/g')"
      android_tap_text '^Password' && "${A[@]}" shell input text "$(cat "$FBTEST_TEST_USER_PASSWORD_FILE" | sed "s/ /%s/g")"
      android_tap_text '^Log in$' || "${A[@]}" shell input keyevent KEYCODE_ENTER
      android_wait_tap_text '^(Continue as |Continue$)' 30 || true
    fi
  else
    log "no FB session and no test user configured: login cannot be completed (result will be FAIL/pending)"
  fi
fi
android_wait_log 'FBTEST\] LOGIN (PASS|FAIL|CANCELLED)' 45 || true
sleep 20   # let GRAPH_ME + post-login event flush complete
"${A[@]}" exec-out screencap -p > "$LOGS/android_core_final.png"
F="$(android_dump android_core)"
python3 -I "$SKILL_DIR/scripts/lib/analyze.py" android core "$F" | tee -a "$RESULTS/$R.result"
python3 -I "$SKILL_DIR/scripts/lib/analyze.py" android login "$F" | tee -a "$RESULTS/android_login.result"
