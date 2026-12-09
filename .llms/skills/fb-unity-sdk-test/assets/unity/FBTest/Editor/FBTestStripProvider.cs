using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Android;
using UnityEngine;

// Test-harness only: if another installed app uses the same FB App ID it owns the FacebookContentProvider<appId>
// authority and the test APK fails with INSTALL_FAILED_CONFLICTING_PROVIDER. The provider is only needed for
// photo/video sharing, so strip it (set FBTEST_STRIP_FB_CONTENT_PROVIDER=0 to keep it).
public class FBTestStripProvider : IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 10000; } }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if (System.Environment.GetEnvironmentVariable("FBTEST_STRIP_FB_CONTENT_PROVIDER") == "0") return;
        string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
        if (!File.Exists(manifest)) return;
        string xml = File.ReadAllText(manifest);
        string stripped = Regex.Replace(xml, @"<provider[^>]*com\.facebook\.FacebookContentProvider[^>]*?(/>|>.*?</provider>)", "", RegexOptions.Singleline);
        File.WriteAllText(manifest, stripped);
        Debug.Log("[FBTESTBUILD] stripped FacebookContentProvider: " + (xml != stripped));
    }
}
