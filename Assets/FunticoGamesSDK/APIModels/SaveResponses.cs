using System;
using System.Collections.Generic;

namespace FunticoGamesSDK.APIModels
{
    /// <summary>A save without its data.</summary>
    public class SaveInfo
    {
        public string Slot { get; set; }

        /// <summary>Pass it as expectedRevision to replace or delete this save. Revisions only grow, not always by 1.</summary>
        public long Revision { get; set; }

        /// <summary>The schemaVersion it was written with.</summary>
        public int SchemaVersion { get; set; }

        /// <summary>The size of the data in UTF-8 bytes.</summary>
        public int Size { get; set; }

        /// <summary>When it was saved, by the server's clock (UTC).</summary>
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>A save with its data.</summary>
    public class GameSave : SaveInfo
    {
        /// <summary>Exactly the text that was written, character for character.</summary>
        public string DataJson { get; set; }
    }

    /// <summary>What GetSave and GetSaveBackup read.</summary>
    public class SaveResponse
    {
        /// <summary>
        /// The server's clock when this was read (UTC). ServerTime minus <see cref="SaveInfo.UpdatedAt"/> is how long
        /// the player was away; the device's clock can be wrong or changed.
        /// </summary>
        public DateTime ServerTime { get; set; }

        /// <summary>The save. Null when the slot is empty (a first launch) or the backup is no longer kept.</summary>
        public GameSave Save { get; set; }
    }

    /// <summary>Another player's save, as GetPublicSave reads it. It cannot be written.</summary>
    public class PublicSave
    {
        /// <summary>The schemaVersion it was written with.</summary>
        public int SchemaVersion { get; set; }

        /// <summary>When it was saved, by the server's clock (UTC).</summary>
        public DateTime UpdatedAt { get; set; }

        /// <summary>Exactly the text that was written. That player's client wrote it: check it like any outside data.</summary>
        public string DataJson { get; set; }
    }

    /// <summary>What GetPublicSave and GetPublicSaveByFunticoId read.</summary>
    public class PublicSaveResponse
    {
        /// <summary>The server's clock when this was read (UTC).</summary>
        public DateTime ServerTime { get; set; }

        /// <summary>The save. Null when that player has saved nothing in this slot, or has never played this game.</summary>
        public PublicSave Save { get; set; }
    }

    /// <summary>The player's saves in this game, by slot name, without their data.</summary>
    public class SavesResponse
    {
        public DateTime ServerTime { get; set; }
        public List<SaveInfo> Saves { get; set; } = new List<SaveInfo>();
    }

    /// <summary>The older versions of a save that are still kept, newest first, without their data.</summary>
    public class SaveBackupsResponse
    {
        public DateTime ServerTime { get; set; }
        public List<SaveInfo> Backups { get; set; } = new List<SaveInfo>();
    }

    /// <summary>What PutSave wrote.</summary>
    public class SavePutResponse
    {
        public string Slot { get; set; }

        /// <summary>The expectedRevision of the next write.</summary>
        public long Revision { get; set; }

        /// <summary>When it was saved, by the server's clock (UTC).</summary>
        public DateTime UpdatedAt { get; set; }
    }

    public class SaveDeleteResponse
    {
        /// <summary>False when the slot was already empty.</summary>
        public bool Deleted { get; set; }
    }

    /// <summary>Why a Saves call failed. Branch on <see cref="Error"/>, never on <see cref="Message"/>.</summary>
    public class SaveErrorResponse
    {
        /// <summary>One of <see cref="SaveErrorCodes"/>.</summary>
        public string Error { get; set; }

        public string Message { get; set; }

        /// <summary>Conflict: the slot's revision now; 0 when the slot is empty. Otherwise null.</summary>
        public long? CurrentRevision { get; set; }

        /// <summary>RateLimited: how many seconds to wait. Otherwise null.</summary>
        public int? RetryAfterSeconds { get; set; }

        /// <summary>PutSave and DeleteSave: the id of the write. Pass it again to repeat that write safely. Null for reads.</summary>
        public Guid? WriteId { get; set; }
    }

    public static class SaveErrorCodes
    {
        /// <summary>
        /// The slot is not at expectedRevision: another device or tab saved since. Nothing was written. Read the slot
        /// again and decide which progress to keep.
        /// </summary>
        public const string Conflict = "Conflict";

        /// <summary>The save is larger than the game's limit.</summary>
        public const string SaveTooLarge = "SaveTooLarge";

        /// <summary>The player already has as many slots as the game allows.</summary>
        public const string TooManySaves = "TooManySaves";

        /// <summary>Too many writes in a minute. See <see cref="SaveErrorResponse.RetryAfterSeconds"/>.</summary>
        public const string RateLimited = "RateLimited";

        /// <summary>A slot name is 1-32 characters of a-z, 0-9, _ and -.</summary>
        public const string InvalidSlot = "InvalidSlot";

        /// <summary>The data is not valid JSON.</summary>
        public const string InvalidData = "InvalidData";

        /// <summary>An argument is not valid, or the writeId was already used for other data.</summary>
        public const string InvalidRequest = "InvalidRequest";

        /// <summary>This game accepts signed writes only: pass signed: true.</summary>
        public const string SignatureRequired = "SignatureRequired";

        /// <summary>The signed write was not signed with this game's key, or it is for another player or slot.</summary>
        public const string InvalidSignature = "InvalidSignature";

        /// <summary>Other writes of this player are in progress; try again with the same writeId.</summary>
        public const string Busy = "Busy";

        /// <summary>Saves are switched off for this game.</summary>
        public const string SavesDisabled = "SavesDisabled";

        /// <summary>GetPublicSave: this slot is not open to other players. Funtico opens slots for your game on request.</summary>
        public const string SlotNotPublic = "SlotNotPublic";

        /// <summary>No player is signed in. Saves are for signed-in players.</summary>
        public const string GuestNotAllowed = "GuestNotAllowed";

        /// <summary>(HTTP 401) Set by the SDK: the player's sign-in is not valid.</summary>
        public const string Unauthorized = "Unauthorized";

        /// <summary>
        /// Set by the SDK when no structured error was returned: no connection, timeout, an unexpected response, or
        /// the payload signer could not sign the write (nothing was sent). Whether a write happened is not known:
        /// repeat it with the same writeId.
        /// </summary>
        public const string RequestFailed = "RequestFailed";
    }
}
