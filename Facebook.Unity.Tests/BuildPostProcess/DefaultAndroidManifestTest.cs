/*
 * Copyright (c) Meta Platforms, Inc. and affiliates.
 *
 * This source code is licensed under the license found in the
 * LICENSE file in the root directory of this source tree.
 */

namespace Facebook.Unity.Tests.BuildPostProcess
{
    using System.IO;
    using System.Xml;
    using Facebook.Unity.Editor;
    using NUnit.Framework;

    [TestFixture]
    public class DefaultAndroidManifestTest
    {
        private const string ToolsNamespace = "http://schemas.android.com/tools";

        private static XmlDocument LoadDefaultManifest()
        {
            using (Stream stream = typeof(ManifestMod).Assembly.GetManifestResourceStream(
                "Facebook.Unity.Editor.android.DefaultAndroidManifest.xml"))
            {
                Assert.IsNotNull(stream);
                var doc = new XmlDocument();
                doc.Load(stream);
                return doc;
            }
        }

        [Test]
        public void DeclaresAndroidAndToolsNamespaces()
        {
            XmlElement manifest = LoadDefaultManifest().DocumentElement;

            Assert.AreEqual("manifest", manifest.Name);
            Assert.AreEqual("http://schemas.android.com/apk/res/android", manifest.GetAttribute("xmlns:android"));
            Assert.AreEqual(ToolsNamespace, manifest.GetAttribute("xmlns:tools"));
        }

        [Test]
        public void ToolsAttributesSurviveASaveAndReload()
        {
            XmlDocument doc = LoadDefaultManifest();
            XmlElement usesSdk = doc.CreateElement("uses-sdk");
            usesSdk.SetAttribute("overrideLibrary", ToolsNamespace, "com.example.library");
            doc.DocumentElement.AppendChild(usesSdk);

            var reloaded = new XmlDocument();
            using (var writer = new StringWriter())
            {
                doc.Save(writer);
                reloaded.LoadXml(writer.ToString());
            }

            XmlNode node = reloaded.DocumentElement.SelectSingleNode("uses-sdk");
            Assert.AreEqual("tools:overrideLibrary", node.Attributes[0].Name);
        }
    }
}
