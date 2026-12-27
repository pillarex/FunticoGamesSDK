using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;

namespace FunticoGamesSDK.CommunityGoalProviders
{
    /// <summary>
    /// Community goals: every player of the game pushes one shared counter toward a target (e.g. a
    /// world boss that everyone hits). A chain, named by its key, opens its goals one after another.
    /// The read methods work without a signed-in player; starting and completing attempts need one.
    /// Every method calls the server (nothing is cached), returns null on failure and leaves the
    /// reason in <see cref="GetLastCommunityGoalError"/>. No IErrorHandler popup is shown.
    /// </summary>
    public interface ICommunityGoalProvider
    {
        /// <summary>Lists the game's community goals: the keys to ask for and what is open now. Returns null on failure.</summary>
        UniTask<CommunityGoalListResponse> GetCommunityGoals();

        /// <summary>
        /// Fetches the chain's open goal (or its latest one while the next is not open yet) and, for a
        /// signed-in player, the player's own state. Returns null on failure.
        /// </summary>
        /// <param name="chainKey">The chain key, e.g. "world-boss".</param>
        UniTask<CommunityGoalResponse> GetCommunityGoal(string chainKey);

        /// <summary>
        /// Fetches any goal of the game by id, open or past, with the player's own state.
        /// Returns null on failure.
        /// </summary>
        UniTask<CommunityGoalResponse> GetCommunityGoalById(Guid goalId);

        /// <summary>
        /// Fetches the goal's shared state only. Poll it while the goal is on screen, waiting
        /// <c>PollAfterSeconds</c> between calls. Returns null on failure.
        /// </summary>
        UniTask<CommunityGoalLiveResponse> GetCommunityGoalLive(Guid goalId);

        /// <summary>
        /// Starts an attempt on an open goal, spending one of today's attempts. If the player already
        /// has a live attempt in the chain, that attempt is returned again with <c>Resumed</c> true and
        /// nothing is spent (use it to resume after a reload). Returns null on failure:
        /// <c>GoalClosed</c> (see <see cref="CommunityGoalErrorResponse.NextGoalId"/>) and
        /// <c>NoAttemptsLeft</c> (see <see cref="CommunityGoalErrorResponse.ResetsAt"/>) are normal outcomes.
        /// <para>
        /// With <paramref name="paid"/> the attempt is one of the chain's paid ones
        /// (<see cref="CommunityGoalChainDto.PaidAttempts"/>): the price is charged once per attempt (calling again never
        /// charges twice) and the attempt is returned only when it is paid (<c>Entry.Status</c> "Charged"). It is paid
        /// back only if it never reached the player; once returned there is no refund, also when it expires unfinished.
        /// Paid failures: <c>NoPaidAttemptsLeft</c>, <c>InsufficientFunds</c>, <c>KycRequired</c>, <c>EntryUnavailable</c>
        /// (nothing charged), <c>PaymentPending</c> (call again later) and <c>ReloginRequired</c>.
        /// </para>
        /// </summary>
        /// <param name="goalId">The goal to strike.</param>
        /// <param name="startData">
        /// Optional: the game's own data for the attempt (e.g. the build it starts with), up to 8 KB in UTF-8. Stored
        /// as is and returned in <c>Attempt.StartData</c>, also on every resume (another device can continue the
        /// attempt with it). Ignored when the live attempt is returned again: the first one sent stays.
        /// </param>
        /// <param name="paid">
        /// True to buy a paid attempt instead of spending a free one. Ignored when the live attempt is returned again
        /// (check <c>Attempt.Paid</c>).
        /// </param>
        UniTask<StartGoalAttemptResponse> StartGoalAttempt(Guid goalId, string startData = null, bool paid = false);

        /// <summary>
        /// Completes an attempt with its contribution, encrypted and signed with the game's private key.
        /// An attempt is completed once; completing it again returns the first result with
        /// <c>Replayed</c> true, so retrying after a network error is safe. An attempt started before
        /// the goal closed still counts. Returns null on failure.
        /// </summary>
        /// <param name="attempt">The attempt from StartGoalAttempt (its AttemptId and GoalId are sent).</param>
        /// <param name="contribution">What the attempt achieved toward the goal (damage, coins...): 0 or more.</param>
        /// <param name="clientDurationSeconds">Optional: the game's own measure of the attempt; informative only.</param>
        /// <param name="metrics">Optional: numbers for analytics (up to 16 keys are kept).</param>
        /// <param name="fightHash">Optional: the game's hash of the attempt for a later check (up to 128 characters are kept).</param>
        /// <param name="strikeData">
        /// Optional: the game's own data of the strike (e.g. the build and what a replay needs), up to 16 KB in UTF-8,
        /// sent signed with the result. The one of each player's best strike is kept and can be read back with
        /// GetCommunityGoalStrike. Too long: <c>DataTooLarge</c>, nothing counted, the attempt stays open.
        /// </param>
        /// <param name="facts">
        /// Optional: quest facts of this attempt (see ReportQuestFacts), signed with the result. Invalid facts are
        /// left out with a logged error; the result itself is still sent.
        /// </param>
        /// <param name="replay">
        /// Optional: the replay for the check of a chain with <c>RewardsAfterCheck</c>, up to 3 MB. Too long:
        /// <c>DataTooLarge</c>, nothing counted, the attempt stays open.
        /// </param>
        UniTask<CompleteGoalAttemptResponse> CompleteGoalAttempt(GoalAttemptDto attempt, long contribution,
            double? clientDurationSeconds = null, IDictionary<string, double> metrics = null, string fightHash = null,
            string strikeData = null, IList<QuestFact> facts = null, GoalAttemptReplay replay = null);

        /// <summary>
        /// Fetches a player's best strike on a goal by the <c>BestStrikeId</c> of their leaderboard row, with the
        /// strikeData sent with it (e.g. to copy the build or replay the strike). Works before sign-in. Returns null
        /// on failure; <c>StrikeNotFound</c> means it is no longer that player's best (reload the leaderboard).
        /// </summary>
        UniTask<CommunityGoalStrikeDto> GetCommunityGoalStrike(Guid goalId, Guid strikeId);

        /// <summary>
        /// Fetches the goal's contributors ranked by score, plus the player's own row and the rows
        /// around it. Returns null on failure.
        /// </summary>
        /// <param name="goalId">The goal.</param>
        /// <param name="page">1-based page number.</param>
        /// <param name="limit">Entries per page, 1-100.</param>
        UniTask<CommunityGoalLeaderboardResponse> GetCommunityGoalLeaderboard(Guid goalId, int page = 1, int limit = 20);

        /// <summary>
        /// Fetches the chain's past goals (closed or settled), newest first, with the signed-in
        /// player's part in each: score, best strike, share of the goal, final place, bracket and
        /// reward status. For one goal's full state and the rewards it paid, use GetCommunityGoalById.
        /// Returns null on failure.
        /// </summary>
        /// <param name="chainKey">The chain key, e.g. "world-boss".</param>
        /// <param name="page">1-based page number.</param>
        /// <param name="limit">Entries per page, 1-20.</param>
        UniTask<CommunityGoalHistoryResponse> GetCommunityGoalHistory(string chainKey, int page = 1, int limit = 10);

        /// <summary>
        /// Polls the goal's live state at the interval the server asks for and calls
        /// <paramref name="onChange"/> whenever the value, status or contributor count changes (and once
        /// at the start). Polling pauses while the application has no focus and stops by itself once the
        /// goal is settled. Stop the returned watch when the goal leaves the screen.
        /// </summary>
        /// <param name="goalId">The goal to follow.</param>
        /// <param name="onChange">Called on the main thread with the new live state.</param>
        /// <param name="onError">Optional: called when a poll fails; polling goes on.</param>
        /// <param name="minIntervalSeconds">Never poll more often than this, whatever the server asks.</param>
        /// <param name="pollInBackground">Keep polling while the application has no focus.</param>
        CommunityGoalWatch WatchCommunityGoal(Guid goalId, Action<CommunityGoalLiveResponse> onChange,
            Action<CommunityGoalErrorResponse> onError = null, int minIntervalSeconds = 2, bool pollInBackground = false);

        /// <summary>
        /// Returns why the last Community Goal call failed, or null if it succeeded (or nothing has
        /// been called yet). Compare <c>Error</c> with <see cref="CommunityGoalErrorCodes"/>.
        /// </summary>
        CommunityGoalErrorResponse GetLastCommunityGoalError();
    }
}
