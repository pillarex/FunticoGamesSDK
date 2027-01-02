using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.AuthDataProviders;
using FunticoGamesSDK.Encryption;
using FunticoGamesSDK.NetworkUtils;
using FunticoGamesSDK.UserDataProviders;
using Newtonsoft.Json;
using UnityEngine.Networking;
using Logger = FunticoGamesSDK.Logging.Logger;

namespace FunticoGamesSDK.SavesProviders
{
    public class SavesProvider : ISavesProvider
    {
        private const int MaxSlotLength = 32;

        private readonly IPayloadSigner _signer;
        private readonly IAuthDataProvider _authDataProvider;
        private readonly IUserDataService _userDataService;
        private SaveErrorResponse _lastError;

        public SavesProvider(IPayloadSigner signer, IAuthDataProvider authDataProvider, IUserDataService userDataService)
        {
            _signer = signer;
            _authDataProvider = authDataProvider;
            _userDataService = userDataService;
        }

        #region Public

        public async UniTask<SaveResponse> GetSave(string slot)
        {
            const string action = "read the save";
            if (!Ready(slot, action, null))
                return null;

            return await Get<SaveResponse>(Url(slot), action);
        }

        public async UniTask<SavesResponse> ListSaves()
        {
            const string action = "list the saves";
            if (!SignedIn(action, null))
                return null;

            var response = await Get<SavesResponse>(APIConstants.Saves, action);
            if (response == null)
                return null;

            response.Saves ??= new List<SaveInfo>();
            response.Saves.RemoveAll(save => save == null);
            return response;
        }

        public async UniTask<SavePutResponse> PutSave(string slot, string dataJson, long expectedRevision = 0, int schemaVersion = 1,
            Guid? writeId = null, bool signed = false)
        {
            const string action = "write the save";
            var id = NewIfEmpty(writeId);
            if (!Ready(slot, action, id))
                return null;
            if (string.IsNullOrEmpty(dataJson))
                return Fail<SavePutResponse>(SaveErrorCodes.InvalidData, "dataJson is empty.", action, id);
            if (expectedRevision < 0)
                return Fail<SavePutResponse>(SaveErrorCodes.InvalidRequest, "expectedRevision must be a Revision from GetSave or PutSave.", action, id);
            if (schemaVersion < 1)
                return Fail<SavePutResponse>(SaveErrorCodes.InvalidRequest, "schemaVersion must be 1 or more.", action, id);

            if (signed)
            {
                return await SendSigned<SavePutResponse>(new SignedWrite
                {
                    WriteId = id, Action = "put", Slot = slot, ExpectedRevision = expectedRevision, SchemaVersion = schemaVersion, DataJson = dataJson
                }, action);
            }

            var body = new PutRequest { WriteId = id, ExpectedRevision = expectedRevision, SchemaVersion = schemaVersion, DataJson = dataJson };
            SaveErrorResponse error = null;
            (bool success, SavePutResponse response) = await HTTPClient.Put<SavePutResponse>(Url(slot), body, www => error = ReadError(www));
            return Complete(success, response, error, action, id);
        }

        public async UniTask<SaveDeleteResponse> DeleteSave(string slot, long expectedRevision, Guid? writeId = null, bool signed = false)
        {
            const string action = "delete the save";
            var id = NewIfEmpty(writeId);
            if (!Ready(slot, action, id))
                return null;
            if (expectedRevision < 1)
                return Fail<SaveDeleteResponse>(SaveErrorCodes.InvalidRequest, "expectedRevision must be a Revision from GetSave or PutSave.", action, id);

            if (signed)
            {
                return await SendSigned<SaveDeleteResponse>(new SignedWrite
                {
                    WriteId = id, Action = "delete", Slot = slot, ExpectedRevision = expectedRevision
                }, action);
            }

            SaveErrorResponse error = null;
            (bool success, SaveDeleteResponse response) = await HTTPClient.Delete<SaveDeleteResponse>(
                APIConstants.WithQuery(Url(slot), $"expectedRevision={expectedRevision}"), www => error = ReadError(www));
            return Complete(success, response, error, action, id);
        }

        public async UniTask<SaveBackupsResponse> ListSaveBackups(string slot)
        {
            const string action = "list the backups";
            if (!Ready(slot, action, null))
                return null;

            var response = await Get<SaveBackupsResponse>(Url(slot) + "/backups", action);
            if (response == null)
                return null;

            response.Backups ??= new List<SaveInfo>();
            response.Backups.RemoveAll(save => save == null);
            return response;
        }

        public async UniTask<SaveResponse> GetSaveBackup(string slot, long revision)
        {
            const string action = "read the backup";
            if (!Ready(slot, action, null))
                return null;
            if (revision < 1)
                return Fail<SaveResponse>(SaveErrorCodes.InvalidRequest, "revision must be a Revision from ListSaveBackups.", action, null);

            return await Get<SaveResponse>($"{Url(slot)}/backups/{revision}", action);
        }

        public UniTask<PublicSaveResponse> GetPublicSave(int userId, string slot) => ReadPublic("userId", userId, slot);

        public UniTask<PublicSaveResponse> GetPublicSaveByFunticoId(int funticoId, string slot) => ReadPublic("funticoId", funticoId, slot);

        public SaveErrorResponse GetLastSaveError() => _lastError;

        #endregion

        #region Private

        private static string Url(string slot) => APIConstants.GetUrlAPIWithId(APIConstants.Saves, slot);

        private static Guid NewIfEmpty(Guid? writeId) => writeId is { } given && given != Guid.Empty ? given : Guid.NewGuid();

        /// <summary>Needs no signed-in player, unlike every other save call.</summary>
        private async UniTask<PublicSaveResponse> ReadPublic(string idName, int id, string slot)
        {
            const string action = "read another player's save";
            if (!ValidSlot(slot, action, null))
                return null;
            if (id < 1)
                return Fail<PublicSaveResponse>(SaveErrorCodes.InvalidRequest, $"{idName} must be 1 or more.", action, null);

            return await Get<PublicSaveResponse>(APIConstants.WithQuery(Url(slot) + "/public", $"{idName}={id}"), action);
        }

        private bool Ready(string slot, string action, Guid? writeId) => SignedIn(action, writeId) && ValidSlot(slot, action, writeId);

        private bool ValidSlot(string slot, string action, Guid? writeId)
        {
            if (IsSlot(slot))
                return true;

            Fail<object>(SaveErrorCodes.InvalidSlot, "A slot name is 1-32 characters of a-z, 0-9, _ and -.", action, writeId);
            return false;
        }

        private static bool IsSlot(string slot)
        {
            if (string.IsNullOrEmpty(slot) || slot.Length > MaxSlotLength)
                return false;
            foreach (var c in slot)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_' || c == '-'))
                    return false;
            return true;
        }

        /// <summary>Saves need a signed-in player; a guest is refused before any call.</summary>
        private bool SignedIn(string action, Guid? writeId)
        {
            if (!string.IsNullOrEmpty(_authDataProvider?.GetUserToken()))
                return true;

            Fail<object>(SaveErrorCodes.GuestNotAllowed, "Saves need a signed-in player.", action, writeId);
            return false;
        }

        /// <summary>Signs a write for the signed-in player and sends it.</summary>
        private async UniTask<T> SendSigned<T>(SignedWrite write, string action) where T : class
        {
            // Only a key-based signer needs the key; a game's own signer holds it elsewhere.
            if (_signer is LocalPayloadSigner local && !local.HasKey)
                return Fail<T>(SaveErrorCodes.RequestFailed, "The game's private key is not set; pass it to Initialize.", action, write.WriteId);

            var user = _userDataService.GetCachedUserData() ?? await _userDataService.GetUserData(false);
            if (user == null)
                return Fail<T>(SaveErrorCodes.RequestFailed, "The player's data could not be read, so the save was not sent.", action, write.WriteId);

            write.UserId = user.UserId;
            var signed = await PayloadSigning.Sign(_signer, PayloadKind.Save, write.WriteId.ToString("D"), write);
            if (signed == null)
                return Fail<T>(SaveErrorCodes.RequestFailed, "The save could not be signed, so it was not sent.", action, write.WriteId);

            var body = new SignedRequest { WriteId = write.WriteId, EncryptedData = signed.Data, Hash = signed.Hash };
            SaveErrorResponse error = null;
            (bool success, T response) = await HTTPClient.Post<T>(Url(write.Slot) + "/signed", body, www => error = ReadError(www));
            return Complete(success, response, error, action, write.WriteId);
        }

        private async UniTask<T> Get<T>(string url, string action) where T : class
        {
            SaveErrorResponse error = null;
            (bool success, T response) = await HTTPClient.Get<T>(url, www => error = ReadError(www));
            return Complete(success, response, error, action, null);
        }

        /// <summary>Records the outcome: the response on success, null and the last error otherwise.</summary>
        private T Complete<T>(bool success, T response, SaveErrorResponse error, string action, Guid? writeId) where T : class
        {
            if (success && response != null)
            {
                _lastError = null;
                return response;
            }

            // No error captured means the request went through but the body could not be read.
            _lastError = error ?? new SaveErrorResponse { Error = SaveErrorCodes.RequestFailed, Message = "The response could not be read." };
            _lastError.WriteId = writeId;
            Log(action);
            return null;
        }

        private T Fail<T>(string code, string message, string action, Guid? writeId) where T : class
        {
            _lastError = new SaveErrorResponse { Error = code, Message = message, WriteId = writeId };
            Log(action);
            return null;
        }

        private void Log(string action)
        {
            var text = $"Failed to {action}: {_lastError.Error} {_lastError.Message}";
            // A guest, and a save made on another device, are normal outcomes, not faults.
            if (_lastError.Error == SaveErrorCodes.GuestNotAllowed || _lastError.Error == SaveErrorCodes.Conflict)
                Logger.Log(text);
            else
                Logger.LogError(text);
        }

        /// <summary>
        /// Turns a failed request into a <see cref="SaveErrorResponse"/>: the structured body when the server sent one,
        /// an SDK-side code otherwise.
        /// </summary>
        private static SaveErrorResponse ReadError(UnityWebRequest www)
        {
            if (www.responseCode == 401)
                return new SaveErrorResponse { Error = SaveErrorCodes.Unauthorized, Message = "The player is not authenticated." };

            var body = www.downloadHandler?.text;
            if (www.responseCode >= 400 && !string.IsNullOrEmpty(body))
            {
                try
                {
                    var error = JsonConvert.DeserializeObject<SaveErrorResponse>(body);
                    if (error != null && !string.IsNullOrEmpty(error.Error))
                        return error;
                }
                catch (Exception)
                {
                    // Not a structured save error body: fall through.
                }
            }

            if (www.responseCode == 413)
                return new SaveErrorResponse { Error = SaveErrorCodes.SaveTooLarge, Message = "The save is too large." };

            var reason = www.responseCode > 0 ? $"HTTP {www.responseCode}" : www.error;
            return new SaveErrorResponse { Error = SaveErrorCodes.RequestFailed, Message = $"The request failed: {reason}" };
        }

        private class PutRequest
        {
            public Guid WriteId { get; set; }
            public long ExpectedRevision { get; set; }
            public int SchemaVersion { get; set; }
            public string DataJson { get; set; }
        }

        private class SignedRequest
        {
            public Guid WriteId { get; set; }
            public string EncryptedData { get; set; }
            public string Hash { get; set; }
        }

        /// <summary>Plaintext payload that gets AES-encrypted before sending.</summary>
        private class SignedWrite
        {
            public Guid WriteId { get; set; }
            public int UserId { get; set; }
            public string Action { get; set; }
            public string Slot { get; set; }
            public long ExpectedRevision { get; set; }

            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public int? SchemaVersion { get; set; }

            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public string DataJson { get; set; }
        }

        #endregion
    }
}
