using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.CampaignProviders;

namespace FunticoGamesSDK
{
	public partial class FunticoSDK : ICampaignProvider
	{
		private ICampaignProvider _campaignProvider;

		private void SetupCampaignProvider()
		{
			_campaignProvider = new CampaignProvider(_signer, _clientSessionManager, _authDataProvider, _publicGameKey);
		}

		public UniTask<CampaignAvailabilityResponse> GetCampaignAvailability(bool useCache = true) =>
			_campaignProvider.GetCampaignAvailability(useCache);

		public CampaignAvailabilityResponse GetCachedCampaignAvailability() =>
			_campaignProvider.GetCachedCampaignAvailability();

		public UniTask<CampaignLevelsResponse> GetCampaignLevels(bool useCache = true) =>
			_campaignProvider.GetCampaignLevels(useCache);

		public CampaignLevelsResponse GetCachedCampaignLevels() => _campaignProvider.GetCachedCampaignLevels();

		public UniTask<StartLevelResponse> StartCampaignLevel(Guid levelId) =>
			_campaignProvider.StartCampaignLevel(levelId);

		public StartLevelResponse GetActiveCampaignAttempt() => _campaignProvider.GetActiveCampaignAttempt();

		public void AbandonCampaignAttempt() => _campaignProvider.AbandonCampaignAttempt();

		public UniTask<CompleteLevelResponse> CompleteCampaignLevel(Dictionary<string, double> metrics, IList<QuestFact> facts = null) =>
			_campaignProvider.CompleteCampaignLevel(metrics, facts);

		public T GetCampaignLevelConfig<T>(CampaignLevelDto level) => _campaignProvider.GetCampaignLevelConfig<T>(level);

		public CampaignStarRules GetCampaignStarRules(CampaignLevelDto level) =>
			_campaignProvider.GetCampaignStarRules(level);

		public UniTask<GuestCampaignConfigResponse> GetGuestCampaignConfig() => _campaignProvider.GetGuestCampaignConfig();

		public UniTask<GuestCampaignSessionResponse> StartGuestCampaign() => _campaignProvider.StartGuestCampaign();

		public bool IsGuest() => _campaignProvider.IsGuest();

		public bool HasGuestCampaignProgress() => _campaignProvider.HasGuestCampaignProgress();

		public UniTask<GuestCampaignClaimResponse> ClaimGuestCampaign() => _campaignProvider.ClaimGuestCampaign();

		public void ForgetGuestCampaign() => _campaignProvider.ForgetGuestCampaign();

		public string GetLastCampaignError() => _campaignProvider.GetLastCampaignError();
	}
}
