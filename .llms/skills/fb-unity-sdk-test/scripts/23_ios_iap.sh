#!/bin/bash
# iOS IAP via XCTest (FBTestIAPBridgeTests): SKTestSession with the package's FBSDKUnityStoreKit.storekit,
# buys consumable/non-consumable/subscription through the SDK's SK2 bridge, waits 90s for FB dedup, flushes events.
. "$(dirname "$0")/lib/common.sh"
R=ios_iap; reset_result $R
U="$(sim_udid)"
# Fresh install: SKTestSession restarts transaction ids at 0, and the FB SDK skips ids it already logged.
xcrun simctl uninstall "$U" "$FBTEST_IOS_BUNDLE_ID" 2>/dev/null
L="$LOGS/ios_iap.oslog"; : > "$L"
xcrun simctl spawn "$U" log stream --level debug --style compact --predicate 'process == "FBSDKUnityTest"' > "$L" 2>&1 & LP=$!
sleep 2
TEST_RUNNER_FBTEST_SKIP_ATT=1 xcodebuild test-without-building -project "$XCPROJ" -scheme Unity-iPhone -destination "platform=iOS Simulator,id=$U" \
  "${XCB_FLAGS[@]}" -only-testing:"Unity-iPhone Tests/FBTestIAPBridgeTests" > "$LOGS/ios_iap_test.log" 2>&1
sleep 3; kill $LP 2>/dev/null
redact "$L"; redact "$LOGS/ios_iap_test.log"
grep -E "Test Case .*(passed|failed)|\.m:[0-9]+: error" "$LOGS/ios_iap_test.log" | cut -c1-200 >&2
[ -n "${FBTEST_SK_INCLUDE_CONSUMABLES:-}" ] || log "NOTE: SKIncludeConsumableInAppPurchaseHistory not set -> consumable will not be auto-logged (expected)"
python3 -I "$SKILL_DIR/scripts/lib/analyze.py" ios iap "$L" "$LOGS/ios_iap_test.log" | tee -a "$RESULTS/$R.result"
