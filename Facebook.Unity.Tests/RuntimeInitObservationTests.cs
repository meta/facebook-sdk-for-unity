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
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.RegularExpressions;
    using Facebook.Unity.Example;
    using NUnit.Framework;

    [TestFixture]
    public class RuntimeInitObservationTests
    {
        private List<string> records;
        private RuntimeInitObservation observation;

        [SetUp]
        public void SetUp()
        {
            this.records = new List<string>();
            this.observation = new RuntimeInitObservation(this.records.Add);
        }

        [Test]
        public void MissingEmitterIsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new RuntimeInitObservation(null));
        }

        [TestCase(false, false, true)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, true, false)]
        public void ReadinessRequiresFreshUnloggedInState(bool initialized, bool loggedIn, bool ready)
        {
            this.observation.Reset("MainMenu", initialized, loggedIn);
            Assert.AreEqual(ready, this.observation.IsReady);
            Assert.IsFalse(this.observation.InitSucceeded);
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void StateChangeBeforeClickRejectsInit(bool initialized, bool loggedIn)
        {
            this.observation.Reset("MainMenu", false, false);
            Assert.AreEqual(0, this.observation.BeginInit(initialized, loggedIn));
            Assert.IsFalse(this.observation.IsReady);
            Assert.IsFalse(this.observation.InitSucceeded);
            Assert.IsFalse(this.records.Exists(record => record.Contains("init_clicked")));
        }

        [TestCase(null)]
        [TestCase("UnityMainMenu")]
        [TestCase("unsafe \"scene\"\ninput")]
        public void WrongSceneIsRejectedWithoutEchoingInput(string scene)
        {
            this.observation.Reset(scene, false, false);
            Assert.IsFalse(this.observation.IsReady);
            Assert.AreEqual(0, this.observation.BeginInit(false, false));
            StringAssert.Contains("\"scene\":\"other\"", this.records[0]);
            StringAssert.Contains("\"event\":\"wrong_scene\"", this.records[0]);
        }

        [Test]
        public void SynchronousCallbackMatchesAlreadyRegisteredClick()
        {
            this.observation.Reset("MainMenu", false, false);
            int epoch = this.observation.Epoch;
            int attempt = this.observation.BeginInit(false, false);
            this.observation.CompleteInit(epoch, attempt, true, false);
            Assert.IsTrue(this.observation.InitSucceeded);
            Assert.AreEqual(3, this.records.Count);
            StringAssert.Contains("\"event\":\"init_clicked\"", this.records[1]);
            StringAssert.Contains("\"event\":\"init_complete\"", this.records[2]);
            StringAssert.Contains("\"attempt\":1", this.records[2]);
            StringAssert.Contains("\"initialized\":true,\"logged_in\":false", this.records[2]);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void CallbackRequiresInitializedAndUnloggedInState(bool initialized, bool loggedIn)
        {
            this.observation.Reset("MainMenu", false, false);
            int attempt = this.observation.BeginInit(false, false);
            this.observation.CompleteInit(this.observation.Epoch, attempt, initialized, loggedIn);
            Assert.IsFalse(this.observation.InitSucceeded);
        }

        [Test]
        public void InitializedStateWithoutClickAndCallbackCannotPass()
        {
            this.observation.Reset("MainMenu", true, false);
            this.observation.ObserveVisibility(true);
            Assert.IsFalse(this.observation.InitSucceeded);
            this.observation.CompleteInit(this.observation.Epoch, 0, true, false);
            Assert.IsFalse(this.observation.InitSucceeded);
        }

        [Test]
        public void MissingCallbackRemainsPendingWithoutManufacturingTimeout()
        {
            this.observation.Reset("MainMenu", false, false);
            this.observation.BeginInit(false, false);
            this.observation.ObserveVisibility(false);
            this.observation.ObserveVisibility(true);
            Assert.IsFalse(this.observation.IsReady);
            Assert.IsFalse(this.observation.InitSucceeded);
            Assert.IsFalse(this.records.Exists(record => record.Contains("init_complete")));
        }

        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(1, 2)]
        public void UnmatchedCallbackCannotPass(int epoch, int attempt)
        {
            this.observation.Reset("MainMenu", false, false);
            this.observation.BeginInit(false, false);
            this.observation.CompleteInit(epoch, attempt, true, false);
            Assert.IsFalse(this.observation.InitSucceeded);
            StringAssert.Contains("\"event\":\"stale_callback\"", this.records[this.records.Count - 1]);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void PreClickResetCannotStartAnotherSceneAttempt(bool initialized, bool loggedIn)
        {
            this.observation.Reset("MainMenu", initialized, loggedIn);
            this.observation.Reset("MainMenu", false, false);
            Assert.IsFalse(this.observation.IsReady);
            Assert.AreEqual(0, this.observation.BeginInit(false, false));
        }

        [Test]
        public void ResetInvalidatesCallbackAndDoesNotPermitSecondAttempt()
        {
            this.observation.Reset("MainMenu", false, false);
            int epoch = this.observation.Epoch;
            int attempt = this.observation.BeginInit(false, false);
            this.observation.Reset("MainMenu", false, false);
            this.observation.CompleteInit(epoch, attempt, true, false);
            Assert.IsFalse(this.observation.InitSucceeded);
            Assert.AreEqual(0, this.observation.BeginInit(false, false));
        }

        [Test]
        public void DestructionInvalidatesCallback()
        {
            this.observation.Reset("MainMenu", false, false);
            int epoch = this.observation.Epoch;
            int attempt = this.observation.BeginInit(false, false);
            this.observation.Invalidate();
            this.observation.CompleteInit(epoch, attempt, true, false);
            Assert.IsFalse(this.observation.InitSucceeded);
        }

        [Test]
        public void DuplicateCallbackInvalidatesSuccess()
        {
            this.observation.Reset("MainMenu", false, false);
            int attempt = this.observation.BeginInit(false, false);
            this.observation.CompleteInit(this.observation.Epoch, attempt, true, false);
            this.observation.CompleteInit(this.observation.Epoch, attempt, true, false);
            Assert.IsFalse(this.observation.InitSucceeded);
            StringAssert.Contains("\"event\":\"unexpected_callback\"", this.records[this.records.Count - 1]);
        }

        [Test]
        public void SecondClickIsRejected()
        {
            this.observation.Reset("MainMenu", false, false);
            Assert.AreEqual(1, this.observation.BeginInit(false, false));
            Assert.AreEqual(0, this.observation.BeginInit(false, false));
            Assert.IsFalse(this.observation.InitSucceeded);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VisibilityDoesNotCompleteOrOverwriteInit(bool shown)
        {
            this.observation.Reset("MainMenu", false, false);
            int attempt = this.observation.BeginInit(false, false);
            this.observation.ObserveVisibility(shown);
            Assert.IsFalse(this.observation.InitSucceeded);
            this.observation.CompleteInit(this.observation.Epoch, attempt, true, false);
            this.observation.ObserveVisibility(shown);
            Assert.IsTrue(this.observation.InitSucceeded);
        }

        [Test]
        public void UnexpectedResultCannotPass()
        {
            this.observation.Reset("MainMenu", false, false);
            int attempt = this.observation.BeginInit(false, false);
            this.observation.UnexpectedResult();
            this.observation.CompleteInit(this.observation.Epoch, attempt, true, false);
            Assert.IsFalse(this.observation.InitSucceeded);
        }

        [Test]
        public void RecordBudgetFailsClosedAndBoundsCounters()
        {
            this.observation.Reset("MainMenu", false, false);
            int epoch = this.observation.Epoch;
            int attempt = this.observation.BeginInit(false, false);
            for (int index = 0; index < RuntimeInitObservation.MaxRecords * 2; index++)
            {
                this.observation.ObserveVisibility(false);
            }

            Assert.AreEqual(RuntimeInitObservation.MaxRecords, this.records.Count);
            StringAssert.Contains("\"event\":\"record_limit\"", this.records[this.records.Count - 1]);
            this.observation.CompleteInit(epoch, attempt, true, false);
            this.observation.Reset("MainMenu", false, false);
            this.observation.Invalidate();
            Assert.AreEqual(epoch, this.observation.Epoch);
            Assert.AreEqual(RuntimeInitObservation.MaxRecords, this.records.Count);
            Assert.IsFalse(this.observation.IsReady);
            Assert.IsFalse(this.observation.InitSucceeded);
        }

        [Test]
        public void ExhaustingRecordBudgetAtClickDoesNotAuthorizeInit()
        {
            this.observation.Reset("MainMenu", false, false);
            for (int index = 0; index < RuntimeInitObservation.MaxRecords - 2; index++)
            {
                this.observation.ObserveVisibility(false);
            }

            Assert.AreEqual(0, this.observation.BeginInit(false, false));
            Assert.AreEqual(RuntimeInitObservation.MaxRecords, this.records.Count);
            Assert.IsFalse(this.observation.IsReady);
            Assert.IsFalse(this.observation.InitSucceeded);
        }

        [Test]
        public void RecordsHaveOnlyFixedFieldsAndBoundedSingleLineValues()
        {
            this.observation.Reset("MainMenu", false, false);
            int attempt = this.observation.BeginInit(false, false);
            this.observation.CompleteInit(this.observation.Epoch, attempt, true, false);
            this.observation.ObserveVisibility(false);
            const string schema = "^UNITY_SDK_INIT_V1 \\{\"v\":1,\"boot\":\"(?<boot>[0-9a-f]{32})\"," +
                "\"seq\":(?<seq>[0-9]+),\"scene\":\"MainMenu\",\"epoch\":1,\"attempt\":[01]," +
                "\"event\":\"(ready|init_clicked|init_complete|unity_hidden)\"," +
                "\"initialized\":(true|false),\"logged_in\":false\\}$";
            string boot = null;
            for (int index = 0; index < this.records.Count; index++)
            {
                string record = this.records[index];
                Assert.LessOrEqual(record.Length, 4096);
                Assert.IsFalse(record.Contains("\n"));
                Match match = Regex.Match(record, schema);
                Assert.IsTrue(match.Success);
                Assert.AreEqual(index + 1, int.Parse(match.Groups["seq"].Value, CultureInfo.InvariantCulture));
                if (boot == null)
                {
                    boot = match.Groups["boot"].Value;
                }

                Assert.AreEqual(boot, match.Groups["boot"].Value);
            }
        }
    }
}
