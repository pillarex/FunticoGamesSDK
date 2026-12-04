using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.Encryption;
using FunticoGamesSDK.NetworkUtils;
using FunticoGamesSDK.QuestsProviders;
using FunticoGamesSDK.SessionsManagement;
using FunticoGamesSDK.AuthDataProviders;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;
using Logger = FunticoGamesSDK.Logging.Logger;

namespace FunticoGamesSDK.CampaignProviders
{
    public class CampaignProvider : ICampaignProvider
    {
        private const int MetricsMinCount = 1;
        private const int MetricsMaxCount = 32;
        private const int MetricKeyMinLength = 1;
        private const int MetricKeyMaxLength = 64;

        private const string ErrorAttemptNotFound = "AttemptNotFound";
        private const string ErrorCompletionTooFast = "CompletionTooFast";

        private readonly IPayloadSigner _signer;
        private readonly IClientSessionManager _clientSessionManager;
        private readonly IAuthDataProvider _authDataProvider;
        private readonly string _guestStorageKey;

        private CampaignAvailabilityResponse _availability;
        private CampaignLevelsResponse _levels;
        private StartLevelResponse _activeAttempt;

        // Guest campaign: the guest's bearer token, used while no player is signed in.
        private string _guestToken;
        // Whose progress _levels / _activeAttempt hold, so a sign-in never shows the guest's.
        private bool _stateIsGuest;
        private string _lastError;

        public CampaignProvider(IPayloadSigner signer, IClientSessionManager clientSessionManager,
            IAuthDataProvider authDataProvider = null, string publicGameKey = null)
        {
            _signer = signer;
            _clientSessionManager = clientSessionManager;
            _authDataProvider = authDataProvider;
            _guestStorageKey = "funtico.campaignGuest." + (publicGameKey ?? "");
        }

        #region Public

        public async UniTask<CampaignAvailabilityResponse> GetCampaignAvailability(bool useCache = true)
        {
            if (_availability != null && useCache)
                return _availability;

            (bool success, CampaignAvailabilityResponse response) =
                await HTTPClient.Get<CampaignAvailabilityResponse>(APIConstants.Get_Campaign_Availability, null, CampaignToken);
            if (!success || response == null)
            {
                Logger.LogError("Failed to get campaign availability");
                return _availability ?? new CampaignAvailabilityResponse();
            }

            _availability = response;
            return _availability;
        }

        public CampaignAvailabilityResponse GetCachedCampaignAvailability() => _availability;

        public async UniTask<CampaignLevelsResponse> GetCampaignLevels(bool useCache = true)
        {
            SyncStateOwner();
            if (_levels != null && useCache)
                return _levels;

            (bool success, CampaignLevelsResponse response) =
                await HTTPClient.Get<CampaignLevelsResponse>(APIConstants.Get_Campaign_Levels, RememberError, CampaignToken);
            if (!success || response == null)
            {
                Logger.LogError("Failed to get campaign levels");
                return _levels ?? new CampaignLevelsResponse();
            }

            _levels = response;
            return _levels;
        }

        public CampaignLevelsResponse GetCachedCampaignLevels() => _levels;

        public async UniTask<StartLevelResponse> StartCampaignLevel(Guid levelId)
        {
            SyncStateOwner();
            var url = $"{APIConstants.Post_Campaign_Start_Level}?levelId={levelId}";
            (bool success, StartLevelResponse response) = await HTTPClient.Post<StartLevelResponse>(url, null,
                www =>
                {
                    RememberError(www);
                    HTTPClient.DefaultErrorHandler(www);
                }, CampaignToken);
            if (!success || response == null)
            {
                Logger.LogError("Failed to start campaign level");
                return null;
            }

            _activeAttempt = response;
            return _activeAttempt;
        }

        public StartLevelResponse GetActiveCampaignAttempt()
        {
            SyncStateOwner();
            return _activeAttempt;
        }

        public void AbandonCampaignAttempt() => _activeAttempt = null;

        public async UniTask<CompleteLevelResponse> CompleteCampaignLevel(Dictionary<string, double> metrics, IList<QuestFact> facts = null)
        {
            SyncStateOwner();
            if (_activeAttempt == null)
            {
                Logger.LogError("No active campaign attempt. Call StartCampaignLevel before CompleteCampaignLevel.");
                return null;
            }

            if (!ValidateMetrics(metrics))
                return null;

            // The signer may answer later; the attempt this result belongs to is the one active now.
            var attempt = _activeAttempt;
            var gameEvents = _clientSessionManager?.GetCurrentSessionEvents_Client() ?? new List<string>();
            var payload = new CampaignCompletePayload
            {
                AttemptId = attempt.AttemptId,
                LevelId = attempt.LevelId,
                Metrics = metrics,
                GameEvents = gameEvents,
                Facts = QuestFactsCheck.ForResult(facts, "campaign level")
            };

            var signed = await PayloadSigning.Sign(_signer, PayloadKind.Campaign, attempt.AttemptId.ToString(), payload);
            if (signed == null)
            {
                // Nothing was sent: the attempt stays active, so the game may retry.
                Logger.LogError("Failed to complete campaign level");
                return null;
            }

            var request = new CampaignCompleteLevelRequest
            {
                AttemptId = attempt.AttemptId,
                EncryptedData = signed.Data,
                Hash = signed.Hash
            };

            (bool success, CompleteLevelResponse response) = await HTTPClient.Post<CompleteLevelResponse>(
                APIConstants.Post_Campaign_Complete_Level, request,
                www =>
                {
                    RememberError(www);
                    ClearAttemptIfDead(www);
                    HTTPClient.DefaultErrorHandler(www);
                }, CampaignToken);
            if (!success || response == null)
            {
                Logger.LogError("Failed to complete campaign level");
                // _activeAttempt is kept for network/5xx errors so the game may retry;
                // ClearAttemptIfDead already dropped it for AttemptNotFound/CompletionTooFast.
                return null;
            }

            _activeAttempt = null;
            // Progress changed (statuses/stars/unlocks) — drop both caches so the next Get re-fetches.
            _availability = null;
            _levels = null;
            // events were delivered in this submission; the client session itself is untouched
            _clientSessionManager?.ClearSessionEvents_Client();
            return response;
        }

        public T GetCampaignLevelConfig<T>(CampaignLevelDto level)
        {
            if (level == null)
                throw new InvalidOperationException("Cannot read campaign level config: level is null.");
            if (level.LevelJsonData == null)
                throw new InvalidOperationException(
                    $"Cannot read config of campaign level '{level.Name}' ({level.LevelId}): LevelJsonData is null. Locked levels do not expose their config.");

            return JsonConvert.DeserializeObject<T>(level.LevelJsonData);
        }

        public CampaignStarRules GetCampaignStarRules(CampaignLevelDto level)
        {
            if (level == null || string.IsNullOrEmpty(level.StarRulesJson))
                return null;

            try
            {
                return JsonConvert.DeserializeObject<CampaignStarRules>(level.StarRulesJson);
            }
            catch (Exception e)
            {
                Logger.LogError($"Failed to parse star rules of campaign level '{level.Name}' ({level.LevelId}): {e.Message}");
                return null;
            }
        }

        public async UniTask<GuestCampaignConfigResponse> GetGuestCampaignConfig()
        {
            (bool success, GuestCampaignConfigResponse response) =
                await HTTPClient.Get<GuestCampaignConfigResponse>(APIConstants.Get_Campaign_Guest_Config, RememberError);
            if (!success || response == null)
            {
                Logger.LogError("Failed to get guest campaign config");
                return new GuestCampaignConfigResponse();
            }

            return response;
        }

        public async UniTask<GuestCampaignSessionResponse> StartGuestCampaign()
        {
            _lastError = null;
            if (IsPlayerSignedIn)
            {
                Logger.LogError("A player is signed in; the guest campaign is for players without an account.");
                return null;
            }

            var stored = ReadStoredGuest();
            var session = await RequestGuestSession(stored);
            if (session == null && stored != null &&
                (_lastError == GuestCampaignErrors.GuestNotFound || _lastError == GuestCampaignErrors.GuestAlreadyClaimed))
            {
                // The stored guest can no longer play: start a fresh one.
                ForgetGuestCampaign();
                session = await RequestGuestSession(null);
            }

            if (session == null)
            {
                Logger.LogError($"Failed to start the guest campaign ({_lastError ?? "network"})");
                return null;
            }

            if (session.Created && !string.IsNullOrEmpty(session.GuestSecret))
                WriteStoredGuest(new StoredGuest { GuestId = session.GuestId, GuestSecret = session.GuestSecret });

            _guestToken = session.Token;
            SyncStateOwner();
            return session;
        }

        public bool IsGuest() => !IsPlayerSignedIn && _guestToken != null;

        public bool HasGuestCampaignProgress() => ReadStoredGuest() != null;

        public async UniTask<GuestCampaignClaimResponse> ClaimGuestCampaign()
        {
            _lastError = null;
            if (!IsPlayerSignedIn)
            {
                Logger.LogError("Sign the player in before claiming guest campaign progress.");
                return null;
            }

            var stored = ReadStoredGuest();
            if (stored == null)
                return null;

            (bool success, GuestCampaignClaimResponse response) = await HTTPClient.Post<GuestCampaignClaimResponse>(
                APIConstants.Post_Campaign_Guest_Claim, stored, RememberError);
            if (!success || response == null)
            {
                if (_lastError == GuestCampaignErrors.GuestNotFound || _lastError == GuestCampaignErrors.GuestAlreadyClaimed)
                    ForgetGuestCampaign();
                else
                    Logger.LogError($"Failed to claim guest campaign progress ({_lastError ?? "network"})");
                return null;
            }

            ForgetGuestCampaign();
            _guestToken = null;
            _availability = null;
            _levels = null;
            _activeAttempt = null;
            return response;
        }

        public void ForgetGuestCampaign()
        {
            PlayerPrefs.DeleteKey(_guestStorageKey);
            PlayerPrefs.Save();
        }

        public string GetLastCampaignError() => _lastError;

        #endregion

        #region Private

        private bool IsPlayerSignedIn => !string.IsNullOrEmpty(_authDataProvider?.GetUserToken());

        /// <summary>null = the player's token (HTTPClient's default); the guest token while playing as a guest.</summary>
        private string CampaignToken => IsPlayerSignedIn ? null : _guestToken;

        /// <summary>Drops the level list and tracked attempt when they belong to the other identity.</summary>
        private void SyncStateOwner()
        {
            var guestNow = IsGuest();
            if (_stateIsGuest == guestNow)
                return;

            _stateIsGuest = guestNow;
            _levels = null;
            _activeAttempt = null;
        }

        private async UniTask<GuestCampaignSessionResponse> RequestGuestSession(StoredGuest stored)
        {
            _lastError = null;
            object body = stored != null ? (object)stored : new Dictionary<string, object>();
            (bool success, GuestCampaignSessionResponse response) = await HTTPClient.Post<GuestCampaignSessionResponse>(
                APIConstants.Post_Campaign_Guest_Session, body, RememberError);
            return success ? response : null;
        }

        private void RememberError(UnityWebRequest www)
        {
            _lastError = null;
            var body = www?.downloadHandler?.text;
            if (string.IsNullOrEmpty(body))
                return;

            try
            {
                _lastError = JsonConvert.DeserializeObject<CampaignErrorBody>(body)?.Error;
            }
            catch (Exception)
            {
                // Not a structured campaign error body.
            }
        }

        private StoredGuest ReadStoredGuest()
        {
            var raw = PlayerPrefs.GetString(_guestStorageKey, null);
            if (string.IsNullOrEmpty(raw))
                return null;

            try
            {
                var guest = JsonConvert.DeserializeObject<StoredGuest>(raw);
                return guest != null && guest.GuestId != Guid.Empty && !string.IsNullOrEmpty(guest.GuestSecret) ? guest : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void WriteStoredGuest(StoredGuest guest)
        {
            PlayerPrefs.SetString(_guestStorageKey, JsonConvert.SerializeObject(guest));
            PlayerPrefs.Save();
        }

        /// <summary>The device's guest, also the body of guest/session and guest/claim.</summary>
        private class StoredGuest
        {
            public Guid GuestId { get; set; }
            public string GuestSecret { get; set; }
        }

        private static bool ValidateMetrics(Dictionary<string, double> metrics)
        {
            if (metrics == null || metrics.Count < MetricsMinCount || metrics.Count > MetricsMaxCount)
            {
                Logger.LogError($"Campaign metrics must contain {MetricsMinCount}-{MetricsMaxCount} entries");
                return false;
            }

            foreach (var pair in metrics)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Key.Length > MetricKeyMaxLength)
                {
                    Logger.LogError($"Campaign metric keys must be {MetricKeyMinLength}-{MetricKeyMaxLength} characters long");
                    return false;
                }

                if (double.IsNaN(pair.Value) || double.IsInfinity(pair.Value))
                {
                    Logger.LogError($"Campaign metric '{pair.Key}' must be a finite number");
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Drops the tracked attempt when the server says it is dead (AttemptNotFound, or
        /// CompletionTooFast — which flips the attempt to Abandoned before responding), so the
        /// game does not retry a submission that can never succeed. Network errors and 5xx
        /// responses keep the attempt intact for retry.
        /// </summary>
        private void ClearAttemptIfDead(UnityWebRequest www)
        {
            if (www.responseCode < 400 || www.responseCode >= 500)
                return;

            var body = www.downloadHandler?.text;
            if (string.IsNullOrEmpty(body))
                return;

            try
            {
                var error = JsonConvert.DeserializeObject<CampaignErrorBody>(body);
                if (error != null && (error.Error == ErrorAttemptNotFound || error.Error == ErrorCompletionTooFast))
                    _activeAttempt = null;
            }
            catch (Exception)
            {
                // Not a structured campaign error body — keep the attempt.
            }
        }

        /// <summary>Plaintext payload that gets AES-encrypted before sending.</summary>
        private class CampaignCompletePayload
        {
            public Guid AttemptId { get; set; }
            public Guid LevelId { get; set; }
            public Dictionary<string, double> Metrics { get; set; }
            public List<string> GameEvents { get; set; }

            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public List<QuestFact> Facts { get; set; }
        }

        /// <summary>Minimal shape of the backend's structured error body.</summary>
        private class CampaignErrorBody
        {
            public string Error { get; set; }
        }

        #endregion
    }
}
