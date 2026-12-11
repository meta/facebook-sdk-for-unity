# FB Unity SDK test — input spec

**Zero inputs are required.** With no config, the suite tests the newest `~/Downloads/FacebookSDK*.unitypackage`
against the shared **"IOS SDK Hackbook" app (`421415891237674`)** and auto-detects the machine (Unity, Xcode, AVD,
emulator, simulator, proxy). Anyone can run it without their own Facebook app. Events, logins, and app settings all
go to Hackbook unless overridden (see §1). Login automation (iOS and Android) is the only area that needs user-supplied data:
a test user of the app. The agent asks for one and saves it with `scripts/set_test_user.sh`; without it, only that check is skipped.

Overrides go in env vars or `~/.config/fb-unity-sdk-test/config.env` (`chmod 600`; template: `config.env.example`).
Env vars beat the config file. Never commit a filled config.

## 1. What to test (defaulted)

| Variable | Default | Override when |
|---|---|---|
| `FBTEST_UNITYPACKAGE` | Newest `~/Downloads/FacebookSDK*.unitypackage` (preflight prints path + date — confirm it's the build the user means) | The package lives elsewhere, or several are in Downloads. `repo` = build it from this checkout (uncommitted changes included) with `build_unitypackage.sh`, to test a diff; the report records the commit. |
| `FB_APP_ID` + `FB_CLIENT_TOKEN` | `421415891237674` ("IOS SDK Hackbook") + its client token, baked into `scripts/lib/common.sh` | Testing with another app. Set **both** (client token: Settings → Advanced → Security; low sensitivity, **not** the App Secret). Setting only the token is an error. |

The Hackbook client token is not a secret: client tokens ship in every app binary built for the app. A wrong token makes every app-level Graph call fail with `400 Invalid OAuth access token signature`.

## 2. Area-specific inputs

| Area | Variable(s) | Notes |
|---|---|---|
| iOS login (automated) | `FBTEST_TEST_USER_EMAIL`, `FBTEST_TEST_USER_PASSWORD_FILE` | A **Facebook test user** of the app under test (Hackbook by default; App Dashboard → App Roles → Test Users), never a personal account. Set with `printf '%s' "$PW" \| bash scripts/set_test_user.sh <email>` (or interactively without stdin). It writes a `chmod 600` password file and the config entries. The password is passed via `TEST_RUNNER_` env and scrubbed from logs. |
| Android login | (optional) same test user | If Chrome on the emulator already has a FB session the script only taps "Continue as …". Otherwise it fills the web form with the test user. |
| Android IAP (GPBL bridge) | none: built from this repo's `UnitySDK/IAP-android-wrapper` | The `.unitypackage` does **not** contain the bridge; `02_build_iap_bridge.sh` builds it with JDK 17. Optional `FBTEST_IAP_BRIDGE_SRC` = another checkout's `UnitySDK/IAP-android-wrapper` (e.g. an unmerged bridge change). |
| Android IAP (real purchase) | `FBTEST_ANDROID_PACKAGE` (default `com.facebook.adssdk.coffeeshop`) + a license-tester Google account signed in on the emulator | Product IDs are hard-coded in the bridge and must exist in the Play Console listing for that package: `coffee` / `premium_blend` / `black` since D117363145 (landed 2026-12-09), `coffee` / `unconsumed_coffee` / `black_tea` in older bridge sources (the harness reads them from the bridge). To open the non-consumable or subscription sheet, launch with `fbtest_mode` `iap_nonconsumable` or `iap_subscription`. Tester access: butterfly form https://www.internalfb.com/butterfly/form/915203267278217 (personal Gmail), then accept the internal-testing opt-in on the device. |
| Android **automatic** IAP logging | An app whose Android settings have "Log in-app events automatically" on | Checked via `app_events_feature_bitmask` bits 8 and 16. The default app (Hackbook) has them **off** on Android, so this case reports WARN unless you override the app (e.g. CoffeeShop 1331469518817791, with its token). |
| iOS IAP | none (uses the package's `FBSDKUnityStoreKit.storekit` via StoreKit Testing) | Products `com.fbsdk.unity.{consumable,nonconsumable,subscription}` |
| App Links | `FBTEST_APPLINK_SCHEME` (default `fbunitytest`) | Custom URL scheme registered through `FacebookSettings.AppLinkSchemes` |
| Deferred app links (optional) | User sends a test deferred link from App Ads Helper to the device advertising ID | Otherwise only "API returns cleanly" is verified |

## 3. Machine prerequisites (preflight checks these; all locations auto-detected)

- macOS on Apple Silicon (scripts assume arm64 emulator/simulator).
- Unity Hub editor with **Android Build Support** (incl. SDK/NDK/OpenJDK) and **iOS Build Support**, license activated (batch mode).
  Picks `6000.3.29f1` (the validated version) if installed, else the newest final (`fN`) editor with both modules under
  `/Applications/Unity/Hub/Editor` (preflight WARNs on an unvalidated version). Override: `FBTEST_UNITY_VERSION`, `FBTEST_UNITY_EDITORS_DIR`.
- Full Xcode (not just CLT): newest `/Applications/Xcode*.app` (Meta installs are named `Xcode_<ver>_…_fb.app` and `xcode-select` may still point at CLT). Override: `FBTEST_XCODE`.
- Android SDK at `~/Library/Android/sdk` (`FBTEST_ANDROID_SDK`) with platform-tools + emulator, and at least one AVD using a
  **Google Play** system image — the first such AVD is used (`FBTEST_AVD`). The first running emulator is used, else `emulator-5554` (`FBTEST_ADB_SERIAL`).
  `03_start_devices.sh` boots it with `FBTEST_EMULATOR_CORES` (4) and `FBTEST_EMULATOR_MEMORY_MB` (4096); `run_all.sh` shuts down what it booted unless `FBTEST_KEEP_DEVICES=1`.
- An iOS simulator runtime. `03_start_devices.sh` creates (or reuses) `FBSDKUnityTest-<type>` with the newest plain "iPhone N" type an installed runtime supports, on the newest such runtime (`FBTEST_IOS_DEVICE_TYPE`, `FBTEST_IOS_RUNTIME`).
- Network proxy: parsed from `HTTPS_PROXY` (`FBTEST_PROXY_HOST`/`_PORT`) and applied to Gradle and the emulator, which ignore `HTTPS_PROXY`.
- JDK 17 for the GPBL bridge build: the Unity-bundled OpenJDK.
- Only with `FBTEST_UNITYPACKAGE=repo`: Unity `2021.3.33f1` (the version CI builds packages with; `FBTEST_PACKAGE_UNITY_VERSION`), Mono with `msbuild` and `nuget`, JDK 11 (the Android wrapper's Gradle 7.5), and network access to GitHub for the External Dependency Manager.

## 4. Outputs

- `$FBTEST_WORKDIR` (default `~/FBSDKTest`): Unity project, builds, raw logs (redacted).
- `$FBTEST_WORKDIR/results/*.result` — one line per check: `<PLATFORM> <AREA> <PASS|FAIL|WARN|SKIP> <detail>`.
- `$FBTEST_WORKDIR/results/REPORT.md` — summary table + comparison against the known-issue baseline in `SKILL.md`.

## 5. What the agent must ask the user before running

Nothing is needed to *start*. Before the steps that touch the user's devices or accounts, ask:

1. **Confirm the package**: show the path and date that preflight picked (it may be an older download). For a diff or local change, build from the checkout instead (`FBTEST_UNITYPACKAGE=repo`).
2. **Uninstall permission** (`FBTEST_ALLOW_UNINSTALL=1`): only needed if preflight reports an existing `FBTEST_ANDROID_PACKAGE` signed with another key.
3. **Play test purchases** (`FBTEST_ALLOW_PLAY_TEST_PURCHASE=1`): test card, no charge, on the emulator's Google account. Without it, the purchase sheet is verified but not confirmed.
4. **Login** (if no test user is configured): ask for a Facebook test user email + password of the app under test, then save it with `scripts/set_test_user.sh`; or skip that check. Used for iOS and Android login. Never accept a personal Facebook password.
5. **Existing Facebook session on the emulator** (only if the Android login step reports one): clear Chrome's data on the emulator (`adb shell pm clear com.android.chrome`) or allow it with `FBTEST_ALLOW_EXISTING_FB_SESSION=1`. It isn't necessarily the test user.
