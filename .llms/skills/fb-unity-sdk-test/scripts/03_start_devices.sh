#!/bin/bash
# Boot the Android emulator (+ route it through the proxy) and create/boot a dedicated iOS simulator.
. "$(dirname "$0")/lib/common.sh"
WHICH="${1:-all}"   # all | android | ios

if [ "$WHICH" != "ios" ]; then
  if ! "${A[@]}" get-state >/dev/null 2>&1; then
    log "booting emulator $FBTEST_AVD"
    nohup "$FBTEST_ANDROID_SDK/emulator/emulator" -avd "$FBTEST_AVD" -no-snapshot-save -no-audio -no-boot-anim > "$LOGS/emulator.log" 2>&1 &
    "${A[@]}" wait-for-device
    for _ in $(seq 1 120); do [ "$("${A[@]}" shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = "1" ] && break; sleep 2; done
  fi
  if [ -n "$FBTEST_PROXY_HOST" ]; then
    host="$FBTEST_PROXY_HOST"; [[ "$host" == localhost || "$host" == 127.0.0.1 ]] && host=10.0.2.2   # host loopback as seen from emulator
    "${A[@]}" shell settings put global http_proxy "$host:$FBTEST_PROXY_PORT"
    log "emulator proxy -> $host:$FBTEST_PROXY_PORT (undo: adb shell settings put global http_proxy :0)"
  fi
  log "emulator ready: $FBTEST_ADB_SERIAL"
fi

if [ "$WHICH" != "android" ]; then
  U="$(sim_udid)"
  if [ -z "$U" ] || ! xcrun simctl list devices | grep -q "$U"; then
    # Pick <device type>\t<runtime>. Device type: FBTEST_IOS_DEVICE_TYPE, else the newest plain "iPhone N"
    # (avoids odd types like "iPhone Duo" that screenshot black). Runtime: FBTEST_IOS_RUNTIME, else the newest
    # available iOS runtime supporting that type.
    PICK=$(xcrun simctl list runtimes -j | python3 -I -c '
import json, re, sys
want_dt, want_rt = sys.argv[1], sys.argv[2]
ver = lambda r: [int(x) for x in r["version"].split(".")]
rts = [r for r in json.load(sys.stdin)["runtimes"] if r.get("isAvailable") and r["platform"] == "iOS"]
if want_rt: rts = [r for r in rts if r["identifier"] == want_rt]
def types(r): return {d["name"] for d in r.get("supportedDeviceTypes", [])}
if want_dt: dt = want_dt
else:
    plain = {n for r in rts for n in types(r) if re.fullmatch(r"iPhone \d+", n)}
    dt = max(plain, key=lambda n: int(n.split()[1]), default="")
ok = sorted((r for r in rts if dt in types(r)), key=ver)
print(dt + "\t" + (ok[-1]["identifier"] if dt and ok else ""))' "$FBTEST_IOS_DEVICE_TYPE" "${FBTEST_IOS_RUNTIME:-}")
    FBTEST_IOS_DEVICE_TYPE="${PICK%%$'\t'*}"; RT="${PICK#*$'\t'}"
    [ -n "$RT" ] || die "no installed iOS runtime supports '${FBTEST_IOS_DEVICE_TYPE:-any iPhone N}' (set FBTEST_IOS_DEVICE_TYPE / FBTEST_IOS_RUNTIME, or install a runtime in Xcode > Settings > Components)"
    U=$(xcrun simctl create "FBSDKUnityTest-${FBTEST_IOS_DEVICE_TYPE// /}" "$FBTEST_IOS_DEVICE_TYPE" "$RT") || die "simctl create failed"
    echo "$U" > "$FBTEST_WORKDIR/sim_udid"
    log "created simulator $U ($FBTEST_IOS_DEVICE_TYPE, $RT)"
  fi
  xcrun simctl boot "$U" 2>/dev/null; xcrun simctl bootstatus "$U" -b >/dev/null 2>&1
  log "simulator ready: $U"
fi
