#!/bin/bash
# Android: FB.Init, app events (+upload), manual LogPurchase, Login (browser/Custom Tab) + /me.
. "$(dirname "$0")/lib/common.sh"
R=android_core; reset_result $R; reset_result android_login
android_install
android_launch ""
android_wait_log 'FBTEST\] INIT (PASS|FAIL)' 60 || log "no INIT result yet"
android_wait_log 'FBTEST\] LOGIN INFO calling' 60 || log "login did not start"
sleep 6

# Login dialog (Chrome Custom Tab on m.facebook.com). Only ever taps or types inside Chrome while its URL bar shows
# facebook.com. With a test user configured: fill the form (fields are unlabeled EditTexts; Tab to the password and
# submit with Enter), then confirm "Continue as <test user>". A session that was already in Chrome is someone
# else's (often a personal account): it's only used with FBTEST_ALLOW_EXISTING_FB_SESSION=1.
C=com.android.chrome
# First name of the test user, saved after a verified login: a later run may reuse that session ("Continue as <name>").
NAMEF="$(dirname "$FBTEST_CONFIG")/test_user_name"
known="$( [ -n "${FBTEST_TEST_USER_EMAIL:-}" ] && grep -s "^$FBTEST_TEST_USER_EMAIL " "$NAMEF" | cut -d' ' -f2-)"
login_dialog() {
  local typed=0 ui xy focus
  ui="$(mktemp)"
  for _ in $(seq 1 80); do   # ~4-6 min: the page is slow to load through the proxy on an emulator
    "${A[@]}" logcat -d | grep -qE 'FBTEST\] LOGIN (PASS|FAIL|CANCELLED)' && break
    focus="$(android_focus)"; android_ui_dump "$ui"
    if [[ "$focus" == $C/*FirstRun* ]]; then   # fresh Chrome: never sign it in to the device's Google account
      xy="$(android_ui_find "$ui" $C '^(Use without an account|No thanks|Accept & continue)$')"
      [ -n "$xy" ] && { "${A[@]}" shell input tap $xy; log "Chrome first run: dismissed a screen"; }
    elif [[ "$focus" == $C/* ]]; then
      xy="$(android_ui_find "$ui" $C '^No thanks$')"   # Chrome notifications prompt
      if [ -n "$xy" ]; then "${A[@]}" shell input tap $xy
      elif [ -n "$(android_ui_find "$ui" $C 'facebook\.com$')" ]; then
        xy="$(android_ui_find "$ui" $C '^(Continue as |Continue$)')"
        if [ -n "$xy" ] && { [ $typed = 1 ] || [ "$FBTEST_ALLOW_EXISTING_FB_SESSION" = 1 ] ||
                             { [ -n "$known" ] && grep -qF "Continue as $known\"" "$ui"; }; }; then
          "${A[@]}" shell input tap $xy; log "tapped Continue on the Facebook dialog"
        elif [ -n "$xy" ]; then
          refused=1
          log "ERROR: Chrome on the emulator already has a Facebook session (\"$(grep -oE 'Continue as [^"]+' "$ui" | head -1)\"), possibly a personal account. Not using it: ask the user, then clear it (adb shell pm clear com.android.chrome) or set FBTEST_ALLOW_EXISTING_FB_SESSION=1."
          break
        elif [ $typed = 0 ] && [[ "$focus" == *CustomTabActivity* ]] && xy="$(android_ui_find "$ui" $C '' android.widget.EditText)" && [ -n "$xy" ]; then
          if [ -z "${FBTEST_TEST_USER_EMAIL:-}" ] || [ ! -f "${FBTEST_TEST_USER_PASSWORD_FILE:-/nonexistent}" ]; then
            log "Facebook login form shown but no test user configured (scripts/set_test_user.sh <email>)"; break
          fi
          # Keystrokes sent before the field has keyboard focus are dropped: type, then check the field shows the email.
          for _ in 1 2 3; do
            "${A[@]}" shell input tap $xy; sleep 2
            "${A[@]}" shell input keycombination KEYCODE_CTRL_LEFT KEYCODE_A; "${A[@]}" shell input keyevent KEYCODE_DEL
            printf '%s' "$FBTEST_TEST_USER_EMAIL" | android_input_text; sleep 1
            android_ui_dump "$ui"; grep -qF "text=\"$FBTEST_TEST_USER_EMAIL\"" "$ui" && { typed=1; break; }
          done
          [ $typed = 1 ] || { log "ERROR: could not type into the Facebook login form"; break; }
          # Tab doesn't reach the password field and Enter doesn't submit: tap the field, then the "Log in" button.
          xy="$(android_ui_find "$ui" $C '' android.widget.EditText password)"
          [ -n "$xy" ] || { log "ERROR: no password field on the Facebook login form"; break; }
          "${A[@]}" shell input tap $xy; sleep 2
          android_input_text < "$FBTEST_TEST_USER_PASSWORD_FILE"; sleep 1
          # The keyboard covers "Log in". Back closes the keyboard, but would close the login dialog if none is shown.
          "${A[@]}" shell dumpsys input_method | grep -q 'mInputShown=true' && "${A[@]}" shell input keyevent KEYCODE_BACK
          sleep 2; android_tap_in $C '^Log in$' || log "Log in button not found"
          log "entered the test user's credentials"
        elif xy="$(android_ui_find "$ui" $C '^Not now$')" && [ -n "$xy" ]; then   # "Save your login info?"
          "${A[@]}" shell input tap $xy
        fi
      fi
    fi
    sleep 3
  done
  rm -f "$ui"
}
login_dialog
android_wait_log 'FBTEST\] LOGIN (PASS|FAIL|CANCELLED)' 45 || true
sleep 20   # let GRAPH_ME + post-login event flush complete
me="$("${A[@]}" logcat -d | grep -oE 'FBTEST\] GRAPH_ME PASS .*"name":"[^"]+"' | tail -1 | sed -E 's/.*"name":"([^" ]+).*/\1/')"
if [ -n "$me" ] && [ -n "${FBTEST_TEST_USER_EMAIL:-}" ]; then
  { grep -sv "^$FBTEST_TEST_USER_EMAIL " "$NAMEF"; echo "$FBTEST_TEST_USER_EMAIL $me"; } > "$NAMEF.tmp" && mv "$NAMEF.tmp" "$NAMEF"
fi
"${A[@]}" exec-out screencap -p > "$LOGS/android_core_final.png"
F="$(android_dump android_core)"
python3 -I "$SKILL_DIR/scripts/lib/analyze.py" android core "$F" | tee -a "$RESULTS/$R.result"
python3 -I "$SKILL_DIR/scripts/lib/analyze.py" android login "$F" | tee -a "$RESULTS/android_login.result"
[ "${refused:-0}" = 1 ] && result android_login ANDROID LOGIN_EXISTING_SESSION FAIL "Chrome on the emulator has a Facebook session that isn't the known test user; not used (clear Chrome on the emulator or set FBTEST_ALLOW_EXISTING_FB_SESSION=1, after asking the user)"
