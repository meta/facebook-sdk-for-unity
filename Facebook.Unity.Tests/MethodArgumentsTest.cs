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

namespace Facebook.Unity.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;

    [TestFixture]
    public class MethodArgumentsTest
    {
        [Test]
        public void AddDictionaryDropsNullValues()
        {
            var args = new MethodArguments();
            args.AddDictionary(
                "parameters",
                new Dictionary<string, object>()
                {
                    { "key0", "value0" },
                    { "key1", null },
                    { "key2", 2 },
                });

            var json = MiniJSON.Json.Deserialize(args.ToJsonString()) as IDictionary<string, object>;
            var parameters = json["parameters"] as IDictionary<string, object>;
            Assert.AreEqual(2, parameters.Count);
            Assert.AreEqual("value0", parameters["key0"]);
            Assert.AreEqual("2", parameters["key2"]);
            Assert.IsFalse(parameters.ContainsKey("key1"));
        }
    }
}
