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

namespace Facebook.Unity
{
    /// <summary>
    /// Contains the names used for standard App Events.
    /// </summary>
    public static class AppEventName
    {
        /// <summary>
        /// App Event for achieved level.
        /// </summary>
        public const string AchievedLevel = "fb_mobile_level_achieved";

        /// <summary>
        /// App Event for  activated app.
        /// </summary>
        public const string ActivatedApp = "fb_mobile_activate_app";

        /// <summary>
        /// App Event for a user clicking an ad.
        /// </summary>
        public const string AdClick = "AdClick";

        /// <summary>
        /// App Event for a user viewing an ad.
        /// </summary>
        public const string AdImpression = "AdImpression";

        /// <summary>
        /// App Event for  added payment info.
        /// </summary>
        public const string AddedPaymentInfo = "fb_mobile_add_payment_info";

        /// <summary>
        /// App Event for  added to cart.
        /// </summary>
        public const string AddedToCart = "fb_mobile_add_to_cart";

        /// <summary>
        /// App Event for  added to wishlist.
        /// </summary>
        public const string AddedToWishlist = "fb_mobile_add_to_wishlist";

        /// <summary>
        /// App Event for  completed registration.
        /// </summary>
        public const string CompletedRegistration = "fb_mobile_complete_registration";

        /// <summary>
        /// App Event for  completed tutorial.
        /// </summary>
        public const string CompletedTutorial = "fb_mobile_tutorial_completion";

        /// <summary>
        /// App Event for  initiated checkout.
        /// </summary>
        public const string InitiatedCheckout = "fb_mobile_initiated_checkout";

        /// <summary>
        /// App Event for  purchased.
        /// </summary>
        public const string Purchased = "fb_mobile_purchase";

        /// <summary>
        /// App Event for  rated.
        /// </summary>
        public const string Rated = "fb_mobile_rate";

        /// <summary>
        /// App Event for  searched.
        /// </summary>
        public const string Searched = "fb_mobile_search";

        /// <summary>
        /// App Event for  spent credits.
        /// </summary>
        public const string SpentCredits = "fb_mobile_spent_credits";

        /// <summary>
        /// App Event for  unlocked achievement.
        /// </summary>
        public const string UnlockedAchievement = "fb_mobile_achievement_unlocked";

        /// <summary>
        /// App Event for  content of the viewed.
        /// </summary>
        public const string ViewedContent = "fb_mobile_content_view";

        /// <summary>App Event for a social action.</summary>
        public const string SocialAction = "fb_mobile_social_action";
        /// <summary>App Event for saving an item.</summary>
        public const string SavedItem = "fb_mobile_save_item";
        /// <summary>App Event for starting a level.</summary>
        public const string LevelStarted = "fb_mobile_level_start";
        /// <summary>App Event for ending a level.</summary>
        public const string LevelEnded = "fb_mobile_level_end";
        /// <summary>App Event for completing a quest.</summary>
        public const string QuestCompleted = "fb_mobile_quest_complete";
        /// <summary>App Event for posting a score.</summary>
        public const string PostedScore = "fb_mobile_post_score";
        /// <summary>App Event for a rank change.</summary>
        public const string RankChanged = "fb_mobile_rank_change";
        /// <summary>App Event for unlocking content.</summary>
        public const string ContentUnlocked = "fb_mobile_content_unlock";
        /// <summary>App Event for starting a tutorial.</summary>
        public const string TutorialStarted = "fb_mobile_tutorial_start";
        /// <summary>App Event for an action in a game round.</summary>
        public const string RoundAction = "fb_mobile_round_action";
        /// <summary>App Event for combat.</summary>
        public const string Combat = "fb_mobile_combat";
        /// <summary>App Event for depleted energy.</summary>
        public const string EnergyDepleted = "fb_mobile_energy_depleted";
        /// <summary>App Event for using a game prop.</summary>
        public const string PropUsed = "fb_mobile_use_prop";
        /// <summary>App Event for predicted lifetime value.</summary>
        public const string PredictedLTV = "fb_mobile_predicted_ltv";
        /// <summary>App Event for cancelling a subscription.</summary>
        public const string SubscriptionCancelled = "fb_mobile_subscription_cancel";
        /// <summary>App Event for renewing a subscription.</summary>
        public const string SubscriptionRenewed = "fb_mobile_subscription_renew";
        /// <summary>App Event for viewing a paywall.</summary>
        public const string PaywallViewed = "fb_mobile_paywall_view";
        /// <summary>App Event for earning virtual currency.</summary>
        public const string EarnedVirtualCurrency = "fb_mobile_earn_virtual_currency";
        /// <summary>App Event for a refund.</summary>
        public const string Refunded = "fb_mobile_refund";
        /// <summary>App Event for entering the in-game shop.</summary>
        public const string GameShopEntered = "fb_mobile_game_shop_enter";
        /// <summary>App Event for a rewarded-ad opportunity.</summary>
        public const string RewardedAdOpportunity = "fb_mobile_rewarded_ad_opportunity";
        /// <summary>App Event for watching an ad.</summary>
        public const string AdWatched = "fb_mobile_ad_watched";
        /// <summary>App Event for an interrupted rewarded ad.</summary>
        public const string RewardedAdInterrupted = "fb_mobile_rewarded_ad_interrupted";
        /// <summary>App Event for a daily login.</summary>
        public const string DailyLogin = "fb_mobile_daily_login";
        /// <summary>App Event for joining a group.</summary>
        public const string GroupJoined = "fb_mobile_group_joined";
        /// <summary>App Event for viewing a post.</summary>
        public const string PostViewed = "fb_mobile_post_view";
        /// <summary>App Event for creating a post.</summary>
        public const string PostCreated = "fb_mobile_post_created";
        /// <summary>App Event for linking an account.</summary>
        public const string AccountLinked = "fb_mobile_account_linked";
        /// <summary>App Event for sharing content.</summary>
        public const string Shared = "fb_mobile_share";
        /// <summary>App Event for inviting a friend.</summary>
        public const string FriendInvited = "fb_mobile_friend_invite";
        /// <summary>App Event for sending a chat message.</summary>
        public const string ChatSent = "fb_mobile_chat_sent";
        /// <summary>App Event for a gift transaction.</summary>
        public const string GiftTransaction = "fb_mobile_gift_transaction";
        /// <summary>App Event for campaign attribution.</summary>
        public const string CampaignAttribution = "fb_mobile_campaign_attribution";
        /// <summary>App Event for account verification.</summary>
        public const string AccountVerification = "fb_mobile_account_verification";
    }
}
