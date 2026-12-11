#!/bin/bash
# Shut down the test iOS simulator(s) and the emulator if 03_start_devices.sh booted it. Frees several GB of memory;
# simulators left booted by earlier runs otherwise keep using CPU. Usage: 99_stop_devices.sh [android|ios|all]
. "$(dirname "$0")/lib/common.sh"
WHICH="${1:-all}"
if [ "$WHICH" != "android" ]; then
  for u in $(xcrun simctl list devices booted | grep -E 'FBSDKUnityTest' | grep -oE '[0-9A-F-]{36}'); do
    xcrun simctl shutdown "$u" && log "shut down simulator $u"
  done
fi
if [ "$WHICH" != "ios" ] && [ -f "$FBTEST_WORKDIR/.emulator_booted_by_fbtest" ]; then
  "${A[@]}" emu kill >/dev/null 2>&1 && log "stopped emulator $FBTEST_ADB_SERIAL"
  rm -f "$FBTEST_WORKDIR/.emulator_booted_by_fbtest"
fi
