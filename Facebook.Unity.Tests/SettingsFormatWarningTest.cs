/*
 * Copyright (c) Meta Platforms, Inc. and affiliates.
 *
 * This source code is licensed under the license found in the
 * LICENSE file in the root directory of this source tree.
 */

namespace Facebook.Unity.Tests
{
    using System.Collections.Generic;
    using Facebook.Unity.Settings;
    using NUnit.Framework;

    public class SettingsFormatWarningTest
    {
        private const string ClientToken = "0123456789abcdef0123456789ABCDEF";

        private CapturingLogger logger;

        [SetUp]
        public void SetUp()
        {
            this.logger = new CapturingLogger();
            FacebookLogger.Instance = this.logger;
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("0")]
        [TestCase("421415891237674")]
        public void AcceptsEmptyOrNumericAppIds(string appId)
        {
            Assert.IsNull(FacebookSettings.GetAppIdFormatWarning(appId));
        }

        [TestCase("My Game")]
        [TestCase(" 421415891237674")]
        [TestCase("421415891237674 ")]
        [TestCase("4214158912376a4")]
        [TestCase("421415891237674|abc")]
        public void WarnsAboutAppIdsThatAreNotNumbers(string appId)
        {
            string warning = FacebookSettings.GetAppIdFormatWarning(appId);

            Assert.IsNotNull(warning);
            StringAssert.Contains(appId, warning);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(ClientToken)]
        [TestCase("abc123")]
        public void AcceptsEmptyOrAlphanumericClientTokens(string clientToken)
        {
            Assert.IsNull(FacebookSettings.GetClientTokenFormatWarning(clientToken));
        }

        [TestCase("421415891237674|" + ClientToken, "access token")]
        [TestCase(" " + ClientToken, "letters and digits")]
        [TestCase(ClientToken + "\n", "letters and digits")]
        [TestCase("My Game", "letters and digits")]
        [TestCase("0123456789abcd\u00e9f", "letters and digits")]
        [TestCase("421415891237674", "App ID")]
        public void WarnsAboutClientTokenMistakes(string clientToken, string expected)
        {
            string warning = FacebookSettings.GetClientTokenFormatWarning(clientToken);

            Assert.IsNotNull(warning);
            StringAssert.Contains(expected, warning);
        }

        [Test]
        public void ClientTokenWarningsDoNotIncludeTheToken()
        {
            string token = "secret" + ClientToken + " ";

            StringAssert.DoesNotContain(token.Trim(), FacebookSettings.GetClientTokenFormatWarning(token));
        }

        [Test]
        public void InitLogsNothingForValidSettings()
        {
            FB.LogSettingsFormatWarnings("421415891237674", ClientToken);

            CollectionAssert.IsEmpty(this.logger.Warnings);
        }

        [Test]
        public void InitLogsAWarningForEachMistake()
        {
            FB.LogSettingsFormatWarnings("My Game", "421415891237674");

            Assert.AreEqual(2, this.logger.Warnings.Count);
            StringAssert.Contains("My Game", this.logger.Warnings[0]);
            StringAssert.Contains("App ID", this.logger.Warnings[1]);
        }

        private class CapturingLogger : IFacebookLogger
        {
            private readonly List<string> warnings = new List<string>();

            public List<string> Warnings
            {
                get { return this.warnings; }
            }

            public void Log(string msg)
            {
            }

            public void Info(string msg)
            {
            }

            public void Warn(string msg)
            {
                this.Warnings.Add(msg);
            }

            public void Error(string msg)
            {
            }
        }
    }
}
