#!/bin/bash
# iOS login via XCUITest (FBTestLoginUITests): ATT Allow -> system sign-in prompt -> web form (test user) -> consent.
# With ATT allowed this exercises Classic Login (m.facebook.com); with FBTEST_ENABLE_ATT=0 it is Limited Login.
. "$(dirname "$0")/lib/common.sh"
R=ios_login; reset_result $R
need FBTEST_TEST_USER_EMAIL FBTEST_TEST_USER_PASSWORD_FILE
[ -f "$FBTEST_TEST_USER_PASSWORD_FILE" ] || die "password file missing"
U="$(sim_udid)"
xcrun simctl uninstall "$U" "$FBTEST_IOS_BUNDLE_ID" 2>/dev/null   # fresh ATT decision + no cached token
L="$LOGS/ios_login.oslog"; : > "$L"
xcrun simctl spawn "$U" log stream --level debug --style compact --predicate 'process == "FBSDKUnityTest" OR process == "FBTestUITests-Runner"' > "$L" 2>&1 & LP=$!
sleep 2
TEST_RUNNER_FB_TEST_EMAIL="$FBTEST_TEST_USER_EMAIL" TEST_RUNNER_FB_TEST_PASSWORD="$(cat "$FBTEST_TEST_USER_PASSWORD_FILE")" \
TEST_RUNNER_FBTEST_SHOT_DIR="$LOGS/ios_login_shots" \
  xcodebuild test-without-building -project "$XCPROJ" -scheme Unity-iPhone -destination "platform=iOS Simulator,id=$U" \
  "${XCB_FLAGS[@]}" -only-testing:"FBTestUITests/FBTestLoginUITests" > "$LOGS/ios_login_test.log" 2>&1
rc=$?; sleep 3; kill $LP 2>/dev/null
redact "$L"; redact "$LOGS/ios_login_test.log"
grep -E "Test Case .*(passed|failed)|\.m:[0-9]+: error" "$LOGS/ios_login_test.log" | cut -c1-200 >&2
grep -oE '\[FBTEST\] UITEST [^"]*' "$L" | awk '!s[$0]++' | cut -c1-160 >&2
[ $rc = 0 ] && result $R IOS LOGIN_UI_AUTOMATION PASS "XCUITest completed" || result $R IOS LOGIN_UI_AUTOMATION FAIL "XCUITest failed (screens: $LOGS/ios_login_shots)"
python3 -I "$SKILL_DIR/scripts/lib/analyze.py" ios login "$L" "$LOGS/ios_login_test.log" | tee -a "$RESULTS/$R.result"
log "NOTE: xcresult bundles under $BUILD_DIR/ios_dd/Logs/Test may record typed text; delete them if sharing."
