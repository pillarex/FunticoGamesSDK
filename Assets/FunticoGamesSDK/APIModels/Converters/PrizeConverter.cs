using System;
using System.Collections.Generic;
using FunticoGamesSDK.APIModels.PrizesResponses;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FunticoGamesSDK.APIModels.Converters
{
	public class PrizeConverter : JsonConverter
	{
		private static readonly Dictionary<PrizeType, Type> PrizeTypeMapping = new()
		{
			{ PrizeType.External, typeof(ManualPrize) },
			{ PrizeType.Placeholder, typeof(ManualPrize) },
			{ PrizeType.Item, typeof(ItemAutomatedPrize) },
			{ PrizeType.DepositStakePoolShare, typeof(DepositStakeAutomatedPrize) },
			{ PrizeType.DepositStakePerPlayer, typeof(DepositStakeAutomatedPrize) },
			{ PrizeType.GppPoolShare, typeof(GppAutomatedPrize) },
			{ PrizeType.GppPerPlayer, typeof(GppAutomatedPrize) },
			{ PrizeType.Reward, typeof(RewardAutomatedPrize) },
			{ PrizeType.GameManagedReward, typeof(GameManagedPrize) },
		};

		public override bool CanConvert(Type objectType)
		{
			return objectType == typeof(Prize) || objectType.IsSubclassOf(typeof(Prize));
		}

		public override object ReadJson(JsonReader reader, Type objectType, object existingValue,
			JsonSerializer serializer)
		{
			var jsonObject = JObject.Load(reader);
			var typeToken = jsonObject.GetValue("type", StringComparison.OrdinalIgnoreCase);

			// A kind of prize newer than this SDK is shown as a placeholder: throwing here would lose every room or
			// tournament of the same response.
			if (!Enum.TryParse(typeToken?.ToString(), out PrizeType type) || !PrizeTypeMapping.TryGetValue(type, out Type prizeType))
			{
				Logging.Logger.LogWarning($"Unknown prize type: {typeToken}. Update the SDK to show it.");
				return new ManualPrize
				{
					Type = PrizeType.Placeholder,
					Name = Text(jsonObject, "name"),
					Description = Text(jsonObject, "description"),
					ImageUrl = Text(jsonObject, "image_url")
				};
			}

			var prize = (Prize)Activator.CreateInstance(prizeType);

			serializer.Populate(jsonObject.CreateReader(), prize);

			return prize;
		}

		private static string Text(JObject prize, string field) =>
			prize.GetValue(field, StringComparison.OrdinalIgnoreCase) is { Type: JTokenType.String } value ? (string)value : null;

		public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
		{
			if (value is not Prize prize)
			{
				throw new JsonSerializationException("Expected Prize object.");
			}

			var jsonObject = new JObject
			{
				["type"] = JToken.FromObject(prize.Type, serializer)
			};

			foreach (var prop in value.GetType().GetProperties())
			{
				if (prop.Name == nameof(Prize.Type)) continue; // Пропускаємо дублювання Type

				var propValue = prop.GetValue(value);
				if (propValue != null)
				{
					jsonObject[prop.Name] = JToken.FromObject(propValue, serializer);
				}
			}

			jsonObject.WriteTo(writer);
		}
	}
}