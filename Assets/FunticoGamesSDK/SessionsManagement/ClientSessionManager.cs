using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.Encryption;
using FunticoGamesSDK.Logging;
using FunticoGamesSDK.NetworkUtils;
using FunticoGamesSDK.UserDataProviders;
using Newtonsoft.Json;

namespace FunticoGamesSDK.SessionsManagement
{
	public class ClientSessionManager : IClientSessionManager
	{
		private readonly IUserDataService _userDataService;
		private List<string> _sessionLogs = new List<string>();
		private readonly Dictionary<string, int> _collected = new Dictionary<string, int>();
		private readonly Dictionary<string, long> _stats = new Dictionary<string, long>();
		private SavedSessionResponse _currentSessionData;
		private readonly IPayloadSigner _signer;

		public ClientSessionManager(IUserDataService userDataService, IPayloadSigner signer)
		{
			_signer = signer;
			_userDataService = userDataService;
		}

		public async UniTask<UnfinishedSessionsResponse> UserHasUnfinishedSession_Client()
		{
			var (_, response) = await HTTPClient.Get<UnfinishedSessionsResponse>(APIConstants.UNFINISHED_SESSION);
			return response;
		}

		public async UniTask<string> ReconnectToUnfinishedSession_Client(string id)
		{
			var url = APIConstants.WithQuery(APIConstants.RECONNECT_TO_SESSION, $"id={id}");
			var (success, data) = await HTTPClient.Get<SavedSessionResponse>(url);
			if (!success)
				return null;

			_currentSessionData = data;
			var decryptedData = await _signer.DecryptSession(CurrentUserId(), data.Data);
			if (decryptedData == null)
			{
				Logger.LogError("The saved session could not be decrypted.");
				return null;
			}

			var sessionModel = JsonConvert.DeserializeObject<SessionModel>(decryptedData);
			if (sessionModel == null)
				return null;

			_sessionLogs = sessionModel.EventsList ?? new List<string>();
			_collected.Clear();
			if (sessionModel.Collected != null)
				foreach (var pair in sessionModel.Collected)
					_collected[pair.Key] = pair.Value;
			return sessionModel.Data;
		}

		public async UniTask<SavedSessionResponse> CreateSession_Client(string json, GameTypeEnum gameType, string eventId, string saveSessionId)
		{
			// Counts left by a run whose result never went through must not ride on this one.
			_collected.Clear();
			_stats.Clear();

			var encryptedData = await EncryptCurrentSessionData(json);
			if (encryptedData == null)
			{
				_currentSessionData = null;
				return null;
			}

			encryptedData.GameType = (int) gameType;
			encryptedData.SessionId = eventId;
			encryptedData.SaveSessionId = saveSessionId;
			encryptedData.Hash = HashUtils.HashString(encryptedData.Data, eventId);
			var (success, response) = await HTTPClient.Post<SavedSessionResponse>(APIConstants.CREATE_SESSION, encryptedData);
			_currentSessionData = response;
			return _currentSessionData;
		}

		public async UniTask<bool> UpdateSession_Client(string json)
		{
			// The signer may answer later; the checkpoint belongs to the session open now.
			var session = _currentSessionData;
			if (session == null)
			{
				Logger.LogError("Can't find started session");
				return false;
			}

			var encryptedData = await EncryptCurrentSessionData(json);
			if (encryptedData == null)
				return false;

			encryptedData.Id = session.Id;
			encryptedData.Hash = HashUtils.HashString(encryptedData.Data, session.SessionId);
			var success = await HTTPClient.Post_Short(APIConstants.UPDATE_SESSION, encryptedData);
			return success;
		}

		public void CloseCurrentSession_Client()
		{
			_sessionLogs.Clear();
			_collected.Clear();
			_stats.Clear();
			_currentSessionData = null;
		}

		public List<string> GetCurrentSessionEvents_Client() => _sessionLogs;

		public void ClearSessionEvents_Client() => _sessionLogs.Clear();

		public void RecordEvent_Client(string eventInfo) => _sessionLogs.Add(eventInfo);

		public void RecordCollected_Client(string key, int count = 1)
		{
			if (string.IsNullOrEmpty(key) || count <= 0)
			{
				Logger.LogError($"RecordCollected_Client ignored an invalid call: key \"{key}\", count {count}.");
				return;
			}

			_collected.TryGetValue(key, out var current);
			_collected[key] = current + count;
		}

		public Dictionary<string, int> GetCurrentSessionCollected_Client() => new Dictionary<string, int>(_collected);

		public void ClearSessionCollected_Client() => _collected.Clear();

		public void RecordStat_Client(string key, long amount = 1)
		{
			if (string.IsNullOrEmpty(key) || amount <= 0)
			{
				Logger.LogError($"RecordStat_Client ignored an invalid call: key \"{key}\", amount {amount}.");
				return;
			}

			_stats.TryGetValue(key, out var current);
			_stats[key] = current + amount;
		}

		public void SetStat_Client(string key, long value)
		{
			if (string.IsNullOrEmpty(key) || value < 0)
			{
				Logger.LogError($"SetStat_Client ignored an invalid call: key \"{key}\", value {value}.");
				return;
			}

			_stats[key] = value;
		}

		public Dictionary<string, long> GetCurrentSessionStats_Client() => new Dictionary<string, long>(_stats);

		public void ClearSessionStats_Client() => _stats.Clear();

		private string CurrentUserId() =>
			_userDataService.GetCachedUserData().UserId.ToString(CultureInfo.InvariantCulture);

		/// <summary>The session encrypted by the signer; null when the signer failed.</summary>
		private async UniTask<SavedSessionResponse> EncryptCurrentSessionData(string json)
		{
			var data = new SessionModel()
			{
				Data = json,
				EventsList = _sessionLogs,
				Collected = _collected.Count > 0 ? _collected : null
			};

			var encrypted = await _signer.EncryptSession(CurrentUserId(), JsonConvert.SerializeObject(data));
			if (string.IsNullOrEmpty(encrypted))
			{
				Logger.LogError("The session could not be encrypted, so it was not saved.");
				return null;
			}

			return new SavedSessionResponse()
			{
				Data = encrypted
			};
		}
	}
}