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
    /// Loadout is what a player wears: one owned item per slot of the config (a paint, a banner).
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
        /// The player's slots: what is worn and which items of each slot the player owns. An item the player
        /// no longer owns is taken off. Fails with LoadoutDisabled, GuestNotAllowed.
        /// </summary>
        UniTask<LoadoutResponse> GetLoadout();

        /// <summary>
        /// Wears an owned item in a slot, or takes the slot off with <paramref name="itemId"/> null. Returns
        /// the whole loadout. Fails with SlotNotFound, ItemNotAllowed, ItemNotOwned, InventoryUnavailable,
        /// LoadoutDisabled, GuestNotAllowed.
        /// </summary>
        UniTask<LoadoutResponse> SetLoadout(string slot, long? itemId);

        /// <summary>
        /// What other players wear, by UserId (as the Hall of Fame and leaderboards show them), at most 100
        /// per call. Works before sign-in. Fails with TooManyPlayers, LoadoutDisabled.
        /// </summary>
        UniTask<LoadoutPlayersResponse> GetLoadouts(IList<int> userIds);

        /// <summary>Why the last Quests or Loadout call failed; null after a successful call.</summary>
        QuestErrorResponse GetLastQuestError();
    }
}
