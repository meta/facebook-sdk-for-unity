/**
 * Copyright (c) 2014-present, Facebook, Inc. All rights reserved.
 *
 * You are hereby granted a non-exclusive, worldwide, royalty-free license to use,
 * copy, modify, and distribute this software in source code or binary form for use
 * in connection with the web services and APIs provided by Facebook.
 *
 * As with any software that integrates with the Facebook platform, your use of
 * this software is subject to the Facebook Developer Principles and Policies
 * [http://developers.facebook.com/policy/]. This copyright notice shall be
 * included in all copies or substantial portions of the software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS
 * FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
 * COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
 * IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
 * CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
 */

using System;
using System.Collections.Generic;
using Facebook.Unity;
using UnityEngine;

// IMGUI keeps the scene free of UI prefabs and works with either input system.
public class FacebookDemo : MonoBehaviour
{
    private const int MaxLogLines = 200;
    private static readonly string[] ReadPermissions = { "public_profile" };

    private readonly List<string> logLines = new List<string>();
    private Vector2 logScroll;

    private void Awake()
    {
        Log("Facebook SDK " + FacebookSdkVersion.Build + ", Unity " + Application.unityVersion);
    }

    private void OnGUI()
    {
        float scale = Mathf.Max(1f, Screen.dpi / 160f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        Rect safe = Screen.safeArea;

        GUILayout.BeginArea(new Rect(
            safe.x / scale + 8f,
            (Screen.height - safe.yMax) / scale + 8f,
            safe.width / scale - 16f,
            safe.height / scale - 16f));

        GUILayout.Label(Status());

        if (Button("FB.Init"))
        {
            CallInit();
        }

        GUI.enabled = FB.IsInitialized;
        if (Button("Login (classic)"))
        {
            FB.LogInWithReadPermissions(ReadPermissions, OnLogin);
        }

        // The SDK implements Limited Login on iOS only; Android logs a no-op.
        GUI.enabled = FB.IsInitialized && Application.platform == RuntimePlatform.IPhonePlayer;
        if (Button("Login (Limited, iOS)"))
        {
            FB.Mobile.LoginWithTrackingPreference(
                LoginTracking.LIMITED, ReadPermissions, Guid.NewGuid().ToString("N"), OnLogin);
        }

        GUI.enabled = FB.IsInitialized;
        if (Button("LogAppEvent"))
        {
            FB.LogAppEvent(
                AppEventName.AchievedLevel,
                null,
                new Dictionary<string, object> { { AppEventParameterName.Level, "1" } });
            Log("Logged " + AppEventName.AchievedLevel);
        }

        // Limited Login returns no access token, so Graph calls need a classic login.
        GUI.enabled = FB.IsInitialized && AccessToken.CurrentAccessToken != null;
        if (Button("Graph API: /me"))
        {
            FB.API("/me?fields=id,name", HttpMethod.GET, OnGraph);
        }

        GUI.enabled = FB.IsInitialized;
        if (Button("Logout"))
        {
            FB.LogOut();
            Log("Logged out");
        }

        GUI.enabled = true;
        logScroll = GUILayout.BeginScrollView(logScroll, GUI.skin.box, GUILayout.ExpandHeight(true));
        GUILayout.Label(string.Join("\n", logLines.ToArray()));
        GUILayout.EndScrollView();

        GUILayout.EndArea();
    }

    private static bool Button(string label)
    {
        return GUILayout.Button(label, GUILayout.Height(44f));
    }

    private static string Status()
    {
        if (!FB.IsInitialized)
        {
            return "Not initialized";
        }

        if (AccessToken.CurrentAccessToken != null)
        {
            return "Logged in (classic): " + AccessToken.CurrentAccessToken.UserId;
        }

        if (Application.platform == RuntimePlatform.IPhonePlayer &&
            FB.Mobile.CurrentAuthenticationToken() != null)
        {
            return "Logged in (Limited)";
        }

        return "Initialized, logged out";
    }

    private void CallInit()
    {
        if (FB.IsInitialized)
        {
            Log("Already initialized");
            return;
        }

        Log("FB.Init with app ID from Facebook > Edit Settings");
        FB.Init(
            () => Log("FB.Init done: IsInitialized=" + FB.IsInitialized + ", AppId=" + FB.AppId),
            isGameShown => Time.timeScale = isGameShown ? 1f : 0f);
    }

    private void OnLogin(ILoginResult result)
    {
        if (!string.IsNullOrEmpty(result.Error))
        {
            Log("Login error: " + result.Error);
            return;
        }

        if (result.Cancelled)
        {
            Log("Login cancelled");
            return;
        }

        if (result.AccessToken != null)
        {
            Log("Classic login OK: user " + result.AccessToken.UserId);
        }

        if (result.AuthenticationToken != null)
        {
            Profile profile = FB.Mobile.CurrentProfile();
            Log("Limited login OK: " + (profile != null ? profile.Name : "(no profile)"));
        }
    }

    private void OnGraph(IGraphResult result)
    {
        Log(string.IsNullOrEmpty(result.Error)
            ? "Graph /me: " + result.RawResult
            : "Graph error: " + result.Error);
    }

    private void Log(string line)
    {
        Debug.Log("[FacebookDemo] " + line);
        logLines.Add(DateTime.Now.ToString("HH:mm:ss ") + line);
        if (logLines.Count > MaxLogLines)
        {
            logLines.RemoveAt(0);
        }

        logScroll.y = float.MaxValue;
    }
}
