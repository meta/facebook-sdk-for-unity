// Copyright (c) 2014-present, Facebook, Inc. All rights reserved.
//
// You are hereby granted a non-exclusive, worldwide, royalty-free license to use,
// copy, modify, and distribute this software in source code or binary form for use
// in connection with the web services and APIs provided by Facebook.
//
// As with any software that integrates with the Facebook platform, your use of
// this software is subject to the Facebook Developer Principles and Policies
// [http://developers.facebook.com/policy/]. This copyright notice shall be
// included in all copies or substantial portions of the software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS
// FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
// COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
// IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
// CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.


// UnityFramework-Swift.h also declares the game's own Swift classes. It only imports the frameworks those classes
// need when modules are on, which is not the case in Objective-C++, so it is imported from this Objective-C file
// instead of IAPUnityInterface.mm.
#import <UnityFramework/UnityFramework-Swift.h>

#import "IAPSK2Bridge.h"

@implementation IAPSK2Bridge

+ (void)initializeStore
{
  if (@available(iOS 15.0, *)) {
    [[IAPSK2 shared] initialize];
  }
}

+ (void)purchaseConsumable
{
  if (@available(iOS 15.0, *)) {
    [[IAPSK2 shared] purchaseConsumable];
  }
}

+ (void)purchaseNonConsumable
{
  if (@available(iOS 15.0, *)) {
    [[IAPSK2 shared] purchaseNonConsumable];
  }
}

+ (void)purchaseSubscription
{
  if (@available(iOS 15.0, *)) {
    [[IAPSK2 shared] purchaseSubscription];
  }
}

@end
