using System;
using System.Collections.Generic;

namespace FunticoGamesSDK.APIModels
{
    /// <summary>The products the player can buy in this game, as returned by GET /Purchases/products.</summary>
    public class PurchaseProductsResponse
    {
        public List<PurchaseProduct> Products { get; set; } = new List<PurchaseProduct>();
    }

    /// <summary>One product on sale: what it costs and what it gives.</summary>
    public class PurchaseProduct
    {
        /// <summary>The product's key. Pass it to Purchase.</summary>
        public string Key { get; set; }

        public string Name { get; set; }
        public string Description { get; set; }
        public string ImageUrl { get; set; }

        /// <summary>
        /// The price as a decimal string (for example "100"), in <see cref="Currency"/>. Null when the price could not
        /// be read now (the player has no Funtico account, is not signed in to Funtico for this game, or Funtico did
        /// not answer); <see cref="Available"/> is then false. Show it in the game's own confirmation before Purchase.
        /// </summary>
        public string Price { get; set; }

        /// <summary>The currency of <see cref="Price"/>, for example "PLAYR".</summary>
        public string Currency { get; set; }

        /// <summary>
        /// True when the player can buy it now. False when <see cref="Price"/> is null, the player has bought it
        /// <see cref="MaxPerPlayer"/> times already, or (when a run id was sent) <see cref="PurchasedThisRun"/> has
        /// reached <see cref="MaxPerRun"/>.
        /// </summary>
        public bool Available { get; set; }

        /// <summary>How many times one player can buy it. Null: no limit.</summary>
        public int? MaxPerPlayer { get; set; }

        /// <summary>How many times this player has bought it.</summary>
        public int Purchased { get; set; }

        /// <summary>How many times one player can buy it in one run. Null: no per-run limit. Buying it needs a run id.</summary>
        public int? MaxPerRun { get; set; }

        /// <summary>How many times this player has bought it in the run whose id was sent. 0 when no run id was sent.</summary>
        public int PurchasedThisRun { get; set; }

        /// <summary>
        /// True when the game itself applies the effect (for example "+1 reroll") once the purchase is
        /// <see cref="PurchaseStatus.Delivered"/>. Such a product may have no <see cref="Rewards"/>. Apply the effect
        /// exactly once per <see cref="Purchase.PurchaseId"/>.
        /// </summary>
        public bool GrantedByGame { get; set; }

        /// <summary>What the product gives, for display (Type, Amount, ItemId, Name, ImageUrl, IsShard, Quantity).</summary>
        public List<CampaignReward> Rewards { get; set; } = new List<CampaignReward>();
    }

    /// <summary>One purchase of a product by the player.</summary>
    public class Purchase
    {
        /// <summary>The id the game sent (or the SDK made) for this purchase.</summary>
        public Guid PurchaseId { get; set; }

        public string ProductKey { get; set; }

        /// <summary>The run id the purchase was made in. Null when none was sent.</summary>
        public string RunId { get; set; }

        /// <summary>See <see cref="PurchaseStatus"/>.</summary>
        public string Status { get; set; }

        /// <summary>What was charged, as a decimal string. Null when nothing was charged.</summary>
        public string Price { get; set; }

        /// <summary>The player's balance after the charge, as a decimal string. Null when not known.</summary>
        public string BalanceAfter { get; set; }

        /// <summary>Why the purchase failed (Status Failed), for example "insufficient_funds". Null otherwise.</summary>
        public string FailureReason { get; set; }

        /// <summary>The rewards the purchase gives, in the same form as <see cref="RecentReward"/>.</summary>
        public List<RecentReward> Rewards { get; set; } = new List<RecentReward>();

        public DateTime CreatedAt { get; set; }
        public DateTime? ChargedAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public DateTime? RefundedAt { get; set; }

        public bool IsDelivered => Status == PurchaseStatus.Delivered;
    }

    /// <summary>The player's latest purchases, newest first, as returned by GET /Purchases/history.</summary>
    public class PurchaseHistoryResponse
    {
        public List<Purchase> Purchases { get; set; } = new List<Purchase>();
    }

    public class PurchaseRequest
    {
        public string ProductKey { get; set; }
        public Guid PurchaseId { get; set; }

        /// <summary>The run the purchase is made in. Null: none.</summary>
        public string RunId { get; set; }
    }

    /// <summary>Values of <see cref="Purchase.Status"/>.</summary>
    public static class PurchaseStatus
    {
        /// <summary>The payment is not confirmed yet. Show "processing" and read the purchase again.</summary>
        public const string Charging = "Charging";

        /// <summary>Paid; the rewards are on their way. This can take a while: show "paid, delivering" and read the purchase later.</summary>
        public const string Delivering = "Delivering";

        /// <summary>Paid and everything delivered. Show the rewards.</summary>
        public const string Delivered = "Delivered";

        /// <summary>Nothing was charged. <see cref="Purchase.FailureReason"/> says why.</summary>
        public const string Failed = "Failed";

        /// <summary>The rewards could not be delivered and the money is being given back.</summary>
        public const string Refunding = "Refunding";

        /// <summary>The rewards could not be delivered and the money came back.</summary>
        public const string Refunded = "Refunded";

        /// <summary>Paid, only part of the rewards arrived. The player should contact support.</summary>
        public const string NeedsAttention = "NeedsAttention";
    }

    /// <summary>
    /// Why a Purchases call failed. Branch on <see cref="Error"/>, never on <see cref="Message"/>.
    /// </summary>
    public class PurchaseErrorResponse
    {
        /// <summary>One of <see cref="PurchaseErrorCodes"/>.</summary>
        public string Error { get; set; }

        public string Message { get; set; }

        /// <summary>
        /// Purchase and GetPurchase: the id of the purchase that failed. Set by the SDK on every failure, also when
        /// the request timed out. Pass it to Purchase to try again (it never charges twice) or to GetPurchase to read
        /// what happened.
        /// </summary>
        public Guid? PurchaseId { get; set; }
    }

    public static class PurchaseErrorCodes
    {
        /// <summary>No such product on sale in this game.</summary>
        public const string ProductNotFound = "ProductNotFound";

        /// <summary>The product cannot be bought now. Nothing was charged.</summary>
        public const string ProductUnavailable = "ProductUnavailable";

        /// <summary>The player has bought the product as many times as allowed (in total, or in this run).</summary>
        public const string LimitReached = "LimitReached";

        /// <summary>The player cannot pay the price. Nothing was charged.</summary>
        public const string InsufficientFunds = "InsufficientFunds";

        /// <summary>The player has to complete identity verification before paying. Nothing was charged.</summary>
        public const string KycRequired = "KycRequired";

        /// <summary>The player has no Funtico account.</summary>
        public const string NotLinked = "NotLinked";

        /// <summary>
        /// The player's Funtico session expired or belongs to another game. Sign in again, then call Purchase with
        /// the same purchase id.
        /// </summary>
        public const string ReloginRequired = "ReloginRequired";

        /// <summary>The payment is not confirmed yet. Call Purchase again with the same purchase id, or read it with GetPurchase.</summary>
        public const string PaymentPending = "PaymentPending";

        /// <summary>The game cannot take payments right now. Nothing was charged.</summary>
        public const string PaymentUnavailable = "PaymentUnavailable";

        /// <summary>This purchase id was already used for another product. Use a new id.</summary>
        public const string PurchaseIdReused = "PurchaseIdReused";

        public const string PlayerNotFound = "PlayerNotFound";

        /// <summary>GetPurchase: the player has no purchase with this id.</summary>
        public const string PurchaseNotFound = "PurchaseNotFound";

        /// <summary>
        /// Set by the SDK when no structured error was returned: no connection, a timeout, or an unexpected
        /// response. After a failed Purchase the payment may still have gone through: call Purchase again with the
        /// same purchase id, or read it with GetPurchase.
        /// </summary>
        public const string RequestFailed = "RequestFailed";

        /// <summary>The player is not authenticated.</summary>
        public const string Unauthorized = "Unauthorized";
    }
}
