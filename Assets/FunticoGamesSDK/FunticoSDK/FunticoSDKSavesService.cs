using System;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.SavesProviders;

namespace FunticoGamesSDK
{
	public partial class FunticoSDK : ISavesProvider
	{
		private ISavesProvider _savesProvider;

		private void SetupSavesProvider()
		{
			_savesProvider = new SavesProvider(_signer, _authDataProvider, _userDataService);
		}

		public UniTask<SaveResponse> GetSave(string slot) => _savesProvider.GetSave(slot);

		public UniTask<SavesResponse> ListSaves() => _savesProvider.ListSaves();

		public UniTask<SavePutResponse> PutSave(string slot, string dataJson, long expectedRevision = 0, int schemaVersion = 1,
			Guid? writeId = null, bool signed = false) =>
			_savesProvider.PutSave(slot, dataJson, expectedRevision, schemaVersion, writeId, signed);

		public UniTask<SaveDeleteResponse> DeleteSave(string slot, long expectedRevision, Guid? writeId = null, bool signed = false) =>
			_savesProvider.DeleteSave(slot, expectedRevision, writeId, signed);

		public UniTask<SaveBackupsResponse> ListSaveBackups(string slot) => _savesProvider.ListSaveBackups(slot);

		public UniTask<SaveResponse> GetSaveBackup(string slot, long revision) => _savesProvider.GetSaveBackup(slot, revision);

		public UniTask<PublicSaveResponse> GetPublicSave(int userId, string slot) => _savesProvider.GetPublicSave(userId, slot);

		public UniTask<PublicSaveResponse> GetPublicSaveByFunticoId(int funticoId, string slot) =>
			_savesProvider.GetPublicSaveByFunticoId(funticoId, slot);

		public SaveErrorResponse GetLastSaveError() => _savesProvider.GetLastSaveError();
	}
}
