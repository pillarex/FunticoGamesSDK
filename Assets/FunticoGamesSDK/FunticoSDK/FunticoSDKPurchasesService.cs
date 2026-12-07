using System;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.PurchasesProviders;

namespace FunticoGamesSDK
{
	public partial class FunticoSDK : IPurchasesProvider
	{
		private IPurchasesProvider _purchasesProvider;

		private void SetupPurchasesProvider()
		{
			_purchasesProvider = new PurchasesProvider();
		}

		public UniTask<PurchaseProductsResponse> GetPurchaseProducts(string runId = null) =>
			_purchasesProvider.GetPurchaseProducts(runId);

		public UniTask<Purchase> Purchase(string productKey, Guid? purchaseId = null, string runId = null) =>
			_purchasesProvider.Purchase(productKey, purchaseId, runId);

		public UniTask<Purchase> GetPurchase(Guid purchaseId) => _purchasesProvider.GetPurchase(purchaseId);

		public UniTask<PurchaseHistoryResponse> GetPurchaseHistory(int limit = 20) =>
			_purchasesProvider.GetPurchaseHistory(limit);

		public PurchaseErrorResponse GetLastPurchaseError() => _purchasesProvider.GetLastPurchaseError();
	}
}
