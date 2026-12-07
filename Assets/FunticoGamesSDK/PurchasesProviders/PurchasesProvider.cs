using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.NetworkUtils;
using Newtonsoft.Json;
using UnityEngine.Networking;
using Logger = FunticoGamesSDK.Logging.Logger;

namespace FunticoGamesSDK.PurchasesProviders
{
    public class PurchasesProvider : IPurchasesProvider
    {
        private PurchaseErrorResponse _lastError;

        #region Public

        public async UniTask<PurchaseProductsResponse> GetPurchaseProducts(string runId = null)
        {
            var url = string.IsNullOrEmpty(runId)
                ? APIConstants.Get_Purchases_Products
                : APIConstants.WithQuery(APIConstants.Get_Purchases_Products, $"runId={Uri.EscapeDataString(runId)}");
            var response = await Get<PurchaseProductsResponse>(url, "get products");
            if (response == null)
                return null;

            response.Products ??= new List<PurchaseProduct>();
            response.Products.RemoveAll(product => product == null);
            foreach (var product in response.Products)
            {
                product.Rewards ??= new List<CampaignReward>();
                product.Rewards.RemoveAll(reward => reward == null);
            }

            return response;
        }

        public async UniTask<Purchase> Purchase(string productKey, Guid? purchaseId = null, string runId = null)
        {
            const string action = "purchase";
            var id = purchaseId is { } given && given != Guid.Empty ? given : Guid.NewGuid();

            if (string.IsNullOrEmpty(productKey))
                return Fail<Purchase>(PurchaseErrorCodes.ProductNotFound, "The product key is empty.", action, id);

            var body = new PurchaseRequest
            {
                ProductKey = productKey,
                PurchaseId = id,
                RunId = string.IsNullOrEmpty(runId) ? null : runId
            };
            PurchaseErrorResponse error = null;
            (bool success, Purchase response) =
                await HTTPClient.Post<Purchase>(APIConstants.Post_Purchases_Buy, body, www => error = ReadError(www));
            return Complete(success, response, error, action, id);
        }

        public async UniTask<Purchase> GetPurchase(Guid purchaseId)
        {
            const string action = "get purchase";
            if (purchaseId == Guid.Empty)
                return Fail<Purchase>(PurchaseErrorCodes.PurchaseNotFound, "The purchase id is empty.", action, null);

            var url = APIConstants.GetUrlAPIWithId(APIConstants.Get_Purchase, purchaseId.ToString());
            PurchaseErrorResponse error = null;
            (bool success, Purchase response) = await HTTPClient.Get<Purchase>(url, www => error = ReadError(www));
            return Complete(success, response, error, action, purchaseId);
        }

        public async UniTask<PurchaseHistoryResponse> GetPurchaseHistory(int limit = 20)
        {
            var url = APIConstants.WithQuery(APIConstants.Get_Purchases_History, $"limit={Math.Clamp(limit, 1, 100)}");
            var response = await Get<PurchaseHistoryResponse>(url, "get history");
            if (response == null)
                return null;

            response.Purchases ??= new List<Purchase>();
            response.Purchases.RemoveAll(purchase => purchase == null);
            foreach (var purchase in response.Purchases)
                Normalize(purchase);
            return response;
        }

        public PurchaseErrorResponse GetLastPurchaseError() => _lastError;

        #endregion

        #region Private

        private async UniTask<T> Get<T>(string url, string action) where T : class
        {
            PurchaseErrorResponse error = null;
            (bool success, T response) = await HTTPClient.Get<T>(url, www => error = ReadError(www));
            return Complete(success, response, error, action, null);
        }

        /// <summary>Records the outcome: the response on success, null and the last error otherwise.</summary>
        private T Complete<T>(bool success, T response, PurchaseErrorResponse error, string action, Guid? purchaseId)
            where T : class
        {
            if (!success || response == null)
            {
                // No error captured means the request went through but the body could not be read.
                var failure = error ?? new PurchaseErrorResponse
                {
                    Error = PurchaseErrorCodes.RequestFailed,
                    Message = $"The {action} response could not be read."
                };
                return Fail<T>(failure.Error, failure.Message, action, purchaseId);
            }

            _lastError = null;
            if (response is Purchase purchase)
                Normalize(purchase);
            return response;
        }

        private T Fail<T>(string code, string message, string action, Guid? purchaseId) where T : class
        {
            _lastError = new PurchaseErrorResponse { Error = code, Message = message, PurchaseId = purchaseId };
            Logger.LogError($"Failed to {action}: {code} {message}" + (purchaseId != null ? $" (purchase {purchaseId})" : ""));
            return null;
        }

        private static void Normalize(Purchase purchase)
        {
            purchase.Rewards ??= new List<RecentReward>();
            purchase.Rewards.RemoveAll(reward => reward == null);
            foreach (var reward in purchase.Rewards)
                reward.Items ??= new List<RecentRewardItem>();
        }

        /// <summary>
        /// Turns a failed request into a <see cref="PurchaseErrorResponse"/>: the structured { Error, Message }
        /// body when the server sent one, an SDK-side code otherwise.
        /// </summary>
        private static PurchaseErrorResponse ReadError(UnityWebRequest www)
        {
            if (www.responseCode == 401)
            {
                return new PurchaseErrorResponse
                {
                    Error = PurchaseErrorCodes.Unauthorized,
                    Message = "The player is not authenticated."
                };
            }

            var body = www.downloadHandler?.text;
            if (www.responseCode >= 400 && !string.IsNullOrEmpty(body))
            {
                try
                {
                    var error = JsonConvert.DeserializeObject<PurchaseErrorResponse>(body);
                    if (error != null && !string.IsNullOrEmpty(error.Error))
                        return error;
                }
                catch (Exception)
                {
                    // Not a structured purchase error body: fall through to RequestFailed.
                }
            }

            var reason = www.responseCode > 0 ? $"HTTP {www.responseCode}" : www.error;
            return new PurchaseErrorResponse
            {
                Error = PurchaseErrorCodes.RequestFailed,
                Message = $"The purchase request failed: {reason}"
            };
        }

        #endregion
    }
}
