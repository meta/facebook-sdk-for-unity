---
name: fb-unity-sdk-test
description: >
  Agentically test a Facebook SDK for Unity release (.unitypackage) end to end on an Android emulator and iOS
  simulator: FB.Init, Login (classic/limited), App Events (+ server upload), IAP (manual LogPurchase, GPBL bridge +
  Play test purchase, StoreKit SK2 bridge, automatic purchase logging) and App Link URLs (cold/warm, App Links
  protocol, deferred API). Zero-config: defaults to the shared "IOS SDK Hackbook" test app (421415891237674) and the
  newest ~/Downloads/FacebookSDK*.unitypackage, or builds the package from the current checkout
  (FBTEST_UNITYPACKAGE=repo). Use when asked to test/verify/QA the Unity SDK, a FacebookSDK.unitypackage, a Unity SDK
  diff, or any of those features in a Unity test app, or to re-run the Unity SDK compatibility test plan.
metadata:
  oncalls: ['app_signals']
---

# FB Unity SDK end-to-end test

Builds a Unity test app from a `FacebookSDK.unitypackage`, installs a test harness (`FBAutoTest`) that exercises
the SDK and logs machine-readable `[FBTEST] <STEP> <PASS|FAIL|INFO|WARN> …` lines, drives the native UI where
needed (adb + uiautomator on Android, XCUITest on iOS), verifies **server responses** (not just "no exception"),
and writes `results/REPORT.md`.

> **Default app: "IOS SDK Hackbook" (App ID `421415891237674`).** Its client token is built into
> `scripts/lib/common.sh`, so anyone can run the suite without a Facebook app of their own. Every build, event,
> and login goes to Hackbook unless `FB_APP_ID` and `FB_CLIENT_TOKEN` are both set. Consequences:
> - Test users must belong to Hackbook (App Dashboard → App Roles → Test Users; only Hackbook admins and developers can create them).
> - Hackbook has Android "Log in-app events automatically" **off**, so Android automatic IAP logging always WARNs.
>   To verify it, use an app with that setting on, e.g. CoffeeShop `1331469518817791` (with its token).
> - Test events show up in Hackbook's Events Manager. Use your own app if that matters.

## 0. Before running — inputs and consent
**No inputs are required** (details in `SPEC.md`). Defaults: the newest `~/Downloads/FacebookSDK*.unitypackage`, the
Hackbook app above, the GPBL bridge source from this repo, and auto-detected Unity, Xcode, AVD, emulator, simulator, and proxy.
Overrides go in env vars or `~/.config/fb-unity-sdk-test/config.env`.
To test a diff or local changes instead of a downloaded release, set `FBTEST_UNITYPACKAGE=repo`: `run_all.sh` first builds
the package from this checkout (uncommitted changes included) with `build_unitypackage.sh`, in a scratch copy (~10 min).

1. Run `bash scripts/00_preflight.sh` and fix every `MISS`.
2. Show the user the package path and date preflight picked, and say which app the run uses (Hackbook unless overridden).
3. **Ask for a test user if none is configured** (preflight shows `WARN test user`), together with the questions below.
   Ask for a Facebook *test user* email + password of the app under test, or permission to skip login (iOS and Android).
   Save the answer with `printf '%s' "<password>" | bash scripts/set_test_user.sh <email>`. It writes a chmod-600
   password file and the config entries, and persists for future runs.
   The user can also run `! bash <skill dir>/scripts/set_test_user.sh <email>` to type the password hidden.
   Never accept a personal Facebook account; if the email isn't `@tfbnw.net`, confirm it's a test user first.
4. Also ask, only when it applies:
   - Play **test** purchase (test card, no charge) → `FBTEST_ALLOW_PLAY_TEST_PURCHASE=1`.
   - Only if preflight reports an existing app in the package slot: uninstall it → `FBTEST_ALLOW_UNINSTALL=1`.
   - Only if the Android login step reports a Facebook session already in the emulator's Chrome (it never uses one by itself):
     clear it (`adb shell pm clear com.android.chrome`, emulator only) or use it anyway → `FBTEST_ALLOW_EXISTING_FB_SESSION=1`.
   - Testing another app: set `FB_APP_ID` **and** `FB_CLIENT_TOKEN` (and use that app's test user).

## 1. Run
```bash
S=<this skill's directory>/scripts   # xplat/unity-sdk/.llms/skills/fb-unity-sdk-test/scripts
bash $S/run_all.sh all            # or: android | ios ; add --skip-setup to reuse an existing project
FBTEST_UNITYPACKAGE=repo bash $S/run_all.sh all   # test the current checkout (e.g. a diff) instead of a download
cat ~/FBSDKTest/results/REPORT.md
```
Or step by step (each script appends to `results/<name>.result`; logs in `$FBTEST_WORKDIR/logs`, redacted):

| Script | What |
|---|---|
| `00_preflight.sh` | Resolved inputs and auto-detected tools/devices, app settings (warns if Android IAP auto-logging is off server-side) |
| `01_setup_project.sh` | Create project, add uGUI + legacy input, import package, install harness, Configure, EDM resolve |
| `02_build_iap_bridge.sh` | Build `IAPUnity-release.aar` from the repo's `UnitySDK/IAP-android-wrapper` (or `FBTEST_IAP_BRIDGE_SRC`), JDK 17 → `Assets/Plugins/Android` |
| `build_unitypackage.sh` | Build the package from this checkout like CI (configure, NuGet + DLLs, patched EDM, Android wrapper, export) in `$FBTEST_WORKDIR/package`; used when `FBTEST_UNITYPACKAGE=repo` |
| `set_test_user.sh <email>` | Save the login test user, used on iOS and Android (password from stdin or a hidden prompt), to `~/.config/fb-unity-sdk-test` |
| `03_start_devices.sh [android\|ios]` | Boot emulator with `FBTEST_EMULATOR_CORES`/`_MEMORY_MB` (+proxy); boot the `FBSDKUnityTest-*` simulator (created once, then reused) |
| `10_android_build.sh` | IL2CPP arm64 APK; checks manifest (App ID, app-link scheme, Billing, bridge in dex) |
| `11_android_core_login.sh` | Init, events + `/activities` upload, LogPurchase, test-user login via Custom Tab (taps/types only in Chrome on facebook.com), `/me` |
| `12_android_iap.sh` | Bridge init, billing connection, product query, consumable test purchase, auto-logging |
| `13_android_applinks.sh` | No link / cold+warm plain URL / cold+warm App Links protocol (helper sender app) / deferred API |
| `20_ios_build.sh` | Unity iOS export + `xcodebuild build-for-testing` (simulator) |
| `21_ios_core.sh` | Init, events + upload, LogPurchase (waits 100 s for dedup-delayed upload) |
| `22_ios_login.sh` | XCUITest: ATT Allow → sign-in prompt → test-user web login → consent; `/me` |
| `23_ios_iap.sh` | XCTest + SKTestSession with the package's `.storekit`: 3 purchases via SK2 bridge, auto-logging |
| `24_ios_applinks.sh` | No link + XCUITest cold/warm plain and `al_applink_data` URLs |
| `90_report.sh` | `results/REPORT.md` (area table, failures/warnings tagged against `references/known_issues.md`) |
| `99_stop_devices.sh [android\|ios]` | Shut down the test simulator(s) and an emulator `03` booted; `run_all.sh` runs it unless `FBTEST_KEEP_DEVICES=1` |

Typical durations: setup ~5 min, each Unity build 2–5 min, Android tests ~5 min, iOS tests ~8 min.

## 2. How each area is verified
- **FB.Init**: `FB.Init` callback + native `FacebookSdk.isInitialized`/iOS `FBSDKSettings` values.
- **App events**: events present in the SDK's upload payload *and* `/activities` POST returned `success`.
  Native debug logging is switched on by the harness (`FacebookSDK.Request/Response` on Android, `FBSDKLog` on iOS).
- **Login**: `ILoginResult` → token/permissions; `GET /me` through `FB.API`; post-login event uploaded.
  iOS without ATT = Limited Login (expect `/me` 400). The harness's iOS post-process requests ATT so Classic Login works.
- **IAP**: manual `FB.LogPurchase` value precision; bridge init; Play/StoreKit products; purchase completion;
  implicitly logged events (`_implicitlyLogged=1`, exact prices); the `is_implicit_purchase_logging_enabled` flag
  explains missing auto events (app setting, not SDK).
- **App Links**: `FB.GetAppLink` at launch and on every resume, `FB.Mobile.FetchDeferredAppLinkData` at launch.
  Android protocol cases send `al_applink_data` as an intent **Bundle extra** (what the FB app does);
  iOS sends it as URL-query JSON. Warm cases must report `APPLINK_RESUME` (same process).

## 3. Interpreting results
`PASS` verified; `WARN` works with a caveat or a known gap; `FAIL` broken or not verifiable; `INFO` context.
Compare against `references/known_issues.md` (19.0.1 baseline): anything FAIL/WARN **not** tagged "known issue" is
new — investigate before reporting. Confirm root causes from source when possible (the Unity SDK repo is
`xplat/unity-sdk` / GitHub `facebook-sdk-for-unity`; iOS bridge sources ship in the package under
`Assets/FacebookSDK/SDK/Editor/iOS`, the Android wrapper can be inspected with `javap` on the AAR's `classes.jar`).

## 4. Gotchas (all hit in practice)
- **Xcode not "missing"**: `xcode-select` may point at CLT while `/Applications/Xcode_*_fb.app` exists → scripts set `DEVELOPER_DIR`.
- **Proxy**: Gradle ignores `HTTPS_PROXY` (harness writes `systemProp.*` into `gradleTemplate.properties`; never put `|` in `GRADLE_OPTS`).
  The emulator needs `settings put global http_proxy 10.0.2.2:<port>` or every Graph call fails with `UnknownHostException`.
- **Client token**: placeholder token → `400 Invalid OAuth access token signature` on all app-level calls.
- **Emulator storage**: a full `/data` gives `INSTALL_FAILED_INSUFFICIENT_STORAGE` (replacing an app needs room for both copies).
  `pm trim-caches` rarely helps; ask the user before uninstalling old test apps.
- **Package build from the repo**: don't use the repo's `scripts/setup.sh` locally: its EDM import passes `-projectPath=<path>`,
  which Unity ignores, so it opens the last-used project (possibly a skill test project). `build_unitypackage.sh` avoids it.
- **Provider clash**: another installed app on the same App ID owns `FacebookContentProvider<appId>` → `INSTALL_FAILED_CONFLICTING_PROVIDER`; harness strips the provider.
- **Signature mismatch** with an older build of the same package → must uninstall (ask first).
- **Emulator CPU**: an AVD created with 1 core (`hw.cpu.ncore = 1`) can't run Android 15+ with Play services: system apps ANR and
  Chrome hangs on the FB login page. `03` boots it with `-cores 4 -memory 4096`; preflight warns if a running one has 1 core.
  A killed emulator can leave stale `*.lock` files in the AVD dir ("Running multiple emulators with the same AVD"); `03` removes them when no emulator runs.
- **Android login**: Chrome shows the FB form fields as unlabeled `EditText`s and the page can take minutes to load through the proxy.
  An existing session in the emulator's Chrome may not be the test user (it was a personal account once): the step stops instead of using it,
  unless it is the test user's own (its first name is saved to `~/.config/fb-unity-sdk-test/test_user_name` after a verified login).
  The form fields: tap each one (Tab doesn't reach the password), close the keyboard, then tap "Log in" (Enter doesn't submit).
  Fresh Chrome shows first-run screens ("Use without an account") and a fresh device Android's "Viewing full screen" hint, which pauses Unity; both are dismissed.
  Taps are scoped to one package (Chrome, Play Store, System UI) so labels like "Phone" on the launcher can't be hit.
- **Leftover simulators**: each booted simulator keeps using CPU; earlier versions left one per run running. `99_stop_devices.sh` shuts them down.
- **SwiftPM in a sandbox**: `sandbox-exec: Operation not permitted` → `-IDEPackageSupportDisableManifestSandbox=YES -IDEPackageSupportDisablePluginExecutionSandbox=YES`.
- **Simulator arch**: Unity defaults the simulator SDK to x86_64 → harness sets `simulatorSdkArchitecture = ARM64`.
- **Simulator device type**: newest runtimes may not support e.g. "iPhone 17" (only odd types like "iPhone Duo", which screenshot black). The auto-pick takes the newest plain "iPhone N" and then the newest runtime that supports it.
- **StoreKit Testing** needs ad-hoc signing + `get-task-allow` (else storekitd: "not installed for development"), a fresh install per run
  (transaction ids restart at 0 and the FB SDK dedups by id), and ~90 s before FB uploads purchase events.
- **Objective-C test code**: UnityFramework hides the `IAP*` C symbols (use the ObjC runtime: `[[IAPUnityInterface sharedInstance] …]`);
  Unity's test target disables ObjC exceptions (XCTAssert needs `GCC_ENABLE_OBJC_EXCEPTIONS=YES`).
- **iOS custom-scheme URLs** show "Open in …?"; unanswered `simctl openurl` prompts queue and shift results — use the XCUITest; reboot sim to clear.
- **iOS warm start**: opening a URL while the app is foreground causes no pause/resume → press Home first (real-world flow).
- **ATT prompt on fresh installs** blocks hosted XCTests (they can't tap system alerts) and stalled FB uploads during the IAP test →
  scripts pass `FBTEST_SKIP_ATT=1` everywhere except the login test, which taps "Allow".
- **iOS web login form**: wait for the field's own keyboard focus before `typeText`; after the email, the keyboard accessory bar
  (⌃ ⌄ ✓) covers the password field → tap its "Next" button. Fresh simulators have no FB web session, so the form appears;
  reused ones go straight to "Continue as …".
- **adb restarts** during Unity builds (`daemon not running`) → `android_install` waits and retries.
- **Config precedence**: env vars given on the command line override `config.env` (e.g. `FBTEST_WORKDIR=... run_all.sh`).
- **Android GPBL**: bridges before D117363145 (landed 2026-12-09) log nothing about failures; newer ones log under `IAPUnityAndroidWrapper`; the harness reads the private `productDetailsMap` and the `*_PRODUCT_ID` constants via JNI reflection.
  In-app and subscription products arrive in separate queries (~0.5 s apart), so wait for every expected ID before checking or purchasing.
  Purchases work on a Play-image emulator if its Google account is a license tester.
- **Unity Debug.Log on iOS** goes to stdout (not captured for UI-test launches) → harness mirrors `[FBTEST]` lines to `NSLog`.
- **Safety**: logs are redacted (user tokens, client token, password, Gmail). xcresult bundles may contain typed text — delete before sharing.
  Don't `rm -rf` the export dir from inside it; Unity replaces it on export.

## 5. Files
- `SPEC.md` — inputs/prerequisites; `config.env.example` — config template.
- `scripts/` — runnable steps; `scripts/lib/common.sh` (config, tools, helpers), `scripts/lib/analyze.py` (log → results).
- `assets/unity/FBTest/` — harness copied into `Assets/FBTest`: `FBAutoTest.cs` (runtime test runner; launch modes via
  Android intent extra `fbtest_mode` / iOS env `FBTEST_MODE`: `iap` (consumable), `iap_nonconsumable`, `iap_subscription`, `applink`), `Editor/FBTestBuild.cs` (Configure/Resolve/Build/BuildIOS,
  App Link scheme), `Editor/FBTestStoreKitPostProcess.cs` (Xcode wiring: StoreKit, UI tests, ATT, entitlements),
  `Editor/FBTestStripProvider.cs`, `Editor/FBTestBillingDependencies.xml` (Play Billing 7.1.1), `Editor/iOSTests/*.m.txt`, `Plugins/iOS/FBTestNative.mm`.
- `assets/applink_sender/` — Android helper that opens links with an `al_applink_data` Bundle.
- `references/known_issues.md` — baseline findings to diff against.

## 6. References
- FBSDK Onboarding doc ("Note on the IAP sample scene"): https://docs.google.com/document/d/1vaYUphrgTFnXo1YBxJK2lK5wUIOnuUd0_BdVkt01kvg
- [2026H2] Unity SDK Compatibility QA Test Plan: doc `19eA_6vRYWNbVDPPJxxbM3scPiJk-3Au2PWfJbPx-bc0`
- GPBL V8+ IAP Testing — Setup Guide (CoffeeShop Play listing, license testers): doc `1EnX4a2FWmsF3Wo1kKRIl4iekiJEtKK-Uf7u_gtLgvtQ`
- GPBL bridge diffs: D73043895, D73043963, D73044061, D73044507; packaging fix D105221090; product-ID fix + logging D117363145 (landed 2026-12-09)
