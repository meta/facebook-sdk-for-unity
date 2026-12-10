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

// Tournament entry points for the C# DllImports. They use the SDK's tournament classes from
// UnityFramework-Swift.h, which also declares the game's own Swift classes. That header only imports the frameworks
// those classes need when modules are on, which is not the case in Objective-C++, so it is imported from
// Objective-C (.m) files only.

#import <UnityFramework/UnityFramework-Swift.h>

#import "FBUnitySDKDelegate.h"
#import "FBUnityUtility.h"

@interface FBUnitySDKDelegate () <FBSDKShareTournamentDialogDelegate>
@end

void IOSFBGetTournaments(int requestID)
{
  FBSDKTournamentFetcher *fetcher = [[FBSDKTournamentFetcher alloc] init];
  [fetcher fetchTournamentsWithCompletionHandler:^(NSArray<FBSDKTournament *> * tournaments, NSError * error) {
    if (error) {
      [FBUnityUtility sendErrorToUnity:FBUnityMessageName_OnGetTournamentsComplete error:error requestId:requestID];
    }

    NSMutableDictionary *userData = [NSMutableDictionary new];
    for (FBSDKTournament *tournament in tournaments) {
      userData[tournament.identifier] = [tournament toDictionary];
    }

    [FBUnityUtility sendMessageToUnity:FBUnityMessageName_OnGetTournamentsComplete
                              userData:userData
                             requestId:requestID];
  }];
}

void IOSFBUpdateTournament(const char *tournamentID, int score, int requestID)
{
  FBSDKTournamentUpdater *updater = [[FBSDKTournamentUpdater alloc] init];
  [updater updateWithTournamentID:[NSString stringWithUTF8String:tournamentID]
                            score:score
                completionHandler:^(BOOL success, NSError * _Nullable error) {
    if (!success || error) {
      [FBUnityUtility sendErrorToUnity:FBUnityMessageName_OnUpdateTournamentComplete error:error requestId:requestID];
    } else {
      [FBUnityUtility sendMessageToUnity:FBUnityMessageName_OnUpdateTournamentComplete
                                userData:NULL
                               requestId:requestID];
    }
  }];
}

void IOSFBUpdateAndShareTournament(const char *tournamentID, int score, int requestID)
{
  NSError *error;
  FBUnitySDKDelegate *delegate = [FBUnitySDKDelegate instanceWithRequestID:requestID];
  FBSDKShareTournamentDialog *dialog = [[FBSDKShareTournamentDialog alloc] initWithDelegate: delegate];
  [dialog showWithScore:score tournamentID:[NSString stringWithUTF8String:tournamentID] error:&error];
    if (error) {
      [FBUnityUtility sendErrorToUnity:FBUnityMessageName_OnGetTournamentsComplete error:error requestId:requestID];
    }
}

void IOSFBCreateAndShareTournament(
  int initialScore,
  const char *title,
  int sortOrder,
  int scoreFormat,
  long endTime,
  const char *payload,
  int requestID)
{
  NSError *error;
  FBUnitySDKDelegate *delegate = [FBUnitySDKDelegate instanceWithRequestID:requestID];
  FBSDKShareTournamentDialog *dialog = [[FBSDKShareTournamentDialog alloc] initWithDelegate: delegate];
  NSString *payloadString;
  if (payload) {
    payloadString = [NSString stringWithUTF8String:payload];
  }
  [dialog showWithInitialScore:initialScore
                       title:[NSString stringWithUTF8String:title]
                     endTime:[NSDate dateWithTimeIntervalSince1970: endTime]
                   scoreType:scoreFormat
                   sortOrder:sortOrder
                     payload:payloadString
                         error: &error];
    if (error) {
      [FBUnityUtility sendErrorToUnity:FBUnityMessageName_OnGetTournamentsComplete error:error requestId:requestID];
    }
}
