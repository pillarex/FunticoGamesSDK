using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;

namespace FunticoGamesSDK.QuestsProviders
{
    /// <summary>
    /// Quests are missions your game describes as data in its quests config: daily orders drawn for each
    /// player, career goals, streaks, rank tracks. The server counts what the player does (room, tournament,
    /// practice, campaign, Community Goal and ghost results) and the facts your game reports itself
    /// (<see cref="ReportQuestFacts"/>, or <c>facts</c> on a campaign, Community Goal, ghost or practice
    /// result), completes quests and pays their rewards, at once or when the player claims a manual one.
    /// Quests need a signed-in player.
    /// <para>
    /// Loadout is what a player wears: per slot of the config (a paint, a banner), one owned platform item or
    /// one owned game-owned cosmetic (a code of the game's cosmetic catalog, granted only by the server).
    /// </para>
    /// Every method calls the server (nothing is cached), returns null on failure and leaves the reason in
    /// <see cref="GetLastQuestError"/>. No IErrorHandler popup is shown.
    /// </summary>
    public interface IQuestsProvider
    {
        /// <summary>
        /// The player's boards with every quest's progress, all metric values, and the completions the
        /// player has not been shown yet. Show them, then pass their ids to <see cref="AckQuests"/>.
        /// Fails with QuestsDisabled, GuestNotAllowed.
        /// </summary>
        UniTask<QuestsResponse> GetQuests();

        /// <summary>
        /// Claims the rewards of a completed manual quest. Claiming one that is already claimed returns it
        /// and pays nothing more. Fails with QuestNotFound, NotClaimable, Busy, QuestsDisabled, GuestNotAllowed.
        /// </summary>
        /// <param name="questId">The quest's id.</param>
        /// <param name="period">The quest's Period as GetQuests returned it; null for the current one.</param>
        UniTask<QuestClaimResponse> ClaimQuest(string questId, string period = null);

        /// <summary>
        /// Marks grants as shown (by <see cref="QuestGrantDto.Id"/>), so no device of the player shows them
        /// again. Returns how many were marked (0 for an empty list, without a call), or null on failure.
        /// </summary>
        UniTask<int?> AckQuests(IList<Guid> grantIds);

        /// <summary>
        /// Reports facts of your game that quests count (keys your quests config declares, starting with
        /// "game."), encrypted and signed like other results. Up to 32 facts per report. Facts over the
        /// config's limits are dropped, not refused. A report counts once per report id: after a failure,
        /// send it again with <paramref name="reportId"/> set to the error's ReportId.
        /// <para>
        /// Prefer <c>facts</c> on the campaign, Community Goal, ghost or practice result when the fact belongs
        /// to that run: it is signed together with the result.
        /// </para>
        /// Fails with InvalidFacts (nothing sent), InvalidSignature, QuestsDisabled, Busy, GuestNotAllowed,
        /// RequestFailed (also when the payload signer could not sign: nothing was sent).
        /// </summary>
        /// <param name="facts">1-32 facts.</param>
        /// <param name="reportId">The report's id; the SDK makes one when null.</param>
        UniTask<QuestFactsResponse> ReportQuestFacts(IList<QuestFact> facts, Guid? reportId = null);

        /// <summary>
        /// The player's slots: what is worn, which items and cosmetic codes of each slot the player owns, and
        /// every owned cosmetic with its source. Something the player no longer owns is taken off.
        /// Fails with LoadoutDisabled, GuestNotAllowed.
        /// </summary>
        UniTask<LoadoutResponse> GetLoadout();

        /// <summary>
        /// Wears an owned platform item in a slot, or takes the slot off with <paramref name="itemId"/> null.
        /// Returns the whole loadout. Fails with SlotNotFound, ItemNotAllowed, ItemNotOwned, InventoryUnavailable,
        /// Busy, LoadoutDisabled, GuestNotAllowed.
        /// </summary>
        UniTask<LoadoutResponse> SetLoadout(string slot, long? itemId);

        /// <summary>
        /// Wears an owned cosmetic (a code of the game's catalog) in its slot, or takes the slot off with
        /// <paramref name="code"/> null (or use <see cref="ClearLoadout"/>). Returns the whole loadout.
        /// Fails with SlotNotFound, ItemNotAllowed (a code of another slot, unknown or disabled), ItemNotOwned,
        /// InvalidRequest, Busy (more than 10 changes a minute), LoadoutDisabled, GuestNotAllowed.
        /// </summary>
        UniTask<LoadoutResponse> SetLoadout(string slot, string code);

        /// <summary>Takes the slot off, whatever is worn there. Returns the whole loadout. Fails like SetLoadout.</summary>
        UniTask<LoadoutResponse> ClearLoadout(string slot);

        /// <summary>
        /// The game's enabled cosmetics (code, slot, name, rarity), e.g. to hide a tile the server has disabled.
        /// Works before sign-in. Fails with LoadoutDisabled when the game has no cosmetics.
        /// </summary>
        UniTask<CosmeticCatalogResponse> GetCosmeticCatalog();

        /// <summary>
        /// What other players wear (items in Worn, cosmetic codes in WornCodes), by UserId (as the Hall of Fame
        /// and leaderboards show them), at most 100 per call. Works before sign-in. Fails with TooManyPlayers, LoadoutDisabled.
        /// </summary>
        UniTask<LoadoutPlayersResponse> GetLoadouts(IList<int> userIds);

        /// <summary>
        /// The same by Funtico account id, for room and tournament leaderboards (LeaderboardItemViewModel.FunticoId,
        /// TournamentPlayerViewModel.FunticoId). One entry per id, found by its FunticoId; ids of 0 are skipped.
        /// </summary>
        UniTask<LoadoutPlayersResponse> GetLoadoutsByFunticoIds(IList<int> funticoIds);

        /// <summary>Why the last Quests or Loadout call failed; null after a successful call.</summary>
        QuestErrorResponse GetLastQuestError();
    }
}
