using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.AuthDataProviders;
using FunticoGamesSDK.Encryption;
using FunticoGamesSDK.NetworkUtils;
using Newtonsoft.Json;
using UnityEngine.Networking;
using Logger = FunticoGamesSDK.Logging.Logger;

namespace FunticoGamesSDK.QuestsProviders
{
    public class QuestsProvider : IQuestsProvider
    {
        private readonly IPayloadSigner _signer;
        private readonly IAuthDataProvider _authDataProvider;
        private QuestErrorResponse _lastError;

        public QuestsProvider(IPayloadSigner signer, IAuthDataProvider authDataProvider)
        {
            _signer = signer;
            _authDataProvider = authDataProvider;
        }

        #region Public

        public async UniTask<QuestsResponse> GetQuests()
        {
            if (!SignedIn("get"))
                return null;

            return Normalize(await Get<QuestsResponse>(APIConstants.Get_Quests, "get"));
        }

        public async UniTask<QuestClaimResponse> ClaimQuest(string questId, string period = null)
        {
            if (!SignedIn("claim"))
                return null;

            if (string.IsNullOrEmpty(questId))
                return Fail<QuestClaimResponse>(QuestErrorCodes.QuestNotFound, "The quest id is empty.", "claim");

            var body = new ClaimRequest { QuestId = questId, Period = string.IsNullOrEmpty(period) ? null : period };
            var response = await Post<QuestClaimResponse>(APIConstants.Post_Quests_Claim, body, "claim");
            if (response == null)
                return null;

            if (response.Grant == null)
                return Fail<QuestClaimResponse>(QuestErrorCodes.RequestFailed, "The claim response has no grant.", "claim");

            Normalize(response.Grant);
            return response;
        }

        public async UniTask<int?> AckQuests(IList<Guid> grantIds)
        {
            if (grantIds == null || grantIds.Count == 0)
                return 0;

            if (!SignedIn("ack"))
                return null;

            var response = await Post<AckResponse>(APIConstants.Post_Quests_Ack, new AckRequest { Ids = new List<Guid>(grantIds) }, "ack");
            return response?.Acknowledged;
        }

        public async UniTask<QuestFactsResponse> ReportQuestFacts(IList<QuestFact> facts, Guid? reportId = null)
        {
            const string action = "fact report";
            var id = reportId ?? Guid.NewGuid();

            var clean = QuestFactsCheck.Clean(facts, out var invalid);
            if (invalid != null || clean == null)
                return Fail<QuestFactsResponse>(QuestErrorCodes.InvalidFacts, invalid ?? "Pass at least one fact.", action, id);

            if (!SignedIn(action, id))
                return null;

            // Only a key-based signer needs the key; a game's own signer holds it elsewhere.
            if (_signer is LocalPayloadSigner local && !local.HasKey)
                return Fail<QuestFactsResponse>(QuestErrorCodes.RequestFailed,
                    "The game's private key is not set; pass it to Initialize.", action, id);

            var payload = new FactPayload { Ref = id, Facts = clean };
            var signed = await PayloadSigning.Sign(_signer, PayloadKind.QuestFact, Id(id), payload);
            if (signed == null)
                return Fail<QuestFactsResponse>(QuestErrorCodes.RequestFailed,
                    "The report could not be signed, so it was not sent. Send it again with the same report id.", action, id);

            var request = new FactRequest { Ref = id, EncryptedData = signed.Data, Hash = signed.Hash };
            var response = await Post<QuestFactsResponse>(APIConstants.Post_Quests_Fact, request, action, id);
            if (response == null)
                return null;

            response.ReportId = id;
            response.Completed ??= new List<string>();
            return response;
        }

        public async UniTask<LoadoutResponse> GetLoadout()
        {
            if (!SignedIn("loadout get"))
                return null;

            return Normalize(await Get<LoadoutResponse>(APIConstants.Get_Loadout, "loadout get"));
        }

        public UniTask<LoadoutResponse> SetLoadout(string slot, long? itemId) =>
            Put(new LoadoutSetRequest { Slot = slot, ItemId = itemId });

        public UniTask<LoadoutResponse> SetLoadout(string slot, string code) =>
            Put(new LoadoutSetRequest { Slot = slot, Code = string.IsNullOrEmpty(code) ? null : code });

        public UniTask<LoadoutResponse> ClearLoadout(string slot) => Put(new LoadoutSetRequest { Slot = slot });

        public async UniTask<CosmeticCatalogResponse> GetCosmeticCatalog()
        {
            var response = await Get<CosmeticCatalogResponse>(APIConstants.Get_Cosmetics_Catalog, "cosmetic catalog");
            if (response == null)
                return null;

            response.Cosmetics ??= new List<CosmeticCatalogEntryDto>();
            response.Cosmetics.RemoveAll(cosmetic => cosmetic == null);
            return response;
        }

        private async UniTask<LoadoutResponse> Put(LoadoutSetRequest body)
        {
            if (!SignedIn("loadout set"))
                return null;

            if (string.IsNullOrEmpty(body.Slot))
                return Fail<LoadoutResponse>(QuestErrorCodes.SlotNotFound, "The slot is empty.", "loadout set");

            QuestErrorResponse error = null;
            (bool success, LoadoutResponse response) = await HTTPClient.Put<LoadoutResponse>(APIConstants.Put_Loadout, body,
                www => error = ReadError(www));
            return Normalize(Complete(success, response, error, "loadout set"));
        }

        public UniTask<LoadoutPlayersResponse> GetLoadouts(IList<int> userIds) =>
            PostLoadoutPlayers(new LoadoutPlayersRequest { UserIds = userIds != null ? new List<int>(userIds) : new List<int>() });

        public UniTask<LoadoutPlayersResponse> GetLoadoutsByFunticoIds(IList<int> funticoIds) =>
            PostLoadoutPlayers(new LoadoutPlayersRequest { FunticoIds = funticoIds != null ? new List<int>(funticoIds) : new List<int>() });

        private async UniTask<LoadoutPlayersResponse> PostLoadoutPlayers(LoadoutPlayersRequest body)
        {
            var response = await Post<LoadoutPlayersResponse>(APIConstants.Post_Loadout_Players, body, "loadouts");
            if (response == null)
                return null;

            response.Players ??= new List<PlayerLoadoutDto>();
            response.Players.RemoveAll(player => player == null);
            foreach (var player in response.Players)
            {
                player.Worn ??= new Dictionary<string, long>();
                player.WornCodes ??= new Dictionary<string, string>();
            }
            return response;
        }

        public QuestErrorResponse GetLastQuestError() => _lastError;

        #endregion

        #region Private

        /// <summary>Quests need a signed-in player; a guest is refused before any call.</summary>
        private bool SignedIn(string action, Guid? reportId = null)
        {
            if (!string.IsNullOrEmpty(_authDataProvider?.GetUserToken()))
                return true;

            Fail<object>(QuestErrorCodes.GuestNotAllowed, "Quests need a signed-in player.", action, reportId);
            return false;
        }

        private async UniTask<T> Get<T>(string url, string action) where T : class
        {
            QuestErrorResponse error = null;
            (bool success, T response) = await HTTPClient.Get<T>(url, www => error = ReadError(www));
            return Complete(success, response, error, action);
        }

        private async UniTask<T> Post<T>(string url, object body, string action, Guid? reportId = null) where T : class
        {
            QuestErrorResponse error = null;
            (bool success, T response) = await HTTPClient.Post<T>(url, body, www => error = ReadError(www));
            return Complete(success, response, error, action, reportId);
        }

        private T Complete<T>(bool success, T response, QuestErrorResponse error, string action, Guid? reportId = null) where T : class
        {
            if (success && response != null)
            {
                _lastError = null;
                return response;
            }

            // No error captured means the request went through but the body could not be read.
            _lastError = error ?? new QuestErrorResponse
            {
                Error = QuestErrorCodes.RequestFailed,
                Message = $"The quests {action} response could not be read."
            };
            _lastError.ReportId = reportId;
            Log(action);
            return null;
        }

        private T Fail<T>(string code, string message, string action, Guid? reportId = null) where T : class
        {
            _lastError = new QuestErrorResponse { Error = code, Message = message, ReportId = reportId };
            Log(action);
            return null;
        }

        private void Log(string action)
        {
            var text = $"Quests {action} failed: {_lastError.Error} {_lastError.Message}";
            // A game without quests or loadout, and a guest, are normal outcomes, not faults.
            if (_lastError.Error == QuestErrorCodes.QuestsDisabled || _lastError.Error == QuestErrorCodes.LoadoutDisabled ||
                _lastError.Error == QuestErrorCodes.GuestNotAllowed)
                Logger.Log(text);
            else
                Logger.LogError(text);
        }

        /// <summary>
        /// Turns a failed request into a <see cref="QuestErrorResponse"/>: the structured { Error, Message }
        /// body when the server sent one, an SDK-side code otherwise.
        /// </summary>
        private static QuestErrorResponse ReadError(UnityWebRequest www)
        {
            if (www.responseCode == 401)
            {
                return new QuestErrorResponse
                {
                    Error = QuestErrorCodes.Unauthorized,
                    Message = "The player is not authenticated."
                };
            }

            var body = www.downloadHandler?.text;
            if (www.responseCode >= 400 && !string.IsNullOrEmpty(body))
            {
                try
                {
                    var error = JsonConvert.DeserializeObject<QuestErrorResponse>(body);
                    if (error != null && !string.IsNullOrEmpty(error.Error))
                        return error;
                }
                catch (Exception)
                {
                    // Not a structured quests error body — fall through to RequestFailed.
                }
            }

            var reason = www.responseCode > 0 ? $"HTTP {www.responseCode}" : www.error;
            return new QuestErrorResponse
            {
                Error = QuestErrorCodes.RequestFailed,
                Message = $"The quests request failed: {reason}"
            };
        }

        /// <summary>The id as the server writes it: lowercase, with hyphens.</summary>
        private static string Id(Guid id) => id.ToString("D");

        /// <summary>Guarantees non-null lists so callers can read them without null checks.</summary>
        private static QuestsResponse Normalize(QuestsResponse response)
        {
            if (response == null)
                return null;

            response.Metrics ??= new Dictionary<string, long>();
            response.Boards ??= new List<QuestBoardDto>();
            response.Boards.RemoveAll(board => board == null);
            foreach (var board in response.Boards)
            {
                board.Quests ??= new List<QuestStateDto>();
                board.Quests.RemoveAll(quest => quest == null);
                foreach (var quest in board.Quests)
                {
                    quest.Rewards ??= new List<QuestRewardDto>();
                    quest.Rewards.RemoveAll(reward => reward == null);
                }
            }

            response.NewGrants ??= new List<QuestGrantDto>();
            response.NewGrants.RemoveAll(grant => grant == null);
            foreach (var grant in response.NewGrants)
                Normalize(grant);
            return response;
        }

        private static void Normalize(QuestGrantDto grant)
        {
            grant.Rewards ??= new List<QuestRewardDto>();
            grant.Rewards.RemoveAll(reward => reward == null);
            grant.Delivery ??= QuestDeliveries.None;
        }

        private static LoadoutResponse Normalize(LoadoutResponse response)
        {
            if (response == null)
                return null;

            response.Slots ??= new List<LoadoutSlotDto>();
            response.Slots.RemoveAll(slot => slot == null);
            foreach (var slot in response.Slots)
            {
                slot.Owned ??= new List<long>();
                slot.OwnedCodes ??= new List<string>();
            }
            response.Cosmetics ??= new List<OwnedCosmeticDto>();
            response.Cosmetics.RemoveAll(cosmetic => cosmetic == null);
            return response;
        }

        private class ClaimRequest
        {
            public string QuestId { get; set; }

            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public string Period { get; set; }
        }

        private class AckRequest
        {
            public List<Guid> Ids { get; set; }
        }

        private class AckResponse
        {
            public int Acknowledged { get; set; }
        }

        /// <summary>Plaintext payload that gets AES-encrypted before sending.</summary>
        private class FactPayload
        {
            public Guid Ref { get; set; }
            public List<QuestFact> Facts { get; set; }
        }

        private class FactRequest
        {
            public Guid Ref { get; set; }
            public string EncryptedData { get; set; }
            public string Hash { get; set; }
        }

        private class LoadoutSetRequest
        {
            public string Slot { get; set; }

            /// <summary>Sent as null (with Code null) to take the slot off.</summary>
            public long? ItemId { get; set; }

            /// <summary>A cosmetic code; left out when not set, so an item request stays as before.</summary>
            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public string Code { get; set; }
        }

        private class LoadoutPlayersRequest
        {
            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public List<int> UserIds { get; set; }

            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public List<int> FunticoIds { get; set; }
        }

        #endregion
    }
}
