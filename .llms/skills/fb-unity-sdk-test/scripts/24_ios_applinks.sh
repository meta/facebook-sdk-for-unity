#!/bin/bash
# iOS App Link URLs. Case 1 (no link) via simctl; cases 2-5 via XCUITest (FBTestAppLinkUITests), because iOS shows an
# "Open in <app>?" prompt for custom schemes. Do NOT use `simctl openurl` directly: unanswered prompts queue up and
# shift later results by one (reboot the simulator to clear them).
. "$(dirname "$0")/lib/common.sh"
R=ios_applinks; reset_result $R
U="$(sim_udid)"; S="$FBTEST_APPLINK_SCHEME"; B="$FBTEST_IOS_BUNDLE_ID"
ALDATA=$(python3 -I -c 'import json,urllib.parse; print(urllib.parse.quote(json.dumps({"target_url":"https://example.com/product/42?src=fb","extras":{"fb_ref":"unity_ref_ios","promo":"spring"},"referer_data":{"fb_ref":"unity_ref_ios"},"referer_app_link":{"url":"fb://feed","app_name":"Facebook"},"version":"1.0"},separators=(",",":")),safe=""))')
xcrun simctl install "$U" "$BUILD_DIR/ios_dd/Build/Products/Debug-iphonesimulator/FBSDKUnityTest.app"

L="$LOGS/ios_applinks.oslog"; : > "$L"
xcrun simctl spawn "$U" log stream --level debug --style compact --predicate 'process == "FBSDKUnityTest" OR process == "FBTestUITests-Runner"' > "$L" 2>&1 & LP=$!
sleep 2
xcrun simctl terminate "$U" "$B" 2>/dev/null
SIMCTL_CHILD_FBTEST_SKIP_ATT=1 SIMCTL_CHILD_FBTEST_MODE=applink xcrun simctl launch "$U" "$B" >/dev/null; sleep 15
TEST_RUNNER_FBTEST_ALDATA="$ALDATA" TEST_RUNNER_FBTEST_APPLINK_SCHEME="$S" \
  xcodebuild test-without-building -project "$XCPROJ" -scheme Unity-iPhone -destination "platform=iOS Simulator,id=$U" \
  "${XCB_FLAGS[@]}" -only-testing:"FBTestUITests/FBTestAppLinkUITests" > "$LOGS/ios_applinks_test.log" 2>&1
sleep 2; kill $LP 2>/dev/null; redact "$L"
grep -E "Test Case .*(passed|failed)" "$LOGS/ios_applinks_test.log" >&2

python3 -I - "$L" "$S" <<'PY' | tee -a "$RESULTS/$R.result"
import re, sys
text = open(sys.argv[1], errors="replace").read(); S = sys.argv[2]
lines = [l for l in text.splitlines() if "[FBTEST]" in l]
def body(l): return l.split("[FBTEST] ", 1)[1]
# case 1: first APPLINK_LAUNCH before any UITEST CASE
first_case = next((i for i, l in enumerate(lines) if "UITEST CASE" in l), len(lines))
pre = [body(l) for l in lines[:first_case] if "APPLINK_" in l]
l1 = next((b for b in pre if b.startswith("APPLINK_LAUNCH")), "")
print("IOS APPLINK_NO_LINK", "PASS" if "INFO url= " in l1 else "FAIL", l1[:160] or "no launch result")
d = next((b for b in pre if b.startswith("APPLINK_DEFERRED")), "")
print("IOS APPLINK_DEFERRED_API", "PASS" if d else "FAIL", "FetchDeferredAppLinkData returned" if d else "no callback")
expect = {"2_cold_plain": ("APPLINK_LAUNCH", "product/42?utm_source=cold_plain", False),
          "3_cold_al": ("APPLINK_LAUNCH", "product/42?al_applink_data=", True),
          "4_warm_plain": ("APPLINK_RESUME", "promo/spring?utm_source=warm_plain", False),
          "5_warm_al": ("APPLINK_RESUME", "promo/summer?al_applink_data=", True)}
cur = None; seen = {}
for l in lines:
    b = body(l)
    m = re.search(r"UITEST CASE (\S+)", b)
    if m: cur = m.group(1); continue
    if cur and b.startswith("APPLINK_") and " PASS " in b: seen.setdefault(cur, b)
for case, (marker, sub, proto) in expect.items():
    b = seen.get(case, "")
    name = "APPLINK_" + case.upper()
    if not b: print("IOS", name, "FAIL", "no APPLINK result for case"); continue
    ok_url = f"url={S}://{sub}" in b
    ok_marker = b.startswith(marker)
    det = []
    if not ok_marker: det.append(f"got {b.split()[0]} (expected {marker}: app was relaunched, not resumed)")
    if proto:
        det.append("target_url ok" if "target_url=https://example.com/product/42" in b else "target_url missing")
        det.append("extras ok" if "extras={" in b else "extras missing")
        if "ref= " in b: print("IOS", "APPLINK_REF_" + case.upper(), "WARN", "IAppLinkResult.Ref empty (iOS bridge has '// TODO - Try to parse ref param'))")
    print("IOS", name, "PASS" if ok_url and ok_marker and all("missing" not in x for x in det) else "FAIL", ("url ok; " if ok_url else "url mismatch; ") + "; ".join(det))
PY
