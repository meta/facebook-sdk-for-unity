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

package com.facebook.unity;

import com.facebook.CallbackManager;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;

public class FBUnityLoginActivity extends BaseActivity {
    public static final String LOGIN_PARAMS = "login_params";
    public static final String LOGIN_TYPE = "login_type";

    private boolean mLoginStarted;
    private boolean mResultSent;
    private String mCallbackId;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        LoginType type = (LoginType) getIntent().getSerializableExtra(LOGIN_TYPE);
        String loginParams = getIntent().getStringExtra(LOGIN_PARAMS);
        // Started without the login extras, e.g. relaunched by the system: there's no login to run.
        if (type == null) {
            finish();
            return;
        }
        switch (type) {
            case READ:
                FBLogin.loginWithReadPermissions(loginParams, this);
                break;
            case PUBLISH:
                FBLogin.loginWithPublishPermissions(loginParams, this);
                break;
            case TV_READ:
                FBLogin.loginForTVWithReadPermissions(loginParams, this);
                break;
            case TV_PUBLISH:
                FBLogin.loginForTVWithPublishPermissions(loginParams, this);
                break;
        }
    }

    @Override
    protected void onDestroy() {
        // This activity can be destroyed before the login returns a result, e.g. when the user
        // leaves the login screen and reopens the app from its launcher icon: Unity's singleTask
        // activity then clears every activity above it, and onActivityResult never runs. Report a
        // cancelled login so the Unity callback still runs.
        if (mLoginStarted && !mResultSent && isFinishing() && !isChangingConfigurations()) {
            onLoginResultSent();
            FBLogin.sendLoginCancelOrErrorMessage(mCallbackId, null);
        }
        super.onDestroy();
    }

    public CallbackManager getCallbackManager() {
        return mCallbackManager;
    }

    void onLoginStarted(String callbackId) {
        mLoginStarted = true;
        mCallbackId = callbackId;
    }

    void onLoginResultSent() {
        mResultSent = true;
    }

    public enum LoginType {
        READ,
        PUBLISH,
        TV_READ,
        TV_PUBLISH
    }

}
