#!/bin/bash
# Create the Unity test project, import the SDK package, install the harness, configure FB settings, resolve deps.
. "$(dirname "$0")/lib/common.sh"
need FBTEST_UNITYPACKAGE FB_APP_ID FB_CLIENT_TOKEN

if [ ! -d "$PROJECT/Assets" ]; then
  log "creating Unity project at $PROJECT"
  "$UNITY" -batchmode -quit -createProject "$PROJECT" -logFile "$LOGS/create.log" || die "project creation failed (see $LOGS/create.log; is the Unity license activated?)"
fi

# Example scenes need uGUI and the legacy Input Manager.
python3 -I - "$PROJECT/Packages/manifest.json" <<'PY'
import json, sys
p = sys.argv[1]; m = json.load(open(p)); m["dependencies"].setdefault("com.unity.ugui", "2.0.0"); json.dump(m, open(p, "w"), indent=2)
PY
sed -i '' 's/activeInputHandler: .*/activeInputHandler: 2/' "$PROJECT/ProjectSettings/ProjectSettings.asset"

# Import the package under test. (Unity copies the package; it is untrusted input but importing it is the task.)
log "importing $FBTEST_UNITYPACKAGE"
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -importPackage "$FBTEST_UNITYPACKAGE" -logFile "$LOGS/import.log"
grep -E 'error CS' "$LOGS/import.log" | sort -u | head -5 >&2

# Install the harness (FBAutoTest + editor build scripts + iOS tests + iOS native helper).
rsync -a "$SKILL_DIR/assets/unity/FBTest/" "$PROJECT/Assets/FBTest/"
log "harness installed"

# Configure: FB settings asset, player settings, gradle templates (+proxy), FB manifest, AutoTest scene, scene list.
unity_batch Android FBTestBuild.Configure configure || die "Configure failed (see $LOGS/configure.log)"
# Resolve Android dependencies through External Dependency Manager into mainTemplate.gradle.
unity_batch Android FBTestBuild.Resolve resolve || die "EDM resolve failed (see $LOGS/resolve.log)"
sed -n '/Android Resolver Dependencies Start/,/Android Resolver Dependencies End/p' "$PROJECT/Assets/Plugins/Android/mainTemplate.gradle" >&2
log "project ready: $PROJECT"
