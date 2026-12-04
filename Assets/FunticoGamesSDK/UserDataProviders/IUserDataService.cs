using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.APIModels.UserData;

namespace FunticoGamesSDK.UserDataProviders
{
	public interface IUserDataService
	{
		List<VoucherData> GetCachedVouchers();
		UniTask<List<VoucherData>> GetVouchers(bool useCache = true);
		BalanceResponse GetCachedBalance();
		UniTask<BalanceResponse> GetBalance(bool useCache = true);
		UserData GetCachedUserData();
		UniTask<UserData> GetUserData(bool useCache = true);
		bool CanAffordFromCache(EntryFeeType type, int amount);
		UniTask<bool> CanAfford(EntryFeeType type, int amount);
		UniTask<bool> CompletePractice(int score);

		/// <summary>Submits a practice result together with what the run collected.</summary>
		UniTask<bool> CompletePractice(int score, Dictionary<string, int> collected);

		/// <summary>
		/// Submits a practice result together with what the run collected, the events it logged and, optionally,
		/// its quest facts (see ReportQuestFacts). Invalid facts are left out with a logged error; the result is still sent.
		/// </summary>
		UniTask<bool> CompletePractice(int score, Dictionary<string, int> collected, List<string> gameEvents, IList<QuestFact> facts = null);
	}
}