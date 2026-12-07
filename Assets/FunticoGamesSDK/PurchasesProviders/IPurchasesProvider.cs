using System;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;

namespace FunticoGamesSDK.PurchasesProviders
{
    public interface IPurchasesProvider
    {
        /// <summary>
        /// The products on sale in this game with the player's price for each. Always calls the server; the result
        /// is not cached. Returns null on failure; <see cref="GetLastPurchaseError"/> then says why.
        /// </summary>
        /// <param name="runId">
        /// The id of the current run. Send it to get <see cref="PurchaseProduct.PurchasedThisRun"/> and a
        /// per-run <see cref="PurchaseProduct.Available"/>. Null: no run (PurchasedThisRun is 0).
        /// </param>
        UniTask<PurchaseProductsResponse> GetPurchaseProducts(string runId = null);

        /// <summary>
        /// Buys a product. Show your own confirmation with <see cref="PurchaseProduct.Price"/> first: this call
        /// charges the player.
        /// Returns the purchase when the server accepted it; check <see cref="Purchase.Status"/>
        /// (<see cref="PurchaseStatus"/>): Delivering means paid and the rewards are on their way, and it can take a
        /// while. Returns null on failure; <see cref="GetLastPurchaseError"/> then says why and carries
        /// <see cref="PurchaseErrorResponse.PurchaseId"/>, the id this call used.
        /// </summary>
        /// <param name="productKey"><see cref="PurchaseProduct.Key"/>.</param>
        /// <param name="purchaseId">
        /// The id of this one purchase. Null: the SDK makes a new one. Calling again with the same id (after a
        /// timeout, or a PaymentPending or ReloginRequired error) never charges twice: it returns the same purchase.
        /// Keep the id until the purchase is Delivered, Failed or Refunded.
        /// </param>
        /// <param name="runId">
        /// The id of the current run (1-64 characters: letters, digits, _ . : -; a GUID string fits). Required for
        /// a product with <see cref="PurchaseProduct.MaxPerRun"/>; over the run limit the call fails with LimitReached.
        /// </param>
        UniTask<Purchase> Purchase(string productKey, Guid? purchaseId = null, string runId = null);

        /// <summary>
        /// Reads one purchase and finishes it if it is still open: use it after a failed Purchase, or to follow a
        /// Delivering purchase until it is Delivered. Returns null on failure (PurchaseNotFound when the player has
        /// no such purchase); <see cref="GetLastPurchaseError"/> then says why.
        /// </summary>
        UniTask<Purchase> GetPurchase(Guid purchaseId);

        /// <summary>
        /// The player's latest purchases in this game, newest first. Read-only. Returns null on failure.
        /// </summary>
        /// <param name="limit">1-100, default 20.</param>
        UniTask<PurchaseHistoryResponse> GetPurchaseHistory(int limit = 20);

        /// <summary>
        /// Returns why the last Purchases call (<see cref="GetPurchaseProducts"/>, <see cref="Purchase"/>,
        /// <see cref="GetPurchase"/> or <see cref="GetPurchaseHistory"/>) failed, or null if it succeeded (or none
        /// has been made yet). Compare <c>Error</c> with <see cref="PurchaseErrorCodes"/>.
        /// </summary>
        PurchaseErrorResponse GetLastPurchaseError();
    }
}
