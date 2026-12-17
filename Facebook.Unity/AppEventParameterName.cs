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
    /// Contains the parameter names used for standard App Events.
    /// </summary>
    public static class AppEventParameterName
    {
        /// <summary>
        /// App Event parameter for serialized content data.
        /// </summary>
        public const string Content = "fb_content";

        /// <summary>
        /// App Event parameter for content ID.
        /// </summary>
        public const string ContentID = "fb_content_id";

        /// <summary>
        /// App Event parameter for type of the content.
        /// </summary>
        public const string ContentType = "fb_content_type";

        /// <summary>
        /// App Event parameter for currency.
        /// </summary>
        public const string Currency = "fb_currency";

        /// <summary>
        /// App Event parameter for description.
        /// </summary>
        public const string Description = "fb_description";

        /// <summary>
        /// App Event parameter for level.
        /// </summary>
        public const string Level = "fb_level";

        /// <summary>
        /// App Event parameter for max rating value.
        /// </summary>
        public const string MaxRatingValue = "fb_max_rating_value";

        /// <summary>
        /// App Event parameter for number items.
        /// </summary>
        public const string NumItems = "fb_num_items";

        /// <summary>
        /// App Event parameter for payment info available.
        /// </summary>
        public const string PaymentInfoAvailable = "fb_payment_info_available";

        /// <summary>
        /// App Event parameter for registration method.
        /// </summary>
        public const string RegistrationMethod = "fb_registration_method";

        /// <summary>
        /// App Event parameter for search string.
        /// </summary>
        public const string SearchString = "fb_search_string";

        /// <summary>
        /// App Event parameter for success.
        /// </summary>
        public const string Success = "fb_success";

        /// <summary>
        /// App Event parameter for the type of ad in an AdImpression or AdClick event,
        /// such as "banner", "interstitial", "rewarded_video" or "native".
        /// </summary>
        public const string AdType = "ad_type";

        /// <summary>App Event parameter for action type.</summary>
        public const string ActionType = "action_type";
        /// <summary>App Event parameter for entity type.</summary>
        public const string EntityType = "entity_type";
        /// <summary>App Event parameter for content name.</summary>
        public const string ContentName = "content_name";
        /// <summary>App Event parameter for difficulty.</summary>
        public const string Difficulty = "difficulty";
        /// <summary>App Event parameter for quest ID.</summary>
        public const string QuestID = "quest_id";
        /// <summary>App Event parameter for quest type.</summary>
        public const string QuestType = "quest_type";
        /// <summary>App Event parameter for elapsed seconds.</summary>
        public const string TimeTakenSeconds = "time_taken_sec";
        /// <summary>App Event parameter for whether a reward was claimed.</summary>
        public const string RewardClaimed = "reward_claimed";
        /// <summary>App Event parameter for reward value.</summary>
        public const string RewardValue = "reward_value";
        /// <summary>App Event parameter for target ID.</summary>
        public const string TargetID = "target_id";
        /// <summary>App Event parameter for score.</summary>
        public const string Score = "score";
        /// <summary>App Event parameter for high-score status.</summary>
        public const string IsHighScore = "is_high_score";
        /// <summary>App Event parameter for game mode.</summary>
        public const string GameMode = "game_mode";
        /// <summary>App Event parameter for leaderboard ID.</summary>
        public const string LeaderboardID = "leaderboard_id";
        /// <summary>App Event parameter for character.</summary>
        public const string Character = "character";
        /// <summary>App Event parameter for previous rank.</summary>
        public const string PreviousRank = "previous_rank";
        /// <summary>App Event parameter for new rank.</summary>
        public const string NewRank = "new_rank";
        /// <summary>App Event parameter for leaderboard name.</summary>
        public const string LeaderboardName = "leaderboard_name";
        /// <summary>App Event parameter for content semantics.</summary>
        public const string ContentSemantics = "content_semantics";
        /// <summary>App Event parameter for content importance.</summary>
        public const string ContentImportance = "content_importance";
        /// <summary>App Event parameter for tutorial version.</summary>
        public const string TutorialVersion = "tutorial_version";
        /// <summary>App Event parameter for replay status.</summary>
        public const string IsReplaying = "is_replaying";
        /// <summary>App Event parameter for context.</summary>
        public const string Context = "context";
        /// <summary>App Event parameter for phase.</summary>
        public const string Phase = "phase";
        /// <summary>App Event parameter for result.</summary>
        public const string Result = "result";
        /// <summary>App Event parameter for enemy type.</summary>
        public const string EnemyType = "enemy_type";
        /// <summary>App Event parameter for battle ID.</summary>
        public const string BattleID = "battle_id";
        /// <summary>App Event parameter for current energy.</summary>
        public const string CurrentEnergy = "current_energy";
        /// <summary>App Event parameter for maximum energy.</summary>
        public const string MaxEnergy = "max_energy";
        /// <summary>App Event parameter for seconds until full regeneration.</summary>
        public const string TimeToFullRegenSeconds = "time_to_full_regen_sec";
        /// <summary>App Event parameter for whether a prompt was shown.</summary>
        public const string PromptShown = "prompt_shown";
        /// <summary>App Event parameter for prop ID.</summary>
        public const string PropID = "prop_id";
        /// <summary>App Event parameter for prop type.</summary>
        public const string PropType = "prop_type";
        /// <summary>App Event parameter for quantity remaining.</summary>
        public const string QuantityRemaining = "quantity_remaining";
        /// <summary>App Event parameter for predicted lifetime value.</summary>
        public const string PredictedLTV = "predicted_ltv";
        /// <summary>App Event parameter for observation day.</summary>
        public const string ObservationDay = "observation_day";
        /// <summary>App Event parameter for prediction day.</summary>
        public const string PredictionDay = "prediction_day";
        /// <summary>App Event parameter for prediction scope.</summary>
        public const string PredictionScope = "prediction_scope";
        /// <summary>App Event parameter for prediction region.</summary>
        public const string PredictionRegion = "prediction_region";
        /// <summary>App Event parameter for model version.</summary>
        public const string ModelVersion = "model_version";
        /// <summary>App Event parameter for lifetime-value type.</summary>
        public const string LTVType = "ltv_type";
        /// <summary>App Event parameter for predicted lifetime-value score.</summary>
        public const string PLTVScore = "pltv_score";
        /// <summary>App Event parameter for predicted tier.</summary>
        public const string PredictedTier = "predicted_tier";
        /// <summary>App Event parameter for confidence score.</summary>
        public const string ConfidenceScore = "confidence_score";
        /// <summary>App Event parameter for days since install.</summary>
        public const string DaysSinceInstall = "days_since_install";
        /// <summary>App Event parameter for cancellation reason.</summary>
        public const string CancellationReason = "cancellation_reason";
        /// <summary>App Event parameter for subscription period in days.</summary>
        public const string SubscriptionPeriodDays = "subscription_period_days";
        /// <summary>App Event parameter for trial type.</summary>
        public const string TrialType = "trial_type";
        /// <summary>App Event parameter for renewal count.</summary>
        public const string RenewalCount = "renewal_count";
        /// <summary>App Event parameter for paywall ID.</summary>
        public const string PaywallID = "paywall_id";
        /// <summary>App Event parameter for placement ID.</summary>
        public const string PlacementID = "placement_id";
        /// <summary>App Event parameter for virtual currency name.</summary>
        public const string VirtualCurrencyName = "virtual_currency_name";
        /// <summary>App Event parameter for resource type.</summary>
        public const string ResourceType = "resource_type";
        /// <summary>App Event parameter for game transaction ID.</summary>
        public const string GameTransactionID = "transaction_id";
        /// <summary>App Event parameter for refund value.</summary>
        public const string RefundValue = "value";
        /// <summary>App Event parameter for refund currency.</summary>
        public const string RefundCurrency = "currency";
        /// <summary>App Event parameter for reason category.</summary>
        public const string ReasonCategory = "reason_category";
        /// <summary>App Event parameter for coupon.</summary>
        public const string Coupon = "coupon";
        /// <summary>App Event parameter for shipping.</summary>
        public const string Shipping = "shipping";
        /// <summary>App Event parameter for tax.</summary>
        public const string Tax = "tax";
        /// <summary>App Event parameter for entry point.</summary>
        public const string EntryPoint = "entry_point";
        /// <summary>App Event parameter for serialized currency balances.</summary>
        public const string CurrencyBalances = "currency_balances";
        /// <summary>App Event parameter for shop page.</summary>
        public const string ShopPage = "shop_page";
        /// <summary>App Event parameter for trigger source.</summary>
        public const string TriggerSource = "trigger_source";
        /// <summary>App Event parameter for the user's virtual currency balance.</summary>
        public const string UserVirtualCurrencyBalance = "user_virtual_currency_balance";
        /// <summary>App Event parameter for creative ID.</summary>
        public const string CreativeID = "creative_id";
        /// <summary>App Event parameter for watch duration in seconds.</summary>
        public const string WatchDurationSeconds = "watch_duration_sec";
        /// <summary>App Event parameter for video length in seconds.</summary>
        public const string VideoLengthSeconds = "video_length_sec";
        /// <summary>App Event parameter for completion rate.</summary>
        public const string CompletionRate = "completion_rate";
        /// <summary>App Event parameter for completion status.</summary>
        public const string IsCompleted = "is_completed";
        /// <summary>App Event parameter for interruption reason.</summary>
        public const string InterruptionReason = "interruption_reason";
        /// <summary>App Event parameter for watched duration in seconds.</summary>
        public const string WatchedDurationSeconds = "watched_duration_sec";
        /// <summary>App Event parameter for video duration in seconds.</summary>
        public const string VideoDurationSeconds = "video_duration_sec";
        /// <summary>App Event parameter for streak days.</summary>
        public const string StreakDays = "streak_days";
        /// <summary>App Event parameter for login reward day.</summary>
        public const string LoginRewardDay = "login_reward_day";
        /// <summary>App Event parameter for days since the last session.</summary>
        public const string DaysSinceLastSession = "days_since_last_session";
        /// <summary>App Event parameter for group ID.</summary>
        public const string GroupID = "group_id";
        /// <summary>App Event parameter for group name.</summary>
        public const string GroupName = "group_name";
        /// <summary>App Event parameter for group type.</summary>
        public const string GroupType = "group_type";
        /// <summary>App Event parameter for member count.</summary>
        public const string MemberCount = "member_count";
        /// <summary>App Event parameter for post ID.</summary>
        public const string PostID = "post_id";
        /// <summary>App Event parameter for author ID.</summary>
        public const string AuthorID = "author_id";
        /// <summary>App Event parameter for view duration in seconds.</summary>
        public const string ViewDurationSeconds = "view_duration_sec";
        /// <summary>App Event parameter for account platform.</summary>
        public const string AccountPlatform = "account_platform";
        /// <summary>App Event parameter for hashed account ID.</summary>
        public const string AccountIDHash = "account_id_hash";
        /// <summary>App Event parameter for primary-account status.</summary>
        public const string IsPrimaryAccount = "is_primary_account";
        /// <summary>App Event parameter for destination.</summary>
        public const string Destination = "destination";
        /// <summary>App Event parameter for item ID.</summary>
        public const string ItemID = "item_id";
        /// <summary>App Event parameter for channel type.</summary>
        public const string ChannelType = "channel_type";
        /// <summary>App Event parameter for invite code.</summary>
        public const string InviteCode = "invite_code";
        /// <summary>App Event parameter for sender level.</summary>
        public const string SenderLevel = "sender_level";
        /// <summary>App Event parameter for message length.</summary>
        public const string MessageLength = "message_length";
        /// <summary>App Event parameter for attachment status.</summary>
        public const string HasAttachment = "has_attachment";
        /// <summary>App Event parameter for gift ID.</summary>
        public const string GiftID = "gift_id";
        /// <summary>App Event parameter for gift type.</summary>
        public const string GiftType = "gift_type";
        /// <summary>App Event parameter for recipient ID.</summary>
        public const string RecipientID = "recipient_id";
        /// <summary>App Event parameter for gift direction.</summary>
        public const string GiftDirection = "gift_direction";
        /// <summary>App Event parameter for campaign source.</summary>
        public const string CampaignSource = "campaign_source";
        /// <summary>App Event parameter for campaign medium.</summary>
        public const string CampaignMedium = "campaign_medium";
        /// <summary>App Event parameter for campaign name.</summary>
        public const string CampaignName = "campaign_name";
        /// <summary>App Event parameter for campaign term.</summary>
        public const string CampaignTerm = "campaign_term";
        /// <summary>App Event parameter for campaign content.</summary>
        public const string CampaignContent = "campaign_content";
        /// <summary>App Event parameter for verification status.</summary>
        public const string VerificationStatus = "verification_status";
        /// <summary>App Event parameter for verification method.</summary>
        public const string VerificationMethod = "verification_method";
        /// <summary>App Event parameter for attempt count.</summary>
        public const string AttemptCount = "attempt_count";
    }
}
