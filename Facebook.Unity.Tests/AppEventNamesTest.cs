/*
 * Copyright (c) Meta Platforms, Inc. and affiliates.
 *
 * This source code is licensed under the license found in the
 * LICENSE file in the root directory of this source tree.
 */

namespace Facebook.Unity.Tests
{
    using NUnit.Framework;

    // The names are sent as-is, so they must match the native SDKs: Android AppEventsConstants and iOS
    // FBSDKAppEventName / FBSDKAppEventParameterName.
    [TestFixture]
    public class AppEventNamesTest
    {
        [TestCase(AppEventName.AdClick, "AdClick")]
        [TestCase(AppEventName.AdImpression, "AdImpression")]
        public void AdEventNamesMatchNativeSdks(string actual, string expected)
        {
            Assert.AreEqual(expected, actual);
        }

        [Test]
        public void AdTypeParameterMatchesNativeSdks()
        {
            Assert.AreEqual("ad_type", AppEventParameterName.AdType);
        }
    }
}
