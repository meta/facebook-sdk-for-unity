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

namespace Facebook.Unity.Tests.Mobile.IOS
{
    using System;
    using System.Collections.Generic;
    using NUnit.Framework;

    [IOSTest]
    [TestFixture]
    public class GraphAPI : FacebookTestClass
    {
        [TearDown]
        public void TearDown()
        {
            AccessToken.CurrentAccessToken = null;
        }

        [Test]
        public void TestLimitedLoginUsesEmptyAccessToken()
        {
            AccessToken.CurrentAccessToken = null;
            ((MockIOS)this.Mock).AuthenticationToken = new AuthenticationToken("auth_token", "nonce");
            Assert.IsTrue(FB.IsLoggedIn);

            Assert.AreEqual(string.Empty, FacebookBase.LoggedInAccessTokenString());
        }

        [Test]
        public void TestAccessTokenLoginUsesTokenString()
        {
            AccessToken.CurrentAccessToken = new AccessToken(
                "access_token",
                "1",
                DateTime.UtcNow.AddDays(1),
                new List<string>(),
                null,
                null);

            Assert.AreEqual("access_token", FacebookBase.LoggedInAccessTokenString());
        }

        [Test]
        public void TestLoggedOutUsesEmptyAccessToken()
        {
            AccessToken.CurrentAccessToken = null;
            Assert.IsFalse(FB.IsLoggedIn);

            Assert.AreEqual(string.Empty, FacebookBase.LoggedInAccessTokenString());
        }
    }
}
