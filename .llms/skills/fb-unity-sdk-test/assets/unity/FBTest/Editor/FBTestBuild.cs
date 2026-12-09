using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch-mode entry points:
//   -executeMethod FBTestBuild.Configure   (FB settings, manifest, player settings, gradle templates, scenes)
//   -executeMethod FBTestBuild.Resolve     (External Dependency Manager -> gradle deps)
//   -executeMethod FBTestBuild.Build       (APK)
// App ID / client token come from env vars FB_APP_ID / FB_CLIENT_TOKEN.
public static class FBTestBuild
{
    const string PackageName = "com.fbsdk.unitytest";
    const string AutoTestScene = "Assets/FBTest/AutoTest.unity";
    static string EditorRoot { get { return BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None); } }
    static string OutApk { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../build/fbtest.apk")); } }

    public static void Configure()
    {
        string appId = Environment.GetEnvironmentVariable("FB_APP_ID");
        string clientToken = Environment.GetEnvironmentVariable("FB_CLIENT_TOKEN");
        if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(clientToken))
        {
            Debug.LogError("[FBTESTBUILD] FB_APP_ID and FB_CLIENT_TOKEN env vars are required (no placeholders: app events/settings calls fail with a fake token)");
            EditorApplication.Exit(3);
            return;
        }

        // --- FB settings ---
        EnsureSettingsAsset();
        Facebook.Unity.Settings.FacebookSettings.AppLabels = new List<string> { "FBSDK Unity Test" };
        Facebook.Unity.Settings.FacebookSettings.AppIds = new List<string> { appId };
        Facebook.Unity.Settings.FacebookSettings.ClientTokens = new List<string> { clientToken };
        Facebook.Unity.Settings.FacebookSettings.SelectedAppIndex = 0;
        Facebook.Unity.Settings.FacebookSettings.AutoLogAppEventsEnabled = true;
        Facebook.Unity.Settings.FacebookSettings.AdvertiserIDCollectionEnabled = true;
        var inst = typeof(Facebook.Unity.Settings.FacebookSettings)
            .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as UnityEngine.Object;
        if (inst != null) EditorUtility.SetDirty(inst);
        AssetDatabase.SaveAssets();
        Debug.Log("[FBTESTBUILD] FB settings: appId=" + appId + " asset=" + (inst != null ? AssetDatabase.GetAssetPath(inst) : "null"));

        // --- Player settings ---
        PlayerSettings.companyName = "FBSDKTest";
        PlayerSettings.productName = "FBSDK Unity Test";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, PackageName);
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)25;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

        // --- Gradle templates so EDM can inject dependencies ---
        string pluginDir = "Assets/Plugins/Android";
        Directory.CreateDirectory(pluginDir);
        foreach (var f in new[] { "mainTemplate.gradle", "settingsTemplate.gradle", "gradleTemplate.properties" })
        {
            string dst = Path.Combine(pluginDir, f);
            if (!File.Exists(dst)) File.Copy(Path.Combine(EditorRoot, "Tools/GradleTemplates", f), dst);
        }
        // AndroidX + Jetifier are required by the FB Android SDK.
        string props = Path.Combine(pluginDir, "gradleTemplate.properties");
        string p = File.ReadAllText(props);
        if (!p.Contains("android.useAndroidX")) p += "\nandroid.useAndroidX=true\n";
        if (!p.Contains("android.enableJetifier")) p += "android.enableJetifier=true\n";
        // Gradle ignores HTTP(S)_PROXY env vars; pass a corporate proxy through as JVM system props.
        string proxyHost = Environment.GetEnvironmentVariable("FBTEST_PROXY_HOST");
        string proxyPort = Environment.GetEnvironmentVariable("FBTEST_PROXY_PORT");
        if (!string.IsNullOrEmpty(proxyHost) && !string.IsNullOrEmpty(proxyPort) && !p.Contains("systemProp.https.proxyHost"))
            p += "systemProp.http.proxyHost=" + proxyHost + "\nsystemProp.http.proxyPort=" + proxyPort +
                 "\nsystemProp.https.proxyHost=" + proxyHost + "\nsystemProp.https.proxyPort=" + proxyPort + "\n";
        File.WriteAllText(props, p);

        // --- FB AndroidManifest ---
        Facebook.Unity.Editor.ManifestMod.GenerateManifest();

        // --- AutoTest scene ---
        Directory.CreateDirectory("Assets/FBTest");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        new GameObject("FBAutoTest").AddComponent<FBAutoTest>();
        EditorSceneManager.SaveScene(scene, AutoTestScene);

        var scenes = new List<string> { AutoTestScene };
        scenes.AddRange(Directory.GetFiles("Assets/FacebookSDK/Examples/Mobile", "*.unity").Select(s => s.Replace('\\', '/')).OrderBy(s => s.Contains("MainMenu") ? 0 : 1));
        EditorBuildSettings.scenes = scenes.Select(s => new EditorBuildSettingsScene(s, true)).ToArray();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FBTESTBUILD] Configure done. scenes=" + string.Join(",", scenes.ToArray()));
    }

    static void EnsureSettingsAsset()
    {
        var t = typeof(Facebook.Unity.Settings.FacebookSettings);
        const BindingFlags all = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, string> c = n => { var f = t.GetField(n, all); return f == null ? null : f.GetValue(null) as string; };
        string dir = c("FacebookSettingsPath"), name = c("FacebookSettingsAssetName"), ext = c("FacebookSettingsAssetExtension");
        Debug.Log("[FBTESTBUILD] settings consts path=" + dir + " name=" + name + " ext=" + ext);
        string assetPath = "Assets/" + dir + "/" + name + ext;
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath) == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance(t), assetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        Debug.Log("[FBTESTBUILD] settings asset at " + assetPath + " exists=" + File.Exists(assetPath));
    }

    public static void Resolve()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        var t = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("GooglePlayServices.PlayServicesResolver", false)).FirstOrDefault(x => x != null);
        if (t == null) { Debug.LogError("[FBTESTBUILD] EDM PlayServicesResolver not loaded"); EditorApplication.Exit(2); return; }
        var m = t.GetMethod("ResolveSync", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(bool) }, null);
        object ok = m.Invoke(null, new object[] { true });
        Debug.Log("[FBTESTBUILD] EDM ResolveSync returned " + ok);
        AssetDatabase.Refresh();
    }

    // Configure an App Link URL scheme so the SDK's manifest/plist generation registers it
    // (Android: intent-filter on FBUnityDeepLinkingActivity; iOS: CFBundleURLSchemes).
    static void ConfigureAppLinkScheme()
    {
        string scheme = Environment.GetEnvironmentVariable("FBTEST_APPLINK_SCHEME") ?? "fbunitytest";
        var fs = typeof(Facebook.Unity.Settings.FacebookSettings);
        var urlT = fs.Assembly.GetTypes().First(t => t.Name == "UrlSchemes");
        var ctor = urlT.GetConstructors().OrderBy(c => c.GetParameters().Length).First();
        object inst = ctor.Invoke(ctor.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray());
        urlT.GetProperty("Schemes").SetValue(inst, new List<string> { scheme });
        var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(urlT));
        list.Add(inst);
        fs.GetProperty("AppLinkSchemes", BindingFlags.Static | BindingFlags.Public).SetValue(null, list);
        var settings = fs.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as UnityEngine.Object;
        if (settings != null) EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log("[FBTESTBUILD] AppLinkSchemes=[" + scheme + "] (UrlSchemes ctor params=" + ctor.GetParameters().Length + ")");
    }

    public static void BuildIOS()
    {
        ConfigureAppLinkScheme();
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../build/ios"));
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, PackageName);
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
        PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        var opts = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = outDir,
            target = BuildTarget.iOS,
            options = BuildOptions.Development,
        };
        BuildReport r = BuildPipeline.BuildPlayer(opts);
        Debug.Log("[FBTESTBUILD] iOS export result=" + r.summary.result + " errors=" + r.summary.totalErrors + " out=" + outDir);
        if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    public static void Build()
    {
        ConfigureAppLinkScheme();
        Facebook.Unity.Editor.ManifestMod.GenerateManifest();
        Directory.CreateDirectory(Path.GetDirectoryName(OutApk));
        EditorUserBuildSettings.buildAppBundle = false;
        // The GPBL bridge's product IDs live in the CoffeeShop Play Console listing, so Android IAP testing needs that package name.
        string androidPkg = Environment.GetEnvironmentVariable("FBTEST_ANDROID_PACKAGE") ?? "com.facebook.adssdk.coffeeshop";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, androidPkg);
        Debug.Log("[FBTESTBUILD] Android package=" + androidPkg);
        var opts = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = OutApk,
            target = BuildTarget.Android,
            options = BuildOptions.Development,
        };
        BuildReport r = BuildPipeline.BuildPlayer(opts);
        Debug.Log("[FBTESTBUILD] Build result=" + r.summary.result + " errors=" + r.summary.totalErrors + " size=" + r.summary.totalSize + " out=" + OutApk);
        if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
