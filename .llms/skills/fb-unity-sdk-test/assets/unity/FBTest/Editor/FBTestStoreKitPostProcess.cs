#if UNITY_IOS
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

// Test-harness only. Wires the package's FBSDKUnityStoreKit.storekit into the exported Xcode project:
//  1. copies it next to the .xcodeproj and sets it as the Unity-iPhone scheme's StoreKit configuration (for Xcode ▶︎ Run)
//  2. adds it + an SKTestSession-based XCTest (FBTestIAPBridgeTests.m) to the "Unity-iPhone Tests" target
public static class FBTestStoreKitPostProcess
{
    const string TestSrc = "Assets/FBTest/Editor/iOSTests/FBTestIAPBridgeTests.m.txt";

    [PostProcessBuild(500)]
    public static void OnPostprocess(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;

        // Looked up by name: packages up to 19.0.1 ship it under Assets/IAPiOS, later ones under Assets/FacebookSDK/Examples/IAP.
        string storeKitSrc = System.Array.Find(
            System.Array.ConvertAll(AssetDatabase.FindAssets("FBSDKUnityStoreKit"), AssetDatabase.GUIDToAssetPath),
            p => p.EndsWith("/FBSDKUnityStoreKit.storekit"));
        if (storeKitSrc == null) throw new FileNotFoundException("FBSDKUnityStoreKit.storekit not found in the project");
        Debug.Log("[FBTESTBUILD] StoreKit config: " + storeKitSrc);
        File.Copy(storeKitSrc, Path.Combine(path, "FBSDKUnityStoreKit.storekit"), true);
        Directory.CreateDirectory(Path.Combine(path, "FBTestTests"));
        File.Copy(TestSrc, Path.Combine(path, "FBTestTests/FBTestIAPBridgeTests.m"), true);

        string projPath = PBXProject.GetPBXProjectPath(path);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        string testTarget = proj.TargetGuidByName(PBXProject.GetUnityTestTargetName());
        string skGuid = proj.AddFile("FBSDKUnityStoreKit.storekit", "FBSDKUnityStoreKit.storekit");
        proj.AddFileToBuild(testTarget, skGuid); // resource of the test bundle, so SKTestSession can find it
        string testGuid = proj.AddFile("FBTestTests/FBTestIAPBridgeTests.m", "FBTestTests/FBTestIAPBridgeTests.m");
        proj.AddFileToBuild(testTarget, testGuid);
        proj.AddFrameworkToProject(testTarget, "StoreKitTest.framework", false);
        proj.AddFrameworkToProject(testTarget, "StoreKit.framework", false);
        proj.SetBuildProperty(testTarget, "GCC_ENABLE_OBJC_EXCEPTIONS", "YES"); // XCTAssert macros use @try

        // storekitd only accepts StoreKit test configs for apps "installed for development" (get-task-allow).
        File.WriteAllText(Path.Combine(path, "FBTestDev.entitlements"),
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
            "<plist version=\"1.0\"><dict><key>get-task-allow</key><true/></dict></plist>\n");
        proj.SetBuildProperty(proj.GetUnityMainTargetGuid(), "CODE_SIGN_ENTITLEMENTS", "FBTestDev.entitlements");

        // --- ATT prompt so FBSDKLoginKit v17+ can do Classic Login instead of downgrading to Limited Login ---
        if (System.Environment.GetEnvironmentVariable("FBTEST_ENABLE_ATT") != "0")
        {
            var attPlist = new PlistDocument();
            string attPlistPath = Path.Combine(path, "Info.plist");
            attPlist.ReadFromFile(attPlistPath);
            attPlist.root.SetString("NSUserTrackingUsageDescription", "This allows us to provide a better login experience");
            attPlist.WriteToFile(attPlistPath);

            string ac = Path.Combine(path, "Classes/UnityAppController.mm");
            string src = File.ReadAllText(ac);
            if (!src.Contains("ATTrackingManager"))
            {
                src = "#import <AppTrackingTransparency/AppTrackingTransparency.h>\n" + src;
                src = Regex.Replace(src, @"(- \(void\)applicationDidBecomeActive:\(UIApplication\*\)application\s*\{)",
                    "$1\n    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 1 * NSEC_PER_SEC), dispatch_get_main_queue(), ^{\n" +
                    "        // FBTEST_SKIP_ATT=1 (runtime env): don't show the prompt (hosted XCTests can't dismiss it)\n" +
                    "        if ([[[NSProcessInfo processInfo] environment][@\"FBTEST_SKIP_ATT\"] isEqualToString:@\"1\"]) return;\n" +
                    "        if (@available(iOS 14, *)) {\n" +
                    "            [ATTrackingManager requestTrackingAuthorizationWithCompletionHandler:^(ATTrackingManagerAuthorizationStatus status) {\n" +
                    "                NSLog(@\"ATT status: %lu\", (unsigned long)status);\n" +
                    "            }];\n" +
                    "        }\n" +
                    "    });\n");
                File.WriteAllText(ac, src);
            }
            proj.AddFrameworkToProject(proj.GetUnityFrameworkTargetGuid(), "AppTrackingTransparency.framework", true);
            Debug.Log("[FBTESTBUILD] ATT: NSUserTrackingUsageDescription + request in applicationDidBecomeActive");
        }

        // Experiment toggle: keep finished SK2 consumables in transaction history (iOS 18+).
        if (System.Environment.GetEnvironmentVariable("FBTEST_SK_INCLUDE_CONSUMABLES") == "1")
        {
            var plist = new PlistDocument();
            string plistPath = Path.Combine(path, "Info.plist");
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("SKIncludeConsumableInAppPurchaseHistory", true);
            plist.WriteToFile(plistPath);
            Debug.Log("[FBTESTBUILD] Info.plist SKIncludeConsumableInAppPurchaseHistory=YES");
        }
        // --- UI test target that drives FB login in the system web-auth sheet ---
        File.Copy("Assets/FBTest/Editor/iOSTests/FBTestLoginUITests.m.txt", Path.Combine(path, "FBTestTests/FBTestLoginUITests.m"), true);
        string mainTarget = proj.GetUnityMainTargetGuid();
        string uiTarget = proj.AddTarget("FBTestUITests", ".xctest", "com.apple.product-type.bundle.ui-testing");
        proj.AddSourcesBuildPhase(uiTarget);
        proj.AddFrameworksBuildPhase(uiTarget);
        proj.AddResourcesBuildPhase(uiTarget);
        proj.AddFileToBuild(uiTarget, proj.AddFile("FBTestTests/FBTestLoginUITests.m", "FBTestTests/FBTestLoginUITests.m"));
        File.Copy("Assets/FBTest/Editor/iOSTests/FBTestAppLinkUITests.m.txt", Path.Combine(path, "FBTestTests/FBTestAppLinkUITests.m"), true);
        proj.AddFileToBuild(uiTarget, proj.AddFile("FBTestTests/FBTestAppLinkUITests.m", "FBTestTests/FBTestAppLinkUITests.m"));
        proj.AddTargetDependency(uiTarget, mainTarget);
        foreach (var kv in new[] {
            new[] { "PRODUCT_NAME", "FBTestUITests" }, new[] { "PRODUCT_BUNDLE_IDENTIFIER", "com.fbsdk.unitytest.uitests" },
            new[] { "TEST_TARGET_NAME", "Unity-iPhone" }, new[] { "SDKROOT", "iphoneos" },
            new[] { "SUPPORTED_PLATFORMS", "iphoneos iphonesimulator" }, new[] { "IPHONEOS_DEPLOYMENT_TARGET", "15.0" },
            new[] { "GENERATE_INFOPLIST_FILE", "YES" }, new[] { "TARGETED_DEVICE_FAMILY", "1,2" },
            new[] { "CLANG_ENABLE_OBJC_ARC", "YES" }, new[] { "GCC_ENABLE_OBJC_EXCEPTIONS", "YES" },
            new[] { "LD_RUNPATH_SEARCH_PATHS", "$(inherited) @executable_path/Frameworks @loader_path/Frameworks" },
            new[] { "CODE_SIGN_STYLE", "Manual" }, new[] { "ENABLE_BITCODE", "NO" } })
            proj.SetBuildProperty(uiTarget, kv[0], kv[1]);
        proj.WriteToFile(projPath);

        // Scheme: StoreKit configuration for Xcode Run.
        string scheme = Path.Combine(path, "Unity-iPhone.xcodeproj/xcshareddata/xcschemes/Unity-iPhone.xcscheme");
        if (File.Exists(scheme))
        {
            string xml = File.ReadAllText(scheme);
            if (!xml.Contains("StoreKitConfigurationFileReference"))
            {
                xml = Regex.Replace(xml, @"(<LaunchAction[^>]*>)",
                    "$1\n      <StoreKitConfigurationFileReference\n         identifier = \"../FBSDKUnityStoreKit.storekit\">\n      </StoreKitConfigurationFileReference>",
                    RegexOptions.Singleline);
                File.WriteAllText(scheme, xml);
            }
            xml = File.ReadAllText(scheme);
            if (!xml.Contains("FBTestUITests.xctest"))
            {
                xml = Regex.Replace(xml, @"(<Testables>)",
                    "$1\n         <TestableReference skipped=\"NO\">\n            <BuildableReference BuildableIdentifier=\"primary\" BlueprintIdentifier=\"" + uiTarget +
                    "\" BuildableName=\"FBTestUITests.xctest\" BlueprintName=\"FBTestUITests\" ReferencedContainer=\"container:Unity-iPhone.xcodeproj\">\n            </BuildableReference>\n         </TestableReference>",
                    RegexOptions.Singleline);
                File.WriteAllText(scheme, xml);
            }
        }
        Debug.Log("[FBTESTBUILD] StoreKit config + IAP XCTest wired into Xcode project");
    }
}
#endif
