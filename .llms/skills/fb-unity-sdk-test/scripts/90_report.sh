#!/bin/bash
# Aggregate results/*.result into results/REPORT.md (per-area table + flagged items vs. known-issue baseline).
. "$(dirname "$0")/lib/common.sh"
python3 -I - "$RESULTS" "$SKILL_DIR/references/known_issues.md" "${FBTEST_UNITYPACKAGE:-?}" "${FB_APP_ID:-?}" <<'PY'
import glob, os, re, sys, datetime
res_dir, baseline, pkg, app = sys.argv[1:5]
rows = []
for f in sorted(glob.glob(os.path.join(res_dir, "*.result"))):
    for line in open(f):
        p = line.strip().split(" ", 3)
        if len(p) >= 3: rows.append((p[0], p[1], p[2], p[3] if len(p) > 3 else "", os.path.basename(f)[:-7]))
def area(check, src):
    c = check.upper()
    if "INIT" in c and "IAP" not in c: return "FB.Init"
    if "LOGIN" in c or "GRAPH_ME" in c: return "Login"
    if "APPLINK" in c: return "App Links"
    if "IAP" in c or "PURCHASE" in c or "STOREKIT" in c: return "IAP"
    if "APPEVENT" in c or "ACTIVATE" in c or "CLIENT_TOKEN" in c or "NETWORK" in c: return "App Events"
    return "Other"
order = ["FB.Init", "Login", "App Events", "IAP", "App Links", "Other"]
rank = {"FAIL": 3, "WARN": 2, "PASS": 1, "INFO": 0, "SKIP": 0}
summary = {}
for plat, chk, st, det, src in rows:
    k = (area(chk, src), plat)
    summary[k] = max(summary.get(k, "INFO"), st, key=lambda s: rank.get(s, 0))
icon = {"PASS": "✅", "WARN": "⚠️", "FAIL": "❌", "INFO": "ℹ️", None: "—"}
known = open(baseline).read() if os.path.exists(baseline) else ""
info = os.path.join(os.path.dirname(pkg), "BUILD_INFO")
built = ["- Built from: " + " / ".join(l.strip() for l in open(info) if l.strip())] if os.path.exists(info) else []
out = [f"# FB Unity SDK test report", "", f"- Package: `{pkg}`"] + built + [f"- App ID: {app}", f"- Generated: {datetime.datetime.now():%Y-%m-%d %H:%M}", "",
       "| Area | Android | iOS |", "|---|---|---|"]
for a in order:
    if not any(k[0] == a for k in summary): continue
    out.append(f"| {a} | {icon.get(summary.get((a,'ANDROID')))} | {icon.get(summary.get((a,'IOS')))} |")
out += ["", "## Failures and warnings", ""]
for plat, chk, st, det, src in rows:
    if st in ("FAIL", "WARN"):
        tag = ""
        for kw in re.findall(r"`([A-Z_]+)`", known):
            if kw in chk.upper(): tag = " _(known issue)_"; break
        out.append(f"- {icon[st]} **{plat} {chk}** — {det}{tag}")
out += ["", "## All checks", "", "| Platform | Check | Status | Detail |", "|---|---|---|---|"]
for plat, chk, st, det, src in rows:
    out.append(f"| {plat} | {chk} | {st} | {det.replace('|', '/')[:200]} |")
open(os.path.join(res_dir, "REPORT.md"), "w").write("\n".join(out) + "\n")
print("\n".join(out[:out.index("## All checks")]))
PY
log "full report: $RESULTS/REPORT.md"
