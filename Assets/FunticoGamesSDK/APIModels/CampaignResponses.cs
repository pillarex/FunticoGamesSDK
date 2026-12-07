using System;
using System.Collections.Generic;

namespace FunticoGamesSDK.APIModels
{
    public class CampaignAvailabilityResponse
    {
        public bool IsAvailable { get; set; }
        public int LevelCount { get; set; }
        public int MaxStars { get; set; }
    }

    public class CampaignLevelsResponse
    {
        public bool IsAvailable { get; set; }
        public int TotalLevels { get; set; }
        public int CompletedLevels { get; set; }
        public int TotalStarsEarned { get; set; }
        public int MaxStars { get; set; }
        public List<CampaignLevelDto> Levels { get; set; } = new List<CampaignLevelDto>();
    }

    public enum CampaignLevelStatus
    {
        Locked = 0,
        Unlocked = 1,
        Completed = 2
    }

    public class CampaignLevelDto
    {
        public Guid LevelId { get; set; }
        public int Order { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }

        /// <summary>Raw wire value; use <see cref="GetStatus"/> for the typed enum.</summary>
        public int Status { get; set; }

        public int BestStars { get; set; }
        public Dictionary<string, double> BestMetrics { get; set; }

        /// <summary>Null while the level is Locked.</summary>
        public string LevelJsonData { get; set; }

        /// <summary>Null while the level is Locked.</summary>
        public string StarRulesJson { get; set; }

        public int MinDurationSeconds { get; set; }
        public int ConfigVersion { get; set; }
        public List<CampaignReward> Rewards { get; set; } = new List<CampaignReward>();
        public DateTime? CompletedAt { get; set; }

        public CampaignLevelStatus GetStatus() => (CampaignLevelStatus)Status;
    }

    public class CampaignReward
    {
        public string Type { get; set; }
        public double Amount { get; set; }
        public long? ItemId { get; set; }
        public int RequiredStars { get; set; }
        public string Name { get; set; }

        /// <summary>The whole item's picture, also for shards: draw <see cref="AssetsProvider.ShardBadge"/> over it when IsShard.</summary>
        public string ImageUrl { get; set; }

        /// <summary>True when the reward is shards of the item (ItemId), not the item itself. 100 shards make one item.</summary>
        public bool IsShard { get; set; }

        /// <summary>How many the player gets, for display (for example 10 shards). Null means Amount.</summary>
        public int? Quantity { get; set; }
    }

    public class StartLevelResponse
    {
        public Guid AttemptId { get; set; }
        public Guid LevelId { get; set; }
        public int ConfigVersion { get; set; }
        public DateTime StartedAt { get; set; }
    }

    public class CampaignCompleteLevelRequest
    {
        public Guid AttemptId { get; set; }
        public string EncryptedData { get; set; }
        public string Hash { get; set; }
    }

    public class CompleteLevelResponse
    {
        public bool IsWin { get; set; }
        public int Stars { get; set; }
        public int BestStars { get; set; }
        public bool IsNewBest { get; set; }
        public bool LevelCompletedFirstTime { get; set; }
        public Guid? UnlockedLevelId { get; set; }
        public List<CampaignReward> Rewards { get; set; } = new List<CampaignReward>();
        public bool RewardsGranted { get; set; }
        public int TotalLevels { get; set; }
        public int CompletedLevels { get; set; }
        public int TotalStarsEarned { get; set; }
        public int MaxStars { get; set; }
    }

    /// <summary>Whether this game lets players without an account play the campaign.</summary>
    public class GuestCampaignConfigResponse
    {
        public bool Enabled { get; set; }

        /// <summary>Guests may play the first N levels; null = the whole campaign.</summary>
        public int? MaxLevels { get; set; }
    }

    /// <summary>A started guest session; the Campaign methods now play as this guest.</summary>
    public class GuestCampaignSessionResponse
    {
        public Guid GuestId { get; set; }

        /// <summary>Only when the guest was just created. The SDK stores it; never log it.</summary>
        public string GuestSecret { get; set; }

        /// <summary>True when this device got a new guest.</summary>
        public bool Created { get; set; }

        /// <summary>Bearer token of the guest. The SDK uses it for the Campaign calls.</summary>
        public string Token { get; set; }

        /// <summary>When the guest session ends; call StartGuestCampaign again after it.</summary>
        public DateTime ExpiresAt { get; set; }

        /// <summary>Guests may play the first N levels; null = the whole campaign.</summary>
        public int? MaxLevels { get; set; }
    }

    /// <summary>What ClaimGuestCampaign moved into the signed-in account.</summary>
    public class GuestCampaignClaimResponse
    {
        /// <summary>False when this account had already claimed this guest (nothing changed this time).</summary>
        public bool Claimed { get; set; }

        /// <summary>Levels the account had not completed before.</summary>
        public int LevelsAdded { get; set; }

        /// <summary>Levels where the guest had more stars; the better result is kept.</summary>
        public int LevelsImproved { get; set; }

        /// <summary>Rewards earned as a guest, now on their way to the account.</summary>
        public int RewardsQueued { get; set; }

        public int CompletedLevels { get; set; }
        public int TotalStarsEarned { get; set; }
    }

    /// <summary>Guest campaign error codes (the Error field of a failed Campaign response).</summary>
    public static class GuestCampaignErrors
    {
        public const string GuestModeDisabled = "GuestModeDisabled";
        public const string GuestNotFound = "GuestNotFound";
        public const string GuestAlreadyClaimed = "GuestAlreadyClaimed";
        public const string SignInRequired = "SignInRequired";
        public const string TooManyGuests = "TooManyGuests";
        public const string GuestNotAllowed = "GuestNotAllowed";
    }

    public class CampaignStarRules
    {
        public List<CampaignStarRuleCondition> Win { get; set; } = new List<CampaignStarRuleCondition>();
        public List<CampaignStarTier> Stars { get; set; } = new List<CampaignStarTier>();
    }

    public class CampaignStarTier
    {
        public int Star { get; set; }
        public List<CampaignStarRuleCondition> Conditions { get; set; } = new List<CampaignStarRuleCondition>();
    }

    public class CampaignStarRuleCondition
    {
        public string Metric { get; set; }
        public string Op { get; set; }
        public double Value { get; set; }
    }
}
