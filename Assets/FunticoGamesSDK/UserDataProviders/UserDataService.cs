using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.APIModels.UserData;
using FunticoGamesSDK.Encryption;
using FunticoGamesSDK.NetworkUtils;
using FunticoGamesSDK.QuestsProviders;

namespace FunticoGamesSDK.UserDataProviders
{
	public class UserDataService : IUserDataService
	{
		#region Fields & Properties

		private readonly IPayloadSigner _signer;
		private UserData Data { get; set; }
		private BalanceResponse Balance { get; set; }
		private List<VoucherData> Vouchers { get; set; } = new List<VoucherData>();
		private List<VoucherStaticData> _vouchersStaticData;
		private string _practiceRunId;

		#endregion

		public UserDataService(IPayloadSigner signer)
		{
			_signer = signer;
		}

		#region Public Methods

		public List<VoucherData> GetCachedVouchers() => Vouchers;

		public async UniTask<List<VoucherData>> GetVouchers(bool useCache = true)
		{
			if (Vouchers == null || !useCache)
			{
				await UpdateVouchers();
			}

			return Vouchers;
		}


		public BalanceResponse GetCachedBalance() => Balance;

		public async UniTask<BalanceResponse> GetBalance(bool useCache = true)
		{
			if (Balance == null || !useCache)
			{
				await UpdateUserBalance();
			}

			return Balance;
		}

		public UserData GetCachedUserData() => Data;

		public async UniTask<UserData> GetUserData(bool useCache = true)
		{
			if (Data == null || !useCache)
			{
				await UpdateUserData();
			}

			return Data;
		}

		public bool CanAffordFromCache(EntryFeeType type, int amount)
		{
			var data = GetCachedBalance();
			switch (type)
			{
				case EntryFeeType.Tico:
					return data.Tico >= amount;
				case EntryFeeType.SemifinalsTickets:
					return data.SemiFinalTickets >= amount;
				case EntryFeeType.FinalTickets:
					return data.FinalTickets >= amount;
				case EntryFeeType.PrivateTickets:
					return data.PrivateTickets >= amount;
				case EntryFeeType.FanTickets:
					return data.FanTickets >= amount;
				case EntryFeeType.Free:
					return true;
				default:
					break;
			}

			return true; // to make API check
		}

		public async UniTask<bool> CanAfford(EntryFeeType type, int amount)
		{
			await GetUserData(false);
			return CanAffordFromCache(type, amount);
		}

		public UniTask<bool> CompletePractice(int score) => CompletePractice(score, null);

		public UniTask<bool> CompletePractice(int score, Dictionary<string, int> collected) => CompletePractice(score, collected, null);

		public async UniTask<bool> CompletePractice(int score, Dictionary<string, int> collected, List<string> gameEvents, IList<QuestFact> facts = null)
		{
			// The run id survives a failed submit, so retrying the same result cannot be counted twice;
			// a successful submit starts the next run with a fresh one.
			_practiceRunId ??= Guid.NewGuid().ToString();

			var userData = GetCachedUserData();
			var practiceRequest = new CompletePracticeRequest()
			{
				Score = score,
				RunId = _practiceRunId,
				Collected = collected != null && collected.Count > 0 ? collected : null,
				GameEvents = gameEvents != null && gameEvents.Count > 0 ? new List<string>(gameEvents) : null,
				Facts = QuestFactsCheck.ForResult(facts, "practice result")
			};

			var userId = userData.UserId.ToString(CultureInfo.InvariantCulture);
			var signed = await PayloadSigning.Sign(_signer, PayloadKind.Practice, userId, practiceRequest);
			if (signed == null)
				return false;

			var request = new CompletePracticeRequestEncoded()
			{
				Data = signed.Data,
				Hash = signed.Hash
			};

			var success = await HTTPClient.Post_Short(APIConstants.COMPLETE_PRACTICE, request);
			if (success)
				_practiceRunId = null;
			return success;
		}

		#endregion

		#region Private Methods

		private async UniTask UpdateVouchers()
		{
			if (_vouchersStaticData == null)
			{
				var (_, vouchersStaticData) =
					await HTTPClient.Get<VoucherStaticDataResponse>(APIConstants.VOUCHERS_STATIC_DATA);

				_vouchersStaticData = vouchersStaticData?.Data;
			}

			var (_, response) = await HTTPClient.Get<VoucherResponse>(APIConstants.VOUCHERS);
			ProcessVouchersResponse(response);
		}

		private void ProcessVouchersResponse(VoucherResponse voucherResponse)
		{
			Vouchers.Clear();
			foreach (var staticData in _vouchersStaticData)
			{
				Vouchers.Add(new VoucherData()
				{
					ItemImage = staticData.Image,
					ItemName = staticData.Name,
					ItemId = staticData.Id,
					Tier = (int)staticData.RoomTierEnum,
					PlaysRequiredToActivate = 10
				});
			}

			if (voucherResponse == null)
				return;

			foreach (var voucher in voucherResponse.Data)
			{
				var item = Vouchers.FirstOrDefault(data => data.Tier == voucher.Tier);
				if (item == null)
				{
					Vouchers.Add(voucher);
				}
				else
				{
					item.Count = voucher.Count;
					item.PlayCount = voucher.PlayCount;
					item.PlaysRequiredToActivate = voucher.PlaysRequiredToActivate;
				}
			}
		}

		private async UniTask UpdateUserBalance()
		{
			var (_, balance) = await HTTPClient.Get<BalanceResponse>(APIConstants.USER_BALANCE);
			balance.Tico /= 10000d;
			Balance = balance;
		}

		private async UniTask UpdateUserData()
		{
			var (_, response) = await HTTPClient.Get<UserData>(APIConstants.USER_ALL_DATA);
			response.Tico /= 10000d;
			Data = response;
		}

		#endregion
	}
}