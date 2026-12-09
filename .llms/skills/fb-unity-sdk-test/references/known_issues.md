# Known-issue baseline (FB Unity SDK 19.0.1, Unity 6000.3.29f1, run 2026-12-07/08)

Backtick names are matched against check names by `90_report.sh` to tag repeats as "known issue".
Re-verify each against the version under test; remove entries once fixed.

## SDK / package bugs
- `IAP_BRIDGE` (Android) — `com.facebook.unity.gpbl.iapunity.IAPUnityInterface` is not in the .unitypackage; `IAPAndroidImpl.cs` throws `ClassNotFoundException`. The bridge lives in `UnitySDK/IAP-android-wrapper` (built manually, `./gradlew :IAPUnity:assembleRelease`, JDK 17). D105221090 (May 2026) packaged `Assets/Scripts` + `Assets/IAPiOS` but not the AAR.
- `LOGPURCHASE_VALUE` (iOS) — `FB.LogPurchase(4.99m)` reaches the iOS SDK as float32 (`4.989999771118164`). Android sends 4.99; iOS auto-logged values are exact.
- `ACTIVATE_APP_COLD_START` — `fb_mobile_activate_app` not logged on cold start/first install (no install ping on Android); logged after background->foreground. Likely because lifecycle tracking starts at `FB.Init` after the Unity activity already resumed. Unconfirmed root cause.
- `APPLINK_EXTRAS_` (Android) — `IAppLinkResult.Extras` is null: the Java wrapper puts extras as a JSON string; the C# result expects a dictionary. Data only in `RawResult`.
- `APPLINK_REF_` (iOS) — `IAppLinkResult.Ref` never set: `FBUnityUtility appLinkDataFromUrl` has `// TODO - Try to parse ref param out and pass back`.
- `IAP_AUTOLOG_com.fbsdk.unity.consumable` (iOS) — consumables are only auto-logged when Info.plist has `SKIncludeConsumableInAppPurchaseHistory=YES`; the package's Xcode post-process does not add it.

## Smaller / packaging
- Graph API versions differ: Android native v16.0, Unity C# `FB.API` v24.0, iOS native v26.0.
- `FBSDKUnityStoreKit.storekit` ships under an `Editor/` folder and is never copied into the Xcode project or scheme.
- The iOS StoreKit bridge swallows errors (no logs when products are missing or a purchase fails). The Android GPBL bridge logs them since D117363145, except a subscription with no offers, which still returns silently.
- Editor DLL injects legacy `com.android.support:*:25.3.1` (needs Jetifier).
- `FacebookSettings.asset` is not created in batch mode (harness creates it).
- iOS links FacebookCore/AEM/Login/Share wrapper modules into both app and UnityFramework (`Class … is implemented in both`).
- Access token expiry reported as 9999-12-31 on both platforms.
- Typo in Android warning "Activite app only needs to be called once".
- Android target_url = opened URL (native AppLinkData semantics); iOS target_url = al_applink_data target_url.
- No C# event when a link arrives while the app is running; apps must call `FB.GetAppLink()` on resume.

## Configuration (not SDK bugs)
- `IAP_AUTOLOG` (Android) WARN with `is_implicit_purchase_logging_enabled=0`: the app's `app_events_feature_bitmask` lacks Android bits 8 (auto logging) and 16 (IAP auto logging). App 421415891237674 (IOS SDK Hackbook) has them off; iOS reads other bits and auto-logs.
- iOS Classic Login requires ATT authorization; otherwise FBSDKLoginKit v17+ downgrades to Limited Login (`GRAPH_ME` 400 is then expected).
- Android has no URL filter until `FacebookSettings.AppLinkSchemes` is set (SDK puts it on `FBUnityAppLinkActivity`).
