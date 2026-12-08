using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.Encryption;
using FunticoGamesSDK.Logging;
using FunticoGamesSDK.SessionsManagement;
using FunticoGamesSDK.UserDataProviders;

namespace FunticoGamesSDK
{
	public partial class FunticoSDK : IClientSessionManager
	{
		private IClientSessionManager _clientSessionManager;

		private void SetupClientSessionManager(IUserDataService userDataService, IPayloadSigner signer)
		{
			_clientSessionManager = new ClientSessionManager(userDataService, signer);
		}

		public UniTask<UnfinishedSessionsResponse> UserHasUnfinishedSession_Client() =>
			_clientSessionManager.UserHasUnfinishedSession_Client();

		public UniTask<string> ReconnectToUnfinishedSession_Client(string id) =>
			_clientSessionManager.ReconnectToUnfinishedSession_Client(id);

		public UniTask<SavedSessionResponse> CreateSession_Client(string json, GameTypeEnum gameType, string eventId, string saveSessionId) =>
			_clientSessionManager.CreateSession_Client(json, gameType, eventId, saveSessionId);

		public UniTask<bool> UpdateSession_Client(string json) =>
			_clientSessionManager.UpdateSession_Client(json);

		public void CloseCurrentSession_Client() =>
			Logger.LogWarning("You are not supposed to call CloseCurrentSession manually");

		public List<string> GetCurrentSessionEvents_Client() => _clientSessionManager.GetCurrentSessionEvents_Client();

		public void ClearSessionEvents_Client() => _clientSessionManager.ClearSessionEvents_Client();

		public void RecordEvent_Client(string eventInfo) => _clientSessionManager.RecordEvent_Client(eventInfo);

		public void RecordCollected_Client(string key, int count = 1) => _clientSessionManager.RecordCollected_Client(key, count);

		public Dictionary<string, int> GetCurrentSessionCollected_Client() => _clientSessionManager.GetCurrentSessionCollected_Client();

		public void ClearSessionCollected_Client() => _clientSessionManager.ClearSessionCollected_Client();

		public void RecordStat_Client(string key, long amount = 1) => _clientSessionManager.RecordStat_Client(key, amount);

		public void SetStat_Client(string key, long value) => _clientSessionManager.SetStat_Client(key, value);

		public Dictionary<string, long> GetCurrentSessionStats_Client() => _clientSessionManager.GetCurrentSessionStats_Client();

		public void ClearSessionStats_Client() => _clientSessionManager.ClearSessionStats_Client();
	}
}