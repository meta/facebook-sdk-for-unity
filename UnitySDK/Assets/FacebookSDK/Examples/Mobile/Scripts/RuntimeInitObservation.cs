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

namespace Facebook.Unity.Example
{
    using System;
    using System.Globalization;

    internal sealed class RuntimeInitObservation
    {
        internal const string Prefix = "UNITY_SDK_INIT_V1 ";
        internal const int MaxRecords = 512;
        private static readonly string boot = Guid.NewGuid().ToString("N");
        private readonly Action<string> emit;
        private InitState state;
        private int sequence;
        private int attempt;
        private string scene = "other";
        private bool initialized;
        private bool loggedIn;

        private enum InitState
        {
            Unavailable,
            Ready,
            Pending,
            Complete,
            Failed,
        }

        internal RuntimeInitObservation(Action<string> emit)
        {
            if (emit == null)
            {
                throw new ArgumentNullException("emit");
            }

            this.emit = emit;
        }

        internal int Epoch { get; private set; }

        internal bool IsReady
        {
            get
            {
                return this.state == InitState.Ready;
            }
        }

        internal bool InitSucceeded
        {
            get
            {
                return this.state == InitState.Complete;
            }
        }

        internal void Reset(string sceneName, bool isInitialized, bool isLoggedIn)
        {
            if (this.sequence >= MaxRecords)
            {
                return;
            }

            this.Epoch++;
            this.scene = sceneName == "MainMenu" ? "MainMenu" : "other";
            this.initialized = isInitialized;
            this.loggedIn = isLoggedIn;
            if (this.Epoch != 1 || this.state == InitState.Failed)
            {
                this.Fail("scene_reset");
            }
            else if (this.scene != "MainMenu")
            {
                this.Fail("wrong_scene");
            }
            else if (isLoggedIn)
            {
                this.Fail("authenticated");
            }
            else if (isInitialized)
            {
                this.Fail("already_initialized");
            }
            else
            {
                this.state = InitState.Ready;
                this.Emit("ready");
            }
        }

        internal int BeginInit(bool isInitialized, bool isLoggedIn)
        {
            this.initialized = isInitialized;
            this.loggedIn = isLoggedIn;
            if (!this.IsReady)
            {
                this.Fail("unexpected_click");
                return 0;
            }

            if (isLoggedIn)
            {
                this.Fail("authenticated");
                return 0;
            }

            if (isInitialized)
            {
                this.Fail("already_initialized");
                return 0;
            }

            this.attempt++;
            this.state = InitState.Pending;
            this.Emit("init_clicked");
            if (this.state != InitState.Pending)
            {
                return 0;
            }

            return this.attempt;
        }

        internal void CompleteInit(int callbackEpoch, int callbackAttempt, bool isInitialized, bool isLoggedIn)
        {
            if (callbackEpoch != this.Epoch || callbackAttempt != this.attempt || callbackAttempt == 0)
            {
                this.Fail("stale_callback");
                return;
            }

            if (this.state != InitState.Pending)
            {
                this.Fail("unexpected_callback");
                return;
            }

            this.initialized = isInitialized;
            this.loggedIn = isLoggedIn;
            if (isLoggedIn)
            {
                this.Fail("authenticated");
                return;
            }

            if (!isInitialized)
            {
                this.Fail("init_not_initialized");
                return;
            }

            this.state = InitState.Complete;
            this.Emit("init_complete");
        }

        internal void ObserveVisibility(bool isGameShown)
        {
            this.Emit(isGameShown ? "unity_shown" : "unity_hidden");
        }

        internal void UnexpectedResult()
        {
            this.Fail("unexpected_result");
        }

        internal void Invalidate()
        {
            if (this.sequence >= MaxRecords)
            {
                return;
            }

            this.Epoch++;
            this.Fail("scene_unloaded");
        }

        private void Fail(string eventName)
        {
            this.state = InitState.Failed;
            this.Emit(eventName);
        }

        private void Emit(string eventName)
        {
            if (this.sequence >= MaxRecords)
            {
                this.state = InitState.Failed;
                return;
            }

            if (this.sequence == MaxRecords - 1)
            {
                this.state = InitState.Failed;
                eventName = "record_limit";
            }

            this.emit(string.Format(
                CultureInfo.InvariantCulture,
                Prefix + "{{\"v\":1,\"boot\":\"{0}\",\"seq\":{1},\"scene\":\"{2}\"," +
                "\"epoch\":{3},\"attempt\":{4},\"event\":\"{5}\"," +
                "\"initialized\":{6},\"logged_in\":{7}}}",
                boot,
                ++this.sequence,
                this.scene,
                this.Epoch,
                this.attempt,
                eventName,
                this.initialized ? "true" : "false",
                this.loggedIn ? "true" : "false"));
        }
    }
}
