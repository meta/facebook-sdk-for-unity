#!/bin/sh
#
# Copyright (c) 2014-present, Facebook, Inc. All rights reserved.
#
# You are hereby granted a non-exclusive, worldwide, royalty-free license to use,
# copy, modify, and distribute this software in source code or binary form for use
# in connection with the web services and APIs provided by Facebook.
#
# As with any software that integrates with the Facebook platform, your use of
# this software is subject to the Facebook Developer Principles and Policies
# [http://developers.facebook.com/policy/]. This copyright notice shall be
# included in all copies or substantial portions of the software.
#
# THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
# IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS
# FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
# COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
# IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN

# shellcheck disable=SC2039

cd "$( dirname "${BASH_SOURCE[0]}" )/.." || exit 1
PROJECT_ROOT=$(pwd)

export SCRIPTS_DIR="$PROJECT_ROOT/scripts"

CORE_ROOT=$PROJECT_ROOT/Facebook.Unity

UNITY_PACKAGE_ROOT=$PROJECT_ROOT/UnitySDK
UNITY_PACKAGE_PLUGIN=$UNITY_PACKAGE_ROOT/Assets/FacebookSDK/Plugins/
export UNITY_ANDROID_PLUGIN=$UNITY_PACKAGE_PLUGIN/Android/
export UNITY_CANVAS_PLUGIN=$UNITY_PACKAGE_PLUGIN/Canvas/
export UNITY_EDITOR_PLUGIN=$UNITY_PACKAGE_PLUGIN/Editor/
export UNITY_IOS_PLUGIN=$UNITY_PACKAGE_PLUGIN/iOS/
export UNITY_SETTINGS_PLUGIN=$UNITY_PACKAGE_PLUGIN/Settings/
export UNITY_WINDOWS_PLUGIN=$UNITY_PACKAGE_PLUGIN/Windows/

RED='\033[0;31m'
NC='\033[0m'
CYAN='\033[0;36m'

# Extract the SDK version from FacebookSdkVersion.java
SDK_VERSION_RAW=$(sed -n 's/.*"\(.*\)\";/\1/p' "$CORE_ROOT/FacebookSdkVersion.cs")
SDK_VERSION_MAJOR=$(echo "$SDK_VERSION_RAW" | awk -F'.' '{print $1}')
SDK_VERSION_MAJOR=${SDK_VERSION_MAJOR:-0}
SDK_VERSION_MINOR=$(echo "$SDK_VERSION_RAW" | awk -F'.' '{print $2}')
SDK_VERSION_MINOR=${SDK_VERSION_MINOR:-0}
SDK_VERSION_REVISION=$(echo "$SDK_VERSION_RAW" | awk -F'.' '{print $3}' | tr -d '\r')
# SDK_VERSION_REVISION=${SDK_VERSION_REVISION:-0}
export SDK_VERSION=$SDK_VERSION_MAJOR.$SDK_VERSION_MINOR.$SDK_VERSION_REVISION

UNITY_JAR_RESOLVER_NAME='unity-jar-resolver'
UNITY_JAR_RESOLVER_PACKAGE_NAME='external-dependency-manager'
UNITY_JAR_RESOLVER_BASE_URL="https://github.com/googlesamples/$UNITY_JAR_RESOLVER_NAME/archive/v"
UNITY_JAR_RESOLVER_VERSION='1.2.188'
UNITY_JAR_RESOLVER_ZIP_URL="$UNITY_JAR_RESOLVER_BASE_URL$UNITY_JAR_RESOLVER_VERSION.zip"

export OUT="$PROJECT_ROOT/out"

# Read UnityReferences.xml and extract unity executable path
set_unity_path_from_settings() {
  UNITY_VERSION_ARRAY=($(awk "/\<UNITY_VERSION\>/, /\<\/UNITY_VERSION\>/" UnityReferences.xml | sed -e "s/\<UNITY_VERSION\>\(.*\)\<\/UNITY_VERSION\>/\1/" | xargs))
  UNITY_VERSION="${UNITY_VERSION_ARRAY[0]}"
  if [ "$UNITY_VERSION" == 'NONE' ]; then
    echo "!Unity project not configured. Please, execute ./configure.sh to set Unity version."
    exit 1
  fi
  UNITY_CONFIG=$(sed -n "/\<PropertyGroup Condition=\"\'\$(UNITY_VERSION)\' == \'$UNITY_VERSION\'\"\>/,/<\/PropertyGroup>/p" UnityReferences.xml | grep -v PropertyGroup)
  MANAGED=($(awk "/\<UNITY_MANAGED_DIR\>/, /\<\/UNITY_MANAGED_DIR\>/" <<< "$UNITY_CONFIG" | sed -e "s/\<UNITY_MANAGED_DIR\>\(.*\)\<\/UNITY_MANAGED_DIR\>/\1/" | xargs))
  UNITY_PATH=$(sed "s/Managed\//MacOS\/Unity/" <<< "${MANAGED[0]}")
  # Export the managed assemblies dir so other scripts (e.g. run_tests.sh) can put
  # Unity's reference assemblies on mono's resolver path. Trailing slash stripped.
  export UNITY_MANAGED_DIR="${MANAGED[0]%/}"
  if [ ! -f "$UNITY_PATH" ]; then
      echo "Unity executable $UNITY_PATH not found."
      exit 1
  fi
  echo "Using Unity executable $UNITY_PATH "
}

set_unity_path_from_settings

die() {
  echo ""
  echo "${RED}FATAL: $* ${NC}" >&2
  exit 1
}

# Echoes a progress message to stderr
progress_message() {
    echo "$@" >&2
}

info() {
  echo "${CYAN}$* ${NC}" >&2
}

# Unity deletes a .meta file whose asset is missing as soon as it opens a project, and gives the
# asset a new GUID when it comes back. The SDK files in Assets/FacebookSDK/Plugins are build
# outputs with checked-in .meta files, and projects reference them by GUID (FacebookSettings.asset
# references Facebook.Unity.Settings.dll), so call this before every Unity launch on UnitySDK.
check_unity_plugin_metas() {
  vcs_diff=""
  vcs_deleted=""

  missing=$(find "$UNITY_PACKAGE_PLUGIN" -name '*.meta' | while IFS= read -r meta; do
    asset="${meta%.meta}"
    [ -e "$asset" ] && continue
    if grep -q '^folderAsset: yes' "$meta"; then
      mkdir -p "$asset"
    else
      echo "  ${asset#"$PROJECT_ROOT"/}"
    fi
  done)
  if [ -n "$missing" ]; then
    die "These SDK files are missing, but their .meta files are checked in:
$missing
Opening UnitySDK now would make Unity delete those .meta files and give the files new GUIDs, which breaks FacebookSettings.asset in projects that upgrade. Run scripts/setup.sh first."
  fi

  if command -v sl >/dev/null 2>&1 && sl root --cwd "$PROJECT_ROOT" >/dev/null 2>&1; then
    vcs_diff=$(sl diff --git "$UNITY_PACKAGE_PLUGIN" 2>/dev/null)
    vcs_deleted=$(sl status -dn "$UNITY_PACKAGE_PLUGIN" 2>/dev/null)
  elif command -v git >/dev/null 2>&1 && git -C "$PROJECT_ROOT" rev-parse --git-dir >/dev/null 2>&1; then
    vcs_diff=$(git -C "$PROJECT_ROOT" diff HEAD -- "$UNITY_PACKAGE_PLUGIN" 2>/dev/null)
  fi
  changed=$({
    printf '%s\n' "$vcs_diff" | awk '/^diff --git /{f=$3} /^-guid:/{print f}'
    printf '%s\n' "$vcs_deleted"
  } | grep '\.meta$' | sed 's|^.*UnitySDK/|  UnitySDK/|' | sort -u)
  if [ -n "$changed" ]; then
    die "These checked-in .meta files lost their original GUID, which happens when UnitySDK is opened while the SDK files are missing:
$changed
Restore them with sl revert (or git checkout) before running Unity on UnitySDK."
  fi
}

downloadUnityJarResolverFromGithub() {
  UNITY_JAR_RESOLVER_PACKAGE="$UNITY_JAR_RESOLVER_PACKAGE_NAME.unitypackage"

  pushd "$PROJECT_ROOT" > /dev/null || exit 1
  info "Downloading unity-jar-resolver..."
  curl -fL "$UNITY_JAR_RESOLVER_ZIP_URL" > "$UNITY_JAR_RESOLVER_NAME.zip" || die "Failed to download $UNITY_JAR_RESOLVER_ZIP_URL"
  python_interpreter=$(command -v fbpython || command -v python3) || die "Python 3 is required to rebuild the iOS resolver"
  "$python_interpreter" "$SCRIPTS_DIR/patch_ios_resolver.py" "$UNITY_JAR_RESOLVER_NAME.zip" \
    "${UNITY_PATH%/Contents/MacOS/Unity}" "$PROJECT_ROOT/$UNITY_JAR_RESOLVER_PACKAGE" \
    || die "Failed to rebuild the iOS resolver"
  rm "$UNITY_JAR_RESOLVER_NAME.zip"
  info "Importing unity-jar-resolver to UnitySDK project..."

  UNITY_PACKAGE_PATH="$PROJECT_ROOT/$UNITY_JAR_RESOLVER_PACKAGE"

  check_unity_plugin_metas
  "$UNITY_PATH" -quit -batchmode -logFile -nographics -projectPath="$PROJECT_ROOT/UnitySDK" \
   -importPackage "$UNITY_PACKAGE_PATH" || die "Failed to import $UNITY_PACKAGE_PATH"
  info "Cleaning up..."
  rm "$UNITY_PACKAGE_PATH"
  popd > /dev/null || exit 1
}

validate_file_exists() {
  if [ ! -f "$1" ]; then
    echo "${RED}FATAL: File not found $1 ${NC}" >&2
    die "$2"
  fi
}

validate_any_file_exists() {
  FILE_COUNT=$(find "$1" -name "$2" | wc -l)

  if [[ $FILE_COUNT -eq 0 ]]; then
    echo "${RED}FATAL: File not found $2 ${NC}" >&2
    die "$3"
  fi
}
