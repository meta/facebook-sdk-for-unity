/*
 * Copyright (c) Meta Platforms, Inc. and affiliates.
 *
 * This source code is licensed under the license found in the
 * LICENSE file in the root directory of this source tree.
 */

namespace Facebook.Unity.Tests.Canvas
{
    using System.Collections.Generic;
    using Facebook.Unity.Canvas;
    using NUnit.Framework;

    // After a WebGL login without permissions in the result, CanvasFacebook reads them from the Graph API.
    [TestFixture]
    public class LoginPermissions
    {
        private const string MissingStatusWarning = "Didn't find status in permissions result";

        private RecordingLogger logger;

        [SetUp]
        public void SetUp()
        {
            this.logger = new RecordingLogger();
            FacebookLogger.Instance = this.logger;
        }

        [TearDown]
        public void TearDown()
        {
            // FacebookLogger.Instance has no getter; don't leave the recorder installed for other fixtures.
            FacebookLogger.Instance = new RecordingLogger();
        }

        [Test]
        public void KeepsOnlyGrantedPermissionsWithoutWarnings()
        {
            var permissions = CanvasFacebook.GetGrantedPermissions(Data(
                Permission("public_profile", "granted"),
                Permission("email", "declined"),
                Permission("user_friends", "GRANTED"),
                Permission("user_birthday", "expired")));

            CollectionAssert.AreEqual(new[] { "public_profile", "user_friends" }, permissions);
            CollectionAssert.IsEmpty(this.logger.Warnings);
        }

        [Test]
        public void WarnsOnlyForEntriesWithoutStatus()
        {
            var permissions = CanvasFacebook.GetGrantedPermissions(Data(
                Permission("public_profile", "granted"),
                new Dictionary<string, object> { { "permission", "email" } }));

            CollectionAssert.AreEqual(new[] { "public_profile" }, permissions);
            CollectionAssert.AreEqual(new[] { MissingStatusWarning }, this.logger.Warnings);
        }

        [Test]
        public void WarnsWhenDataIsMissing()
        {
            var permissions = CanvasFacebook.GetGrantedPermissions(new Dictionary<string, object>());

            CollectionAssert.IsEmpty(permissions);
            CollectionAssert.AreEqual(new[] { "Failed to extract data from permissions" }, this.logger.Warnings);
        }

        private static IDictionary<string, object> Data(params object[] entries)
        {
            return new Dictionary<string, object> { { "data", new List<object>(entries) } };
        }

        private static IDictionary<string, object> Permission(string name, string status)
        {
            return new Dictionary<string, object> { { "permission", name }, { "status", status } };
        }

        private class RecordingLogger : IFacebookLogger
        {
            public RecordingLogger()
            {
                this.Warnings = new List<string>();
            }

            public List<string> Warnings { get; private set; }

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
