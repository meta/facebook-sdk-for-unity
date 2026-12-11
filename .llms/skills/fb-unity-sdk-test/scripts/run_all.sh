#!/bin/bash
# Run the whole suite. Usage: run_all.sh [android|ios|all] [--skip-setup]
# FBTEST_UNITYPACKAGE=repo builds the package from this checkout first (skipped with --skip-setup).
# Each step is independent; a failing step is recorded and the run continues.
. "$(dirname "$0")/lib/common.sh"
D="$(dirname "$0")"; WHICH="${1:-all}"; SKIP_SETUP=0; [ "${2:-}" = "--skip-setup" ] && SKIP_SETUP=1
step() { log "===== $1"; bash "$D/$1" "${@:2}" || log "step $1 exited non-zero (continuing)"; }

bash "$D/00_preflight.sh" || die "preflight failed; fix the MISS items (see SPEC.md)"
rm -f "$RESULTS"/*.result
if [ $SKIP_SETUP = 0 ]; then
  if [ "$FBTEST_PACKAGE_FROM_REPO" = 1 ]; then
    log "===== build_unitypackage.sh"; bash "$D/build_unitypackage.sh" || die "package build failed; nothing to test"
  fi
  step 01_setup_project.sh
  step 02_build_iap_bridge.sh
fi
step 03_start_devices.sh "$WHICH"
if [ "$WHICH" != "ios" ]; then
  step 10_android_build.sh
  step 11_android_core_login.sh
  step 12_android_iap.sh
  step 13_android_applinks.sh
fi
if [ "$WHICH" != "android" ]; then
  step 20_ios_build.sh
  step 21_ios_core.sh
  if [ -n "${FBTEST_TEST_USER_EMAIL:-}" ]; then step 22_ios_login.sh; else echo "IOS LOGIN SKIP no test user configured (scripts/set_test_user.sh <email>)" > "$RESULTS/ios_login.result"; fi
  step 23_ios_iap.sh
  step 24_ios_applinks.sh
fi
bash "$D/90_report.sh"
[ "$FBTEST_KEEP_DEVICES" = 1 ] || bash "$D/99_stop_devices.sh" "$WHICH"
