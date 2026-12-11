/*
 * Copyright (c) Meta Platforms, Inc. and affiliates.
 *
 * This source code is licensed under the license found in the
 * LICENSE file in the root directory of this source tree.
 */

namespace Facebook.Unity.Tests.BuildPostProcess
{
    using Facebook.Unity.Editor;
    using NUnit.Framework;

    [TestFixture]
    public class FacebookImporterTest
    {
        [TestCase("Assets/FacebookSDK/Plugins/Android/Facebook.Unity.Android.dll")]
        [TestCase("Assets/FacebookSDK/Plugins/Canvas/CanvasJSSDKBindings.jslib")]
        [TestCase("Assets/FacebookSDK/Plugins/Windows/x64/libcurl.dll")]
        [TestCase("Assets/FacebookSDK/SDK/Editor/iOS/Swift/FBSDKTournament.swift")]
        public void ProcessesSdkAssets(string assetPath)
        {
            Assert.IsTrue(FacebookImporter.IsSdkAsset(assetPath));
        }

        [TestCase("Assets/Scripts/PlayerController.cs")]
        [TestCase("Assets/Textures/hero.png")]
        [TestCase("Assets/MyGame/FacebookSDK/Plugins/Facebook.Unity.Android.dll")]
        [TestCase("assets/facebooksdk/Plugins/Facebook.Unity.Android.dll")]
        [TestCase("Assets/FacebookSDK")]
        public void SkipsOtherAssets(string assetPath)
        {
            Assert.IsFalse(FacebookImporter.IsSdkAsset(assetPath));
        }
    }
}
