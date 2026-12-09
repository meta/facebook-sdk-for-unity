"""Turn a (redacted) device log into result lines: "<PLATFORM> <AREA> <STATUS> <detail>".

Usage: python3 -I analyze.py <android|ios> <core|iap|login> <logfile> [<logfile>...]
Android logs are `adb logcat -d` dumps; iOS logs are simulator unified-log/console captures.
"""

import json
import re
import sys

platform, area, files = sys.argv[1], sys.argv[2], sys.argv[3:]
text = "\n".join(open(f, errors="replace").read() for f in files)
P = platform.upper()
out = []


def res(a, status, detail):
    out.append(f"{P} {a} {status} {detail}")


def fbtest(marker):
    return [
        m.group(0) for m in re.finditer(r"\[FBTEST\] (?:" + marker + r")[^\n]*", text)
    ]


def events():
    """All app events seen in upload payloads / creation logs -> list of dicts."""
    evs = []
    for m in re.finditer(r"custom_events:\s*(\[.*?\])\s*$", text, re.M):
        try:
            evs += json.loads(m.group(1))
        except Exception:
            pass
    for m in re.finditer(r"Created app event '(\{.*?\})'", text):
        try:
            evs.append(json.loads(m.group(1)))
        except Exception:
            pass
    return evs


def activities_responses():
    """Map /activities request ids -> list of (ok, detail)."""
    results = []
    if platform == "android":
        url_by_id, cur_req, cur_resp = {}, None, None
        for line in text.splitlines():
            m = re.search(r"FacebookSDK\.Request:\s+Id:\s*(\d+)", line)
            if m:
                cur_req = m.group(1)
            m = re.search(r"FacebookSDK\.Request:\s+URL:\s*(\S+)", line)
            if m and cur_req:
                url_by_id[cur_req] = m.group(1)
            m = re.search(r"FacebookSDK\.Response:\s+Id:\s*(\d+)", line)
            if m:
                cur_resp = m.group(1)
            if (
                "FacebookSDK.Response: [{Response:" in line
                and cur_resp
                and "/activities" in url_by_id.get(cur_resp, "")
            ):
                ok = "responseCode: 200" in line and '"success":true' in line
                results.append(
                    (ok, re.sub(r".*responseCode", "responseCode", line)[:140])
                )
                cur_resp = None
    else:
        act_ids, resp_id, buf = set(), None, {}
        cur_req = None
        for line in text.splitlines():
            m = re.search(r"FBSDKLog: Request <#(\d+)>", line)
            if m:
                cur_req = m.group(1)
            if cur_req and re.search(r"URL:\s*\S+/activities\b", line):
                act_ids.add(cur_req)
            m = re.search(r"FBSDKLog: Response <#(\d+)>", line)
            if m:
                resp_id = m.group(1)
                buf[resp_id] = ""
            elif resp_id is not None:
                buf[resp_id] += line + "\n"
        for rid in act_ids:
            body = buf.get(rid, "")
            if body:
                ok = "success = 1" in body and "code = 200" in body
                results.append(
                    (
                        ok,
                        "code=200 success=1"
                        if ok
                        else body.strip()[:140].replace("\n", " "),
                    )
                )
    return results


evs = events()
names = [e.get("_eventName") for e in evs]

if area == "core":
    init = fbtest("INIT PASS")
    res(
        "FB_INIT",
        "PASS" if init else "FAIL",
        init[0][len("[FBTEST] INIT PASS ") :] if init else "no INIT PASS marker",
    )
    ae = fbtest("APPEVENTS PASS")
    res(
        "APPEVENTS_LOCAL",
        "PASS" if ae else "FAIL",
        "LogAppEvent calls returned" if ae else "no APPEVENTS PASS",
    )
    for n in (
        "fbtest_custom_event",
        "fb_mobile_achievement_unlocked",
        "fb_mobile_tutorial_completion",
    ):
        res(
            "APPEVENT_" + n,
            "PASS" if n in names else "FAIL",
            "seen in payload" if n in names else "not seen in upload/creation logs",
        )
    ups = activities_responses()
    good = sum(1 for ok, _ in ups if ok)
    if not ups:
        res(
            "APPEVENTS_UPLOAD",
            "FAIL",
            "no /activities responses found (network/proxy? client token?)",
        )
    else:
        res(
            "APPEVENTS_UPLOAD",
            "PASS" if good == len(ups) else "FAIL",
            f"{good}/{len(ups)} /activities uploads returned success"
            + ("" if good == len(ups) else " | " + next(d for ok, d in ups if not ok)),
        )
    if "Invalid OAuth access token signature" in text:
        res(
            "CLIENT_TOKEN",
            "FAIL",
            "server says 'Invalid OAuth access token signature' (wrong FB_CLIENT_TOKEN)",
        )
    if "UnknownHostException" in text or "Unable to resolve host" in text:
        res(
            "NETWORK",
            "FAIL",
            "device cannot resolve graph.facebook.com (set emulator proxy)",
        )
    act = "fb_mobile_activate_app" in names
    res(
        "ACTIVATE_APP_COLD_START",
        "PASS" if act else "WARN",
        "fb_mobile_activate_app logged"
        if act
        else "fb_mobile_activate_app not logged on this cold start (known gap seen on Android; logged after background->foreground)",
    )
    lp = [
        e
        for e in evs
        if e.get("_eventName") == "fb_mobile_purchase"
        and e.get("fb_content_id") == "fbtest_sku_consumable"
    ]
    if lp:
        v = lp[0].get("_valueToSum")
        exact = abs(float(v) - 4.99) < 1e-9
        res(
            "LOGPURCHASE_VALUE",
            "PASS" if exact else "WARN",
            f"FB.LogPurchase(4.99) arrived as _valueToSum={v}"
            + ("" if exact else " (float32 precision loss)"),
        )
    else:
        res(
            "LOGPURCHASE_VALUE",
            "WARN",
            "manual fb_mobile_purchase not seen yet (iOS holds purchases ~60-90s for dedup)",
        )
    m = re.search(r'"is_implicit_purchase_logging_enabled"\s*:\s*"?(\d)', text)
    if m:
        res(
            "IMPLICIT_PURCHASE_LOGGING_FLAG",
            "INFO",
            f"is_implicit_purchase_logging_enabled={m.group(1)} (0 => app setting off for this platform)",
        )
    gv = re.findall(r"graph\.facebook\.com/(v\d+\.\d)", text) + re.findall(
        r"ep\d\.facebook\.com/(v\d+\.\d)", text
    )
    if gv:
        res(
            "GRAPH_API_VERSION",
            "INFO",
            "native requests use " + ",".join(sorted(set(gv))),
        )

elif area == "login":
    lp = fbtest("LOGIN (PASS|FAIL|CANCELLED)")
    if not lp:
        res("LOGIN", "FAIL", "no login result (dialog not completed?)")
    else:
        last = lp[-1]
        st = (
            "PASS"
            if " LOGIN PASS" in last
            else ("WARN" if "CANCELLED" in last else "FAIL")
        )
        res("LOGIN", st, last.split("] ", 1)[1][:220])
    info = fbtest("LOGIN INFO graphDomain")
    if info:
        res("LOGIN_TOKEN", "INFO", info[-1].split("] ", 1)[1][:200])
    gm = fbtest("GRAPH_ME (PASS|FAIL)")
    if gm:
        st = "PASS" if "GRAPH_ME PASS" in gm[-1] else "WARN"
        res(
            "GRAPH_ME",
            st,
            gm[-1].split("] ", 1)[1][:200]
            + ("" if st == "PASS" else " (expected for Limited Login tokens)"),
        )
    if "limited.facebook.com" in text:
        res("LOGIN_MODE", "INFO", "Limited Login (ATT not granted)")
    elif "m.facebook.com" in text:
        res("LOGIN_MODE", "INFO", "Classic Login")
    ups = activities_responses()
    if "fbtest_post_login_event" in names:
        res("POST_LOGIN_EVENT", "PASS", "fbtest_post_login_event uploaded")

elif area == "iap":
    if platform == "android":
        init = fbtest("IAP_GPBL_INIT (PASS|FAIL)")
        if init and "FAIL" in init[-1]:
            res(
                "IAP_BRIDGE",
                "FAIL",
                init[-1].split("] ", 1)[1][:200]
                + " -> build/add the IAPUnity AAR (scripts/02_build_iap_bridge.sh)",
            )
        elif init:
            res("IAP_BRIDGE", "PASS", "IAPWrapper.InitializeGPBL() OK")
        st = fbtest("IAP_GPBL_STATE")
        if st:
            s = st[-1]
            res(
                "IAP_BILLING_CONNECTED",
                "PASS" if "billingClientReady=True" in s else "FAIL",
                s.split("INFO ", 1)[-1],
            )
        for p in fbtest("IAP_GPBL_PRODUCT"):
            pid = p.split()[3]
            res(
                "IAP_PRODUCT_" + pid,
                "PASS" if " PASS " in p else "FAIL",
                p.split(pid, 1)[1].strip()[:150],
            )
        if "Successfully consumed purchase" in text:
            res(
                "IAP_PURCHASE_CONSUMABLE",
                "PASS",
                "Play test purchase completed and consumed by bridge",
            )
        elif "Purchasing Consumable" in text:
            res(
                "IAP_PURCHASE_CONSUMABLE",
                "WARN",
                "purchase sheet shown but not confirmed (FBTEST_ALLOW_PLAY_TEST_PURCHASE=0, or account is not a license tester)",
            )
    else:
        x = fbtest("IAP_XCTEST (PASS|FAIL)")
        res(
            "IAP_BRIDGE_STOREKIT",
            "PASS" if x and "PASS" in x[-1] else "FAIL",
            x[-1].split("] ", 1)[1][:200] if x else "no IAP_XCTEST result",
        )
        if "not installed for development" in text:
            res(
                "STOREKIT_SESSION",
                "FAIL",
                "storekitd: app not installed for development (needs get-task-allow + signing)",
            )
    imp = [e for e in evs if e.get("_implicitlyLogged") == "1"]
    by = {}
    for e in imp:
        by.setdefault(e.get("fb_content_id"), set()).add(
            (e.get("_eventName"), e.get("_valueToSum"))
        )
    if imp:
        for pid, s in sorted(by.items()):
            res(
                "IAP_AUTOLOG_" + str(pid),
                "PASS",
                "; ".join(f"{n} {v}" for n, v in sorted(s, key=str)),
            )
    else:
        m = re.search(r'"is_implicit_purchase_logging_enabled"\s*:\s*"?(\d)', text)
        flag = m.group(1) if m else "?"
        res(
            "IAP_AUTOLOG",
            "WARN" if flag == "0" else "FAIL",
            f"no implicitly logged purchase events (is_implicit_purchase_logging_enabled={flag}"
            + (
                "; app's platform setting 'Log in-app events automatically' is off)"
                if flag == "0"
                else ")"
            ),
        )
    ups = activities_responses()
    if ups:
        good = sum(1 for ok, _ in ups if ok)
        res(
            "IAP_EVENTS_UPLOAD",
            "PASS" if good == len(ups) else "FAIL",
            f"{good}/{len(ups)} /activities uploads succeeded",
        )

seen = set()
print("\n".join(o for o in out if not (o in seen or seen.add(o))))
