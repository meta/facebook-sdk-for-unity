/*
 * Copyright (c) Meta Platforms, Inc. and affiliates.
 *
 * This source code is licensed under the license found in the
 * LICENSE file in the root directory of this source tree.
 */

namespace Facebook.Unity.Tests.BuildPostProcess
{
    using System.IO;
    using System.Text;
    using Facebook.Unity.Editor;
    using NUnit.Framework;

    [TestFixture]
    public class PListParserTest
    {
        private const string Body = "<plist version=\"1.0\"><dict><key>CFBundleName</key><string>App</string></dict></plist>";

        private string temporaryFile;

        [SetUp]
        public void SetUp()
        {
            this.temporaryFile = Path.GetTempFileName();
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(this.temporaryFile);
        }

        [Test]
        public void ReadsWithoutFetchingTheDtd()
        {
            // Nothing listens on port 1, so any attempt to download the DTD fails.
            File.WriteAllText(
                this.temporaryFile,
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://127.0.0.1:1/PropertyList-1.0.dtd\">\n" +
                Body);
            var parser = new PListParser(this.temporaryFile);
            Assert.AreEqual("App", parser.XMLDict["CFBundleName"]);
        }

        [Test]
        public void WritesWithoutByteOrderMark()
        {
            File.WriteAllText(this.temporaryFile, Body);
            var parser = new PListParser(this.temporaryFile);
            parser.WriteToFile();

            byte[] bytes = File.ReadAllBytes(this.temporaryFile);
            Assert.AreEqual((byte)'<', bytes[0]);
            string text = Encoding.UTF8.GetString(bytes);
            StringAssert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", text);
            StringAssert.Contains("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\"", text);
            Assert.AreEqual("App", new PListParser(this.temporaryFile).XMLDict["CFBundleName"]);
        }
    }
}
