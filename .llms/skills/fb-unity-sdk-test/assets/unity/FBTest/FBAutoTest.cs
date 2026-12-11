using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Facebook.Unity;
using Facebook.Unity.Example;   // IAPWrapper (global namespace in packages up to 19.0.1)
using UnityEngine;
using UnityEngine.SceneManagement;

// Automated smoke test for the Facebook Unity SDK.
// Every result is logged as "[FBTEST] <STEP> <PASS|FAIL|INFO> <details>" so it can be scraped from logcat.
public class FBAutoTest : MonoBehaviour
{
#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void FBTest_EnableLogging();
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void FBTest_Flush();
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string FBTest_Info();
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void FBTest_NSLog(string msg);
#endif
    private readonly List<string> lines = new List<string>();
    private bool launchedFromLink;
    private int resumeCount;

    private void LogAppLink(string step, IAppLinkResult r)
    {
        if (r == null) { Log(step, "FAIL", "null result"); return; }
        if (!string.IsNullOrEmpty(r.Error)) { Log(step, "FAIL", "error=" + r.Error); return; }
        string extras = r.Extras == null ? "null" : "{" + string.Join(",", r.Extras.Select(kv => kv.Key + "=" + kv.Value).ToArray()) + "}";
        bool has = !string.IsNullOrEmpty(r.Url) || !string.IsNullOrEmpty(r.TargetUrl);
        if (step == "APPLINK_LAUNCH" && has) launchedFromLink = true;
        Log(step, has ? "PASS" : "INFO", string.Format("url={0} | target_url={1} | ref={2} | extras={3} | raw={4}",
            r.Url, r.TargetUrl, r.Ref, extras, r.RawResult));
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused && FB.IsInitialized) StartCoroutine(ResumeAppLink());
    }

    private IEnumerator ResumeAppLink()
    {
        yield return new WaitForSeconds(1f);
        int n = ++resumeCount;
        Log("RESUME", "INFO", "app resumed #" + n + "; calling FB.GetAppLink");
        FB.GetAppLink(r => LogAppLink("APPLINK_RESUME", r));
    }
    private Vector2 scroll;
    private bool loginStarted;

    private void Log(string step, string status, string detail)
    {
        string msg = string.Format("[FBTEST] {0} {1} {2}", step, status, detail);
        Debug.Log(msg);
#if UNITY_IOS && !UNITY_EDITOR
        FBTest_NSLog(msg); // so it shows up in the simulator's unified log (stdout isn't captured for UI-test launches)
#endif
        lines.Insert(0, string.Format("{0} {1} {2}", step, status, detail));
    }

    private IEnumerator Start()
    {
        Log("BOOT", "INFO", "Unity=" + Application.unityVersion + " UnitySDK=" + FacebookSdkVersion.Build + " pkg=" + Application.identifier);
        EnableNativeDebugLogging();

        // ---- 1. FB.Init ----
        bool initDone = false;
        float t0 = Time.realtimeSinceStartup;
        try
        {
            FB.Init(() => { initDone = true; }, shown => Log("INIT", "INFO", "OnHideUnity isGameShown=" + shown));
        }
        catch (Exception e)
        {
            Log("INIT", "FAIL", "exception: " + e);
        }
        while (!initDone && Time.realtimeSinceStartup - t0 < 20f) yield return null;
        if (initDone && FB.IsInitialized)
        {
            Log("INIT", "PASS", string.Format("IsInitialized=True AppId={0} IsLoggedIn={1} took={2:F2}s nativeSdk={3}",
                FB.AppId, FB.IsLoggedIn, Time.realtimeSinceStartup - t0, NativeSdkVersion()));
        }
        else
        {
            Log("INIT", "FAIL", "initDone=" + initDone + " IsInitialized=" + FB.IsInitialized);
            yield break;
        }
        LogNativeFlags();

        // ---- 1b. App links ----
        bool appLinkDone = false;
        FB.GetAppLink(r => { LogAppLink("APPLINK_LAUNCH", r); appLinkDone = true; });
        float tl = Time.realtimeSinceStartup;
        while (!appLinkDone && Time.realtimeSinceStartup - tl < 10f) yield return null;
        if (!appLinkDone) Log("APPLINK_LAUNCH", "FAIL", "FB.GetAppLink callback not received within 10s");
        if (Constants.IsMobile)
            FB.Mobile.FetchDeferredAppLinkData(r => LogAppLink("APPLINK_DEFERRED", r));
        string launchMode = LaunchMode();
        if (launchMode == "applink" || launchedFromLink)
        {
            Log("BOOT", "INFO", "app-link test launch (mode=" + launchMode + ", fromLink=" + launchedFromLink + "): skipping IAP and auto-login");
            yield break;
        }

        // ---- 2. App events ----
        try
        {
            FB.ActivateApp();
            FB.LogAppEvent("fbtest_custom_event", 3.5f, new Dictionary<string, object> { { "fbtest_param", "hello" }, { "run_ts", DateTime.UtcNow.ToString("o") } });
            FB.LogAppEvent(AppEventName.UnlockedAchievement, null, new Dictionary<string, object> { { AppEventParameterName.Description, "fbtest achievement" } });
            FB.LogAppEvent(AppEventName.CompletedTutorial, null, new Dictionary<string, object> { { AppEventParameterName.Success, "1" } });
            Log("APPEVENTS", "PASS", "ActivateApp + 3 LogAppEvent calls returned without exception");
        }
        catch (Exception e)
        {
            Log("APPEVENTS", "FAIL", "exception: " + e);
        }

        bool underXCTest = new[] { "XCTestConfigurationFilePath", "XCTestSessionIdentifier", "XCTestBundlePath", "XCInjectBundleInto" }
            .Any(k => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(k)))
            && Environment.GetEnvironmentVariable("FBTEST_FORCE_LOGIN") != "1";
        if (underXCTest) Log("BOOT", "INFO", "running as XCTest host: skipping app-driven IAP bridge calls and auto-login");

        // ---- 3. IAP ----
        try
        {
            FB.LogPurchase(4.99m, "USD", new Dictionary<string, object> { { AppEventParameterName.ContentID, "fbtest_sku_consumable" } });
            Log("IAP_LOGPURCHASE", "PASS", "FB.LogPurchase(4.99 USD) returned without exception");
        }
        catch (Exception e)
        {
            Log("IAP_LOGPURCHASE", "FAIL", "exception: " + e);
        }
        Log("IAP_BILLING_LIB", "INFO", "com.android.billingclient.api.BillingClient present=" + JavaClassExists("com.android.billingclient.api.BillingClient"));
        Log("IAP_FB_MANAGER", "INFO", "com.facebook.appevents.iap.InAppPurchaseManager present=" + JavaClassExists("com.facebook.appevents.iap.InAppPurchaseManager"));
#if UNITY_ANDROID && !UNITY_EDITOR
        string mode = LaunchMode();
        bool iapMode = mode != null && mode.StartsWith("iap");
        if (!string.IsNullOrEmpty(mode)) Log("BOOT", "INFO", "launch mode=" + mode);
        try
        {
            IAPWrapper.InitializeGPBL();
            Log("IAP_GPBL_INIT", "PASS", "IAPWrapper.InitializeGPBL() returned without exception");
        }
        catch (Exception e)
        {
            Log("IAP_GPBL_INIT", "FAIL", e.GetType().Name + ": " + FirstLine(e.Message));
        }
        // Billing connection + product queries are async (in-app and subscription queries return separately), so
        // poll the bridge's private state until every product it queries is present, or 20 s pass.
        string idSource;
        string[] productIds = GpblProductIds(out idSource);
        Log("IAP_GPBL_IDS", "INFO", "bridge queries " + string.Join(",", productIds) + " (" + idSource + ")");
        string state = "";
        for (int i = 0; i < 20; i++)
        {
            yield return new WaitForSeconds(1f);
            state = GpblState();
            if (Array.TrueForAll(productIds, id => state.Contains(id))) break;
        }
        Log("IAP_GPBL_STATE", "INFO", state);
        if (idSource.StartsWith("legacy"))  // billingManager may not have existed yet on the first read
        {
            productIds = GpblProductIds(out idSource);
            Log("IAP_GPBL_IDS", "INFO", "re-read: " + string.Join(",", productIds) + " (" + idSource + ")");
        }
        foreach (var id in productIds)
            Log("IAP_GPBL_PRODUCT", state.Contains(id) ? "PASS" : "FAIL", id + (state.Contains(id) ? " returned by Play" : " NOT returned by Play (purchase button for it will silently do nothing)"));
        if (iapMode)
        {
            try
            {
                if (mode == "iap_nonconsumable") { IAPWrapper.PurchaseNonConsumable(); Log("IAP_PURCHASE", "INFO", "IAPWrapper.PurchaseNonConsumable() called (product '" + productIds[1] + "'); watch for Play billing sheet"); }
                else if (mode == "iap_subscription") { IAPWrapper.PurchaseSubscription(); Log("IAP_PURCHASE", "INFO", "IAPWrapper.PurchaseSubscription() called (product '" + productIds[2] + "'); watch for Play billing sheet"); }
                else { IAPWrapper.PurchaseConsumable(); Log("IAP_PURCHASE", "INFO", "IAPWrapper.PurchaseConsumable() called (product '" + productIds[0] + "'); watch for Play billing sheet"); }
            }
            catch (Exception e) { Log("IAP_PURCHASE", "FAIL", e.GetType().Name + ": " + FirstLine(e.Message)); }
        }
#endif
#if UNITY_IOS && !UNITY_EDITOR
        if (!underXCTest) {
        try { IAPWrapper.InitializeSK2(); Log("IAP_SK2_INIT", "PASS", "IAPWrapper.InitializeSK2() returned without exception"); }
        catch (Exception e) { Log("IAP_SK2_INIT", "FAIL", e.GetType().Name + ": " + FirstLine(e.Message)); }
        yield return new WaitForSeconds(4f);
        try { IAPWrapper.PurchaseConsumable(); Log("IAP_PURCHASE", "PASS", "IAPWrapper.PurchaseConsumable() returned without exception (see native log for StoreKit outcome)"); }
        catch (Exception e) { Log("IAP_PURCHASE", "FAIL", e.GetType().Name + ": " + FirstLine(e.Message)); }
        }
#endif

        FlushAppEvents();

        // ---- 4. Login (auto-start after a short pause so logs settle) ----
        yield return new WaitForSeconds(3f);
        bool skipLogin = underXCTest;
#if UNITY_ANDROID && !UNITY_EDITOR
        skipLogin = skipLogin || (LaunchMode() ?? "").StartsWith("iap");
#endif
        if (!skipLogin) StartLogin(); else Log("LOGIN", "INFO", "auto-login skipped for this launch mode");
    }

    private void StartLogin()
    {
        if (loginStarted) return;
        loginStarted = true;
        Log("LOGIN", "INFO", "calling FB.LogInWithReadPermissions([public_profile])");
        FB.LogInWithReadPermissions(new List<string> { "public_profile" }, OnLogin);
    }

    private void OnLogin(ILoginResult r)
    {
        loginStarted = false;
        if (r == null) { Log("LOGIN", "FAIL", "null result"); return; }
        if (!string.IsNullOrEmpty(r.Error)) { Log("LOGIN", "FAIL", "error=" + r.Error); return; }
        if (r.Cancelled) { Log("LOGIN", "CANCELLED", "user cancelled; callback delivered OK"); return; }
        var tok = AccessToken.CurrentAccessToken;
        if (tok == null)
        {
            // iOS without ATT permission falls back to Limited Login: OIDC auth token + Profile, no Graph token.
            var auth = r.AuthenticationToken ?? FB.Mobile.CurrentAuthenticationToken();
            var prof = FB.Mobile.CurrentProfile();
            if (auth != null && !string.IsNullOrEmpty(auth.TokenString))
                Log("LOGIN", "PASS", string.Format("LIMITED login: authTokenLen={0} nonce={1} profileUserId={2} profileName={3}",
                    auth.TokenString.Length, auth.Nonce, prof != null ? prof.UserID : "null", prof != null ? prof.Name : "null"));
            else
                Log("LOGIN", "FAIL", "no access token and no auth token. raw=" + r.RawResult);
            return;
        }
        Log("LOGIN", "PASS", string.Format("userId={0} perms=[{1}] expires={2:u} tokenLen={3}",
            tok.UserId, string.Join(",", tok.Permissions.ToArray()), tok.ExpirationTime, tok.TokenString.Length));
        var authTok = r.AuthenticationToken ?? FB.Mobile.CurrentAuthenticationToken();
        Log("LOGIN", "INFO", string.Format("graphDomain={0} authTokenPresent={1} tokenPrefix={2}",
            tok.GraphDomain, authTok != null && !string.IsNullOrEmpty(authTok.TokenString), tok.TokenString.Substring(0, Math.Min(4, tok.TokenString.Length))));
        FB.API("/me?fields=id,name", HttpMethod.GET, g =>
        {
            if (!string.IsNullOrEmpty(g.Error)) Log("GRAPH_ME", "FAIL", g.Error + " body=" + g.RawResult);
            else Log("GRAPH_ME", "PASS", g.RawResult);
        });
        // A post-login event so it's attributed to the user.
        FB.LogAppEvent("fbtest_post_login_event");
        FlushAppEvents();
    }


    // Android: intent extra "fbtest_mode"; iOS/other: env var FBTEST_MODE (simctl: SIMCTL_CHILD_FBTEST_MODE).
    private static string LaunchMode()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var a = p.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var i = a.Call<AndroidJavaObject>("getIntent"))
            {
                string m = i.Call<string>("getStringExtra", "fbtest_mode");
                if (!string.IsNullOrEmpty(m)) return m;
            }
        }
        catch (Exception) { }
#endif
        return Environment.GetEnvironmentVariable("FBTEST_MODE") ?? "";
    }

#if UNITY_ANDROID && !UNITY_EDITOR

    private static AndroidJavaObject GetPrivateField(AndroidJavaObject obj, string name)
    {
        using (var c = obj.Call<AndroidJavaObject>("getClass"))
        using (var f = c.Call<AndroidJavaObject>("getDeclaredField", name))
        {
            f.Call("setAccessible", true);
            return f.Call<AndroidJavaObject>("get", obj);
        }
    }

    // Product IDs the bridge queries, in order consumable / non-consumable / subscription: read from
    // IAPBillingManager's *_PRODUCT_ID constants when the bridge has them, else the bridge's original literals.
    private static string[] GpblProductIds(out string source)
    {
        var legacy = new[] { "coffee", "unconsumed_coffee", "black_tea" };
        try
        {
            using (var cls = new AndroidJavaClass("com.facebook.unity.gpbl.iapunity.IAPUnityInterface"))
            using (var inst = cls.CallStatic<AndroidJavaObject>("getInstance"))
            using (var mgr = GetPrivateField(inst, "billingManager"))
            using (var mgrClass = mgr.Call<AndroidJavaObject>("getClass"))
            {
                var names = new[] { "CONSUMABLE_PRODUCT_ID", "NON_CONSUMABLE_PRODUCT_ID", "SUBSCRIPTION_PRODUCT_ID" };
                var ids = new string[names.Length];
                for (int i = 0; i < names.Length; i++)
                    using (var f = mgrClass.Call<AndroidJavaObject>("getDeclaredField", names[i]))
                    {
                        f.Call("setAccessible", true);
                        ids[i] = f.Call<string>("get", new object[] { null });
                    }
                source = "bridge constants";
                return ids;
            }
        }
        catch (Exception e)
        {
            source = "legacy literals; constants unreadable: " + FirstLine(e.Message);
            return legacy;
        }
    }

    // Reads IAPUnityInterface -> IAPBillingManager.{billingClient, productDetailsMap} via reflection.
    private static string GpblState()
    {
        try
        {
            using (var cls = new AndroidJavaClass("com.facebook.unity.gpbl.iapunity.IAPUnityInterface"))
            using (var inst = cls.CallStatic<AndroidJavaObject>("getInstance"))
            using (var mgr = GetPrivateField(inst, "billingManager"))
            {
                if (mgr == null) return "billingManager=null";
                using (var client = GetPrivateField(mgr, "billingClient"))
                using (var map = GetPrivateField(mgr, "productDetailsMap"))
                using (var keys = map.Call<AndroidJavaObject>("keySet"))
                    return "billingClientReady=" + (client != null && client.Call<bool>("isReady")) + " products=" + keys.Call<string>("toString");
            }
        }
        catch (Exception e) { return "state err: " + FirstLine(e.Message); }
    }
#endif

    // ---------- Android native helpers ----------
    private static string FirstLine(string s) { return string.IsNullOrEmpty(s) ? "" : s.Split('\n')[0]; }

    private static bool JavaClassExists(string name)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var cls = new AndroidJavaClass("java.lang.Class"))
            using (cls.CallStatic<AndroidJavaObject>("forName", name)) { return true; }
        }
        catch (Exception) { return false; }
#else
        return false;
#endif
    }

    private void EnableNativeDebugLogging()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var sdk = new AndroidJavaClass("com.facebook.FacebookSdk"))
            using (var lb = new AndroidJavaClass("com.facebook.LoggingBehavior"))
            {
                sdk.CallStatic("setIsDebugEnabled", true);
                foreach (var b in new[] { "APP_EVENTS", "REQUESTS", "GRAPH_API_DEBUG_WARNING", "GRAPH_API_DEBUG_INFO", "DEVELOPER_ERRORS" })
                {
                    using (var v = lb.GetStatic<AndroidJavaObject>(b)) sdk.CallStatic("addLoggingBehavior", v);
                }
            }
            Log("BOOT", "INFO", "native FB debug logging enabled (APP_EVENTS, REQUESTS)");
        }
        catch (Exception e) { Log("BOOT", "INFO", "could not enable native logging: " + FirstLine(e.Message)); }
#elif UNITY_IOS && !UNITY_EDITOR
        FBTest_EnableLogging();
#endif
    }

    private static string NativeSdkVersion()
    {
#if UNITY_IOS && !UNITY_EDITOR
        return "(see iOS native INFO line)";
#elif UNITY_ANDROID && !UNITY_EDITOR
        try { using (var sdk = new AndroidJavaClass("com.facebook.FacebookSdk")) return sdk.CallStatic<string>("getSdkVersion"); }
        catch (Exception e) { return "err:" + FirstLine(e.Message); }
#else
        return "n/a";
#endif
    }

    private void LogNativeFlags()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var sdk = new AndroidJavaClass("com.facebook.FacebookSdk"))
            {
                Log("INIT", "INFO", string.Format("native isInitialized={0} applicationId={1} autoLogAppEvents={2} autoInit={3} advertiserId={4}",
                    sdk.CallStatic<bool>("isInitialized"), sdk.CallStatic<string>("getApplicationId"),
                    sdk.CallStatic<bool>("getAutoLogAppEventsEnabled"), sdk.CallStatic<bool>("getAutoInitEnabled"),
                    sdk.CallStatic<bool>("getAdvertiserIDCollectionEnabled")));
            }
        }
        catch (Exception e) { Log("INIT", "INFO", "native flags err: " + FirstLine(e.Message)); }
#elif UNITY_IOS && !UNITY_EDITOR
        Log("INIT", "INFO", "iOS native " + FBTest_Info());
#endif
    }

    private void FlushAppEvents()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var act = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var loggerCls = new AndroidJavaClass("com.facebook.appevents.AppEventsLogger"))
            using (var logger = loggerCls.CallStatic<AndroidJavaObject>("newLogger", act))
            {
                logger.Call("flush");
            }
            Log("APPEVENTS_FLUSH", "INFO", "AppEventsLogger.flush() requested; see FacebookSDK.Request logcat for server response");
        }
        catch (Exception e) { Log("APPEVENTS_FLUSH", "FAIL", FirstLine(e.Message)); }
#elif UNITY_IOS && !UNITY_EDITOR
        FBTest_Flush();
        Log("APPEVENTS_FLUSH", "INFO", "FBSDKAppEvents.shared.flush() requested");
#endif
    }

    // ---------- UI ----------
    private void OnGUI()
    {
        GUI.skin.label.fontSize = GUI.skin.button.fontSize = Mathf.Max(20, Screen.width / 40);
        GUILayout.BeginArea(new Rect(20, 60, Screen.width - 40, Screen.height - 80));
        GUILayout.Label("FB Unity SDK AutoTest  (Init=" + FB.IsInitialized + "  LoggedIn=" + FB.IsLoggedIn + ")");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Login", GUILayout.Height(90))) StartLogin();
        if (GUILayout.Button("Log Event+Flush", GUILayout.Height(90))) { FB.LogAppEvent("fbtest_manual_event"); FlushAppEvents(); }
        if (GUILayout.Button("Logout", GUILayout.Height(90))) { FB.LogOut(); Log("LOGOUT", "INFO", "FB.LogOut called"); }
        if (GUILayout.Button("SDK Example Menu", GUILayout.Height(90))) SceneManager.LoadScene("MainMenu");
        GUILayout.EndHorizontal();
        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var l in lines) GUILayout.Label(l);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
