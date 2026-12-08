using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace FunticoGamesSDK.APIModels
{
	public class RoomSaveScoreRequest
	{
		public long? Score { get; set; }
		public int UserId { get; set; }
		public string? Ip { get; set; }
		public long? GameManagedAward { get; set; }
		public List<string> GameEvents { get; set; }

		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public Dictionary<string, int> Collected { get; set; }

		/// <summary>The run's stats by the game's own keys (RecordStat_Client); a community goal fed by runs counts one of them.</summary>
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public Dictionary<string, long> Stats { get; set; }
	}

	public class RoomSaveScoreRequestEncrypted
	{
		public string EncryptedData { get; set; }
		public Guid TournamentId { get; set; }
		public string Hash { get; set; }
	}

	public class FinishedUser
	{
		public int? Score { get; set; }
		public int UserId { get; set; }
		public int FunticoUserId { get; set; }
		public string UserIp { get; set; }
		public string AdditionalData { get; set; }
		public long? GameManagedAward { get; set; }
		public List<string> GameEvents { get; set; } = null;
	}

	public class RoomEndRequestAllUsers
	{
		[JsonProperty("scores")]
		public List<UserScore> Scores;
	}

	public class UserScore
	{
		[JsonProperty("game_session_id_or_match_id")]
		public string GameSessionIdOrMatchId;

		[JsonProperty("score")]
		public int? Score;

		[JsonProperty("is_suspected_cheater")]
		public bool IsSuspectedCheater;

		[JsonProperty("user_ip_end_session")]
		public string UserIpEndSession;

		[JsonProperty("user_id")]
		public long UserId;
        
		[JsonProperty("game_managed_award")]
		public long? GameManagedAward { get; set; }
	}

	public class NumberWarsUserAdditionalData 
	{
		public float TicoCollectedPercent { get; set; }
	}
}
