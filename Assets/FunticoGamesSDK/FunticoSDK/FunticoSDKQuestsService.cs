using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.QuestsProviders;

namespace FunticoGamesSDK
{
	public partial class FunticoSDK : IQuestsProvider
	{
		private IQuestsProvider _questsProvider;

		private void SetupQuestsProvider()
		{
			_questsProvider = new QuestsProvider(_signer, _authDataProvider);
		}

		public UniTask<QuestsResponse> GetQuests() => _questsProvider.GetQuests();

		public UniTask<QuestClaimResponse> ClaimQuest(string questId, string period = null) =>
			_questsProvider.ClaimQuest(questId, period);

		public UniTask<int?> AckQuests(IList<Guid> grantIds) => _questsProvider.AckQuests(grantIds);

		public UniTask<QuestFactsResponse> ReportQuestFacts(IList<QuestFact> facts, Guid? reportId = null) =>
			_questsProvider.ReportQuestFacts(facts, reportId);

		public UniTask<LoadoutResponse> GetLoadout() => _questsProvider.GetLoadout();

		public UniTask<LoadoutResponse> SetLoadout(string slot, long? itemId) => _questsProvider.SetLoadout(slot, itemId);

		public UniTask<LoadoutResponse> SetLoadout(string slot, string code) => _questsProvider.SetLoadout(slot, code);

		public UniTask<LoadoutResponse> ClearLoadout(string slot) => _questsProvider.ClearLoadout(slot);

		public UniTask<CosmeticCatalogResponse> GetCosmeticCatalog() => _questsProvider.GetCosmeticCatalog();

		public UniTask<LoadoutPlayersResponse> GetLoadouts(IList<int> userIds) => _questsProvider.GetLoadouts(userIds);

		public UniTask<LoadoutPlayersResponse> GetLoadoutsByFunticoIds(IList<int> funticoIds) => _questsProvider.GetLoadoutsByFunticoIds(funticoIds);

		public QuestErrorResponse GetLastQuestError() => _questsProvider.GetLastQuestError();
	}
}
