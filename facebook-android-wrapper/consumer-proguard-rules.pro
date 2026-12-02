# Copyright (c) Meta Platforms, Inc. and affiliates.
#
# This source code is licensed under the MIT license found in the
# LICENSE file in the root directory of this source tree.

# Applied to apps that minify with R8 or ProGuard. The Unity C# layer calls
# these classes and methods by name through JNI, so nothing in Java keeps them.
-keep class com.facebook.unity.** { *; }
-keep class com.facebook.internal.FetchedAppSettingsManager {
    public static void setIsUnityInit(boolean);
}
-keep class com.facebook.appevents.codeless.ViewIndexer {
    public static void sendToServerUnityInstance(java.lang.String);
}
