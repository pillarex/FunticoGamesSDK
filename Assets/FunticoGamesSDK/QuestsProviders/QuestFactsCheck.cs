using System.Collections.Generic;
using FunticoGamesSDK.APIModels;
using Newtonsoft.Json.Linq;
using Logger = FunticoGamesSDK.Logging.Logger;

namespace FunticoGamesSDK.QuestsProviders
{
    /// <summary>Checks quest facts before they are signed: the same rules on every result that carries them.</summary>
    internal static class QuestFactsCheck
    {
        public const int MaxFacts = 32;
        public const int MaxKeyLength = 64;

        /// <summary>
        /// The facts to send, copied and cleaned: dims of unsupported types are left out. Null when there
        /// are none. <paramref name="error"/> is set, and null returned, when a fact is invalid.
        /// </summary>
        public static List<QuestFact> Clean(IList<QuestFact> facts, out string error)
        {
            error = null;
            if (facts == null || facts.Count == 0)
                return null;

            if (facts.Count > MaxFacts)
            {
                error = $"At most {MaxFacts} facts per report, got {facts.Count}.";
                return null;
            }

            var clean = new List<QuestFact>(facts.Count);
            for (var i = 0; i < facts.Count; i++)
            {
                var fact = facts[i];
                if (fact == null || string.IsNullOrEmpty(fact.Key) || fact.Key.Length > MaxKeyLength)
                {
                    error = $"Fact {i}: Key must be a string of 1-{MaxKeyLength} characters.";
                    return null;
                }

                if (fact.Value < 0)
                {
                    error = $"Fact {i}: Value must be 0 or more, got {fact.Value}.";
                    return null;
                }

                clean.Add(new QuestFact(fact.Key, fact.Value, CleanDims(fact.Dims)));
            }

            return clean;
        }

        /// <summary>
        /// For the facts of a run's result: invalid facts are left out with a logged error, so a quest
        /// mistake never costs the player the result itself.
        /// </summary>
        public static List<QuestFact> ForResult(IList<QuestFact> facts, string result)
        {
            var clean = Clean(facts, out var error);
            if (error != null)
                Logger.LogError($"The quest facts of the {result} were left out: {error}");
            return clean;
        }

        private static Dictionary<string, object> CleanDims(Dictionary<string, object> dims)
        {
            if (dims == null || dims.Count == 0)
                return null;

            var clean = new Dictionary<string, object>(dims.Count);
            foreach (var pair in dims)
            {
                var value = pair.Value is JValue json ? json.Value : pair.Value;
                if (pair.Key != null && IsSupported(value))
                    clean[pair.Key] = value;
            }

            return clean.Count > 0 ? clean : null;
        }

        private static bool IsSupported(object value)
        {
            switch (value)
            {
                case string _:
                case bool _:
                case sbyte _:
                case byte _:
                case short _:
                case ushort _:
                case int _:
                case uint _:
                case long _:
                case ulong _:
                case decimal _:
                    return true;
                case float f:
                    return !float.IsNaN(f) && !float.IsInfinity(f);
                case double d:
                    return !double.IsNaN(d) && !double.IsInfinity(d);
                default:
                    return false;
            }
        }
    }
}
