using System;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;

namespace FunticoGamesSDK.SavesProviders
{
    /// <summary>
    /// The player's progress, stored by Funtico for this game and readable on any device. A save is the game's own
    /// JSON text in a named slot. Saves need a signed-in player.
    /// </summary>
    /// <remarks>
    /// Without signed writes the player can edit a save, so nothing valuable may depend on it.
    /// </remarks>
    public interface ISavesProvider
    {
        /// <summary>
        /// Reads a save. Null means the call failed (<see cref="GetLastSaveError"/> says why); an empty slot is a
        /// response whose <see cref="SaveResponse.Save"/> is null. Never start a new game on a null response.
        /// </summary>
        /// <param name="slot">1-32 characters of a-z, 0-9, _ and -.</param>
        UniTask<SaveResponse> GetSave(string slot);

        /// <summary>The player's saves in this game without their data. Null on failure.</summary>
        UniTask<SavesResponse> ListSaves();

        /// <summary>
        /// Writes a save. The write names the revision it replaces, so two devices never overwrite each other
        /// silently. Returns the new revision, or null on failure; <see cref="GetLastSaveError"/> then says why.
        /// Send one write of a slot at a time: two with the same expectedRevision conflict with each other.
        /// </summary>
        /// <param name="slot">1-32 characters of a-z, 0-9, _ and -.</param>
        /// <param name="dataJson">Your JSON text, for example from JsonUtility.ToJson. GetSave returns exactly this text.</param>
        /// <param name="expectedRevision">The Revision from your last GetSave or PutSave of this slot. 0 only when the slot is empty.</param>
        /// <param name="schemaVersion">Your number for the format of the data, 1 or more.</param>
        /// <param name="writeId">
        /// The id of this one write. Null: the SDK makes one. After RequestFailed or Busy, repeat the call with the same
        /// data and <see cref="SaveErrorResponse.WriteId"/>: if the first try did go through, you get its revision.
        /// </param>
        /// <param name="signed">Sign the write with the game's signer. Required in games that accept signed writes only.</param>
        UniTask<SavePutResponse> PutSave(string slot, string dataJson, long expectedRevision = 0, int schemaVersion = 1,
            Guid? writeId = null, bool signed = false);

        /// <summary>
        /// Deletes a save together with its backups. A save that is not at <paramref name="expectedRevision"/> is kept
        /// and the call fails with Conflict. Null on failure.
        /// </summary>
        UniTask<SaveDeleteResponse> DeleteSave(string slot, long expectedRevision, Guid? writeId = null, bool signed = false);

        /// <summary>
        /// Older versions of a save that are still kept, newest first, without their data. A version is kept about once
        /// an hour of saving, and whenever the schemaVersion changes. Null on failure.
        /// </summary>
        UniTask<SaveBackupsResponse> ListSaveBackups(string slot);

        /// <summary>
        /// Reads one older version; <see cref="SaveResponse.Save"/> is null when it is no longer kept. To restore it,
        /// write its DataJson with PutSave over the current revision. Null on failure.
        /// </summary>
        UniTask<SaveResponse> GetSaveBackup(string slot, long revision);

        /// <summary>
        /// Reads another player's save in a slot that is open to everyone (Funtico opens slots for your game on request;
        /// none are open at first). Null means the slot is not open (SlotNotPublic) or the call failed; a player who has
        /// saved nothing is a response whose <see cref="PublicSaveResponse.Save"/> is null. Works before sign-in.
        /// </summary>
        /// <param name="userId">The player's UserId, as the Hall of Fame and the ghost and Community Goal leaderboards show it.</param>
        /// <param name="slot">1-32 characters of a-z, 0-9, _ and -.</param>
        UniTask<PublicSaveResponse> GetPublicSave(int userId, string slot);

        /// <summary>
        /// The same by Funtico account id, for room and tournament leaderboards (LeaderboardItemViewModel.FunticoId,
        /// TournamentPlayerViewModel.FunticoId). Do not mix the two: they are different numbers.
        /// </summary>
        UniTask<PublicSaveResponse> GetPublicSaveByFunticoId(int funticoId, string slot);

        /// <summary>
        /// Why the last Saves call failed, or null if it succeeded (or none has been made yet). Read it right after the
        /// call. Compare <c>Error</c> with <see cref="SaveErrorCodes"/>.
        /// </summary>
        SaveErrorResponse GetLastSaveError();
    }
}
