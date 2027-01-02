using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FunticoGamesSDK.APIModels
{
    /// <summary>
    /// Something that happened in the game, reported for quests: one of the facts your quests config
    /// declares (keys start with "game."). Counted at most as often as the config allows per report and
    /// per day; anything else is dropped.
    /// </summary>
    public class QuestFact
    {
        /// <summary>The fact's key, 1-64 characters, e.g. "game.boss_killed".</summary>
        public string Key { get; set; }

        /// <summary>A whole number of 0 or more; 1 when left out (null). Clamped to the config's MaxValue.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public long? Value { get; set; }

        /// <summary>
        /// Details the config's metrics can filter on: strings, numbers or booleans. Only the dims the config
        /// declares are kept; values of other types are left out.
        /// </summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public Dictionary<string, object> Dims { get; set; }

        public QuestFact()
        {
        }

        public QuestFact(string key, long? value = null, Dictionary<string, object> dims = null)
        {
            Key = key;
            Value = value;
            Dims = dims;
        }
    }

    /// <summary>Response of GetQuests: the player's boards, metric values and completions not shown yet.</summary>
    public class QuestsResponse
    {
        public DateTime ServerTime { get; set; }
        public List<QuestBoardDto> Boards { get; set; }

        /// <summary>Every metric's current value, by metric id.</summary>
        public Dictionary<string, long> Metrics { get; set; }

        /// <summary>Completions the player has not been shown yet. Show them, then pass their ids to AckQuests.</summary>
        public List<QuestGrantDto> NewGrants { get; set; }
    }

    public class QuestBoardDto
    {
        public string Key { get; set; }

        /// <summary>One of <see cref="QuestBoardKinds"/>.</summary>
        public string Kind { get; set; }

        public string Title { get; set; }

        /// <summary>Rotating boards: the current period.</summary>
        public string Period { get; set; }

        /// <summary>Rotating boards: when the next picks are drawn (UTC).</summary>
        public DateTime? NextResetAt { get; set; }

        /// <summary>Track boards: the last completed tier, if any.</summary>
        public string CurrentTier { get; set; }

        /// <summary>Track boards: the tier being worked on, if any.</summary>
        public string NextTier { get; set; }

        /// <summary>Your own data of the board, exactly as configured.</summary>
        public JToken Data { get; set; }

        public List<QuestStateDto> Quests { get; set; }
    }

    public class QuestStateDto
    {
        public string Id { get; set; }
        public string Board { get; set; }
        public string Title { get; set; }
        public string Text { get; set; }

        /// <summary>Progress: the metric's value now. It can be past Need; clamp it yourself for a progress bar.</summary>
        public long Have { get; set; }

        public long Need { get; set; }

        /// <summary>One of <see cref="QuestStates"/>.</summary>
        public string State { get; set; }

        /// <summary>The period the quest is counted in: "life", a day ("d20261204") or a week ("w20261130").</summary>
        public string Period { get; set; }

        public DateTime? CompletedAt { get; set; }

        /// <summary>True when the player has to claim the rewards with ClaimQuest; otherwise they are paid on completion.</summary>
        public bool Manual { get; set; }

        public List<QuestRewardDto> Rewards { get; set; }

        /// <summary>Your own data of the quest (icon, sort order, ...), exactly as configured.</summary>
        public JToken Data { get; set; }
    }

    /// <summary>A reward as the game's quests describe it, for display.</summary>
    public class QuestRewardDto
    {
        /// <summary>Your own label of the kind of reward, if the quest sets one; "cosmetic" for a game-owned cosmetic.</summary>
        public string Type { get; set; }

        public double Amount { get; set; }
        public long? ItemId { get; set; }
        public string Name { get; set; }

        /// <summary>The item's picture; may be null. For shards (<see cref="IsShard"/>) it is still the whole item's picture.</summary>
        public string ImageUrl { get; set; }

        /// <summary>True when the reward is shards of the item, not the item itself: draw the shard badge over the picture.</summary>
        public bool IsShard { get; set; }

        /// <summary>How many the player gets, for display; null means <see cref="Amount"/>.</summary>
        public int? Quantity { get; set; }

        /// <summary>Type "cosmetic": the cosmetic code the reward grants; null for other rewards.</summary>
        public string Code { get; set; }

        /// <summary>
        /// Cosmetic rewards only. In <see cref="QuestStateDto.Rewards"/>: the player owns the code now. In
        /// <see cref="QuestsResponse.NewGrants"/>: the player already owned it before this completion (a repeating
        /// quest paying it again), so there is nothing new to show.
        /// </summary>
        public bool AlreadyOwned { get; set; }
    }

    /// <summary>A completion the player has not been shown yet. Show it (a toast), then pass its Id to AckQuests.</summary>
    public class QuestGrantDto
    {
        public Guid Id { get; set; }
        public string QuestId { get; set; }
        public string Board { get; set; }
        public string Period { get; set; }
        public string Title { get; set; }

        /// <summary>One of <see cref="QuestStates"/>.</summary>
        public string State { get; set; }

        public DateTime CompletedAt { get; set; }
        public List<QuestRewardDto> Rewards { get; set; }

        /// <summary>One of <see cref="QuestDeliveries"/>.</summary>
        public string Delivery { get; set; }
    }

    public class QuestClaimResponse
    {
        public QuestGrantDto Grant { get; set; }
    }

    /// <summary>Response of ReportQuestFacts.</summary>
    public class QuestFactsResponse
    {
        /// <summary>The report's id, as sent. Pass it again to resend the same report.</summary>
        public Guid ReportId { get; set; }

        public int Accepted { get; set; }

        /// <summary>Facts not counted: not declared, over a limit, or already counted.</summary>
        public int Dropped { get; set; }

        /// <summary>Ids of the quests this report completed.</summary>
        public List<string> Completed { get; set; }
    }

    /// <summary>The player's slots: what is worn and which items and cosmetics of each slot the player owns.</summary>
    public class LoadoutResponse
    {
        public List<LoadoutSlotDto> Slots { get; set; }

        /// <summary>Every game-owned cosmetic the player owns, with where it came from.</summary>
        public List<OwnedCosmeticDto> Cosmetics { get; set; }
    }

    /// <summary>A game-owned cosmetic the player owns.</summary>
    public class OwnedCosmeticDto
    {
        public string Code { get; set; }
        public string Slot { get; set; }

        /// <summary>One of <see cref="CosmeticSources"/>.</summary>
        public string Source { get; set; }

        /// <summary>Source "quest": the id of the quest that granted it; null otherwise.</summary>
        public string SourceRef { get; set; }

        public DateTime GrantedAt { get; set; }
    }

    /// <summary>Values of <see cref="OwnedCosmeticDto.Source"/>.</summary>
    public static class CosmeticSources
    {
        public const string Quest = "quest";
        public const string RewardTable = "reward_table";
        public const string Admin = "admin";
        public const string Migration = "migration";
    }

    /// <summary>Response of GetCosmeticCatalog: the game's enabled cosmetics.</summary>
    public class CosmeticCatalogResponse
    {
        public List<CosmeticCatalogEntryDto> Cosmetics { get; set; }
    }

    public class CosmeticCatalogEntryDto
    {
        public string Code { get; set; }

        /// <summary>The loadout slot the cosmetic is worn in.</summary>
        public string Slot { get; set; }

        public string Name { get; set; }

        /// <summary>Common, Rare, Epic or Legendary (display only).</summary>
        public string Rarity { get; set; }
    }

    public class LoadoutSlotDto
    {
        public string Slot { get; set; }

        /// <summary>The item worn in the slot; null when nothing is.</summary>
        public long? ItemId { get; set; }

        /// <summary>The items of this slot the player owns.</summary>
        public List<long> Owned { get; set; }

        /// <summary>The game-owned cosmetic worn in the slot; null when none is.</summary>
        public string Code { get; set; }

        /// <summary>The cosmetic codes of this slot the player owns and can wear.</summary>
        public List<string> OwnedCodes { get; set; }
    }

    public class LoadoutPlayersResponse
    {
        public List<PlayerLoadoutDto> Players { get; set; }
    }

    public class PlayerLoadoutDto
    {
        /// <summary>The player's UserId; 0 when GetLoadoutsByFunticoIds was asked for a player the game's server does not know.</summary>
        public int UserId { get; set; }

        /// <summary>The Funtico account id GetLoadoutsByFunticoIds was asked for; 0 in an answer of GetLoadouts.</summary>
        public int FunticoId { get; set; }

        /// <summary>Worn item by slot key; slots with nothing worn are left out.</summary>
        public Dictionary<string, long> Worn { get; set; }

        /// <summary>Worn cosmetic code by slot key (owned and enabled only); slots without one are left out.</summary>
        public Dictionary<string, string> WornCodes { get; set; }
    }

    /// <summary>Values of <see cref="QuestBoardDto.Kind"/>.</summary>
    public static class QuestBoardKinds
    {
        /// <summary>A few quests drawn for each player for every period (today's orders).</summary>
        public const string Rotating = "rotating";

        /// <summary>Every quest at once (career, streaks).</summary>
        public const string List = "list";

        /// <summary>Quests in order, one tier after another (ranks).</summary>
        public const string Track = "track";
    }

    /// <summary>Values of <see cref="QuestStateDto.State"/> and <see cref="QuestGrantDto.State"/>.</summary>
    public static class QuestStates
    {
        /// <summary>In progress.</summary>
        public const string Active = "Active";

        /// <summary>Done, waiting for ClaimQuest.</summary>
        public const string Claimable = "Claimable";

        /// <summary>Done and paid (or nothing to pay).</summary>
        public const string Claimed = "Claimed";
    }

    /// <summary>Values of <see cref="QuestGrantDto.Delivery"/>: where the rewards of a completion are.</summary>
    public static class QuestDeliveries
    {
        /// <summary>The quest pays nothing.</summary>
        public const string None = "None";

        public const string Pending = "Pending";
        public const string Delivered = "Delivered";

        /// <summary>The rewards could not be delivered.</summary>
        public const string Failed = "Failed";
    }

    /// <summary>Why a Quests or Loadout call failed. Branch on <see cref="Error"/>, never on <see cref="Message"/>.</summary>
    public class QuestErrorResponse
    {
        /// <summary>One of <see cref="QuestErrorCodes"/>.</summary>
        public string Error { get; set; }

        public string Message { get; set; }

        /// <summary>ReportQuestFacts: the id of the report that failed. Pass it as reportId to send it again.</summary>
        public Guid? ReportId { get; set; }
    }

    public static class QuestErrorCodes
    {
        /// <summary>The game has no quests switched on.</summary>
        public const string QuestsDisabled = "QuestsDisabled";

        public const string PlayerNotFound = "PlayerNotFound";

        /// <summary>ClaimQuest: no quest with this id in the game's quests.</summary>
        public const string QuestNotFound = "QuestNotFound";

        /// <summary>ClaimQuest: the quest is not completed in that period (or it pays without a claim).</summary>
        public const string NotClaimable = "NotClaimable";

        /// <summary>ReportQuestFacts: the report was not signed with the game's key.</summary>
        public const string InvalidSignature = "InvalidSignature";

        /// <summary>
        /// Set by the SDK before sending: a fact without a Key, a negative Value, more than 32 facts.
        /// </summary>
        public const string InvalidFacts = "InvalidFacts";

        /// <summary>SetLoadout: the game has no slot with this key.</summary>
        public const string SlotNotFound = "SlotNotFound";

        /// <summary>SetLoadout: the item or cosmetic does not go into this slot (or the cosmetic is unknown or disabled).</summary>
        public const string ItemNotAllowed = "ItemNotAllowed";

        /// <summary>SetLoadout: the player does not own the item or cosmetic.</summary>
        public const string ItemNotOwned = "ItemNotOwned";

        /// <summary>The game has no loadout slots (GetCosmeticCatalog: no cosmetics).</summary>
        public const string LoadoutDisabled = "LoadoutDisabled";

        /// <summary>SetLoadout: a malformed cosmetic code.</summary>
        public const string InvalidRequest = "InvalidRequest";

        /// <summary>SetLoadout: the player's items could not be read just now. Try again.</summary>
        public const string InventoryUnavailable = "InventoryUnavailable";

        /// <summary>GetLoadouts: more than 100 players in one call.</summary>
        public const string TooManyPlayers = "TooManyPlayers";

        /// <summary>Another update of the same player is running, or (SetLoadout) more than 10 changes a minute. Try again.</summary>
        public const string Busy = "Busy";

        /// <summary>Set by the SDK: no player is signed in. Quests are for signed-in players.</summary>
        public const string GuestNotAllowed = "GuestNotAllowed";

        /// <summary>(HTTP 401) Set by the SDK: the player's sign-in is not valid.</summary>
        public const string Unauthorized = "Unauthorized";

        /// <summary>
        /// Set by the SDK when no structured error was returned: no connection, timeout, an unexpected
        /// response, or the payload signer could not sign the report (nothing was sent).
        /// </summary>
        public const string RequestFailed = "RequestFailed";
    }
}
