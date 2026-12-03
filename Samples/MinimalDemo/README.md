# Facebook SDK for Unity: minimal demo

A one-scene Unity 6 LTS project that calls the core Facebook SDK APIs on a device:

| Button | Calls |
|---|---|
| FB.Init | `FB.Init` with the app ID from Facebook settings |
| Login (classic) | `FB.LogInWithReadPermissions(["public_profile"])` |
| Login (Limited, iOS) | `FB.Mobile.LoginWithTrackingPreference(LoginTracking.LIMITED, ...)`. The SDK supports Limited Login on iOS only, so the button is disabled elsewhere |
| LogAppEvent | `FB.LogAppEvent(AppEventName.AchievedLevel, ...)` |
| Graph API: /me | `FB.API("/me?fields=id,name", ...)`. Needs a classic login, because Limited Login returns no access token |
| Logout | `FB.LogOut()` |

Results go to an on-screen log and to the device log, prefixed with `[FacebookDemo]`.
All the code is in `Assets/MinimalDemo/FacebookDemo.cs`, and the scene is `Assets/MinimalDemo/Main.unity`.

Tested with Unity 6000.3.29f1 and Facebook SDK for Unity 19.0.1.

## 1. Open the project

1. Install Unity 6000.3 LTS from Unity Hub, with the **iOS Build Support** and/or
   **Android Build Support** modules.
2. In Unity Hub, choose **Add > Add project from disk** and select this `MinimalDemo` folder.

The project does not include the SDK, so its script doesn't compile until you finish step 2. When
Unity asks whether to open the project in Safe Mode, choose **Ignore**, then import the SDK.

## 2. Import the SDK

1. Download `facebook-unity-sdk-<version>.zip` from the
   [latest release](https://github.com/meta/facebook-sdk-for-unity/releases/latest) and unzip it.
2. In Unity, choose **Assets > Import Package > Custom Package...**, pick
   `facebook-unity-sdk-<version>.unitypackage`, and import everything.

The package includes example scenes that use Unity UI, so this project's `Packages/manifest.json`
lists `com.unity.ugui`. If you import the SDK into a new empty project of your own, add **Unity UI**
from the Package Manager first, or the examples fail to compile.

## 3. Set your app ID

1. Create an app at [developers.facebook.com/apps](https://developers.facebook.com/apps) and add
   Facebook Login to it.
2. In Unity, choose **Facebook > Edit Settings** and fill in **App Name**, **Facebook App Id** and
   **Client Token** (App Dashboard > App settings > Advanced > Security).

Do not commit your app ID or client token to a public repository.

## 4. Build for iOS

1. **File > Build Profiles > iOS**, then **Switch Platform**.
2. **Player Settings > Other Settings**: set **Bundle Identifier** to the one registered in your
   app's iOS settings, and **Target minimum iOS Version** to **15.0** or higher.
3. **Build**, then open the exported project in Xcode:
   - **No other plugin uses CocoaPods (the default):** open `Unity-iPhone.xcodeproj`. The SDK adds
     the Facebook iOS SDK as a Swift package (`https://github.com/meta/facebook-ios-sdk`), and
     Xcode downloads it on the first build.
   - **Another plugin adds CocoaPods dependencies:** the External Dependency Manager writes a
     `Podfile` and runs `pod install`. Open `Unity-iPhone.xcworkspace`. Do not add `FBSDK` pods to
     the Podfile, or the app links two copies of the SDK; the build log warns if it finds them.
4. Select your signing team for the `Unity-iPhone` target, choose a connected iPhone, and **Run**.

## 5. Build for Android

1. **File > Build Profiles > Android**, then **Switch Platform**.
2. **SDK 19.0.1 and earlier only:** select `Assets/FacebookSDK/Plugins/Windows/x86/XInputInterface.dll`
   and, in the Inspector, tick **Android** under **Exclude Platforms** and click **Apply**. Do the
   same for `.../Windows/x64/XInputInterface.dll`. Otherwise the build fails with "Cannot include
   plugin ... XInputInterface.dll since plugin with the same name and architecture was already
   added".
3. **Player Settings > Other Settings**: set **Package Name** to the one registered in your app's
   Android settings.
4. Add your signing key hash to the app's Android settings. **Facebook > Edit Settings** shows the
   debug key hash under **Android Build Facebook Settings**.
5. When asked, let the External Dependency Manager resolve the Android dependencies (or choose
   **Assets > External Dependency Manager > Android Resolver > Force Resolve**).
6. **Build And Run** with a device connected over USB.

## Troubleshooting

- **The iOS login page says `limited.facebook.com`:** expected when the user has not allowed
  tracking through App Tracking Transparency. The Facebook iOS SDK then signs in through its
  limited-login domain, even for a classic login.
- **`Library not loaded: @rpath/FBAEMKit.framework` on iOS launch:** you are on an SDK older than
  19.0.1, or the Podfile still adds `FBSDK` pods next to the Swift package. Update the SDK and
  remove those pods.
- **Login returns "Invalid key hash" on Android:** the key hash in the app's Android settings does
  not match the key that signed the build.
