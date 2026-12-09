#!/bin/bash
# Export the iOS Xcode project from Unity (simulator SDK, arm64) and build app + test bundles for the simulator.
# Post-process (FBTestStoreKitPostProcess.cs) adds: StoreKit config + IAP XCTest, FBTestUITests target (login/app links),
# get-task-allow entitlement, ATT prompt (FBTEST_ENABLE_ATT), SKIncludeConsumableInAppPurchaseHistory (FBTEST_SK_INCLUDE_CONSUMABLES).
. "$(dirname "$0")/lib/common.sh"
need FB_APP_ID FB_CLIENT_TOKEN
U="$(sim_udid)"; [ -n "$U" ] || die "no simulator; run 03_start_devices.sh ios"
rsync -a "$SKILL_DIR/assets/unity/FBTest/" "$PROJECT/Assets/FBTest/"   # keep project harness == skill harness
unity_batch iOS FBTestBuild.BuildIOS build_ios || die "Unity iOS export failed (see $LOGS/build_ios.log)"
log "xcodebuild build-for-testing (resolves facebook-ios-sdk Swift package; first run takes a few minutes)"
xcodebuild build-for-testing -project "$XCPROJ" -scheme Unity-iPhone -configuration Debug \
  -destination "platform=iOS Simulator,id=$U" "${XCB_FLAGS[@]}" "${XCB_SIGN[@]}" > "$LOGS/xcodebuild_ios.log" 2>&1
grep -E '^\*\* | error:|facebook-ios-sdk @' "$LOGS/xcodebuild_ios.log" | sort -u | head -10 >&2
grep -q 'TEST BUILD SUCCEEDED' "$LOGS/xcodebuild_ios.log" || die "iOS build failed (see $LOGS/xcodebuild_ios.log)"
PL="$BUILD_DIR/ios/Info.plist"
log "Info.plist URL schemes: $(/usr/libexec/PlistBuddy -c 'Print :CFBundleURLTypes:0:CFBundleURLSchemes' "$PL" | tr -s ' \n' ' ')"
/usr/libexec/PlistBuddy -c 'Print :FacebookAppID' "$PL" >/dev/null && log "Info.plist FacebookAppID set"
