#!/bin/bash
# Boot the Android emulator (+ route it through the proxy) and boot the test iOS simulator (created once, then reused).
# scripts/99_stop_devices.sh shuts them down; run_all.sh does that at the end unless FBTEST_KEEP_DEVICES=1.
. "$(dirname "$0")/lib/common.sh"
WHICH="${1:-all}"   # all | android | ios

if [ "$WHICH" != "ios" ]; then
  if ! "${A[@]}" get-state >/dev/null 2>&1; then
    # A killed emulator can leave its AVD locked ("Running multiple emulators with the same AVD"); the locks are
    # stale only if no emulator process uses the AVD.
    pgrep -f "qemu-system.*-avd $FBTEST_AVD( |$)" >/dev/null || rm -f "$(_avd_dir "$FBTEST_AVD")"/*.lock
    # Explicit cores/memory: AVDs created with 1 core can't run Android 15+ with Play services without constant
    # ANRs (Chrome hangs on the login page).
    log "booting emulator $FBTEST_AVD ($FBTEST_EMULATOR_CORES cores, $FBTEST_EMULATOR_MEMORY_MB MB)"
    nohup "$FBTEST_ANDROID_SDK/emulator/emulator" -avd "$FBTEST_AVD" -cores "$FBTEST_EMULATOR_CORES" -memory "$FBTEST_EMULATOR_MEMORY_MB" \
      -no-snapshot-save -no-audio -no-boot-anim > "$LOGS/emulator.log" 2>&1 &
    touch "$FBTEST_WORKDIR/.emulator_booted_by_fbtest"
    "${A[@]}" wait-for-device
    for _ in $(seq 1 120); do [ "$("${A[@]}" shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = "1" ] && break; sleep 2; done
  else
    n="$("${A[@]}" shell nproc 2>/dev/null | tr -d '\r')"
    [ "${n:-1}" -lt 2 ] && log "WARNING: the running emulator has ${n:-1} CPU core: expect ANRs and Chrome hangs. Stop it (adb emu kill) and rerun to boot it with $FBTEST_EMULATOR_CORES cores."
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
    U=""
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
    NAME="FBSDKUnityTest-${FBTEST_IOS_DEVICE_TYPE// /}"
    # Reuse a simulator from an earlier run (another FBTEST_WORKDIR) instead of piling up new ones.
    U=$(xcrun simctl list devices -j | python3 -I -c '
import json, sys
for d in json.load(sys.stdin)["devices"].get(sys.argv[2], []):
    if d["name"] == sys.argv[1] and d.get("isAvailable"): print(d["udid"]); break' "$NAME" "$RT")
    if [ -n "$U" ]; then log "reusing simulator $U ($NAME, $RT)"
    else
      U=$(xcrun simctl create "$NAME" "$FBTEST_IOS_DEVICE_TYPE" "$RT") || die "simctl create failed"
      log "created simulator $U ($FBTEST_IOS_DEVICE_TYPE, $RT)"
    fi
    echo "$U" > "$FBTEST_WORKDIR/sim_udid"
  fi
  xcrun simctl boot "$U" 2>/dev/null; xcrun simctl bootstatus "$U" -b >/dev/null 2>&1
  log "simulator ready: $U"
fi
