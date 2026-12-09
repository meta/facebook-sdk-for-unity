// Test-harness helper (not part of the FB SDK): enables FB iOS SDK debug logging and exposes a flush.
#import <Foundation/Foundation.h>
#import <SafariServices/SafariServices.h>
#import <AuthenticationServices/AuthenticationServices.h>
#import <FBSDKCoreKit/FBSDKCoreKit.h>
#import <FBSDKCoreKit/FBSDKCoreKit-Swift.h>

static char *FBTestCopy(NSString *s) {
  const char *u = [s UTF8String] ?: "";
  char *r = (char *)malloc(strlen(u) + 1);
  strcpy(r, u);
  return r;
}

extern "C" {
  void FBTest_NSLog(const char *msg) {
    NSLog(@"%s", msg ?: "");
  }

  void FBTest_EnableLogging() {
    FBSDKSettings.sharedSettings.loggingBehaviors = [NSSet setWithObjects:
      FBSDKLoggingBehaviorAppEvents, FBSDKLoggingBehaviorNetworkRequests,
      FBSDKLoggingBehaviorDeveloperErrors, FBSDKLoggingBehaviorGraphAPIDebugInfo, nil];
    NSLog(@"[FBTEST] BOOT INFO iOS native FB logging enabled");
  }

  void FBTest_Flush() {
    [FBSDKAppEvents.shared flush];
  }

  char *FBTest_Info() {
    FBSDKSettings *s = FBSDKSettings.sharedSettings;
    return FBTestCopy([NSString stringWithFormat:@"nativeSdk=%@ appId=%@ graphApi=%@ autoLogAppEvents=%d advertiserIdCollection=%d",
      s.sdkVersion, s.appID, s.graphAPIVersion, s.isAutoLogAppEventsEnabled, s.isAdvertiserIDCollectionEnabled]);
  }
}
