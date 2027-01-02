# Funtico SDK - Usage Guide

Complete reference guide for all public methods in Funtico SDK.

## Table of Contents

1. [Initialization](#initialization)
2. [Authentication Methods](#authentication-methods)
3. [User Data Methods](#user-data-methods)
4. [Rooms & Tournament Methods](#rooms--tournament-methods)
5. [Special Tournaments Methods](#special-tournaments-methods)
6. [Client Session Methods](#client-session-methods)
7. [Server Session Methods](#server-session-methods)
8. [Hall of Fame Methods](#hall-of-fame-methods)
9. [Campaign Methods](#campaign-methods)
10. [Inventory Methods](#inventory-methods)
11. [Ghost Matchmaking Methods](#ghost-matchmaking-methods)
12. [Community Goal Methods](#community-goal-methods)
13. [Quests and Loadout Methods](#quests-and-loadout-methods)
14. [Saves Methods](#saves-methods)
15. [Usage Examples](#usage-examples)

---

## Initialization

### `Initialize`

Initializes the SDK with required configuration. Must be called before using any other SDK methods.

**Signature:**
```csharp
public async UniTask Initialize(
    Environment env, 
    string privateGameKey, 
    string publicGameKey, 
    string userToken, 
    IErrorHandler errorHandler)
```

**Parameters:**
- `env` - Environment to use (`Environment.STAGING` for development, `Environment.PROD` for production)
- `privateGameKey` - Your game's Private game key: Developer Portal → your game → Keys & access
- `publicGameKey` - Your game's Public game key: Developer Portal → your game → Keys & access
- `userToken` - The player token (the user authentication token from the Funtico platform). In a WebGL build, Funtico opens your page with `?token=<player token>` added to the address; read it from the URL (see "How Funtico opens your game" in the Developer Portal, SDKs & docs). In the Unity Editor or a local build nothing adds it: open your game's **Connect** page in the Developer Portal, press **Copy a player token** (the same button is in the ⋯ menu of the game card on **Games**), and pass that value. The Developer Portal's snippet calls this same value the player token.
- `errorHandler` - Implementation of `IErrorHandler` interface for handling SDK errors

**Returns:** `UniTask` - Completes when initialization is finished

**Description:**
Initializes all SDK services including authentication, user data management, session management, and rooms provider. Automatically authenticates the user and pre-loads user balance and profile data (on client builds).

**Usage:**
```csharp
await FunticoSDK.Instance.Initialize(
    FunticoSDK.Environment.STAGING,
    "your-private-key",
    "your-public-key",
    "user-platform-token",
    new MyErrorHandler()
);
```

**Important Notes:**
- Must be called before any other SDK method
- Should only be called once during application lifetime
- On client builds, automatically pre-loads user data and balance
- On server builds (SERVER or UNITY_SERVER defines), skips automatic authentication
- Since 1.1.0 there is a second overload that takes a signer (below). A call that passes a literal `null` as the private key, `Initialize(env, null, ...)`, now matches both and does not compile; write `(string) null`.

### `Initialize` with a signer (since 1.1.0)

Keeps the private game key out of the client build. The SDK then encrypts and signs nothing itself: it hands every result, and the saved session, to the signer you pass.

**Signature:**
```csharp
public UniTask Initialize(
    Environment env,
    IPayloadSigner signer,
    string publicGameKey,
    string userToken,
    IErrorHandler errorHandler)
```

`IPayloadSigner`, `PayloadKind`, `SignedPayload` and `LocalPayloadSigner` are in `FunticoGamesSDK.Encryption`.

```csharp
public interface IPayloadSigner
{
    UniTask<SignedPayload> Sign(PayloadKind kind, string saltId, string payloadJson);
    UniTask<string> EncryptSession(string userId, string sessionJson);
    UniTask<string> DecryptSession(string userId, string encryptedData);
}
```

| SDK call | Signer method | `kind` | `saltId` / `userId` |
|---|---|---|---|
| `CompletePractice` | `Sign` | `Practice` | the player's `UserId` |
| `FinishRoomSession_Client` | `Sign` | `Room` | `sessionId` |
| `ResultTournament_Client` | `Sign` | `Tournament` | `saveScoreId` |
| `CompleteCampaignLevel` | `Sign` | `Campaign` | the attempt id |
| `ReportGhostResult` | `Sign` | `Ghost` | `matchId` |
| `CompleteGoalAttempt` | `Sign` | `CommunityGoal` | the attempt id |
| `ReportQuestFacts` | `Sign` | `QuestFact` | the report id (lowercase, with hyphens) |
| `PutSave`, `DeleteSave` with `signed: true` | `Sign` | `Save` | the write id (lowercase, with hyphens) |
| `CreateSession_Client`, `UpdateSession_Client` | `EncryptSession` | | the player's `UserId` |
| `ReconnectToUnfinishedSession_Client` | `DecryptSession` | | the player's `UserId` |

**Writing a signer:**
- It must return exactly what `LocalPayloadSigner` returns for the same arguments and your private key; the API cannot tell them apart. The usual signer sends the arguments to your own backend, which holds the key and runs the same algorithm, and returns its answer. `LocalPayloadSigner` is the reference implementation.
- Ids arrive unshortened; the signer derives the key salt from them as `LocalPayloadSigner.Salt` does.
- Encrypt `payloadJson` and `sessionJson` exactly as given; never re-serialise them.
- Authenticate the call to your backend with the player's token (`GetUserToken()`), and have the backend take the player's id from the token rather than from the request.
- Return `null` when signing fails. The SDK then sends nothing and fails the call as it does on a network error: the method returns `false` or `null` (ghost and community goal calls set their last error to `RequestFailed`), and what a retry needs is kept: the practice run id, the campaign attempt and the collected counts. A signer that throws passes the exception to the game's call.

**Usage:**
```csharp
await FunticoSDK.Instance.Initialize(
    FunticoSDK.Environment.STAGING,
    new MyBackendSigner(),
    "your-public-key",
    "user-platform-token",
    new MyErrorHandler()
);
```

**Compiling against older SDK versions:** the package version is 1.1.0 or newer when the signer overload exists. A `versionDefines` entry in your assembly definition lets the same code build against both:

```json
"versionDefines": [
    { "name": "com.funticogames.sdk", "expression": "1.1.0", "define": "FUNTICO_SDK_SIGNER" }
]
```

**Server builds:** server-only calls need the private key, so build a dedicated server with the key overload.

### Network logging

Every request writes one line to the Unity console through the SDK logger: method, path and status code, for example `GET https://.../Inventory 200`. Query strings are replaced with `?***`. A failed request also logs the first 300 characters of the response body, which usually names the reason.

Request and response bodies are **not** logged, because they carry the player's token and other private data. To see them while debugging, turn them on:

```csharp
FunticoGamesSDK.NetworkUtils.HTTPClient.LogBodies = true; // debugging only
```

Even then, values of fields whose name contains `token`, `password`, `secret`, `authorization`, `apikey` or `privatekey`, and anything that looks like a JWT or a bearer token, are replaced with `***`, and bodies are cut at 2000 characters. Leave `LogBodies` off in builds you share: masking is a safety net, not a guarantee.

---

## Authentication Methods

### `Authentication`

Re-authenticates user with a new platform token.

**Signature:**
```csharp
public UniTask<LoginResponse> Authentication(string platformToken)
```

**Parameters:**
- `platformToken` - Platform authentication token

**Returns:** `UniTask<LoginResponse>` - Login response containing authentication details

**Description:**
Manually authenticates or re-authenticates a user with the platform. This is automatically called during initialization, but can be used if token refresh is needed.

**Usage:**
```csharp
LoginResponse response = await FunticoSDK.Instance.Authentication("new-token");
if (response != null)
{
    Debug.Log("Authentication successful");
}
```

---

### `GetUserToken`

Gets the current user authentication token.

**Signature:**
```csharp
public string GetUserToken()
```

**Returns:** `string` - Current user token

**Description:**
Returns the internal user token that was generated after authentication. This is different from the platform token and is used for API requests.

**Usage:**
```csharp
string userToken = FunticoSDK.Instance.GetUserToken();
```

---

### `GetPlatformToken`

Gets the platform authentication token that was provided during initialization.

**Signature:**
```csharp
public string GetPlatformToken()
```

**Returns:** `string` - Platform token

**Description:**
Returns the original platform token that was passed during initialization or latest authentication call.

**Usage:**
```csharp
string platformToken = FunticoSDK.Instance.GetPlatformToken();
```

---

## User Data Methods

### `GetUserData`

Gets user profile data including name, level, experience, TICO balance, and preferences.

**Signature:**
```csharp
public UniTask<UserData> GetUserData(bool useCache = true)
```

**Parameters:**
- `useCache` - If `true`, returns cached data if available; if `false`, always fetches fresh data from server

**Returns:** `UniTask<UserData>` - User profile data

**Description:**
Retrieves complete user profile information. On first call or when `useCache=false`, fetches from server and caches the result. Subsequent calls with `useCache=true` return cached data instantly.

**UserData Properties:**
- `Name` (string) - Username
- `UserId` (int) - Unique user identifier in SDK system (same as `SdkUserId` in server session models)
- `PlatformId` (int) - Unique user identifier in Funtico platform (same as `FunticoUserId` in server session models, used as `platformUserId` parameter in server methods)
- `Level` (int) - Player level
- `Rating` (int) - Player rating
- `Experience` (int) - Current experience points
- `ExperienceToLevel` (int) - Experience needed for next level
- `Tico` (double) - TICO balance (JSON field `Diamonds`)
- `SemiFinalTickets` (uint) - Semi-final tickets count
- `FinalTickets` (uint) - Final tickets count
- `PrivateTickets` (uint) - Private room tickets count
- `KYCVerified` (bool) - KYC verification status
- `SoundsValue` (float) - Sound volume preference
- `MusicValue` (float) - Music volume preference
- `AvatarUrl` / `AvatarType` (string) - Player avatar image URL and its type
- `AvatarBorder` / `AvatarBorderType` (string) - Player avatar border image URL and its type

There is no separate in-game coins balance.

**Usage:**
```csharp
// Fetch from server
UserData userData = await FunticoSDK.Instance.GetUserData(useCache: false);

// Use cached data
UserData cachedUser = await FunticoSDK.Instance.GetUserData(useCache: true);
```

---

### `GetCachedUserData`

Gets cached user data instantly without any network call.

**Signature:**
```csharp
public UserData GetCachedUserData()
```

**Returns:** `UserData` - Cached user profile data (or null if not cached)

**Description:**
Returns previously cached user data instantly. Returns `null` if no data has been cached yet. Use this for frequent UI updates to avoid unnecessary network calls.

**Usage:**
```csharp
UserData userData = FunticoSDK.Instance.GetCachedUserData();
if (userData != null)
{
    usernameText.text = userData.Name;
    levelText.text = $"Level {userData.Level}";
}
```

---

### `GetBalance`

Gets user balance including all currency types and tickets.

**Signature:**
```csharp
public UniTask<BalanceResponse> GetBalance(bool useCache = true)
```

**Parameters:**
- `useCache` - If `true`, returns cached balance; if `false`, fetches fresh balance from server

**Returns:** `UniTask<BalanceResponse>` - User balance information

**Description:**
Retrieves user balance for all currency types. On first call or when `useCache=false`, fetches from server and caches the result.

**BalanceResponse Properties:**
- `Tico` (double) - TICO balance (JSON field `Diamonds`)
- `SemiFinalTickets` (uint) - Semi-final tickets
- `FinalTickets` (uint) - Final tickets
- `PrivateTickets` (uint) - Private tickets
- `KYCVerified` (bool) - KYC verification status

**Usage:**
```csharp
// Fetch fresh balance
BalanceResponse balance = await FunticoSDK.Instance.GetBalance(useCache: false);

// Use cached balance
BalanceResponse cachedBalance = await FunticoSDK.Instance.GetBalance(useCache: true);
```

---

### `GetCachedBalance`

Gets cached balance instantly without any network call.

**Signature:**
```csharp
public BalanceResponse GetCachedBalance()
```

**Returns:** `BalanceResponse` - Cached balance data (or null if not cached)

**Description:**
Returns previously cached balance instantly. Returns `null` if no balance has been cached yet. Ideal for UI updates.

**Usage:**
```csharp
BalanceResponse balance = FunticoSDK.Instance.GetCachedBalance();
if (balance != null)
{
    ticoText.text = balance.Tico.ToString();
    ticketsText.text = $"Finals: {balance.FinalTickets}, Semifinals: {balance.SemiFinalTickets}";
}
```

---

### `GetVouchers`

Gets user vouchers that can be used for free room entry.

**Signature:**
```csharp
public UniTask<List<VoucherData>> GetVouchers(bool useCache = true)
```

**Parameters:**
- `useCache` - If `true`, returns cached vouchers; if `false`, fetches fresh data from server

**Returns:** `UniTask<List<VoucherData>>` - List of user vouchers

**Description:**
Retrieves all vouchers owned by the user. Vouchers allow free entry to rooms of specific tiers.

**VoucherData Properties:**
- `ItemId` (int) - Voucher item identifier
- `ItemName` (string) - Voucher name
- `ItemImage` (string) - URL to voucher image
- `Tier` (int) - Associated room tier (0=Contender, 1=Challenger, 2=Champion)
- `Count` (int) - Number of available vouchers
- `PlayCount` (int) - Current play count progress
- `PlaysRequiredToActivate` (int) - Plays needed to activate one voucher

**Usage:**
```csharp
List<VoucherData> vouchers = await FunticoSDK.Instance.GetVouchers(useCache: true);
foreach (var voucher in vouchers)
{
    Debug.Log($"{voucher.ItemName}: {voucher.Count} available");
    Debug.Log($"Progress: {voucher.PlayCount}/{voucher.PlaysRequiredToActivate}");
}
```

---

### `GetCachedVouchers`

Gets cached vouchers instantly without any network call.

**Signature:**
```csharp
public List<VoucherData> GetCachedVouchers()
```

**Returns:** `List<VoucherData>` - Cached vouchers list (or null if not cached)

**Description:**
Returns previously cached vouchers instantly. Returns `null` if no vouchers have been cached yet.

**Usage:**
```csharp
List<VoucherData> vouchers = FunticoSDK.Instance.GetCachedVouchers();
if (vouchers != null)
{
    DisplayVouchers(vouchers);
}
```

---

### `CanAfford`

Checks if user can afford a specific entry fee (with server call).

**Signature:**
```csharp
public UniTask<bool> CanAfford(EntryFeeType type, int amount)
```

**Parameters:**
- `type` - Type of currency/ticket required (see EntryFeeType enum)
- `amount` - Amount required

**Returns:** `UniTask<bool>` - `true` if user can afford, `false` otherwise

**Description:**
Checks user balance against required amount. Fetches fresh balance from server before checking. Use this when you need to verify affordability with up-to-date balance.

**EntryFeeType Enum:**
- `IC = 1` - In-game currency
- `Tico = 2` - Platform currency (TICO)
- `SemifinalsTickets = 3` - Semi-final tickets
- `FinalTickets = 4` - Final tickets
- `Free = 5` - Free entry (always returns true)
- `InventoryItem = 6` - Inventory item
- `PrivateTickets = 7` - Private tickets

**Usage:**
```csharp
bool canAfford = await FunticoSDK.Instance.CanAfford(EntryFeeType.Tico, 1000);
if (!canAfford)
{
    Debug.Log("Not enough TICO!");
}
```

---

### `CanAffordFromCache`

Checks if user can afford entry fee using cached balance (instant).

**Signature:**
```csharp
public bool CanAffordFromCache(EntryFeeType type, int amount)
```

**Parameters:**
- `type` - Type of currency/ticket required
- `amount` - Amount required

**Returns:** `bool` - `true` if user can afford based on cached balance, `false` otherwise

**Description:**
Instantly checks affordability using cached balance data. No network call. Returns `false` if balance not cached yet.

**Usage:**
```csharp
bool canAfford = FunticoSDK.Instance.CanAffordFromCache(EntryFeeType.Tico, 500);
```

---

### `CompletePractice`

Submits the player's practice game result to the server.

**Signature:**
```csharp
public UniTask<bool> CompletePractice(int score)
```

**Parameters:**
- `score` - The player's final score in the practice game

**Returns:** `UniTask<bool>` - `true` if the result was successfully recorded, `false` otherwise

**Description:**
Sends the practice game result to the server. The SDK automatically handles encryption and integrity hashing of the score data before sending. The server records the result in the Hall of Fame and increments the user's practice play count.

Whatever the run recorded with `RecordCollected_Client` goes with the result, so practice can pay run rewards too, for the keys your game has opened for practice. The counts are cleared once the result is accepted. Each practice run carries an id the SDK makes for it: retrying a failed `CompletePractice` resends the same run, so it is never counted twice.

Events recorded with `RecordEvent_Client` go with the result in the same way, as a room result carries them, and are cleared once the result is accepted. A failed submit keeps them, so a retry sends them again. When a practice run is abandoned without a result, call `ClearSessionEvents_Client` so its events do not travel with the next run.

**Usage:**
```csharp
// After practice game ends
int finalScore = 1500;
bool success = await FunticoSDK.Instance.CompletePractice(finalScore);

if (success)
{
    Debug.Log("Practice result saved!");
}
else
{
    Debug.LogError("Failed to save practice result");
}
```

**Important Notes:**
- User data must be cached before calling (automatically done during SDK initialization)
- Score data is AES-encrypted and HMAC-hashed for anti-cheat protection
- The server records the result in Hall of Fame as a Practice game type
- Collected counts left over from a run that never submitted are sent with the next practice result; a key that is not open for practice earns nothing there
- To send quest facts with the result (see [`ReportQuestFacts`](#reportquestfacts)), use `CompletePractice(score, collected, gameEvents, facts)`. That overload sends exactly what you pass and clears nothing: read the recorded counts and events with `GetCurrentSessionCollected_Client` and `GetCurrentSessionEvents_Client`, and clear them yourself once it returns `true`
- Use `GetRecentRewards` afterwards to show what the run paid

---

## Rooms & Tournament Methods

**Who creates the rooms.** Rooms are set up in the Developer Portal, on your game's **Rooms & events** page: standard rooms are created for your game, and your studio adds artwork and can add its own events. Your game lists and joins them with the methods below.

### `GetTiers`

Gets all available room tiers.

**Signature:**
```csharp
public UniTask<List<TierViewModel>> GetTiers()
```

**Returns:** `UniTask<List<TierViewModel>>` - List of available tiers

**Description:**
Retrieves all room tiers (Contender, Challenger, Champion) with their details and images.

**TierViewModel Properties:**
- `TierName` (string) - Display name of tier
- `Tier` (RoomTierEnum) - Tier enum value (0=Contender, 1=Challenger, 2=Champion)
- `EntryFeeLowerBound` (int) - Minimum entry fee for this tier
- `EntryFeeUpperBound` (int) - Maximum entry fee for this tier
- `TierImage` (Task<Sprite>) - Async task to load tier image
- `Hidden` (bool) - Whether tier should be hidden from UI

**Usage:**
```csharp
List<TierViewModel> tiers = await FunticoSDK.Instance.GetTiers();
foreach (var tier in tiers)
{
    if (!tier.Hidden)
    {
        Debug.Log($"Tier: {tier.TierName}");
        Debug.Log($"Entry Fee Range: {tier.EntryFeeLowerBound} - {tier.EntryFeeUpperBound}");
        
        // Load tier image
        Sprite tierSprite = await tier.TierImage;
    }
}
```

---

### `GetRooms`

Gets available rooms of one room type, optionally filtered by tier.

**Signature:**
```csharp
public UniTask<List<RoomViewModel>> GetRooms(
    RoomTierEnum? tier,
    RoomType roomType = RoomType.singleplayer)
```

**Parameters:**
- `tier` - Optional tier filter. Pass `null` to get all rooms, or specific tier (Contender/Challenger/Champion)
- `roomType` - Which kind of rooms to list: `RoomType.singleplayer` (default), `RoomType.multiplayer` or `RoomType.external` (see [`JoinExternalMatch`](#joinexternalmatch))

**Returns:** `UniTask<List<RoomViewModel>>` - List of available rooms

**Description:**
Retrieves list of available rooms of the given type. Can be filtered by tier or retrieve all rooms. Without `roomType` only single-player rooms are listed.

**RoomViewModel Properties:**
- `Guid` (string) - Unique room identifier
- `Name` (string) - Room display name
- `Description` (string) - Room description
- `Tier` (RoomTierEnum) - Room tier
- `HasPassword` (bool?) - Whether the room needs a password
- `RoomSize` (int?) - Room size
- `EntryFee` (ulong) - Entry fee amount
- `EntryFeeUSDT` (float) - Approximate fee in USDT
- `TotalPrize` (ulong) - Total prize pool
- `IsFree` (bool) - Whether room is free to enter
- `RequireKyc` (bool) - Whether KYC verification is required
- `UserCanJoinWithVoucher` (bool) - Whether user has voucher for this room
- `Voucher` (VoucherData) - Associated voucher if available
- `Ticket` (Ticket) - Entry ticket details
- `FeeIcon` (Sprite) - Currency icon sprite
- `LoadRoomImageTask` (Func<Task<Sprite>>) - Function to load room image
- `IsPrePaid` (bool) - Whether room is pre-paid
- `Config` (RoomConfig) - The room's full configuration

**Usage:**
```csharp
// Get all single-player rooms
List<RoomViewModel> allRooms = await FunticoSDK.Instance.GetRooms(null);

// Get all external (PvP) rooms
List<RoomViewModel> externalRooms = await FunticoSDK.Instance.GetRooms(null, RoomType.external);

// Get only Champion tier rooms
List<RoomViewModel> championRooms = await FunticoSDK.Instance.GetRooms(RoomTierEnum.Champion);

foreach (var room in championRooms)
{
    Debug.Log($"{room.Name} - Entry: {room.EntryFee}, Prize: {room.TotalPrize}");
    
    if (room.RequireKyc)
        Debug.Log("KYC required for this room");
}
```

---

### `GetRoom`

Gets detailed information about a specific room.

**Signature:**
```csharp
public UniTask<RoomViewModel> GetRoom(string guid)
```

**Parameters:**
- `guid` - Room unique identifier

**Returns:** `UniTask<RoomViewModel>` - Room details

**Description:**
Retrieves detailed information about a specific room including entry requirements, prize pool, and user eligibility.

**Usage:**
```csharp
RoomViewModel room = await FunticoSDK.Instance.GetRoom("room-guid-here");

Debug.Log($"Room: {room.Name}");
Debug.Log($"Entry Fee: {room.EntryFee}");
Debug.Log($"Prize Pool: {room.TotalPrize}");
Debug.Log($"Can use voucher: {room.UserCanJoinWithVoucher}");

// Load room cover image
if (room.LoadRoomImageTask != null)
{
    Sprite roomImage = await room.LoadRoomImageTask();
    coverImage.sprite = roomImage;
}
```

---

### `GetRoomSettings`

Gets custom settings/configuration for a specific room.

**Signature:**
```csharp
public UniTask<string> GetRoomSettings(string guid)
```

**Parameters:**
- `guid` - Room unique identifier

**Returns:** `UniTask<string>` - The room settings as JSON text (or `null` if the request failed)

**Description:**
Retrieves custom game settings configured for the room. The structure of returned JSON depends on your game's configuration. To get the settings already parsed, use `GetRoomSettingsObject<T>(string guid)`, which deserializes them into `T` (`null`/default on failure).

**Usage:**
```csharp
string settingsJson = await FunticoSDK.Instance.GetRoomSettings("room-guid");

// Parse based on your game's settings structure
var settings = JsonConvert.DeserializeObject<MyGameSettings>(settingsJson);

Debug.Log($"Difficulty: {settings.difficulty}");
Debug.Log($"Time Limit: {settings.timeLimit}");

// Or let the SDK parse it
MyGameSettings parsed = await FunticoSDK.Instance.GetRoomSettingsObject<MyGameSettings>("room-guid");
```

---

### `JoinRoom`

Joins a room and creates a game session. Rooms and tournaments are separate: this call is for rooms; tournaments use `JoinTournament` and `EnterTournament`.

**Signature:**
```csharp
public UniTask<RoomData> JoinRoom(string roomGuid)
```

**Parameters:**
- `roomGuid` - Room unique identifier to join

**Returns:** `UniTask<RoomData>` - Room session data containing event ID and session ID (or null if join failed)

**Description:**
Attempts to join a room. Automatically handles entry fee payment, voucher usage, and session creation. Returns room data needed to start the game session.

**RoomData Properties:**
- `EventId` (string) - Event/Room identifier
- `SessionOrMatchId` (string) - Session or match identifier for this game instance

**Usage:**
```csharp
RoomViewModel room = await FunticoSDK.Instance.GetRoom(roomGuid);

if (!room.IsFree)
{
    bool canAfford = FunticoSDK.Instance.CanAffordFromCache(
        room.Ticket.CurrencyType.ToEntryFeeType(),
        (int)room.EntryFee
    );
    
    if (!canAfford && !room.UserCanJoinWithVoucher)
    {
        Debug.Log("Cannot afford entry!");
        return;
    }
}

// Join the room
RoomData roomData = await FunticoSDK.Instance.JoinRoom(roomGuid);

if (roomData != null)
{
    Debug.Log($"Joined! Event ID: {roomData.EventId}");
    Debug.Log($"Session ID: {roomData.SessionOrMatchId}");
    
    // Start your game with these IDs
    StartGame(roomData);
}
else
{
    Debug.Log("Failed to join room");
}
```

**Important Notes:**
- Doesn't create game session, so you need to create it manually (because of additional data which required to start session)
- Automatically deducts entry fee from user balance
- Uses voucher if available
- Returns null if join fails (insufficient funds, room full, etc.)
- Error details shown via IErrorHandler

---

### `JoinExternalMatch`

Registers this player in a match of an external (PvP) room that your own matchmaking formed.

**Signature:**
```csharp
public UniTask<RoomData> JoinExternalMatch(
    string eventId,
    string matchId,
    string password = null,
    bool useVoucher = false)
```

**Parameters:**
- `eventId` - The room's id (a GUID)
- `matchId` - The match's GUID, the same for all of its players. Your game server makes it once per match
- `password` - The room's password, for a room that has one
- `useVoucher` - Spend a free-entry voucher instead of the entry fee

**Returns:** `UniTask<RoomData>` - The room data to report under (`SessionOrMatchId` is the match id), or `null` on failure

**Description:**
Every player of the match calls it with the same `matchId`. The room's entry fee, if any, is charged here. External rooms are listed with `GetRooms(null, RoomType.external)`.

When the match is over, report every player's score under the same `matchId` with [`FinishRoomSession_Server`](#finishroomsession_server) (a `null` score means the player left). Prizes are paid by place once every player of the match has a score.

Calling it again for the same match returns the same match. If the player still has an unfinished game in this room under another id, this returns `null`: finish that game first.

**Usage:**
```csharp
// matchId comes from your game server: one GUID per match, the same for every player in it
RoomData roomData = await FunticoSDK.Instance.JoinExternalMatch(room.Guid, matchId);

if (roomData == null)
{
    Debug.LogError("Could not join the match");
    return;
}

// Play the match. Your server reports each player's score under roomData.SessionOrMatchId.
StartMatch(roomData.SessionOrMatchId);
```

**Important Notes:**
- `eventId` and `matchId` must both be GUIDs; anything else returns `null` without a request
- The score is reported by your server with `FinishRoomSession_Server`, not by the client with `FinishRoomSession_Client`

---

### `GetPrizePoolDistribution`

Gets prize pool distribution details for a room.

**Signature:**
```csharp
public UniTask<PrizePoolDistibutionViewModel> GetPrizePoolDistribution(string roomGuid)
```

**Parameters:**
- `roomGuid` - Room unique identifier

**Returns:** `UniTask<PrizePoolDistibutionViewModel>` - Prize distribution information

**Description:**
Retrieves detailed information about how prizes are distributed among winners in the room.

**PrizePoolDistibutionViewModel Properties:**
- `PrizePlaces` (List<PrizePlaceViewModel>) - Prize amounts for each place
- `TotalTicoAccumulated` (long) - Total TICO in prize pool
- `TotalPlayers` (int) - Total number of players
- `TicoPerPlayer` (long) - Average TICO per player
- `PlatformFeePercentage` (float) - Platform fee percentage
- `PlatformFee` (long) - Platform fee amount
- `TotalTicoDistributedToPlayers` (long) - Total TICO distributed to winners

**Usage:**
```csharp
var prizePool = await FunticoSDK.Instance.GetPrizePoolDistribution(roomGuid);

Debug.Log($"Total Prize Pool: {prizePool.TotalTicoDistributedToPlayers} TICO");
Debug.Log($"Platform Fee: {prizePool.PlatformFee} ({prizePool.PlatformFeePercentage}%)");
Debug.Log($"Players: {prizePool.TotalPlayers}");

// Display prize for each place
foreach (var place in prizePool.PrizePlaces)
{
    Debug.Log($"Place {place.Place}: {place.Prize} TICO");
}
```

---

### `GetHistory`

Gets paginated rooms history for the current user.

**Signature:**
```csharp
public UniTask<RoomsHistoryResponse> GetHistory(
    int page, 
    string filters = null, 
    int? limit = null, 
    string cursor = null)
```

**Parameters:**
- `page` - Page number for pagination
- `filters` - Optional match type filter (e.g., `"singleplayer"`, `"multiplayer"`)
- `limit` - Optional number of results per page
- `cursor` - Optional cursor for cursor-based pagination (returned from previous response)

**Returns:** `UniTask<RoomsHistoryResponse>` - History response containing game sessions and pagination cursor

**Description:**
Retrieves the authenticated user's room participation history with pagination support. Can be filtered by match type. Supports both page-based and cursor-based pagination.

**RoomsHistoryResponse Properties:**
- `Data` (Data) - Contains game sessions, events, and item/reward IDs
  - `GameSessions` (List\<GameSession\>) - List of historical game sessions
  - `Events` (List\<RoomConfig\>) - Associated room configurations
  - `ItemIds` (List\<string\>) - Related item identifiers
  - `RewardIds` (List\<string\>) - Related reward identifiers
- `Cursor` (string) - Pagination cursor for fetching next page

**GameSession Properties:**
- `Id` (string) - Session identifier
- `EventId` (string) - Associated room/event identifier
- `MatchId` (string) - Match identifier
- `Score` (int?) - Player's score
- `MatchType` (int?) - Match type
- `StartedAt` (DateTime?) - When the session started
- `ScoredAt` (DateTime?) - When the score was submitted
- `DistributedAt` (DateTime?) - When prizes were distributed
- `VoucherUsed` (bool) - Whether a voucher was used for entry

**Usage:**
```csharp
// Get first page of history
RoomsHistoryResponse history = await FunticoSDK.Instance.GetHistory(page: 1, limit: 10);

if (history?.Data?.GameSessions != null)
{
    foreach (var session in history.Data.GameSessions)
    {
        Debug.Log($"Event: {session.EventId}, Score: {session.Score}, Date: {session.StartedAt}");
    }
    
    // Fetch next page using cursor
    if (!string.IsNullOrEmpty(history.Cursor))
    {
        var nextPage = await FunticoSDK.Instance.GetHistory(
            page: 2, 
            limit: 10, 
            cursor: history.Cursor
        );
    }
}

// Filter by match type
RoomsHistoryResponse filtered = await FunticoSDK.Instance.GetHistory(
    page: 1, 
    filters: "singleplayer", 
    limit: 20
);
```

---

### `GetLeaderboard`

Gets leaderboard/results for a completed or ongoing game session.

**Signature:**
```csharp
public UniTask<RoomLeaderboardViewModel> GetLeaderboard(
    string eventId, 
    string sessionId, 
    string matchId)
```

**Parameters:**
- `eventId` - Event/Room identifier
- `sessionId` - Session identifier
- `matchId` - Match identifier (can be null for single-player)

**Returns:** `UniTask<RoomLeaderboardViewModel>` - Leaderboard with results

**Description:**
Retrieves leaderboard showing player rankings, scores, and rewards for a game session.

**RoomLeaderboardViewModel Properties:**
- `State` (LeadersState) - Current leaderboard state (placed/distributed/returned/to_be_returned)
- `IsPending` (bool) - Whether results are still pending
- `ClosedUnsuccessfully` (bool) - Whether game was closed unsuccessfully
- `RoomName` (string) - Room name
- `RoomTier` (RoomTierEnum) - Room tier
- `YourFee` (Ticket) - Entry fee user paid
- `OriginalFee` (Ticket) - Original entry fee
- `FeeIcon` (Sprite) - Fee currency icon
- `IsFree` (bool) - Whether entry was free
- `YourTicoEarnings` (long) - User's TICO earnings
- `Multiplier` (float) - Win multiplier
- `UserPlace` (string) - User's placement (e.g., "1st", "2nd")
- `YourRewardsFirstRow` (List<RoomPrizeViewModel>) - User rewards (first row)
- `YourRewardsSecondRow` (List<RoomPrizeViewModel>) - User rewards (second row)
- `LeaderboardItems` (List<LeaderboardItemViewModel>) - All player rankings. Each item's `FunticoId` (int) is the player's Funtico account id, 0 for an empty seat: pass the ids to [`GetLoadoutsByFunticoIds`](#getloadoutsbyfunticoids) to show what each player wears

**Usage:**
```csharp
var leaderboard = await FunticoSDK.Instance.GetLeaderboard(
    roomData.EventId, 
    roomData.SessionOrMatchId, 
    null
);

Debug.Log($"Your Place: {leaderboard.UserPlace}");
Debug.Log($"Your Earnings: {leaderboard.YourTicoEarnings} TICO");
Debug.Log($"Multiplier: x{leaderboard.Multiplier}");

if (leaderboard.IsPending)
{
    Debug.Log("Results still being processed...");
}

// Display all rankings
foreach (var item in leaderboard.LeaderboardItems)
{
    Debug.Log($"{item.Place}. {item.PlayerName} - {item.Score} points");
}
```

---

### `GetTierByEventId`

Gets the tier of a specific room/event.

**Signature:**
```csharp
public UniTask<RoomTierEnum?> GetTierByEventId(string eventId, RoomType roomType)
```

**Parameters:**
- `eventId` - Event/Room identifier
- `roomType` - The room's type (`RoomType.singleplayer`, `RoomType.multiplayer` or `RoomType.external`); required

**Returns:** `UniTask<RoomTierEnum?>` - Tier enum or null if not found

**Description:**
Retrieves the tier classification for a specific room. Useful when you have event ID but need tier information.

The tier is looked up in the last room list the SDK loaded. If no list has been loaded yet, the SDK loads the rooms of `roomType` first. If `GetRooms` already loaded a list, that list is searched as it is, whatever type it was loaded for. To find a room of another type, call `GetRooms(null, thatType)` first.

**Usage:**
```csharp
RoomTierEnum? tier = await FunticoSDK.Instance.GetTierByEventId(eventId, RoomType.singleplayer);

if (tier.HasValue)
{
    switch (tier.Value)
    {
        case RoomTierEnum.Contender:
            Debug.Log("Beginner tier");
            break;
        case RoomTierEnum.Challenger:
            Debug.Log("Intermediate tier");
            break;
        case RoomTierEnum.Champion:
            Debug.Log("Advanced tier");
            break;
    }
}
```

---

### `FinishRoomSession_Client`

Finishes a game session and submits final score (client-side).

**Signature:**
```csharp
public UniTask<bool> FinishRoomSession_Client(
    string eventId, 
    string sessionId, 
    int score)
```

**Parameters:**
- `eventId` - Event/Room identifier
- `sessionId` - Session identifier
- `score` - Final game score

**Returns:** `UniTask<bool>` - `true` if successfully finished, `false` otherwise

**Description:**
Completes a game session and submits the final score from the client. Use this in games which don't have servers which can verify progress and result.

**Usage:**
```csharp
public async void OnGameComplete(int finalScore)
{
    bool success = await FunticoSDK.Instance.FinishRoomSession_Client(
        roomData.EventId,
        roomData.SessionOrMatchId,
        finalScore
    );
    
    if (success)
    {
        Debug.Log("Score submitted successfully!");
        
        // Show leaderboard
        var leaderboard = await FunticoSDK.Instance.GetLeaderboard(
            roomData.EventId,
            roomData.SessionOrMatchId,
            null
        );
        DisplayResults(leaderboard);
    }
    else
    {
        Debug.Log("Failed to submit score");
    }
}
```

**Important Notes:**
- Only use in client builds (not on dedicated servers)
- Score must be final - cannot be changed after submission
- Automatically closes the session

---

### `FinishRoomSession_Server`

Finishes a game session and submits score from server (server-side).

**Signature:**
```csharp
public UniTask<bool> FinishRoomSession_Server(
    string eventId, 
    string sessionId, 
    int? score, 
    int userId, 
    int funticoId,
    string userIp,
    long? gameManagedAward = null)
```

**Parameters:**
- `eventId` - Event/Room identifier
- `sessionId` - Session identifier (for an external match, the `matchId` from `JoinExternalMatch`)
- `score` - Final game score; `null` means the player left
- `userId` - User identifier in SDK system (same as `UserData.UserId`)
- `funticoId` - User identifier in Funtico platform (same as `UserData.PlatformId`). Used internally to retrieve session events for the user
- `userIp` - User IP address (for security/validation)
- `gameManagedAward` - Optional; leave it `null` (the default) unless your room uses a game-managed award

**Returns:** `UniTask<bool>` - `true` if successfully finished, `false` otherwise

**Description:**
Completes a game session from a dedicated server. You don't need to additionally call FinishRoomSession_Client on clients if you use this method. The server session is closed automatically (fire-and-forget) after submission.

**Usage:**
```csharp
#if SERVER || UNITY_SERVER
public async void OnPlayerFinishGame(int userId, int funticoId, string userIp, int finalScore)
{
    bool success = await FunticoSDK.Instance.FinishRoomSession_Server(
        eventId,
        sessionId,
        finalScore,
        userId,
        funticoId,
        userIp
    );
    
    if (success)
    {
        Debug.Log($"Score submitted for user {userId}");
    }
}
#endif
```

**Important Notes:**
- Only use in server builds (with SERVER or UNITY_SERVER defines)
- Requires valid user IP for anti-cheat validation
- Cannot be called from client builds

---

### `FinishRoomSession_Server` (multiplayer overload)

Finishes a multiplayer game session and submits results for all participants at once (server-side).

**Signature:**
```csharp
public UniTask<bool> FinishRoomSession_Server(
    string eventId, 
    string sessionId, 
    List<FinishedUser> participants)
```

**Parameters:**
- `eventId` - Event/Room identifier
- `sessionId` - Session/match identifier
- `participants` - List of `FinishedUser` with results for each player

**Returns:** `UniTask<bool>` - `true` if results successfully submitted, `false` otherwise

**Description:**
Completes a multiplayer game session from a dedicated server. Submits the scores of all participants in a single request. After submission, the server session is closed automatically.

**FinishedUser Properties:**
| Property | Type | Description |
|----------|------|-------------|
| `Score` | `int?` | Player's final score; `null` means the player left |
| `UserId` | `int` | User identifier in SDK system (same as `UserData.UserId`); not sent by this overload |
| `FunticoUserId` | `int` | User identifier in Funtico platform (same as `UserData.PlatformId`); this is the id the result is recorded under, so always set it |
| `UserIp` | `string` | User IP address (for validation) |
| `GameManagedAward` | `long?` | Optional; leave it `null` unless your room uses a game-managed award |
| `AdditionalData` | `string` | Not sent by this overload |
| `GameEvents` | `List<string>` | Not sent by this overload |

**Usage:**
```csharp
#if SERVER || UNITY_SERVER
public async void OnMatchComplete(List<PlayerResult> results)
{
    var participants = results.Select(r => new FinishedUser
    {
        Score = r.Score,
        UserId = r.UserId,
        FunticoUserId = r.FunticoId,
        UserIp = r.IpAddress
    }).ToList();

    bool success = await FunticoSDK.Instance.FinishRoomSession_Server(
        eventId,
        sessionId,
        participants
    );
    
    if (success)
    {
        Debug.Log("Match results submitted for all players");
    }
}
#endif
```

**Important Notes:**
- Only use in server builds (with SERVER or UNITY_SERVER defines)
- Per player only `Score`, `FunticoUserId`, `UserIp` and `GameManagedAward` are sent; events recorded with `RecordEvent_Server` are not attached by this overload (the single-player overload attaches them)
- Automatically closes the server session after submission (fire-and-forget)

---

## Special Tournaments Methods

**Who creates the tournaments.** Funtico creates and schedules tournaments together with your game; a studio does not create them. Your game lists them with `GetTournaments`. To test on staging, ask your Funtico contact for a test tournament.

These methods provide access to the Funtico Special Tournaments system — timed competitive events with prize pools, leaderboards, and community groupings.

One attempt goes: `JoinTournament` → `EnterTournament` → play → `ResultTournament_Client` (or `ResultTournament` on a server) with `TournamentEnterData.TournamentScoreUuid` as the `saveScoreId`. Every further attempt starts with a new `JoinTournament`. Call `JoinTournament` before every `EnterTournament`, and never between `EnterTournament` and sending the result: joining ends an open, unsent attempt as a failure. The tournament methods take the id as a `Guid`: use `Guid.Parse(tournament.Guid)`.

### `GetTournaments`

Gets available tournaments with optional filtering and pagination.

**Signature:**
```csharp
public UniTask<List<TournamentViewModel>> GetTournaments(
    int page = 1,
    int perPage = 100,
    TournamentsFilterEnum? filter = null)
```

**Parameters:**
- `page` - Page number for pagination (default: 1)
- `perPage` - Results per page (default: 100)
- `filter` - Optional status filter: `OnGoing`, `Upcoming`, or `Finished`

**Returns:** `UniTask<List<TournamentViewModel>>` - List of tournaments (empty list if none found)

**Description:**
Retrieves a paginated list of tournaments. Can be filtered by status to show only ongoing, upcoming, or finished tournaments.

**TournamentViewModel Properties:**
- `Guid` (string) - Tournament unique identifier (JSON field `Plaftorfm_Guid`). The tournament methods take a `Guid`, so pass `Guid.Parse(t.Guid)`
- `Name` (string) - Tournament display name
- `Description` (string) - Tournament description
- `SpecialTournamentsType` (SpecialTournamentsType) - `Regular`, `Special`, `Finals` or `Semifinals`
- `EntryFeeType` (EntryFeeType) - Currency type for the entry fee
- `EntryFee` (double) - Entry fee amount
- `EntryFeeItemId` (long?), `EntryFeeItemName` (string), `EntryFeeItemImage` (string) - The item charged as the entry fee, when the fee is an item
- `StartDate` (DateTime) - Tournament start time
- `EndDate` (DateTime?) - Tournament end time
- `LeftSeconds` (double) - Seconds left until `EndDate`
- `PlayerLimit` (int?) - Maximum number of players
- `EntryLimit` (int) - Entry limit
- `HavePassword` (bool?) - Whether the tournament needs a password (pass it to `JoinTournament`)
- `IsKycRequired` (bool) - Whether KYC verification is required
- `PrizePoolLabel` (string) - Prize pool text for display
- `GuaranteedPrizePoolUsd` (int) - Guaranteed prize pool in USD
- `Gpp` (int?), `GppLabel` (string) - GPP amount and its display label
- `ScoreMode` (string), `ScoreType` (string) - How scores are counted, as configured for the tournament
- `Settings` (string) - Custom game settings configured for the tournament
- `PracticeStartTime` / `PracticeEndTime` (DateTime?) - Practice window, when the tournament has one
- `MinPlayerLevel` / `MaxPlayerLevel` (uint) - Player level range allowed to take part

**Usage:**
```csharp
// Get all ongoing tournaments
List<TournamentViewModel> ongoing = await FunticoSDK.Instance.GetTournaments(
    filter: TournamentsFilterEnum.OnGoing
);

foreach (var t in ongoing)
{
    Guid tournamentId = Guid.Parse(t.Guid);
    Debug.Log($"{t.Name} ({tournamentId}) — ends {t.EndDate}, {t.LeftSeconds:F0}s left, fee: {t.EntryFee} {t.EntryFeeType}");
}

// Paginated fetch of all tournaments
List<TournamentViewModel> page2 = await FunticoSDK.Instance.GetTournaments(page: 2, perPage: 20);
```

---

### `GetTournamentDetailsLight`

Gets basic details for a specific tournament.

**Signature:**
```csharp
public UniTask<TournamentViewModel> GetTournamentDetailsLight(Guid tournamentId)
```

**Parameters:**
- `tournamentId` - Tournament unique identifier

**Returns:** `UniTask<TournamentViewModel>` - Tournament details (or null if not found)

**Description:**
Retrieves lightweight tournament metadata (the same `TournamentViewModel` fields as `GetTournaments`): name, dates, entry fee and limits. Use this when you need current data for a single tournament without leaderboard player lists.

**Usage:**
```csharp
TournamentViewModel details = await FunticoSDK.Instance.GetTournamentDetailsLight(tournamentId);

if (details != null)
{
    Debug.Log($"Tournament: {details.Name}");
    Debug.Log($"Starts: {details.StartDate}, Ends: {details.EndDate}");
    Debug.Log($"Password: {details.HavePassword == true}, KYC: {details.IsKycRequired}");
}
```

---

### `GetTournamentLeaderboard`

Gets the leaderboard for a tournament including all player rankings.

**Signature:**
```csharp
public UniTask<TournamentLeaderboardViewModel> GetTournamentLeaderboard(Guid tournamentId)
```

**Parameters:**
- `tournamentId` - Tournament unique identifier

**Returns:** `UniTask<TournamentLeaderboardViewModel>` - Leaderboard data (or null if not found)

**Description:**
Retrieves full leaderboard for a tournament, including a ranked list of all players and data for the currently authenticated user's entry.

**TournamentLeaderboardViewModel Properties:**
Inherits all `TournamentViewModel` properties, plus:
- `Players` (List\<TournamentPlayerViewModel\>) - Ranked list of all players
- `CurrentPlayer` (TournamentPlayerViewModel) - Authenticated user's leaderboard entry
- `TotalPlayers` (int) - Total number of participants

**TournamentPlayerViewModel Properties:**
- `FunticoId` (int) - Player identifier in Funtico platform. Pass it to [`GetLoadoutsByFunticoIds`](#getloadoutsbyfunticoids) to show what the player wears
- `Name` (string) - Player display name
- `Place` (int) - Player's current rank
- `Points` (int) - Player's current score
- `TimesPlayed` (int) - How many times the player has played in this tournament
- `BestTime` (double) - Player's best time
- `user_avatar` (FunticoUserAvatar) - Player avatar data (`name`, `url`, `type`, `description`)
- `user_border` (FunticoUserAvatar) - Player border/frame data (same fields)
- `Community` (TournamentCommunityViewModel) - The community the player plays for, if any

**Usage:**
```csharp
TournamentLeaderboardViewModel leaderboard = 
    await FunticoSDK.Instance.GetTournamentLeaderboard(tournamentId);

if (leaderboard != null)
{
    Debug.Log($"Total players: {leaderboard.TotalPlayers}");

    if (leaderboard.CurrentPlayer != null)
        Debug.Log($"My rank: #{leaderboard.CurrentPlayer.Place}, score: {leaderboard.CurrentPlayer.Points}");

    foreach (var player in leaderboard.Players)
    {
        Debug.Log($"#{player.Place} {player.Name} — {player.Points} ({player.TimesPlayed} plays)");
    }
}
```

---

### `GetTournamentCommunities`

Gets community groups available within a tournament.

**Signature:**
```csharp
public UniTask<List<TournamentCommunityViewModel>> GetTournamentCommunities(Guid tournamentId)
```

**Parameters:**
- `tournamentId` - Tournament unique identifier

**Returns:** `UniTask<List<TournamentCommunityViewModel>>` - List of communities (empty list if none)

**Description:**
Retrieves community groupings for a tournament. Communities allow players to compete within subgroups. Pass the chosen community's `Uuid` to `JoinTournament` (as `Guid.Parse(community.Uuid)`) to join within that group.

**TournamentCommunityViewModel Properties:**
- `Uuid` (string) - Community unique identifier (JSON field `UUID`)
- `Name` (string) - Community display name
- `IconUri` (string) - Community icon URL

**Usage:**
```csharp
var communities = await FunticoSDK.Instance.GetTournamentCommunities(tournamentId);

foreach (var community in communities)
{
    Debug.Log($"{community.Name} ({community.Uuid})");
}

// Let user pick a community, then pass its Uuid to JoinTournament
if (communities.Count > 0)
{
    Guid selectedCommunityId = Guid.Parse(communities[0].Uuid);
    await FunticoSDK.Instance.JoinTournament(tournamentId, selectedCommunityId);
}
```

---

### `JoinTournament`

Joins a tournament, optionally specifying a community and password.

**Signature:**
```csharp
public UniTask<bool> JoinTournament(
    Guid tournamentId,
    Guid? communityId = null,
    string password = null)
```

**Parameters:**
- `tournamentId` - Tournament unique identifier
- `communityId` - Optional community to join within the tournament
- `password` - Optional password for password-protected tournaments

**Returns:** `UniTask<bool>` - `true` if successfully joined, `false` otherwise

**Description:**
Registers the authenticated user in a tournament. Call this before every `EnterTournament`. Does not start a game session — use `EnterTournament` when the player is ready to play.

**Usage:**
```csharp
// Join open tournament
bool joined = await FunticoSDK.Instance.JoinTournament(tournamentId);

// Join with community
bool joinedWithCommunity = await FunticoSDK.Instance.JoinTournament(tournamentId, communityId: communityGuid);

// Join password-protected tournament
bool joinedWithPassword = await FunticoSDK.Instance.JoinTournament(tournamentId, password: "secret123");

if (joined)
    Debug.Log("Successfully joined tournament!");
else
    Debug.Log("Failed to join — check the SDK log for details");
```

**Important Notes:**
- A join covers one game attempt: call `JoinTournament` again before every `EnterTournament`, including a replay of a tournament the player has already joined
- Never call `JoinTournament` between `EnterTournament` and sending the result: joining ends an open, unsent attempt as a failure

---

### `EnterTournament`

Enters a tournament game and receives session identifiers.

**Signature:**
```csharp
public UniTask<TournamentEnterData> EnterTournament(Guid tournamentId)
```

**Parameters:**
- `tournamentId` - Tournament unique identifier

**Returns:** `UniTask<TournamentEnterData>` - Session entry data (or null if failed)

**Description:**
Creates a tournament game entry and returns the `saveScoreId` needed to submit a result. Call this immediately before starting the gameplay, after a fresh `JoinTournament` for this attempt. The returned `TournamentScoreUuid` is the `saveScoreId` to pass to `ResultTournament` or `ResultTournament_Client` after the game ends.

**TournamentEnterData Properties:**
- `TournamentScoreUuid` (string) - The `saveScoreId` for this attempt
- `LocalTournamentUuid` (Guid) - Local entry identifier (JSON field `LocalTournamentUUID`). Not the `saveScoreId`: a result sent under it is refused

**Usage:**
```csharp
// Every attempt needs its own join first
bool joined = await FunticoSDK.Instance.JoinTournament(tournamentId);
if (!joined) return;

TournamentEnterData enterData = await FunticoSDK.Instance.EnterTournament(tournamentId);

if (enterData != null)
{
    string saveScoreId = enterData.TournamentScoreUuid;
    Debug.Log($"Entered tournament. SaveScore ID: {saveScoreId}");
    StartTournamentGame(saveScoreId);
}
else
{
    Debug.LogError("Failed to enter tournament");
}
```

---

### `ResultTournament`

Submits a tournament game result from the server (server-side).

**Signature:**
```csharp
public UniTask<TournamentResultViewModel> ResultTournament(
    Guid tournamentId,
    string saveScoreId,
    int? score,
    bool isSuccess)
```

**Parameters:**
- `tournamentId` - Tournament unique identifier
- `saveScoreId` - `TournamentEnterData.TournamentScoreUuid` from `EnterTournament` (not `LocalTournamentUuid`)
- `score` - Final game score (null if score is not applicable)
- `isSuccess` - Whether the game session was completed successfully

**Returns:** `UniTask<TournamentResultViewModel>` - Result confirmation from server (or null if failed)

**Description:**
Submits a plain-text result from a trusted server build. The SDK automatically attaches the authenticated user's `UserId` to the request. Use `ResultTournament_Client` instead for client builds where a dedicated server is not available.

**TournamentResultViewModel Properties:**
- `Score` (double) - Recorded score
- `Time` (double) - Session duration
- `XpReceive` (uint) - XP awarded
- `IcReceive` (int) - In-game currency awarded

**Usage:**
```csharp
#if SERVER || UNITY_SERVER
TournamentResultViewModel result = await FunticoSDK.Instance.ResultTournament(
    tournamentId,
    saveScoreId,
    score: finalScore,
    isSuccess: true
);

if (result != null)
    Debug.Log($"Result recorded. XP gained: {result.XpReceive}");
#endif
```

**Important Notes:**
- Only use in server builds (with `SERVER` or `UNITY_SERVER` defines)
- Requires a valid `saveScoreId` obtained from `EnterTournament`

---

### `ResultTournament_Client`

Submits a tournament game result from the client with AES encryption (client-side).

**Signature:**
```csharp
public UniTask<bool> ResultTournament_Client(
    Guid tournamentId,
    string saveScoreId,
    int? score,
    bool isSuccess,
    string customData = null)
```

**Parameters:**
- `tournamentId` - Tournament unique identifier
- `saveScoreId` - `TournamentEnterData.TournamentScoreUuid` from `EnterTournament`. Do not pass `LocalTournamentUuid`: a result sent under it is refused
- `score` - Final game score (null if score is not applicable)
- `isSuccess` - Whether the game session was completed successfully
- `customData` - Optional JSON string with additional game data

**Returns:** `UniTask<bool>` - `true` if result successfully recorded, `false` otherwise

**Description:**
Submits an encrypted result from a client build. The payload (`score`, `isSuccess`, `customData`) is AES-encrypted using a key derived from `saveScoreId` and the game's private key, then HMAC-signed before sending; when the SDK was initialized with a signer, the signer does this instead. Use this in games without a dedicated server.

Whatever the run recorded with `RecordCollected_Client` goes with the result, and the counts are cleared once the result is accepted.

**Usage:**
```csharp
bool success = await FunticoSDK.Instance.ResultTournament_Client(
    tournamentId,
    saveScoreId,
    score: finalScore,
    isSuccess: true,
    customData: JsonConvert.SerializeObject(new { kills = 5, levelReached = 3 })
);

if (success)
{
    Debug.Log("Tournament result submitted!");
    // Show leaderboard
    var leaderboard = await FunticoSDK.Instance.GetTournamentLeaderboard(tournamentId);
    DisplayLeaderboard(leaderboard);
}
else
{
    Debug.LogError("Failed to submit tournament result");
}
```

**Important Notes:**
- Only use in client builds (not on dedicated servers)
- Payload is AES-encrypted + HMAC-signed automatically — do not encrypt `customData` manually
- `saveScoreId` must be the `TournamentScoreUuid` of a matching `EnterTournament` call

---

### `GetPrizes`

Gets the prize structure for a tournament.

**Signature:**
```csharp
public UniTask<TournamentPrizesViewModel> GetPrizes(Guid tournamentId)
```

**Parameters:**
- `tournamentId` - Tournament unique identifier

**Returns:** `UniTask<TournamentPrizesViewModel>` - Prize distribution info (empty object if none)

**Description:**
Retrieves the prize breakdown for a tournament showing what each place receives.

**TournamentPrizesViewModel Properties:**
- `Prizes` (List\<TournamentPrizePlaceViewModel\>) - One entry per place range

**TournamentPrizePlaceViewModel Properties:**
- `Uuid` (string) - Prize range identifier
- `Name` (string) - Prize range display name
- `Type` (string) - Prize range type
- `From` / `To` (int) - The first and last place this range covers
- `Prizes` (List\<TournamentPrizeItemViewModel\>) - Prizes for each place in this range

**TournamentPrizeItemViewModel Properties:**
- `Name` (string) - Prize display name
- `ImageUrl` (string) - Prize image URL
- `Amount` (int) - Prize amount
- `ValueUsd` (int?) - Prize value in USD (JSON field `Value_usd`)
- `PrizeType` (string) - What the prize pays: `item`, `shard`, `lootpack`, `xp`, ... (null when unknown)
- `IsShard` (bool) - `true` when the prize pays `Amount` shards of the item, not whole copies; draw `ShardBadge.Sprite` over the item's picture, as for campaign shard rewards

**Usage:**
```csharp
TournamentPrizesViewModel prizes = await FunticoSDK.Instance.GetPrizes(tournamentId);

foreach (var range in prizes.Prizes)
{
    string places = range.From == range.To ? $"#{range.From}" : $"#{range.From}–{range.To}";
    string prizeText = string.Join(", ", range.Prizes.Select(p => $"{p.Amount} {p.Name}"));
    Debug.Log($"Place {places}: {prizeText}");
}
```

---

### `GetTournamentsHistory`

Gets paginated history of tournaments the user has participated in.

**Signature:**
```csharp
public UniTask<TournamentHistoryViewModel> GetTournamentsHistory(
    int page = 1,
    int perPage = 10)
```

**Parameters:**
- `page` - Page number for pagination (default: 1)
- `perPage` - Results per page (default: 10)

**Returns:** `UniTask<TournamentHistoryViewModel>` - History with entries and pagination metadata (empty object if none)

**Description:**
Retrieves the authenticated user's tournament participation history with scores, placement, and prizes received.

**TournamentHistoryViewModel Properties:**
- `Entries` (List\<TournamentHistoryEntry\>) - List of tournament history entries
- `Meta` (TournamentHistoryMeta) - Pagination metadata

**TournamentHistoryMeta Properties:**
- `CurrentPage` (int?) - Current page number
- `LastPage` (int?) - Last available page
- `PerPage` (int?) - Items per page
- `From` / `To` (int?) - Positions of the first and last entry on this page
- `Total` (int?) - Total number of entries

**TournamentHistoryEntry Properties:**
- `TournamentName` (string) - Tournament name
- `TournamentUuid` (string) - Tournament identifier
- `StartsAt` / `EndsAt` (DateTime?) - Tournament dates
- `ScoredAt` (DateTime?) - When this entry was scored
- `IsFinished` (bool?) - Whether the tournament has finished
- `BestScore` (int?) - User's best score in this tournament
- `LeaderboardPlace` (int?) - User's final leaderboard position
- `EntriesCount` / `MaxEntries` (int?) - Participation numbers
- `GameId` / `MapId` (int?) - Game and map the tournament was played on
- `Prizes` (List\<TournamentHistoryPrize\>) - Prizes awarded

**TournamentHistoryPrize Properties:**
- `Name` (string) - Prize name
- `Amount` (int?) - Prize amount
- `ImageUrl` (string) - Prize image URL
- `IsRedeemed` (bool?) - Whether prize has been redeemed

**Usage:**
```csharp
TournamentHistoryViewModel history = await FunticoSDK.Instance.GetTournamentsHistory(page: 1, perPage: 10);

Debug.Log($"Page {history.Meta?.CurrentPage} of {history.Meta?.LastPage}, total: {history.Meta?.Total}");

foreach (var entry in history.Entries)
{
    Debug.Log($"{entry.TournamentName} — Place #{entry.LeaderboardPlace}, Score: {entry.BestScore}");

    foreach (var prize in entry.Prizes ?? new())
    {
        string status = prize.IsRedeemed == true ? "redeemed" : "pending";
        Debug.Log($"  Prize: {prize.Amount} {prize.Name} ({status})");
    }
}

// Load next page
if (history.Meta?.CurrentPage < history.Meta?.LastPage)
{
    var nextPage = await FunticoSDK.Instance.GetTournamentsHistory(page: 2, perPage: 10);
}
```

---

## Client Session Methods

Use these methods in **client builds** for session management and reconnection.

### `UserHasUnfinishedSession_Client`

Checks if user has unfinished game sessions.

**Signature:**
```csharp
public UniTask<UnfinishedSessionsResponse> UserHasUnfinishedSession_Client()
```

**Returns:** `UniTask<UnfinishedSessionsResponse>` - Response containing list of unfinished sessions

**Description:**
Retrieves all interrupted or unfinished game sessions for the current user. Use this at game startup to offer session resumption. User may have multiple unfinished sessions if they started multiple games without finishing them.

**UnfinishedSessionsResponse Properties:**
- `SavedSessions` (List<SavedSessionResponse>) - List of unfinished sessions

**SavedSessionResponse Properties:**
- `Id` (string) - Unique session identifier
- `SessionId` (string) - Event/Room identifier
- `SaveSessionId` (string) - Match/Session identifier
- `GameType` (int) - Type of game (see GameTypeEnum)
- `ReconnectTime` (float) - Time remaining to reconnect
- `Data` (string) - Encrypted session data
- `Hash` (string) - Data integrity hash

**Usage:**
```csharp
UnfinishedSessionsResponse response = await FunticoSDK.Instance.UserHasUnfinishedSession_Client();

if (response != null && response.SavedSessions.Count > 0)
{
    Debug.Log($"Found {response.SavedSessions.Count} unfinished session(s)");
    
    // Show list to user or auto-reconnect to first
    var firstSession = response.SavedSessions[0];
    Debug.Log($"Session ID: {firstSession.Id}");
    Debug.Log($"Room ID: {firstSession.SessionId}");
    Debug.Log($"Time to reconnect: {firstSession.ReconnectTime}s");
}
```

---

### `ReconnectToUnfinishedSession_Client`

Reconnects to a specific unfinished session and retrieves session data.

**Signature:**
```csharp
public UniTask<string> ReconnectToUnfinishedSession_Client(string id)
```

**Parameters:**
- `id` - Unique session identifier (from UnfinishedSessionsResponse)

**Returns:** `UniTask<string>` - Decrypted JSON string containing session data (or null if failed)

**Description:**
Retrieves and decrypts the stored data from a specific unfinished session, allowing the user to resume gameplay from where they left off. The session ID must be obtained from `UserHasUnfinishedSession_Client()` response.

**Usage:**
```csharp
// First, get list of unfinished sessions
var sessionsResponse = await FunticoSDK.Instance.UserHasUnfinishedSession_Client();

if (sessionsResponse != null && sessionsResponse.SavedSessions.Count > 0)
{
    // Select session to reconnect (e.g., first one or let user choose)
    var session = sessionsResponse.SavedSessions[0];
    
    // Reconnect to selected session
    string sessionData = await FunticoSDK.Instance.ReconnectToUnfinishedSession_Client(session.Id);
    
    if (sessionData != null)
    {
        // Parse session data based on your game's structure
        var savedState = JsonConvert.DeserializeObject<GameState>(sessionData);
        
        // Restore room data
        currentRoomData = new RoomData()
        {
            EventId = session.SessionId,
            SessionOrMatchId = session.SaveSessionId
        };
        
        // Restore game state
        RestoreGame(savedState);
    }
}
```

---

### `CreateSession_Client`

Creates a new game session with custom data, most likely you would want to call it right after joining room, so in case when user can't successfully load scene, for example, he still will be able to reconnect.

**Signature:**
```csharp
public UniTask<SavedSessionResponse> CreateSession_Client(
    string json, 
    GameTypeEnum gameType, 
    string eventId, 
    string saveSessionId)
```

**Parameters:**
- `json` - JSON string containing custom session data
- `gameType` - Type of game session (see GameTypeEnum)
- `eventId` - Event/Room identifier (from RoomData.EventId)
- `saveSessionId` - Match/Session identifier (from RoomData.SessionOrMatchId)

**Returns:** `UniTask<SavedSessionResponse>` - Created session details (or null if failed)

**Description:**
Creates a new game session and stores encrypted custom data. This data can be retrieved if the session needs to be resumed later. The session is automatically tracked for reconnection.

**GameTypeEnum Values:**
- `Indirect_PVP = 0` - Asynchronous player vs player
- `Direct_PVP = 1` - Real-time player vs player
- `Tournament = 3` - Tournament mode
- `Rooms = 4` - Room/lobby based games
- `Practice = 5` - Practice/training mode
- `MultiplayerPvp = 6` - Real-time multiplayer PvP (server-authoritative)

**SavedSessionResponse Properties:**
- `Id` (string) - Unique session identifier
- `SessionId` (string) - Event/Room identifier
- `SaveSessionId` (string) - Match/Session identifier
- `GameType` (int) - Type of game
- `Data` (string) - Encrypted session data
- `Hash` (string) - Data integrity hash
- `ReconnectTime` (float) - Time available for reconnection

**Usage:**
```csharp
// After joining a room
RoomData roomData = await FunticoSDK.Instance.JoinRoom(roomGuid);

// Prepare session data
var sessionData = new 
{
    roomId = roomData.EventId,
    sessionId = roomData.SessionOrMatchId,
    startTime = DateTime.UtcNow,
    difficulty = "normal",
    customSettings = gameSettings
};

string json = JsonConvert.SerializeObject(sessionData);

// Create session
SavedSessionResponse sessionResponse = await FunticoSDK.Instance.CreateSession_Client(
    json,
    GameTypeEnum.Rooms,
    roomData.EventId,
    roomData.SessionOrMatchId
);

if (sessionResponse != null)
{
    Debug.Log($"Session created! ID: {sessionResponse.Id}");
    StartGame();
}
else
{
    Debug.LogError("Failed to create session");
}
```

**Important Notes:**
- Call after joining a room but before starting gameplay
- Store any data needed for session resumption
- Data is automatically encrypted using user-specific key
- Automatically tracked for reconnection
- Must provide eventId and saveSessionId from RoomData

---

### `UpdateSession_Client`

Updates an existing session with new data. You may want to use it if you want to have a reconnection feature.

**Signature:**
```csharp
public UniTask<bool> UpdateSession_Client(string json)
```

**Parameters:**
- `json` - JSON string containing updated session data

**Returns:** `UniTask<bool>` - `true` if session updated successfully, `false` otherwise

**Description:**
Updates the current session with new data. Use this to save game progress periodically or at checkpoints.

**Usage:**
```csharp
var updateData = new 
{
    currentScore = score,
    level = currentLevel,
    checkpoint = checkpointId,
    timestamp = DateTime.UtcNow
};

string json = JsonConvert.SerializeObject(updateData);
bool updated = await FunticoSDK.Instance.UpdateSession_Client(json);

if (updated)
{
    Debug.Log("Progress saved!");
}
```

**Important Notes:**
- Can be called multiple times during gameplay
- Overwrites previous session data
- Useful for checkpoint saves

---

### `CloseCurrentSession_Client`

⚠️ **This method will be called automatically, so you don't need to use it**

**Signature:**
```csharp
public void CloseCurrentSession_Client()
```

**Description:**
This method is not intended for manual use. Sessions are automatically closed when finishing a room session via `FinishRoomSession_Client`. Calling this manually will log a warning.

---

### `GetCurrentSessionEvents_Client`

Gets all recorded events from the current session.

**Signature:**
```csharp
public List<string> GetCurrentSessionEvents_Client()
```

**Returns:** `List<string>` - List of event JSON strings

**Description:**
Retrieves all events that were recorded during the current session using `RecordEvent_Client`.

**Usage:**
```csharp
List<string> events = FunticoSDK.Instance.GetCurrentSessionEvents_Client();

foreach (string eventJson in events)
{
    var eventData = JsonConvert.DeserializeObject<GameEvent>(eventJson);
    Debug.Log($"Event: {eventData.type} at {eventData.timestamp}");
}
```

---

### `ClearSessionEvents_Client`

Clears only the recorded event log; the session itself (if any) stays open.

**Signature:**
```csharp
public void ClearSessionEvents_Client()
```

**Description:**
Empties the list of events recorded via `RecordEvent_Client` without touching the session lifecycle. The Campaign module calls this automatically after a successful `CompleteCampaignLevel`, and `CompletePractice` after a successful practice result (the events were delivered in that submission). You normally don't need to call it manually — sessions closed via `FinishRoomSession_Client` clear the log as part of closing.

**Usage:**
```csharp
FunticoSDK.Instance.ClearSessionEvents_Client();
```

---

### `RecordEvent_Client`

Records a custom event during the game session, you need to use it, so we can restore user progression by proccessing those events.

**Signature:**
```csharp
public void RecordEvent_Client(string eventInfo)
```

**Parameters:**
- `eventInfo` - JSON string containing event information

**Description:**
Records a game event that can be retrieved later.

**Usage:**
```csharp
public void OnPowerUpUsed(string powerUpName)
{
    var eventData = new 
    {
        type = "powerup_used",
        powerup = powerUpName,
        timestamp = DateTime.UtcNow
    };
    
    FunticoSDK.Instance.RecordEvent_Client(JsonConvert.SerializeObject(eventData));
}
```

---

### `RecordCollected_Client`

Counts an item the player collected during the current run, such as a chest. The game only reports what was collected; what the player receives for it is set up on the platform.

**Signature:**
```csharp
public void RecordCollected_Client(string key, int count = 1)
```

**Parameters:**
- `key` - The reward key agreed for your game, for example `chest_1`. Other keys earn nothing.
- `count` - How many to add. Default: `1`.

**Usage:**
```csharp
public void OnChestCollected()
{
    FunticoSDK.Instance.RecordCollected_Client("chest_1");
}
```

**Important Notes:**
- Synchronous and local. The counts leave the client with the result of `FinishRoomSession_Client` or `ResultTournament_Client`, including when the run was lost (`isSuccess: false`).
- Each key has a limit per run. Agree it together with the key, so that a normal run cannot exceed it.
- The counts are saved with every `UpdateSession_Client` checkpoint and restored by `ReconnectToUnfinishedSession_Client`. Anything collected after the last checkpoint is rolled back with the rest of the run's progress.
- `CreateSession_Client` resets the counts, so create the session before the run can collect anything.
- A failed `FinishRoomSession_Client`, `ResultTournament_Client` or `CompletePractice` keeps the counts, so a retry still sends them. `CompleteCampaignLevel` does not send them: campaign rewards are set per level.
- A key can pay a fixed reward or a random one drawn by the server; the game never chooses the item. Each key is open for chosen modes (rooms, tournaments, practice).
- `GetRecentRewards` shows what the counts paid once the result is in.
- An empty key or a non-positive count logs an error and is ignored.

---

### `GetCurrentSessionCollected_Client`

Returns a copy of what the current run has collected so far, by reward key. Useful for a counter on the HUD or the results screen.

**Signature:**
```csharp
public Dictionary<string, int> GetCurrentSessionCollected_Client()
```

---

### `ClearSessionCollected_Client`

Clears the collected counts without touching the session lifecycle. You normally don't need it: delivering a result and creating a session both clear them.

**Signature:**
```csharp
public void ClearSessionCollected_Client()
```

---

## Server Session Methods

Use these methods in **dedicated server builds** (with SERVER or UNITY_SERVER defines).

The server session system uses a **session-based** approach: one session is created for all players in the match. The server manages the session lifecycle — creating it when the match starts, tracking player events, handling player disconnections, and closing the session when the match ends.

### `CreateSession_Server`

Creates a new server-side session for a multiplayer match.

**Signature:**
```csharp
public UniTask<bool> CreateSession_Server(string serverUrl, string sessionId, List<ServerUserData> playersInfo)
```

**Parameters:**
- `serverUrl` - URL of the game server hosting the match
- `sessionId` - Session/match identifier
- `playersInfo` - List of `ServerUserData` with information about all players in the match

**Returns:** `UniTask<bool>` - `true` if created successfully

**Description:**
Creates a new game session on the server for a multiplayer match. Registers all participating players and initializes event logs for each player. The session is identified by a server-assigned ID returned from the API.

**ServerUserData Properties:**
| Property | Type | Description |
|----------|------|-------------|
| `JoinKey` | `string` | Unique key used by the player to join the match |
| `FunticoUserId` | `int` | User ID in Funtico platform (same as `UserData.PlatformId`) |
| `SdkUserId` | `int` | User ID in SDK system (same as `UserData.UserId`) |
| `UserStatus` | `UserGameStatus` | Current game status of the user |

**UserGameStatus Enum:**
| Value | Code | Description |
|-------|------|-------------|
| `Leave` | 0 | Player left the session |
| `InGame` | 1 | Player is currently in game |
| `Finished` | 2 | Player has finished the game |

**Usage:**
```csharp
#if SERVER || UNITY_SERVER
var players = new List<ServerUserData>
{
    new ServerUserData
    {
        JoinKey = "player1-join-key",
        FunticoUserId = 101,
        SdkUserId = 201,
        UserStatus = UserGameStatus.InGame
    },
    new ServerUserData
    {
        JoinKey = "player2-join-key",
        FunticoUserId = 102,
        SdkUserId = 202,
        UserStatus = UserGameStatus.InGame
    }
};

bool created = await FunticoSDK.Instance.CreateSession_Server(
    "wss://game-server.example.com:7777",
    matchId,
    players
);

if (created)
{
    Debug.Log("Server session created for all players");
}
#endif
```

---

### `UserLeaveSession_Server`

Notifies the API that a user has left the current session.

**Signature:**
```csharp
public UniTask<bool> UserLeaveSession_Server(int platformUserId)
```

**Parameters:**
- `platformUserId` - User identifier in Funtico platform (same as `UserData.PlatformId`)

**Returns:** `UniTask<bool>` - `true` if the leave was recorded successfully

**Description:**
Reports that a player has disconnected or left the current game session. This is used to track player presence and handle leave scenario. The session itself remains active for the remaining players.

**Usage:**
```csharp
#if SERVER || UNITY_SERVER
public async void OnPlayerDisconnected(int platformUserId)
{
    bool success = await FunticoSDK.Instance.UserLeaveSession_Server(platformUserId);
    if (success)
    {
        Debug.Log($"Player {platformUserId} leave recorded");
    }
}
#endif
```

---

### `CloseCurrentSession_Server`

Closes the current server session.

**Signature:**
```csharp
public UniTask<bool> CloseCurrentSession_Server()
```

**Returns:** `UniTask<bool>` - `true` if session closed successfully

**Description:**
This method is not intended for manual use. Sessions are automatically closed when finishing a room session via `FinishRoomSession_Server`. Calling this manually will log a warning.

---

### `GetCurrentSessionEvents_Server`

Gets all recorded events for a user's session.

**Signature:**
```csharp
public List<string> GetCurrentSessionEvents_Server(int platformUserId)
```

**Parameters:**
- `platformUserId` - User identifier in Funtico platform (same as `UserData.PlatformId`)

**Returns:** `List<string>` - List of event JSON strings

**Description:**
Retrieves all events recorded for a specific user's session.

**Usage:**
```csharp
#if SERVER || UNITY_SERVER
List<string> events = FunticoSDK.Instance.GetCurrentSessionEvents_Server(platformUserId);
foreach (var eventJson in events)
{
    ProcessEvent(eventJson);
}
#endif
```

---

### `RecordEvent_Server`

Records an event for a user's session on the server.

**Signature:**
```csharp
public void RecordEvent_Server(int platformUserId, string eventInfo)
```

**Parameters:**
- `platformUserId` - User identifier in Funtico platform (same as `UserData.PlatformId`)
- `eventInfo` - JSON string containing event data

**Description:**
Records a game event for a specific user's session on the server.

**Usage:**
```csharp
#if SERVER || UNITY_SERVER
var eventData = new 
{
    type = "player_action",
    action = "jump",
    position = playerPosition,
    timestamp = DateTime.UtcNow
};

FunticoSDK.Instance.RecordEvent_Server(
    platformUserId, 
    JsonConvert.SerializeObject(eventData)
);
#endif
```

---

## Hall of Fame Methods

### `GetHallOfFame`

Gets the global or monthly Hall of Fame leaderboard with optional game mode filtering. For `Monthly`, an arbitrary past month can be requested via `year`/`month`.

**Signature:**
```csharp
public UniTask<HallOfFameResponse> GetHallOfFame(
    HallOfFamePeriodMode mode, 
    int page, 
    int limit,
    HallOfFameGameModeFilter gameMode,
    int? year = null,
    int? month = null)
```

**Parameters:**
- `mode` - Period filter (`HallOfFamePeriodMode.Global` or `HallOfFamePeriodMode.Monthly`)
- `page` - Page number for pagination (1-based)
- `limit` - Maximum items per page
- `gameMode` - Game mode filter (`HallOfFameGameModeFilter.All`, `HallOfFameGameModeFilter.SpecialTournament`, `HallOfFameGameModeFilter.Rooms`, or `HallOfFameGameModeFilter.Practice`)
- `year` - Calendar year to rank. `null` falls back to the current UTC year. Ignored when `mode` is `Global`.
- `month` - Calendar month to rank, 1-12. `null` falls back to the current UTC month. Ignored when `mode` is `Global`.

**Returns:** `UniTask<HallOfFameResponse>` - Leaderboard response containing player entries, pagination details, and the current player entry.

**Throws:** `ArgumentOutOfRangeException` if `month` is outside 1-12.

**Notes on month switching:**
- `year` and `month` default independently. Passing only `month: 12` in January 2027 resolves to **December 2027**, not December 2026 — pass both values whenever you step outside the current month.
- The response does not echo the period it was built from, so the game must keep its own "currently selected month" state and pass it into every call, including subsequent pages.
- There is no lower bound on the server. Requesting a month before the game shipped returns an empty leaderboard rather than an error — clamp the range in your own switcher UI.
- `GetHallOfFameDistribution` always returns the **current** prize tiers, not the tiers that were active in a past month.

**Usage:**
```csharp
// Current month
HallOfFameResponse response = await FunticoSDK.Instance.GetHallOfFame(
    HallOfFamePeriodMode.Monthly,
    page: 1,
    limit: 10,
    HallOfFameGameModeFilter.Rooms
);

// A specific past month
HallOfFameResponse july = await FunticoSDK.Instance.GetHallOfFame(
    HallOfFamePeriodMode.Monthly,
    page: 1,
    limit: 10,
    HallOfFameGameModeFilter.Rooms,
    year: 2026,
    month: 7
);

if (response != null)
{
    Debug.Log($"Total Players in Hall of Fame: {response.TotalPlayers}");
    foreach (var player in response.Leaderboard)
    {
        Debug.Log($"#{player.Rank} {player.DisplayName} — Points: {player.TotalPoints}");
    }
}
```

---

### `GetHallOfFameDistribution`

Gets the prize pool distribution tiers for monthly/ongoing leaderboards.

**Signature:**
```csharp
public UniTask<HOFViewModel> GetHallOfFameDistribution()
```

**Returns:** `UniTask<HOFViewModel>` - Distribution list showing place ranges and rewarded prizes.

**Usage:**
```csharp
HOFViewModel distribution = await FunticoSDK.Instance.GetHallOfFameDistribution();

if (distribution != null)
{
    foreach (var item in distribution.Items)
    {
        string range = string.IsNullOrEmpty(item.Range) ? item.Place.ToString() : item.Range;
        Debug.Log($"Place range: {range}");
        foreach (var prize in item.Prizes)
        {
            Debug.Log($"  Prize: {prize.Amount} (Sprite available)");
        }
    }
}
```

---

## Campaign Methods

The Campaign module provides a linear single-player level progression: levels unlock one after another, each completion is graded with stars **computed server-side** from the metrics you submit, and rewards are granted automatically.

### `GetCampaignAvailability`

Checks whether a campaign is configured for this game.

**Signature:**
```csharp
public UniTask<CampaignAvailabilityResponse> GetCampaignAvailability(bool useCache = true)
```

**Parameters:**
- `useCache` - If `true`, returns cached data when available; if `false`, always fetches fresh data from server

**Returns:** `UniTask<CampaignAvailabilityResponse>` - Campaign availability info

**CampaignAvailabilityResponse Properties:**
- `IsAvailable` (bool) - Whether a campaign exists for this game
- `LevelCount` (int) - Total number of levels
- `MaxStars` (int) - Maximum stars obtainable across the whole campaign

**Usage:**
```csharp
CampaignAvailabilityResponse availability = await FunticoSDK.Instance.GetCampaignAvailability();

if (availability.IsAvailable)
{
    ShowCampaignButton($"Campaign: {availability.LevelCount} levels");
}
```

---

### `GetCachedCampaignAvailability`

Gets cached campaign availability instantly without any network call.

**Signature:**
```csharp
public CampaignAvailabilityResponse GetCachedCampaignAvailability()
```

**Returns:** `CampaignAvailabilityResponse` - Cached availability (or null if not fetched yet)

---

### `GetCampaignLevels`

Gets the full level list with the player's per-level progress.

**Signature:**
```csharp
public UniTask<CampaignLevelsResponse> GetCampaignLevels(bool useCache = true)
```

**Parameters:**
- `useCache` - If `true`, returns cached data when available; if `false`, always fetches fresh data from server

**Returns:** `UniTask<CampaignLevelsResponse>` - Level list with progress summary

**CampaignLevelsResponse Properties:**
- `IsAvailable` (bool) - Whether the campaign is available (empty campaign returns `false` with an empty `Levels` list)
- `TotalLevels` (int) - Total number of levels
- `CompletedLevels` (int) - Levels the player has completed
- `TotalStarsEarned` (int) - Stars the player has earned so far
- `MaxStars` (int) - Maximum obtainable stars
- `Levels` (List\<CampaignLevelDto\>) - Ordered level list

**CampaignLevelDto Properties:**
- `LevelId` (Guid) - Level unique identifier
- `Order` (int) - Position in the campaign
- `Name` (string) - Level display name
- `Description` (string) - Optional description
- `Status` (int) - Raw status (0=Locked, 1=Unlocked, 2=Completed) — use `GetStatus()` for the typed `CampaignLevelStatus` enum
- `BestStars` (int) - Best star result on this level
- `BestMetrics` (Dictionary\<string, double\>) - Metrics of the best attempt (or null)
- `LevelJsonData` (string) - Game-defined level config JSON. **Null while the level is Locked**
- `StarRulesJson` (string) - Star grading rules JSON. **Null while the level is Locked**
- `MinDurationSeconds` (int) - Minimum legal completion time
- `ConfigVersion` (int) - Level config version
- `Rewards` (List\<CampaignReward\>) - Rewards with their `RequiredStars` thresholds
- `CompletedAt` (DateTime?) - When the level was first completed (or null)

**CampaignReward Properties:**
- `Type` (string) - What kind of reward this is, as the backend names it
- `Amount` (double) - How many/how much is granted
- `ItemId` (long?) - The platform item granted, when the reward is an item
- `RequiredStars` (int) - Minimum stars the completing run must earn for this reward
- `Name` (string) - Display name, when configured
- `ImageUrl` (string) - Artwork URL, when configured. For shards it is the whole item's picture, as on funtico.com
- `IsShard` (bool) - `true` when the reward is shards of the item (`ItemId`), not the item itself. 100 shards make one item
- `Quantity` (int?) - How many the player gets, for display (for example `10` for 10 shards). `null` means `Amount`

**Shard rewards:** draw `ShardBadge.Sprite` (namespace `FunticoGamesSDK.AssetsProvider`, the Funtico shard badge) in a corner of the reward's picture and show the count as `x{Quantity ?? Amount}`:

```csharp
using FunticoGamesSDK.AssetsProvider;

var count = reward.Quantity ?? (int)reward.Amount;
shardBadgeImage.gameObject.SetActive(reward.IsShard);
if (reward.IsShard) shardBadgeImage.sprite = ShardBadge.Sprite;
countText.text = count > 1 ? $"x{count}" : "";
```

**Usage (level select rendering):**
```csharp
CampaignLevelsResponse campaign = await FunticoSDK.Instance.GetCampaignLevels();

Debug.Log($"Progress: {campaign.CompletedLevels}/{campaign.TotalLevels}, stars {campaign.TotalStarsEarned}/{campaign.MaxStars}");

foreach (var level in campaign.Levels)
{
    switch (level.GetStatus())
    {
        case CampaignLevelStatus.Locked:
            RenderLockedLevel(level.Order, level.Name);
            break;
        case CampaignLevelStatus.Unlocked:
            RenderPlayableLevel(level.Order, level.Name, stars: 0);
            break;
        case CampaignLevelStatus.Completed:
            RenderPlayableLevel(level.Order, level.Name, stars: level.BestStars);
            break;
    }
}
```

---

### `GetCachedCampaignLevels`

Gets cached campaign levels instantly without any network call.

**Signature:**
```csharp
public CampaignLevelsResponse GetCachedCampaignLevels()
```

**Returns:** `CampaignLevelsResponse` - Cached levels (or null if not fetched yet)

---

### `GetCampaignLevelConfig<T>`

Deserializes a level's `LevelJsonData` into your game-defined config type.

**Signature:**
```csharp
public T GetCampaignLevelConfig<T>(CampaignLevelDto level)
```

**Parameters:**
- `level` - Level DTO from `GetCampaignLevels`

**Returns:** `T` - Deserialized level config

**Description:**
Convenience wrapper around `JsonConvert.DeserializeObject<T>(level.LevelJsonData)`. Throws `InvalidOperationException` with a clear message if the level is locked (`LevelJsonData` is null) — check `GetStatus()` before calling.

**Usage:**
```csharp
public class MyLevelConfig
{
    public int EnemyCount { get; set; }
    public float TimeLimit { get; set; }
    public string TilemapId { get; set; }
}

if (level.GetStatus() != CampaignLevelStatus.Locked)
{
    MyLevelConfig config = FunticoSDK.Instance.GetCampaignLevelConfig<MyLevelConfig>(level);
    BuildLevel(config);
}
```

---

### `GetCampaignStarRules`

Parses a level's `StarRulesJson` for displaying star requirements in UI.

**Signature:**
```csharp
public CampaignStarRules GetCampaignStarRules(CampaignLevelDto level)
```

**Parameters:**
- `level` - Level DTO from `GetCampaignLevels`

**Returns:** `CampaignStarRules` - Parsed rules, or `null` if the level is locked (rules hidden) or the JSON is unparsable

**CampaignStarRules Properties:**
- `Win` (List\<CampaignStarRuleCondition\>) - Conditions required to win the level at all
- `Stars` (List\<CampaignStarTier\>) - Per-star condition tiers (`Star` number + its `Conditions`)

**CampaignStarRuleCondition Properties:**
- `Metric` (string) - Metric name the condition applies to
- `Op` (string) - Comparison operator
- `Value` (double) - Threshold value

**Usage:**
```csharp
CampaignStarRules rules = FunticoSDK.Instance.GetCampaignStarRules(level);

if (rules != null)
{
    foreach (var tier in rules.Stars)
    {
        string conditions = string.Join(" AND ", tier.Conditions.Select(c => $"{c.Metric} {c.Op} {c.Value}"));
        Debug.Log($"{tier.Star} star(s): {conditions}");
    }
}
```

---

### `StartCampaignLevel`

Starts an attempt on an unlocked level.

**Signature:**
```csharp
public UniTask<StartLevelResponse> StartCampaignLevel(Guid levelId)
```

**Parameters:**
- `levelId` - Level unique identifier (`CampaignLevelDto.LevelId`)

**Returns:** `UniTask<StartLevelResponse>` - Attempt data (or null if failed; error details shown via IErrorHandler)

**StartLevelResponse Properties:**
- `AttemptId` (Guid) - Attempt identifier (used internally by `CompleteCampaignLevel`)
- `LevelId` (Guid) - Level being attempted
- `ConfigVersion` (int) - Config version this attempt was started against
- `StartedAt` (DateTime) - Server-side start timestamp

**Description:**
Creates a server-side attempt and tracks it inside the SDK. Call it right before gameplay begins — the server enforces a minimum completion time (`MinDurationSeconds`) counted from this call. Starting a new attempt replaces the previously tracked one.

**Usage:**
```csharp
StartLevelResponse attempt = await FunticoSDK.Instance.StartCampaignLevel(level.LevelId);

if (attempt != null)
{
    StartGameplay(level);
}
```

---

### `GetActiveCampaignAttempt`

Gets the attempt currently tracked by the SDK.

**Signature:**
```csharp
public StartLevelResponse GetActiveCampaignAttempt()
```

**Returns:** `StartLevelResponse` - Tracked attempt (or null if none is active)

---

### `AbandonCampaignAttempt`

Clears the tracked attempt locally (no server call).

**Signature:**
```csharp
public void AbandonCampaignAttempt()
```

**Description:**
Use when the player quits a level without finishing. Local-only — the server-side attempt simply expires.

---

### `CompleteCampaignLevel`

Completes the tracked attempt and submits gameplay metrics.

**Signature:**
```csharp
public UniTask<CompleteLevelResponse> CompleteCampaignLevel(Dictionary<string, double> metrics, IList<QuestFact> facts = null)
```

**Parameters:**
- `metrics` - Flat metric dictionary describing the play-through: **1-32 entries, key length 1-64, finite values. Fractional values are legal** (do not round or truncate)
- `facts` - Optional: quest facts of this level (see [`ReportQuestFacts`](#reportquestfacts)), signed together with the result. Invalid facts are left out with a logged error; the result itself is still sent

**Returns:** `UniTask<CompleteLevelResponse>` - Result (or null on failure — validation error, no active attempt, or network/server error)

**CompleteLevelResponse Properties:**
- `IsWin` (bool) - Whether the win conditions were met. **Losing is a normal response** (`IsWin=false`, `Stars=0`), not an error
- `Stars` (int) - Stars earned this attempt (computed server-side)
- `BestStars` (int) - Best stars on this level after this attempt
- `IsNewBest` (bool) - Whether this attempt set a new best
- `LevelCompletedFirstTime` (bool) - Whether this was the first completion of the level
- `UnlockedLevelId` (Guid?) - The next level unlocked by this completion (or null)
- `Rewards` (List\<CampaignReward\>) - Rewards from this completion
- `RewardsGranted` (bool) - Whether rewards were actually granted
- `TotalLevels` / `CompletedLevels` / `TotalStarsEarned` / `MaxStars` (int) - Updated campaign progress summary

**Description:**
Encrypts the metrics payload (AES + HMAC, keyed on the attempt id and the game's private key) and submits it. Stars are computed **server-side** from your metrics and the level's star rules — the client never decides stars. On success the tracked attempt is cleared, the availability/levels caches are invalidated so the next `GetCampaignLevels` reflects new statuses, and the recorded client-session event log is cleared (the events were delivered in this submission; the client session itself stays open). On failure the attempt is kept **only for network/5xx errors** so the call may be retried; if the server responds with `AttemptNotFound` or `CompletionTooFast` the server-side attempt is dead, so the SDK clears the tracked attempt automatically — start a new attempt with `StartCampaignLevel` instead of retrying.

**Usage:**
```csharp
public async void OnLevelFinished(bool reachedExit, int coins, float timeSeconds, double accuracy)
{
    var metrics = new Dictionary<string, double>
    {
        ["reachedExit"] = reachedExit ? 1 : 0,
        ["coins"] = coins,
        ["timeSeconds"] = timeSeconds, // fractional values are legal
        ["accuracy"] = accuracy
    };

    CompleteLevelResponse result = await FunticoSDK.Instance.CompleteCampaignLevel(metrics);

    if (result == null)
    {
        // Attempt kept only for network/5xx errors (may retry);
        // cleared automatically for AttemptNotFound/CompletionTooFast (start a new attempt)
        if (FunticoSDK.Instance.GetActiveCampaignAttempt() != null)
            ShowRetryButton();
        else
            ShowError("Failed to submit result");
        return;
    }

    if (result.IsWin)
    {
        ShowWinScreen(result.Stars, result.IsNewBest);
        if (result.UnlockedLevelId.HasValue)
            Debug.Log($"Unlocked next level: {result.UnlockedLevelId}");
    }
    else
    {
        ShowLoseScreen(); // normal outcome, not an error
    }

    // Refresh level select — caches were invalidated automatically
    var campaign = await FunticoSDK.Instance.GetCampaignLevels();
    RenderLevelSelect(campaign);
}
```

**Important Notes:**
- Requires a preceding `StartCampaignLevel` in the same session — logs an error and returns null otherwise
- Payload is AES-encrypted + HMAC-signed automatically — never pre-aggregate or fake metrics client-side
- Completing faster than the level's `MinDurationSeconds` is rejected by the server (`CompletionTooFast`)
- On failure the tracked attempt is kept **only for network/5xx errors**; on `AttemptNotFound` or `CompletionTooFast` it is cleared automatically (the server-side attempt is dead — retrying would fail forever)
- On success the recorded client-session events (`RecordEvent_Client`) are cleared via `ClearSessionEvents_Client` — they were delivered with this submission; the client session itself is untouched
- Server-side errors (`CampaignNotAvailable`, `LevelLocked`, `AttemptNotFound`, `InvalidSignature`, `InvalidMetrics`, `CompletionTooFast`) surface through your `IErrorHandler`

---

## Inventory Methods

The Inventory module reads the items the player owns on the Funtico platform. Items are granted by the platform (prizes, rewards, the shop), never by the game client. The only way the client changes the inventory is to exchange items by the rules your studio configured for the game: **recipes** (`CraftItem`: fixed inputs into fixed outputs) and **fusions** (`FuseItems`: copies the player picks into one random result). Read the rules with `GetRecipes`.

### `GetInventory`

Gets the player's items.

**Signature:**
```csharp
public UniTask<InventoryResponse> GetInventory(bool includeOtherItems = false)
```

**Parameters:**
- `includeOtherItems` - If `false` (default), returns only items that belong to this game; if `true`, also returns platform-wide items and other games' consumables

**Returns:** `UniTask<InventoryResponse>` - The player's items (or null on failure; see `GetLastInventoryError`)

**InventoryResponse Properties:**
- `Items` (List\<InventoryItem\>) - One entry per catalog item, with all of the player's copies folded together (empty when the player owns nothing)

**InventoryItem Properties:**
- `ItemId` (long) - Platform catalog id of the item (the same id prizes and entry fees use)
- `GameItemId` (string) - Your studio's own key for the item, as set in the item catalog (or null)
- `Name` / `Description` / `ImageUrl` (string) - Display data
- `Count` (int) - Number of copies the player holds; for a shard entry, the number of shards
- `UserItemIds` (List\<long\>) - Ids of the individual copies (or shards)
- `IsShard` (bool) - `true` when the entry is shards of the item, not whole copies (100 shards make one copy); shards come as their own entry after the whole copies of the same item. Draw `ShardBadge.Sprite` over `ImageUrl`, as for campaign shard rewards
- `IsConsumable` / `IsInfinity` / `IsSellable` (bool) - Item flags from the catalog
- `IsGameItem` (bool) - `true` when the item belongs to this game (always `true` unless `includeOtherItems` is set)
- `Rarity` (string) - Rarity name, e.g. `"Rare"` (or null)
- `PropertiesJson` (string) - The item's catalog properties as a JSON object string, shaped by your studio (or null) — parse it with `GetInventoryItemProperties<T>`
- `BaseStatsJson` (string) - The item's base stats as entered in the catalog, as a JSON string (or null)
- `Copies` (List\<InventoryItemCopy\>) - Per-copy stats of an infinity item (empty for other items)

**InventoryItemCopy Properties:**
- `UserItemId` (long) - Id of the copy
- `StatsJson` (string) - Stats the copy has accumulated, as a JSON string (`"[]"` when none yet)

**Description:**
Always calls the server (the result is not cached), so call it again after the player may have received items. Failures are logged and do not show an `IErrorHandler` popup — check `GetLastInventoryError` and decide in your UI.

**Usage:**
```csharp
InventoryResponse inventory = await FunticoSDK.Instance.GetInventory();

if (inventory == null)
{
    InventoryErrorResponse error = FunticoSDK.Instance.GetLastInventoryError();
    HandleInventoryError(error); // see GetLastInventoryError
    return;
}

foreach (InventoryItem item in inventory.Items)
{
    Debug.Log($"{item.Name} x{item.Count} (key: {item.GameItemId}, rarity: {item.Rarity})");
}
```

---

### `GetLastInventoryError`

Gets the reason the last `GetInventory`, `GetRecipes`, `CraftItem` or `FuseItems` call failed.

**Signature:**
```csharp
public InventoryErrorResponse GetLastInventoryError()
```

**Returns:** `InventoryErrorResponse` - `Error` (string code) and `Message` (human-readable, may change), or null if the last call succeeded

**Error codes (`InventoryErrorCodes`):**
- `NotLinked` - The player is not linked to a Funtico account
- `ReloginRequired` - The player's Funtico session belongs to another game or has expired. Log in to this game again (`Authentication` with a fresh platform token), then retry
- `PlatformUnavailable` - The Funtico platform is temporarily unavailable. Retry later
- `InvalidRequest` - A field of a craft or fusion is missing or malformed, for example the id or the idempotency key
- `UnknownRule` - The game has no recipe or fusion with that key
- `KeyReused` - The idempotency key was already used for a different action. Use a new key
- `WrongItems` - The copies passed to `FuseItems` do not fit the fusion: not the player's, not eligible, or the wrong count
- `Misconfigured` - The game's recipes or fusions are set up wrong. Not something the player can fix
- `Unauthorized` - Set by the SDK: the player is not authenticated. Call `Authentication` first
- `RequestFailed` - Set by the SDK: no connection, timeout, or an unexpected response. `Message` has the details

**Usage:**
```csharp
void HandleInventoryError(InventoryErrorResponse error)
{
    switch (error?.Error)
    {
        case InventoryErrorCodes.ReloginRequired:
        case InventoryErrorCodes.Unauthorized:
            RequestLogin(); // then FunticoSDK.Instance.Authentication(newPlatformToken) and retry
            break;
        case InventoryErrorCodes.NotLinked:
            ShowMessage("Link your Funtico account to see your items.");
            break;
        default: // PlatformUnavailable, RequestFailed
            ShowRetryButton();
            break;
    }
}
```

---

### `GetInventoryItemProperties<T>`

Deserializes an item's `PropertiesJson` into your game-defined type.

**Signature:**
```csharp
public T GetInventoryItemProperties<T>(InventoryItem item)
```

**Parameters:**
- `item` - Item from `GetInventory`

**Returns:** `T` - Deserialized properties, or `default` (null for classes) if the item has no `PropertiesJson`

**Description:**
Convenience wrapper around `JsonConvert.DeserializeObject<T>(item.PropertiesJson)`. Throws a `JsonException` naming the item if the JSON cannot be read as `T`.

**Usage:**
```csharp
public class MyItemProperties
{
    public MyGameProperties Game { get; set; }
}

public class MyGameProperties
{
    public string Slot { get; set; }
    public int Level { get; set; }
}

MyItemProperties props = FunticoSDK.Instance.GetInventoryItemProperties<MyItemProperties>(item);
if (props?.Game != null)
{
    EquipToSlot(props.Game.Slot, item);
}
```

---

### `GetRecipes`

Gets the crafting recipes and fusions configured for your game. Read them to build the crafting screen instead of hardcoding them.

**Signature:**
```csharp
public UniTask<RecipesResponse> GetRecipes()
```

**Returns:** `UniTask<RecipesResponse>` - `Recipes` (List\<CraftRecipe\>) and `Fusions` (List\<FusionRecipe\>), or null on failure (see `GetLastInventoryError`)

**CraftRecipe Properties:**
- `Key` (string) - Pass it to `CraftItem`
- `Name` (string) - Display name (or null)
- `HasId` (bool) - `true` when the item keys contain `{id}`, so `CraftItem` needs an id
- `Inputs` / `Outputs` (List\<CraftRecipeItem\>) - `Item` (string) and `Amount` (int) lines: what the recipe takes and what it gives. `Item` is your studio's item key and may contain the placeholder `{id}`, which `CraftItem` fills with the id you pass: `sg_shard_{id}` with the id `laser_pulse` is `sg_shard_laser_pulse`

**FusionRecipe Properties:**
- `Key` (string) - Pass it to `FuseItems`
- `Name` (string) - Display name (or null)
- `Need` (int) - How many copies one fusion takes
- `Inputs` (List\<string\>) - Your studio's item keys a picked copy may be of
- `Results` (List\<string\>) - Your studio's item keys the random result may be

**Description:**
Always calls the server (nothing is cached): read it when the crafting screen opens.

---

### `CraftItem`

Crafts by a fixed recipe: takes the recipe's `Inputs` from the player and gives its `Outputs`.

**Signature:**
```csharp
public UniTask<CraftResult> CraftItem(string recipe, string id = null, string idempotencyKey = null)
```

**Parameters:**
- `recipe` - `CraftRecipe.Key`
- `id` - Fills `{id}` in the recipe's item keys: 1-48 characters of `a-z`, `0-9` and `_`. `null` for a recipe whose `HasId` is `false`
- `idempotencyKey` - Optional: 8-64 characters of `A-Z a-z 0-9 _ . : -`. Calls with the same key are one action, done at most once. `null`: the SDK generates a new key for this call

**Returns:** `UniTask<CraftResult>` - The outcome (see `CraftResult` below), or null on failure (see `GetLastInventoryError`)

---

### `FuseItems`

Fuses copies the player picked: takes them and gives one random item of the fusion's `Results`.

**Signature:**
```csharp
public UniTask<CraftResult> FuseItems(string fusion, IEnumerable<long> userItemIds, string idempotencyKey = null)
```

**Parameters:**
- `fusion` - `FusionRecipe.Key`
- `userItemIds` - Exactly `Need` copy ids, each once, from `InventoryItem.UserItemIds` of items whose `GameItemId` is in the fusion's `Inputs`. Copies that do not fit (not the player's, not eligible, the wrong count) fail with `WrongItems`
- `idempotencyKey` - As for `CraftItem`

**Returns:** `UniTask<CraftResult>` - The outcome (see `CraftResult` below), or null on failure (see `GetLastInventoryError`)

---

### `CraftResult`

`CraftItem` and `FuseItems` return a `CraftResult` whenever the server decided, or has not decided yet. A refusal is a normal result, not a failure: the method returns null only when there is no outcome, and `GetLastInventoryError` then says why.

**CraftResult Properties:**
- `Status` (string) - See `CraftStatus`:
  - `Succeeded` - Done. `Burned` lists what was taken, `Granted` what the player received
  - `Pending` - Not confirmed yet. Call again with the same arguments and the same `IdempotencyKey` until the status is `Succeeded` or `Refused`. Nothing is lost or given twice
  - `Refused` - Nothing changed; `Reason` says why. A new attempt needs a new key
- `Replayed` (bool) - `true` when this answer repeats an earlier call made with the same key
- `Burned` / `Granted` (List\<CraftResultItem\>) - `GameItemId` (string) and `UserItemIds` (List\<long\>) per item: the copies taken or given. Empty unless `Succeeded`
- `Reason` (string) - Why a refused action was refused, as a machine-readable string, for example `not_enough_items`, `item_locked`, `unknown_game_item_id`, `max_supply_reached` (or null). Branch on it, never on `Message`
- `Message` (string) - Human-readable detail (or null)
- `OperationId` (string) - Id of the action. Quote it when reporting a problem
- `IdempotencyKey` (string) - The key this call used: yours, or the one the SDK generated

**Retrying:** Repeating the same action with the same key is always safe: it happens at most once, and a repeat answers with the first outcome (`Replayed: true`).
- On `Pending`, call again with `result.IdempotencyKey`
- When the call fails without an outcome (`RequestFailed`, `PlatformUnavailable`), you cannot tell whether it happened. To retry it with the same key, pass your own key and keep it until you get an outcome
- After `Refused`, or to do the action once more (a second blueprint), use a new key, or pass `null`

`GetInventory` is never cached, so call it after a `Succeeded` result to show the new items.

**Usage:**
```csharp
// Calls again with the same key while the outcome is Pending. A failed retry keeps the Pending result.
async UniTask<CraftResult> Settle(CraftResult result, Func<string, UniTask<CraftResult>> again)
{
    for (int attempt = 1; result?.Status == CraftStatus.Pending && attempt <= 5; attempt++)
    {
        await UniTask.Delay(TimeSpan.FromSeconds(attempt));
        CraftResult next = await again(result.IdempotencyKey);
        if (next == null)
            break;
        result = next;
    }
    return result;
}

RecipesResponse rules = await FunticoSDK.Instance.GetRecipes();
if (rules == null)
{
    HandleInventoryError(FunticoSDK.Instance.GetLastInventoryError());
    return;
}

// 1. Craft a blueprint from the shards of one part.
CraftRecipe blueprint = rules.Recipes.Find(r => r.Key == "blueprint");
string partId = "laser_pulse";
CraftResult crafted = await Settle(
    await FunticoSDK.Instance.CraftItem(blueprint.Key, partId),
    key => FunticoSDK.Instance.CraftItem(blueprint.Key, partId, key));

if (crafted == null)
    HandleInventoryError(FunticoSDK.Instance.GetLastInventoryError());
else if (crafted.Status == CraftStatus.Succeeded)
    ShowReceived(crafted.Granted);                  // sg_bp_laser_pulse
else if (crafted.Status == CraftStatus.Refused)
    ShowRefusal(crafted.Reason, crafted.Message);   // e.g. "not_enough_items"
else
    ShowTryLater();                                 // still Pending: retry later with crafted.IdempotencyKey

// 2. Fuse 4 copies the player picked from the inventory.
FusionRecipe fusion = rules.Fusions.Find(f => f.Key == "rare_to_epic");
InventoryResponse inventory = await FunticoSDK.Instance.GetInventory();
if (inventory == null)
    return;

List<long> picked = inventory.Items
    .Where(item => fusion.Inputs.Contains(item.GameItemId))
    .SelectMany(item => item.UserItemIds)
    .Take(fusion.Need)                              // in your game: the copies the player selected
    .ToList();

CraftResult fused = await Settle(
    await FunticoSDK.Instance.FuseItems(fusion.Key, picked),
    key => FunticoSDK.Instance.FuseItems(fusion.Key, picked, key));

if (fused?.Status == CraftStatus.Succeeded)
    ShowReceived(fused.Granted);                    // one random item of fusion.Results
else if (fused == null && FunticoSDK.Instance.GetLastInventoryError()?.Error == InventoryErrorCodes.WrongItems)
    PickAgain(await FunticoSDK.Instance.GetInventory()); // the picked copies no longer fit
```

**Important Notes:**
- Failures are logged and do not show an `IErrorHandler` popup, like the other Inventory methods
- `GetLastInventoryError` is cleared by every call that returns an outcome, including `Refused`

---

### `GetRecentRewards`

Gets the player's latest rewards in this game, newest first: what runs (`RecordCollected_Client`), campaign levels and arena runs paid.

**Signature:**
```csharp
public UniTask<RecentRewardsResponse> GetRecentRewards(int limit = 20, DateTime? since = null)
```

**Parameters:**
- `limit` - How many to return, 1-100. Default: `20`.
- `since` - Only rewards created at or after this time (UTC), for example when the run started. Default: all.

**Returns:** `UniTask<RecentRewardsResponse>` - The rewards, or `null` on failure

**RecentReward Properties:**
- `Id` (Guid) - Unique id of the reward
- `Source` (string) - `Room`, `Tournament`, `Practice`, `Campaign` or `Arena`
- `RunId` (string) - The run it belongs to
- `Key` (string) - The collected key or reward table that produced it; for a Community Goal, the reward bracket
- `Status` (string) - See `RecentRewardStatus`: `Queued` (on its way), `Delivered`, `Empty` (a random draw that paid nothing), `Refused`, `Failed`
- `Items` (List<RecentRewardItem>) - `ItemId`, `GameItemId`, `Name`, `ImageUrl`, `Amount`. Empty for an `Empty` draw
- `CreatedAt` (DateTime) / `DeliveredAt` (DateTime?) - UTC
- `Delayed` (bool) - `true` for a `Queued` reward that was asked to be sent later (a daily limit or a pause between rewards): it is still on its way and is sent again by itself. `false` while it is simply being sent
- `RetryAt` (DateTime?) - For a `Queued` reward: when the next delivery try is due (UTC); null when none is scheduled

**Description:**
Rewards are paid by the server after the result is accepted; a reward that could not reach the platform yet stays `Queued` and is delivered later, at the latest on the player's next login. The list never shows a result the platform has not accepted.

**Usage:**
```csharp
DateTime runStarted = DateTime.UtcNow;
// ... play the run, then submit the result ...
await FunticoSDK.Instance.FinishRoomSession_Client(eventId, sessionId, score);

RecentRewardsResponse recent = await FunticoSDK.Instance.GetRecentRewards(since: runStarted);
if (recent != null)
{
    foreach (RecentReward reward in recent.Rewards)
        foreach (RecentRewardItem item in reward.Items)
            ShowFromYourRun(item.GameItemId, item.Name, item.ImageUrl, item.Amount);
}

// The items themselves: refresh the inventory once something was delivered.
if (recent?.Rewards.Exists(r => r.Status == RecentRewardStatus.Delivered) == true)
    await FunticoSDK.Instance.GetInventory();
```

**Important Notes:**
- Always calls the server; nothing is cached
- `Source` `Arena` rewards arrive when an arena run finishes, which can happen while the player is away (an unanswered fight times out)

---

## Ghost Matchmaking Methods

The Ghost module is asynchronous matchmaking: instead of a live opponent, the player fights a stored copy ("ghost") of another player's ship, or a bot. The game uploads the player's own ship as a JSON string that neither the SDK nor the server interprets, and other players fight it while the player is away. The game plays each fight locally and reports the outcome once; ratings are kept per pool and per season.

A typical flow:
1. `GetGhostPools` - read the pool keys, their attributes and the player's rating
2. For pools with `HasRun`: `GetGhostRun` to resume, or `StartGhostRun`
3. `FindGhostOpponent` - get a match with the opponent's ship (optionally storing the player's ship in the same call)
4. Play the fight, then `ReportGhostResult` with the match id
5. Repeat 3-4 until the run finishes
6. In the menu: `GetGhostReportSummary` ("your ship won 12 fights while you were away"), `GetGhostHistory` and `GetGhostLeaderboard` (the season ranking)

**Paid pools.** A pool whose `Entry` is set charges an entry in PLAYR for each run:
- Show `pool.Entry.DisplayPrice` before the player enters
- `StartGhostRun` charges the entry once per run. Calling it again resumes the same run and never charges again
- After the charge, show `run.Entry.Amount` and `run.Entry.BalanceAfter`
- `AbandonGhostRun` before the run got its first opponent refunds the entry: the run's `Entry.Status` becomes `"Refunded"`. Once an opponent was issued there is no refund
- `InsufficientFunds`, `KycRequired` and `EntryUnavailable` mean nothing was charged and no run started. `PaymentPending` means the payment is not confirmed yet: call `StartGhostRun` again later; until then `FindGhostOpponent` fails with `PaymentPending` too

Free pools have `Entry` null, and so do their runs.

Every method calls the server (nothing is cached) and returns null on failure; `GetLastGhostError` then says why. Failures are logged and do not show an `IErrorHandler` popup.

### `GetGhostPools`

Gets the game's ghost pools.

**Signature:**
```csharp
public UniTask<GhostPoolsResponse> GetGhostPools()
```

**Returns:** `UniTask<GhostPoolsResponse>` - `Pools` (List\<GhostPool\>), or null on failure

**GhostPool Properties:**
- `Key` (string) - Pool key; pass it as `pool` to the other Ghost methods
- `Name` (string) - Display name
- `Partition` (string) - The current season, e.g. `"s3"`. Ships and ratings of different seasons never mix
- `HasRun` (bool) - `true` when the pool plays runs: start a run, fight until a limit is reached, the run finishes. `false`: fight any time, no run needed
- `MaxWins` / `MaxLosses` / `MaxRounds` (int?) - Run limits (null = no limit of that kind)
- `Attributes` (List\<GhostPoolAttribute\>) - The attributes that describe a ship when searching or uploading
- `Rating` (int) - The player's matchmaking rating in the current season (the starting rating if the player has not fought yet). It picks opponents; do not show it as the player's score
- `Trophies` (int) - The player's trophies this season, what the leaderboard ranks by (0 before the first fight)
- `Entry` (GhostEntry) - The entry each run costs in a paid pool; null for a free pool

**GhostEntry Properties:**
- `Product` (string) - What the entry buys
- `Tier` (string) - The price tier of the entry
- `DisplayPrice` (string) - The price in PLAYR as a decimal string, e.g. `"100"`, to show before the player enters (or null)

**GhostPoolAttribute Properties:**
- `Name` (string) - Key to use in the `attributes` dictionary
- `Min` / `Max` (int) - Allowed values, inclusive
- `Exact` (bool) - `true` when opponents always have exactly the same value
- `Bind` (string) - null, or one of `GhostAttributeBinds` (`"Run.Round"`, `"Run.Wins"`, `"Run.Losses"`): the server fills the value from the player's run, so leave it out of `attributes`

**Usage:**
```csharp
GhostPoolsResponse pools = await FunticoSDK.Instance.GetGhostPools();
if (pools == null)
{
    Debug.LogError($"Ghost pools failed: {FunticoSDK.Instance.GetLastGhostError()?.Error}");
    return;
}

foreach (GhostPool pool in pools.Pools)
{
    Debug.Log($"{pool.Key} ({pool.Name}) season {pool.Partition}, rating {pool.Rating}, runs: {pool.HasRun}");
}
```

---

### `GetGhostRun`

Gets the player's active run in a pool and its open match, if any. Use it to resume after a reload or a crash.

**Signature:**
```csharp
public UniTask<GhostRunResponse> GetGhostRun(string pool)
```

**Parameters:**
- `pool` - Pool key (`GhostPool.Key`)

**Returns:** `UniTask<GhostRunResponse>` - The run and its open match, or null on failure

**GhostRunResponse Properties:**
- `Run` (GhostRun) - The active run; null when the player has none. It may read `"Finished"` when an expired match has just ended it
- `OpenMatch` (GhostMatch) - The run's issued but unreported match (see `FindGhostOpponent`); null when there is none

In pools without runs both are always null; call `FindGhostOpponent` again to get an open match back.

**GhostRun Properties:**
- `RunId` (Guid) - Run identifier
- `Pool` / `Partition` (string) - Pool key and season of the run
- `Status` (string) - `"Active"`, `"Finished"` or `"Abandoned"`; `GetStatus()` returns the typed `GhostRunStatus?`
- `Round` (int) - Current round (`Fights + 1`)
- `Fights` / `Wins` / `Losses` / `Draws` (int) - Fights so far
- `MaxWins` / `MaxLosses` / `MaxRounds` (int?) - The pool's run limits
- `StartedAt` (DateTime) / `FinishedAt` (DateTime?) - UTC timestamps
- `Entry` (GhostRunEntry) - The run's entry payment in a paid pool; null in a free pool
- `Rewards` (List\<RecentReward\>) - What the run paid (rewards carried by beaten opponents and the run's reward steps), each with its delivery status. Filled once the run has ended: in the report that ended it and in the abandon response; empty before that. `GetRecentRewards` lists the same entries with `Source` = `"Arena"`

**GhostRunEntry Properties:**
- `Status` (string) - `"Charged"` (paid), `"Pending"` (not confirmed yet), `"Refused"` (not paid), `"Refunded"` (paid back), `"RefundPending"` (being paid back); `GetStatus()` returns the typed `GhostEntryStatus?`
- `Amount` (string) - The amount charged in PLAYR as a decimal string (or null)
- `BalanceAfter` (string) - The player's PLAYR balance after the charge as a decimal string (or null)

**Usage:**
```csharp
GhostRunResponse state = await FunticoSDK.Instance.GetGhostRun("arena");
if (state?.OpenMatch != null)
{
    ResumeFight(state.OpenMatch); // the same opponent as before the reload
}
else if (state?.Run != null)
{
    ShowRunScreen(state.Run.Round, state.Run.Wins, state.Run.Losses);
}
```

---

### `StartGhostRun`

Starts a run in a pool, or returns the active one if the player already has it.

**Signature:**
```csharp
public UniTask<GhostRunResponse> StartGhostRun(string pool)
```

**Parameters:**
- `pool` - Pool key of a pool with `HasRun`

**Returns:** `UniTask<GhostRunResponse>` - The active run (and its open match, if the run was already in progress), or null on failure (`RunNotSupported` for a pool without runs)

**Description:**
Safe to call repeatedly: an existing active run is returned instead of starting another. In a pool with `HasRun`, `FindGhostOpponent` and run-bound attributes need an active run. The run finishes on the server when one of its limits is reached; check `Run.GetStatus()` in the `ReportGhostResult` response.

In a paid pool (`GhostPool.Entry` set) it charges the entry once per run; calling it again resumes the same run and never charges again. It fails with `InsufficientFunds`, `KycRequired` or `EntryUnavailable` when the entry cannot be paid (nothing is charged and no run starts), and with `PaymentPending` while the payment is not confirmed yet: call it again later.

**Usage (paid pool):**
```csharp
GhostPool pool = (await FunticoSDK.Instance.GetGhostPools())?.Pools.Find(p => p.Key == "paid_arena");
if (pool == null)
    return;
if (pool.Entry != null && !await ConfirmEntry(pool.Entry.DisplayPrice)) // "Enter for 100 PLAYR?"
    return;

GhostRunResponse started = await FunticoSDK.Instance.StartGhostRun(pool.Key);
if (started?.Run?.Entry?.GetStatus() == GhostEntryStatus.Charged)
{
    ShowCharged(started.Run.Entry.Amount, started.Run.Entry.BalanceAfter);
}
else if (started == null)
{
    switch (FunticoSDK.Instance.GetLastGhostError()?.Error)
    {
        case GhostErrorCodes.InsufficientFunds: ShowTopUp(); break;
        case GhostErrorCodes.KycRequired: ShowVerifyIdentity(); break;
        case GhostErrorCodes.PaymentPending: RetryStartLater(); break; // never charges twice
        case GhostErrorCodes.ReloginRequired: RequestLogin(); break;
        default: ShowEntryUnavailable(); break;                        // EntryUnavailable and others
    }
}
```

---

### `AbandonGhostRun`

Gives up the player's active run.

**Signature:**
```csharp
public UniTask<GhostRunResponse> AbandonGhostRun(string pool)
```

**Parameters:**
- `pool` - Pool key

**Returns:** `UniTask<GhostRunResponse>` - `Run` is the closed run (`Status` `"Abandoned"`, or `"Finished"` if closing its open match ended it), or null on failure (`RunNotActive` when there is no active run)

**Description:**
An open match of the run is closed as unreported, exactly as if it had expired, so abandoning cannot be used to skip an unwanted opponent.

In a paid pool, abandoning before the run got its first opponent refunds the entry: the returned run's `Entry.Status` is `"Refunded"` (or `"RefundPending"` while the refund is on its way). After an opponent was issued there is no refund.

---

### `FindGhostOpponent`

Finds an opponent and issues a match.

**Signature:**
```csharp
public UniTask<GhostFindResponse> FindGhostOpponent(string pool, Dictionary<string, int> attributes,
    string mySnapshotJson = null, IEnumerable<Guid> exclude = null, bool allowBots = true)
```

**Parameters:**
- `pool` - Pool key
- `attributes` - Attribute values by name (`GhostPoolAttribute.Name`), each within `Min..Max`. Leave out attributes with a `Bind`; if you send one, it must equal the run's value (`RunStateMismatch` otherwise)
- `mySnapshotJson` - Optional: the player's own ship as a JSON string, stored in the pool in the same request (saves a separate `UploadGhostSnapshot` call)
- `exclude` - Optional: snapshot ids (`GhostMatch.SnapshotId`) the player should not face, e.g. the last opponents. The first 20 distinct ids are sent
- `allowBots` - `false` forbids bot opponents for this search; `true` (default) allows them where the pool does

**Returns:** `UniTask<GhostFindResponse>` - The match, or null on failure. `NoOpponent` in `GetLastGhostError` is a **normal outcome** (nobody matched and no bot was available), not a fault

**GhostFindResponse Properties:**
- `Match` (GhostMatch) - The issued match
- `Run` (GhostRun) - The run after the search; null in pools without runs
- `UploadedSnapshotId` (Guid?) - Id of the player's ship stored by this request; null when no ship was sent

**GhostMatch Properties:**
- `MatchId` (Guid) - Pass it to `ReportGhostResult`
- `SnapshotId` (Guid) - Id of the opponent's stored ship (what `exclude` takes)
- `SnapshotJson` (string) - The opponent's ship **exactly as it was uploaded**, byte for byte
- `SnapshotSha256` (string) - Lowercase hex SHA-256 of the UTF-8 bytes of `SnapshotJson`
- `IsBot` (bool) - Whether the opponent is a bot
- `OwnerName` / `OwnerAvatarUrl` / `OwnerBorderUrl` (string) - Display data of the ship's owner
- `OwnerRating` (int) - The opponent's rating
- `PlayerRating` (int) - The player's rating at the time of the match
- `OpponentAttributes` (Dictionary\<string, int\>) - The opponent ship's attribute values
- `Step` (string) - Name of the search step that found the opponent (`"Fallback"` for a fallback bot)
- `ExpiresAt` (DateTime) - Report the fight before this time (UTC)
- `Carry` (GhostCarry) - What this opponent carries, `Code` such as `"chest_rare"`; null when it carries nothing

**Description:**
One match is open at a time: searching again before reporting returns **the same open match**, so a reload or a second search cannot replace an unwanted opponent. If the fight is not reported before `ExpiresAt`, the match expires; depending on the pool, an expired match may count as a loss. The SDK and the server never parse or rewrite the ship: deserialize `SnapshotJson` into your own type with `JsonConvert.DeserializeObject<T>`.

**Carried rewards.** In a pool whose opponents may carry a reward (for example a chest), the server decides when it issues the opponent whether it carries one and which; `Match.Carry` tells you before the fight. It stays the same on every new search and on `GetGhostRun`'s `OpenMatch`. Winning that fight pays it (`GhostReportResponse.CarryWon`); a loss, a draw that counts as a loss, an expired match or an abandoned run does not.

**Usage:**
```csharp
var attributes = new Dictionary<string, int>
{
    ["Tier"] = 3,
    ["ShipClass"] = 2
    // "Round" is bound to the run (Bind = "Run.Round"): the server fills it in
};

string myShip = JsonConvert.SerializeObject(BuildMyShip());

GhostFindResponse found = await FunticoSDK.Instance.FindGhostOpponent("arena", attributes, myShip, _recentOpponents);
if (found == null)
{
    GhostErrorResponse error = FunticoSDK.Instance.GetLastGhostError();
    if (error?.Error == GhostErrorCodes.NoOpponent)
        ShowMessage("No opponent right now. Try again in a moment.");
    else
        HandleGhostError(error); // see GetLastGhostError
    return;
}

GhostMatch match = found.Match;
_recentOpponents.Add(match.SnapshotId);
MyShip opponent = JsonConvert.DeserializeObject<MyShip>(match.SnapshotJson);
StartFight(match.MatchId, opponent, match.OwnerName, match.IsBot);
```

---

### `UploadGhostSnapshot`

Stores the player's ship in a pool without searching for an opponent.

**Signature:**
```csharp
public UniTask<GhostUploadResponse> UploadGhostSnapshot(string pool, Dictionary<string, int> attributes, string snapshotJson)
```

**Parameters:**
- `pool` - Pool key
- `attributes` - Attribute values of the ship, as in `FindGhostOpponent`
- `snapshotJson` - The ship as a JSON string. Opponents receive it exactly as sent

**Returns:** `UniTask<GhostUploadResponse>` - Or null on failure (`InvalidSnapshot` when the ship is missing, not valid JSON, or larger than the pool allows)

**GhostUploadResponse Properties:**
- `SnapshotId` (Guid) - Id of the stored ship
- `Sha256` (string) - Lowercase hex SHA-256 of the UTF-8 bytes of the stored ship
- `Partition` (string) - Season the ship was stored in

**Description:**
Use it when the player's ship changes outside a search, e.g. after building between fights. To store the ship right before a fight, pass it as `mySnapshotJson` to `FindGhostOpponent` instead.

---

### `ReportGhostResult`

Reports the fight of a match.

**Signature:**
```csharp
public UniTask<GhostReportResponse> ReportGhostResult(Guid matchId, GhostOutcome outcome, string fightHash = null, string matchData = null,
    IList<QuestFact> facts = null)
```

**Parameters:**
- `matchId` - `GhostMatch.MatchId`
- `outcome` - `GhostOutcome.Win`, `GhostOutcome.Loss` or `GhostOutcome.Draw`, from the player's point of view
- `fightHash` - Optional: your hash of the fight (e.g. of its seed and inputs), kept with the match so the fight can be checked later. Up to 128 characters are kept
- `matchData` - Optional: your evidence for a later check of this fight, in your own format (for example your run's log up to and including this fight). It is signed together with the report and kept with the match. At most 256 KB in UTF-8: a larger one fails with `DataTooLarge` and nothing is recorded, so report again without it
- `facts` - Optional: quest facts of this fight (see [`ReportQuestFacts`](#reportquestfacts)), signed together with the result. Invalid facts are left out with a logged error; the result itself is still sent

**Returns:** `UniTask<GhostReportResponse>` - The result, or null on failure

**GhostReportResponse Properties:**
- `MatchId` (Guid) - The reported match
- `Outcome` (string) - `"Win"`, `"Loss"` or `"Draw"`; `GetOutcome()` returns the typed `GhostOutcome?`
- `PlayerTrophiesBefore` / `PlayerTrophiesAfter` (int) - The player's trophies before and after the fight: show this change
- `PlayerRatingBefore` / `PlayerRatingAfter` (int) - The player's matchmaking rating change
- `OpponentRatingBefore` / `OpponentRatingAfter` (int) - The opponent's matchmaking rating change
- `Run` (GhostRun) - The run after the fight (null in pools without runs). When a limit was reached, `Run.GetStatus()` is `GhostRunStatus.Finished` and `Run.Rewards` lists everything the run paid, each `Queued` (on its way; `Delayed` when asked to be sent later), `Delivered`, `Empty`, `Refused` or `Failed`
- `CarryWon` (GhostCarry) - The opponent's carried reward when this fight counted as a win; null otherwise (the same on a repeated report)

**Description:**
The report is encrypted and signed with the game's private key (AES + HMAC, keyed on the match id), as in `CompleteCampaignLevel`. A match is reported **once**: reporting it again returns the first result, so after a network error just call `ReportGhostResult` again with the same arguments. A report after `ExpiresAt` fails with `MatchExpired`.

**Usage:**
```csharp
public async void OnFightFinished(Guid matchId, bool won, bool draw, string fightHash)
{
    GhostOutcome outcome = draw ? GhostOutcome.Draw : won ? GhostOutcome.Win : GhostOutcome.Loss;
    GhostReportResponse result = await FunticoSDK.Instance.ReportGhostResult(matchId, outcome, fightHash);

    if (result == null)
    {
        GhostErrorResponse error = FunticoSDK.Instance.GetLastGhostError();
        if (error?.Error == GhostErrorCodes.RequestFailed)
            ShowRetryButton(); // retrying the same report is safe
        else
            HandleGhostError(error);
        return;
    }

    ShowTrophyChange(result.PlayerTrophiesBefore, result.PlayerTrophiesAfter);

    if (result.Run != null && result.Run.GetStatus() == GhostRunStatus.Finished)
        ShowRunSummary(result.Run.Wins, result.Run.Losses, result.Run.Draws);
    else
        GoToNextRound();
}
```

---

### `GetGhostReportSummary`

Gets what the player's ghosts did: how other players' fights against the player's stored ships ended.

**Signature:**
```csharp
public UniTask<GhostReportSummaryResponse> GetGhostReportSummary(string pool)
```

**Parameters:**
- `pool` - Pool key

**Returns:** `UniTask<GhostReportSummaryResponse>` - Or null on failure

**GhostReportSummaryResponse Properties:**
- `Pool` / `Partition` (string) - Pool key and current season
- `Trophies` (int) - The player's trophies this season
- `Rating` (int) - The player's current matchmaking rating (not for display)
- `NewGhostWins` / `NewGhostLosses` / `NewGhostDraws` (int) - Fights the player's ghosts won, lost and drew **since the previous call**
- `NewGhostTrophies` (int) - Trophies the player's ghosts earned (net) **since the previous call**
- `GhostWins` / `GhostLosses` / `GhostDraws` (int) - Totals for this season

**Description:**
Each call resets the `New*` counts, so call it when you are about to show them (e.g. on returning to the menu), not for polling.

**Usage:**
```csharp
GhostReportSummaryResponse summary = await FunticoSDK.Instance.GetGhostReportSummary("arena");
if (summary != null && summary.NewGhostWins + summary.NewGhostLosses + summary.NewGhostDraws > 0)
{
    ShowPopup($"While you were away your ship won {summary.NewGhostWins} and lost {summary.NewGhostLosses} fights (+{summary.NewGhostTrophies} trophies).");
}
```

---

### `GetGhostHistory`

Gets the player's fights and the fights against the player's ghosts, newest first.

**Signature:**
```csharp
public UniTask<GhostHistoryResponse> GetGhostHistory(string pool, int page = 1, int limit = 20)
```

**Parameters:**
- `pool` - Pool key
- `page` - Page number, starting at 1
- `limit` - Items per page, 1-50

**Returns:** `UniTask<GhostHistoryResponse>` - `Items` (List\<GhostHistoryItem\>), `Page`, `Limit`, `HasMore` (bool, another page exists), or null on failure

**GhostHistoryItem Properties:**
- `MatchId` (Guid) - Match identifier
- `Role` (string) - `"Attacker"` (the player fought a ghost) or `"Defender"` (someone fought the player's ghost); `GetRole()` returns the typed `GhostMatchRole?`
- `Outcome` (string) - `"Win"`, `"Loss"`, `"Draw"` from the player's point of view, or null when the match closed without an outcome; `GetOutcome()` returns the typed `GhostOutcome?`
- `Expired` (bool) - `true` when the match expired unreported
- `OpponentName` / `OpponentAvatarUrl` (string) - Display data of the other side
- `OpponentIsBot` (bool) - Whether the opponent was a bot
- `TrophiesDelta` (int?) - Trophies this fight gave the player, as the attacker or as the ghost's owner; null for fights from before trophies
- `RatingBefore` / `RatingAfter` (int) - The player's matchmaking rating change from this fight
- `Partition` (string) - Season of the match
- `CreatedAt` (DateTime) / `ClosedAt` (DateTime?) - UTC timestamps

Open (unreported) matches are not listed.

**Usage:**
```csharp
GhostHistoryResponse history = await FunticoSDK.Instance.GetGhostHistory("arena", page: 1, limit: 20);
if (history == null)
    return;

foreach (GhostHistoryItem item in history.Items)
{
    string side = item.GetRole() == GhostMatchRole.Defender ? "defended against" : "fought";
    Debug.Log($"{side} {item.OpponentName}: {item.Outcome ?? "no result"} ({item.TrophiesDelta:+#;-#;0} trophies)");
}

loadMoreButton.SetActive(history.HasMore);
```

---

### `GetGhostLeaderboard`

Gets the players of a pool's season ranked by trophies, plus the player's own place. Only players who fought this season are ranked (at least `MinFights` fights of their own); a ship that was only uploaded does not count.

Trophies start at 0 every season and never go below 0. A win gains more than a loss costs, beating a stronger player gains more, fights against bots count for less, and the player's ghost earns trophies when it wins while the player is away. So the more a player plays and wins, the higher they rank. The pool's rules set the exact numbers. The rating is separate: it is hidden and only picks opponents of similar strength.

**Signature:**
```csharp
public UniTask<GhostLeaderboardResponse> GetGhostLeaderboard(string pool, int page = 1, int limit = 20, string partition = null)
```

**Parameters:**
- `pool` - Pool key
- `page` - Page number, starting at 1
- `limit` - Entries per page, 1-100
- `partition` - A past season such as `"s1"`; null for the current season

**Returns:** `UniTask<GhostLeaderboardResponse>` - `Pool`, `Partition`, `Items` (List\<GhostLeaderboardEntry\>), `Me` (the player's own entry with its place even when it is not on this page; null until the player has fought this season; `Place` 0 while the player has fewer than `MinFights` fights), `MinFights` (int, own fights needed to be ranked), `Page`, `Limit`, `HasMore`, or null on failure

**GhostLeaderboardEntry Properties:**
- `Place` (int) - 1-based place: trophies, then wins, high to low; 0 for a `Me` entry that is not ranked yet
- `UserId` (int) - The player's UserId: pass the page's ids to [`GetLoadouts`](#getloadouts) to show what each player wears
- `Name` / `AvatarUrl` (string) - Display data
- `Trophies` (int) - Trophies in this season: show this one
- `Rating` (int) - Matchmaking rating in this season (not for display)
- `Wins` / `Losses` / `Draws` (int) - The player's own fights
- `GhostWins` / `GhostLosses` / `GhostDraws` (int) - Fights against the player's ghosts, from the ghost's side
- `IsMe` (bool) - Whether this entry is the current player

**Usage:**
```csharp
GhostLeaderboardResponse board = await FunticoSDK.Instance.GetGhostLeaderboard("arena");
if (board == null)
    return;

foreach (GhostLeaderboardEntry entry in board.Items)
    AddRow(entry.Place, entry.Name, entry.Trophies, entry.IsMe);

if (board.Me != null && !board.Items.Exists(entry => entry.IsMe))
    AddOwnRow(board.Me.Place, board.Me.Trophies); // Place 0: "play N more fights to be ranked"
```

---

### `GetLastGhostError`

Gets the reason the last Ghost call failed.

**Signature:**
```csharp
public GhostErrorResponse GetLastGhostError()
```

**Returns:** `GhostErrorResponse` - `Error` (string code) and `Message` (human-readable, may change), or null if the last call succeeded

**Error codes (`GhostErrorCodes`):**
- `PoolNotFound` - The game has no enabled pool with this key
- `RunNotSupported` - The pool has no runs, so there is nothing to start or abandon
- `RunNotActive` - The pool plays runs and the player has no active one (or it just finished). Call `StartGhostRun`
- `RunStateMismatch` - An attribute bound to the run differs from the run's value. Leave bound attributes out
- `InvalidAttributes` - An attribute is unknown, missing or outside its `Min..Max`
- `InvalidSnapshot` - The ship is missing, not valid JSON, or larger than the pool allows
- `NoOpponent` - Nobody matched and no bot was available. **A normal outcome**: let the player try again later
- `MatchNotFound` - No match with this id was issued to the player
- `MatchExpired` - The match expired before it was reported
- `InvalidSignature` - The report could not be verified (check the private key passed to `Initialize`)
- `InvalidOutcome` - The outcome is not `Win`, `Loss` or `Draw`
- `InsufficientFunds` - Paid pool: the player's balance is below the entry price. Nothing was charged and no run started
- `KycRequired` - Paid pool: the player must complete identity verification before paying an entry
- `EntryUnavailable` - Paid pool: the entry cannot be bought right now (no such product or price, the player is suspended, or paid entries are unavailable)
- `PaymentPending` - Paid pool: the entry payment is not confirmed yet. Call `StartGhostRun` again; it never charges twice for one run. Until then the run gets no opponent (`FindGhostOpponent` fails with this too)
- `ReloginRequired` - The player's Funtico session belongs to another game or has expired. Log in to this game again (`Authentication` with a fresh platform token), then retry
- `Unauthorized` - Set by the SDK: the player is not authenticated. Call `Authentication` first
- `RequestFailed` - Set by the SDK: no connection, timeout, or an unexpected response. `Message` has the details

**Usage:**
```csharp
void HandleGhostError(GhostErrorResponse error)
{
    switch (error?.Error)
    {
        case GhostErrorCodes.NoOpponent:
            ShowMessage("No opponent right now. Try again in a moment.");
            break;
        case GhostErrorCodes.RunNotActive:
            ShowStartRunButton();
            break;
        case GhostErrorCodes.MatchExpired:
            ShowMessage("The fight expired.");
            break;
        case GhostErrorCodes.Unauthorized:
            RequestLogin();
            break;
        default: // RequestFailed and the rest
            ShowRetryButton();
            break;
    }
}
```

**Important Notes:**
- The last error belongs to the most recent Ghost call that finished; check it right after the call that returned null

---

## Community Goal Methods

A community goal is one shared counter that every player of the game pushes toward a target, for example a world boss that everyone hits. Goals belong to a chain named by its key (e.g. `"world-boss"`); the chain opens its goals one after another. A player starts an attempt (spending one of today's attempts), plays, and completes the attempt with a contribution: a whole number of 0 or more (damage dealt, coins collected, metres run...).

The read methods (`GetCommunityGoal`, `GetCommunityGoalById`, `GetCommunityGoalLive`, `GetCommunityGoalLeaderboard`, `GetCommunityGoalHistory`) work before the player signs in, so the goal can be shown on a title screen; `Me` is then null. `StartGoalAttempt` and `CompleteGoalAttempt` need a signed-in player.

A typical flow:
1. `GetCommunityGoal("world-boss")` - the open goal, the chain's rules and the player's own state. If `Me.OpenAttempt` is set, the player has a live attempt: resume it (step 2 returns it)
2. `StartGoalAttempt(goal.GoalId)` - the attempt (with the phase it started in, `MilestonesAtStart`) and its goal
3. Play, then `CompleteGoalAttempt(start.Attempt, contribution)`
4. While the goal is on screen, follow it with `WatchCommunityGoal(goalId, onChange)` (or poll `GetCommunityGoalLive(goalId)` yourself, waiting `PollAfterSeconds` between calls)
5. `GetCommunityGoalLeaderboard(goalId)` for the ranking, `GetCommunityGoalHistory("world-boss")` for past goals

**Paid attempts.** A chain may also sell attempts for PLAYR (`Chain.PaidAttempts`: the price and a daily limit of its own). `StartGoalAttempt(goalId, paid: true)` charges the price once and returns the attempt when it is paid. A paid attempt counts in the goal and the leaderboard exactly like a free one. It is paid back only if it never reached the player; once returned there is no refund, also when it expires unfinished.

**Rewards.** Each goal lists its reward brackets in `Goal.Rewards`, top-down (`#1`, `#2`, `#3`, `TOP 10%`, `ANY HIT`...). When the goal settles, every contributor gets the **first** bracket their final place matches, and only that one (`Me.Bracket`). The rewards then reach the player's inventory by themselves; `Me.RewardStatus` says where they are and `Me.Rewards` lists what arrived. `GetRecentRewards` lists the same entries with `Source` = `"CommunityGoal"`.

Every method calls the server (nothing is cached) and returns null on failure; `GetLastCommunityGoalError` then says why. Failures are logged and do not show an `IErrorHandler` popup.

**Signatures:**
```csharp
public UniTask<CommunityGoalResponse> GetCommunityGoal(string chainKey)
public UniTask<CommunityGoalResponse> GetCommunityGoalById(Guid goalId)
public UniTask<CommunityGoalLiveResponse> GetCommunityGoalLive(Guid goalId)
public UniTask<StartGoalAttemptResponse> StartGoalAttempt(Guid goalId, string startData = null, bool paid = false)
public UniTask<CompleteGoalAttemptResponse> CompleteGoalAttempt(GoalAttemptDto attempt, long contribution,
    double? clientDurationSeconds = null, IDictionary<string, double> metrics = null, string fightHash = null,
    string strikeData = null, IList<QuestFact> facts = null)
public UniTask<CommunityGoalLeaderboardResponse> GetCommunityGoalLeaderboard(Guid goalId, int page = 1, int limit = 20)
public UniTask<CommunityGoalHistoryResponse> GetCommunityGoalHistory(string chainKey, int page = 1, int limit = 10)
public UniTask<CommunityGoalStrikeDto> GetCommunityGoalStrike(Guid goalId, Guid strikeId)
public CommunityGoalWatch WatchCommunityGoal(Guid goalId, Action<CommunityGoalLiveResponse> onChange,
    Action<CommunityGoalErrorResponse> onError = null, int minIntervalSeconds = 2, bool pollInBackground = false)
public CommunityGoalErrorResponse GetLastCommunityGoalError()
```

### `GetCommunityGoal` / `GetCommunityGoalById`

`GetCommunityGoal` returns the chain's open goal, or its latest goal while the next one is not open yet. `GetCommunityGoalById` returns any goal of the game, open or past (e.g. the one an attempt belongs to).

**CommunityGoalResponse Properties:**
- `Chain` - `Key`, `Name`, `Scoring` (`CommunityGoalScorings`: `"Sum"` of all contributions, the single `"Best"`, or `"BestPerDay"`: the best of each UTC day, summed), `FreeAttemptsPerDay` (0 = no limit), `MinAttemptSeconds` (shortest accepted attempt), `AttemptTtlSeconds` (time to complete an attempt), `Milestones` (progress fractions between 0 and 1, ascending), `PaidAttempts` (`CommunityGoalPaidAttempts`: `Product`, `Tier`, `DisplayPrice` (the price in PLAYR as a decimal string, to show before buying; null when it is not on sale) and `PerDay` (0 = no limit) and `Rewards` (List\<CommunityGoalPaidReward\>: what a completed paid attempt pays on top of its contribution, `OnPaidOfDay` (the n-th paid attempt of the day it applies to; null = every one), `Code`, `ChancePct`; show for example "the 3rd paid strike today brings `chest_epic`"); null when the chain sells no paid attempts)
- `Goal` - The goal; null when the chain has never had one
- `AwaitingNext` (bool) - The chain has no open goal right now: the last one closed and the next is not open yet
- `Me` - The player's own state; null when no player is signed in
- `PollAfterSeconds` (int) - How long to wait before polling the live state
- `ServerTime` (DateTime) - The server's clock (UTC)

**CommunityGoalDto Properties:**
- `GoalId` (Guid), `Number` (int, 1, 2, 3... in the chain), `Name` (string)
- `Status` (string) - `CommunityGoalStatuses`: `"Open"` (accepting attempts), `"Closed"` (target reached; attempts already started may still complete and count), `"Settled"` (every late attempt is in; final places are fixed)
- `TargetValue` / `CurrentValue` (long) - `CurrentValue` can pass `TargetValue`, because late attempts still count
- `Progress` (double) - `CurrentValue / TargetValue`, capped at 1
- `MilestonesPassed` (List\<double\>) - The chain's milestones the goal has passed
- `OpenedAt` (DateTime) / `ClosedAt` (DateTime?) - UTC
- `ContributorCount` (int)
- `StrikeCount` (int) - Completed strikes on this goal, every player's
- `ClosedBy` (CommunityGoalClosedByDto) - Who landed the hit that reached the target: `Name`, `AvatarUrl`, `Accepted` (what that hit counted), `IsMe`; null while open or when the goal was closed by hand
- `PayloadJson` (string) - The game's own data for this goal (e.g. which boss to show), exactly as it was configured; may be null
- `NextGoalId` (Guid?) - For a closed goal: the goal opened after it, if any
- `Rewards` (List\<CommunityGoalBracketDto\>) - The reward brackets, top-down: `Name` (the key `Me.Bracket` names), `Label` (what to show, e.g. `"#1"` or `"TOP 10%"`; may be null), exactly one of `MaxPlace` (int?, final places 1..MaxPlace), `MaxPercentile` (double?, final place x 100 / contributors at most this) or `AnyContribution` (bool, everyone who contributed), and `Display` (what the bracket pays, as configured for display: `Name`, `Code` (your game's own key for the entry, such as an item key or a key for a random pool; recognise entries by it, not by `Name`), `ImageUrl`, `Amount`). The actual items are drawn when the goal settles

**CommunityGoalMeDto Properties:**
- `IsContributor` (bool), `Score` (long), `Place` (int?, null until the player contributes), `Contributed` (long), `Best` (long, the player's largest single accepted contribution: the "best strike"), `Attempts` (int, completed attempts on this goal)
- `AttemptsUsedToday` (int) / `AttemptsLeftToday` (int?, null when the chain has no daily limit) / `ResetsAt` (DateTime, UTC midnight) - Free attempts, counted per UTC day across the whole chain
- `PaidAttemptsUsedToday` (int) / `PaidAttemptsLeftToday` (int?, null when the chain sells none or has no limit on them) - Paid attempts, counted the same way
- `OpenAttempt` (GoalAttemptDto) - The player's live attempt in the chain, possibly on another goal; null when there is none. A paid attempt shows here only once it is paid
- `FinalPlace` (int?) / `Bracket` (string) - For a settled goal: the final place and the reward bracket it fell into
- `RewardStatus` (string) - For a settled goal: `CommunityGoalRewardStatuses` - `"None"` (no bracket, or nothing payable), `"Pending"` (placed, not drawn yet: usually within a minute of settling), `"Queued"` (drawn, at least one still on its way; it arrives by itself, at the latest after the next sign-in), `"Delivered"` (everything drawn has arrived; a draw may come up empty), `"Failed"` (nothing left to send, but part of it was not accepted). Null before settlement or for a non-contributor
- `Rewards` (List\<RecentReward\>) - What this goal paid the player, with item names and images: the same shape `GetRecentRewards` returns

### `GetCommunityGoalLive`

The goal's shared state only (`GoalId`, `Number`, `Status`, `TargetValue`, `CurrentValue`, `Progress`, `MilestonesPassed`, `ContributorCount`, `StrikeCount`, `NextGoalId`, `PollAfterSeconds`, `ServerTime`). It is cheap: poll it while the goal is on screen, waiting `PollAfterSeconds` between calls, and react to new `MilestonesPassed` entries or a `Status` change. `WatchCommunityGoal` does exactly that for you.

### `WatchCommunityGoal`

Polls the goal's live state at the interval the server asks for and calls `onChange` (on the main thread) whenever the value, status or contributor count changes, and once at the start. Polling pauses while the application has no focus (unless `pollInBackground` is `true`) and stops by itself once the goal is settled. A failed poll calls `onError` with the reason and polling goes on.

**Returns:** `CommunityGoalWatch` - call `Stop()` (or `Dispose()`) when the goal leaves the screen; `IsRunning` is false once it has stopped.

```csharp
private CommunityGoalWatch _watch;

void OnBossScreenOpened(Guid goalId)
{
    _watch = FunticoSDK.Instance.WatchCommunityGoal(goalId, live =>
    {
        hullBar.fillAmount = 1f - (float)live.Progress;
        if (live.Status != CommunityGoalStatuses.Open && live.NextGoalId != null)
            ShowBossDown(goalId, live.NextGoalId.Value);
    });
}

void OnBossScreenClosed() => _watch?.Stop();
```

### `StartGoalAttempt`

Starts an attempt on an open goal and spends one of today's free attempts, or buys a paid one.

**StartGoalAttemptResponse Properties:**
- `Attempt` (GoalAttemptDto) - `AttemptId`, `GoalId`, `Seed` (int, chosen by the server), `StartedAt`, `ExpiresAt` (UTC), `GoalValueAtStart`, `MilestonesAtStart` (the goal's value and passed milestones when the attempt started: the phase to play in) `StartData` (what you passed as `startData`, unchanged; null if none), `Paid` (bool, `true` for a paid attempt) and `PaidOfDay` (int?, a paid attempt: which paid attempt of the player's day it is, 1-based; null for a free one). All of them are the same every time the attempt is resumed
- `Resumed` (bool) - `true` when this is the player's already-live attempt returned again; nothing was spent
- `Goal` (CommunityGoalDto) - The goal of the attempt with its `PayloadJson` and its current state. On a resumed attempt the goal may have passed more milestones since the start: play in the phase of `Attempt.MilestonesAtStart`
- `AttemptsLeftToday` (int?) / `PaidAttemptsLeftToday` (int?) / `ResetsAt` (DateTime)
- `Entry` (GoalAttemptEntry) - The payment of a paid attempt: `Status` (`"Charged"` whenever the attempt is returned), `Amount` and `BalanceAfter` (PLAYR as decimal strings); null for a free attempt

**Description:**
A player has at most one live attempt per chain. Calling `StartGoalAttempt` while one is live returns **that attempt again** (`Resumed` = `true`), so after a reload or a crash the game can simply call it again and continue. The live attempt may belong to another goal of the chain: check `Attempt.GoalId`. `GoalClosed` and `NoAttemptsLeft` are normal outcomes (see `GetLastCommunityGoalError`).

`startData` (optional, up to 8 KB in UTF-8) is your own data for the attempt, for example the build it starts with. It is kept with a new attempt and comes back in `Attempt.StartData` on every resume and in `Me.OpenAttempt`, so an unfinished strike can be continued with the same build on another device. When the live attempt is returned again, a new `startData` is ignored: the first one stays. Too long: `DataTooLarge`, nothing spent.

`paid: true` buys one of the chain's paid attempts instead of spending a free one; show its price from `Chain.PaidAttempts.DisplayPrice`. The price is charged once per attempt: calling again (after a reload, or after `PaymentPending`) never charges twice. The attempt is returned only when it is paid. It is paid back only if it never reached the player: the payment was refused, or it was confirmed only after the attempt had run out. Once returned there is no refund, also when it expires unfinished. While a live attempt exists, that one is returned whatever `paid` says, so check `Attempt.Paid`. A paid attempt can fail with `NoPaidAttemptsLeft`, `InsufficientFunds`, `KycRequired` or `EntryUnavailable` (nothing charged in any of these), `PaymentPending` (call again later) or `ReloginRequired`.

```csharp
// Out of free attempts: offer a paid one while the chain sells them and today's limit allows.
CommunityGoalPaidAttempts paid = state.Chain.PaidAttempts;
if (state.Me?.AttemptsLeftToday == 0 && paid?.DisplayPrice != null && state.Me.PaidAttemptsLeftToday != 0)
{
    ShowBuyButton($"{paid.DisplayPrice} PLAYR", async () =>
    {
        StartGoalAttemptResponse bought = await FunticoSDK.Instance.StartGoalAttempt(state.Goal.GoalId, paid: true);
        if (bought != null) { PlayStrike(bought.Attempt, bought.Goal); return; }
        switch (FunticoSDK.Instance.GetLastCommunityGoalError()?.Error)
        {
            case CommunityGoalErrorCodes.InsufficientFunds: ShowTopUp(); break;
            case CommunityGoalErrorCodes.PaymentPending: RetryShortly(); break; // never charged twice
            default: ShowRetryButton(); break;
        }
    });
}
```

### `CompleteGoalAttempt`

Completes an attempt with its contribution.

**Parameters:**
- `attempt` - The `Attempt` from `StartGoalAttempt` (or `Me.OpenAttempt`); its `AttemptId` and `GoalId` are sent
- `contribution` - What the attempt achieved toward the goal: 0 or more. A negative value fails with `InvalidContribution` without a request
- `clientDurationSeconds` - Optional: the game's own measure of the attempt; informative only, the server times attempts itself
- `metrics` - Optional: numbers for analytics, up to 16 keys are kept
- `fightHash` - Optional: your hash of the attempt (e.g. of its seed and inputs) for a later check; up to 128 characters are kept
- `strikeData` - Optional, up to 16 KB in UTF-8: your own data of the strike (e.g. the build and what a replay needs), sent signed with the result. The one of each player's best strike is kept and can be read back with `GetCommunityGoalStrike`. Too long: `DataTooLarge`, nothing counted and the attempt stays open, so send it again without it
- `facts` - Optional: quest facts of this attempt (see [`ReportQuestFacts`](#reportquestfacts)), signed together with the result. Invalid facts are left out with a logged error; the result itself is still sent

**CompleteGoalAttemptResponse Properties:**
- `Reported` / `Accepted` (long) / `Capped` (bool) - `Accepted` is what counted; it is less than `Reported` (`Capped` = `true`) when the contribution exceeded the chain's plausibility limits
- `ValueBefore` / `ValueAfter` / `TargetValue` (long) - The shared value around this contribution
- `MilestonesCrossed` (List\<double\>) - Milestones this contribution carried the goal past
- `GoalStatus` (string), `GoalClosed` (bool), `ClosedByMe` (bool, this contribution reached the target), `NextGoalId` (Guid?, the goal opened after a closed one)
- `Score` (long), `ScoreImproved` (bool), `Place` (int?)
- `Best` (long) - The player's best strike on this goal, this one included; `IsNewBest` (bool) - this contribution beat every earlier one of the player on this goal (the same on a replay), e.g. for a "NEW BEST" banner
- `AttemptsLeftToday` (int?), `PaidAttemptsLeftToday` (int?), `ResetsAt` (DateTime)
- `Rewards` (List\<RecentReward\>) - What a completed paid attempt paid on top of its contribution (such as a chest), each with its delivery status; empty for a free attempt; the same on a repeated completion. A chest arrives as a platform box, so show it by `Key` (its `Items` stay empty). A paid attempt that expires unfinished pays none of them
- `Replayed` (bool) - `true` when this answers a repeat of an already completed attempt

**Description:**
The result is encrypted and signed with the game's private key (AES + HMAC, keyed on the attempt id), as in `CompleteCampaignLevel`. An attempt is completed **once**: completing it again returns the first result with `Replayed` = `true`, so after a network error just call `CompleteGoalAttempt` again with the same arguments. An attempt started before the goal closed **still counts** when it is completed in time, even if another player reached the target meanwhile. Complete the attempt before `ExpiresAt` (`AttemptExpired` otherwise) and not sooner than `MinAttemptSeconds` after the start (`CompletionTooFast`); both use up the attempt with no contribution.

### `GetCommunityGoalLeaderboard`

The goal's contributors ranked by score.

**Parameters:** `goalId`; `page` (from 1); `limit` (entries per page, 1-100)

**Returns:** `CommunityGoalLeaderboardResponse` - `GoalId`, `Items`, `Me` (the player's own row wherever it is; null until the player contributes or when nobody is signed in), `Around` (up to two rows above and below the player, the player included), `Total`, `Page`, `Limit`, `HasMore`. Each `CommunityGoalLeaderboardEntryDto` has `Place`, `UserId` (int, the player's UserId for [`GetLoadouts`](#getloadouts)), `Name`, `AvatarUrl`, `Score`, `Contributed`, `Best` (best strike), `BestStrikeId` (Guid?, that strike for `GetCommunityGoalStrike`; null when there is none to show), `Attempts` and `IsMe`.

### `GetCommunityGoalHistory`

The chain's past goals (closed or settled), newest first, with the signed-in player's part in each. Use it for a "previous bosses" screen; for one goal's full state and the rewards it paid, call `GetCommunityGoalById`.

**Parameters:** `chainKey`; `page` (from 1); `limit` (entries per page, 1-20)

**Returns:** `CommunityGoalHistoryResponse` - `Items`, `Total`, `Page`, `Limit`, `HasMore`. Each `CommunityGoalHistoryEntryDto` has `GoalId`, `Number`, `Name`, `Status`, `TargetValue`, `CurrentValue`, `OpenedAt`, `ClosedAt`, `LifetimeSeconds` (how long the goal held out), `ContributorCount`, `StrikeCount`, `ClosedBy` (who landed the last hit; null when closed by hand), `PayloadJson` and `Me` (null when nobody is signed in): `IsContributor`, `Score`, `Contributed`, `Best`, `Attempts`, `Share` (`Contributed` / the goal's `CurrentValue`, 0..1), `FinalPlace`, `Bracket` and `RewardStatus`.

```csharp
// "Boss down" for the goal that just closed: how long it held, the player's share.
CommunityGoalResponse closed = await FunticoSDK.Instance.GetCommunityGoalById(closedGoalId);
TimeSpan heldFor = closed.Goal.ClosedAt.Value - closed.Goal.OpenedAt;
double share = closed.Me != null && closed.Goal.CurrentValue > 0 ? (double)closed.Me.Contributed / closed.Goal.CurrentValue : 0;

// Previous bosses.
CommunityGoalHistoryResponse history = await FunticoSDK.Instance.GetCommunityGoalHistory("world-boss");
foreach (var past in history?.Items ?? new List<CommunityGoalHistoryEntryDto>())
    AddPastBoss(past.Name, past.LifetimeSeconds, past.Me?.FinalPlace, past.Me?.RewardStatus);
```

### `GetCommunityGoalStrike`

A player's best strike on a goal, by the `BestStrikeId` of their leaderboard row, with the `strikeData` sent with it: for example to show their ship, copy the build or replay the strike. Works before sign-in.

**Returns:** `CommunityGoalStrikeDto` - `StrikeId`, `GoalId`, `Name`, `AvatarUrl`, `Accepted` (what the strike counted), `CompletedAt` (UTC), `StrikeData` (exactly as sent; null when none was sent) and `IsMe`. Null on failure; `StrikeNotFound` means it is no longer that player's best (they struck harder since, or were removed): reload the leaderboard.

### `GetLastCommunityGoalError`

**Returns:** `CommunityGoalErrorResponse` - `Error` (string code), `Message` (human-readable, may change), `NextGoalId` (Guid?) and `ResetsAt` (DateTime?), or null if the last call succeeded

**Error codes (`CommunityGoalErrorCodes`):**
- `ChainNotFound` - The game has no enabled chain with this key
- `GoalNotFound` - The game has no goal with this id
- `GoalClosed` - The goal is no longer open. `NextGoalId` names the goal open now, if any: load it with `GetCommunityGoalById` (it has its own data) before starting again
- `NoAttemptsLeft` - Today's attempts are used up. `ResetsAt` says when they reset (UTC)
- `AttemptNotFound` - No such attempt was started by the player
- `AttemptExpired` - The attempt was not completed before `ExpiresAt`; it is used, with no contribution
- `CompletionTooFast` - Completed sooner than `MinAttemptSeconds`; the attempt is used, with no contribution
- `InvalidSignature` - The completion could not be verified (check the private key passed to `Initialize`)
- `InvalidContribution` - The contribution is not a whole number of 0 or more
- `DataTooLarge` - `startData` (8 KB) or `strikeData` (16 KB) is too long in UTF-8. Nothing was spent or counted; the attempt stays open
- `StrikeNotFound` - No such best strike on this goal any more. Reload the leaderboard
- `NoPaidAttemptsLeft` - Today's paid attempts are used up. `ResetsAt` says when they reset (UTC). Nothing was charged
- `InsufficientFunds` - Paid attempt: the player's PLAYR balance is below the price. Nothing was charged
- `KycRequired` - Paid attempt: the player must complete identity verification first. Nothing was charged
- `EntryUnavailable` - Paid attempt: it cannot be bought right now (the chain sells none, it is not on sale, or the player is suspended). Nothing was charged
- `PaymentPending` - Paid attempt: the payment is not confirmed yet. Call `StartGoalAttempt` again: it never charges twice
- `ReloginRequired` - The player's Funtico session belongs to another game or has expired. Logging in to this game again fixes it
- `Unauthorized` - Set by the SDK: the player is not authenticated. Call `Authentication` first
- `RequestFailed` - Set by the SDK: no connection, timeout, or an unexpected response. `Message` has the details

**Usage:**
```csharp
CommunityGoalResponse state = await FunticoSDK.Instance.GetCommunityGoal("world-boss");
if (state?.Goal == null)
    return; // failed, or the chain has no goal yet

ShowBoss(state.Goal.PayloadJson, state.Goal.Progress);

StartGoalAttemptResponse start = await FunticoSDK.Instance.StartGoalAttempt(state.Goal.GoalId);
if (start == null)
{
    CommunityGoalErrorResponse error = FunticoSDK.Instance.GetLastCommunityGoalError();
    switch (error?.Error)
    {
        case CommunityGoalErrorCodes.NoAttemptsLeft:
            ShowMessage($"No attempts left. Come back at {error.ResetsAt:HH:mm} UTC.");
            break;
        case CommunityGoalErrorCodes.GoalClosed:
            if (error.NextGoalId != null)
                ShowGoal(await FunticoSDK.Instance.GetCommunityGoalById(error.NextGoalId.Value));
            break;
        case CommunityGoalErrorCodes.Unauthorized:
            RequestLogin();
            break;
        default:
            ShowRetryButton();
            break;
    }
    return;
}

long damage = await PlayFight(start.Attempt.Seed, start.Goal.PayloadJson, start.Attempt.MilestonesAtStart);

CompleteGoalAttemptResponse result = await FunticoSDK.Instance.CompleteGoalAttempt(start.Attempt, damage);
if (result == null)
{
    if (FunticoSDK.Instance.GetLastCommunityGoalError()?.Error == CommunityGoalErrorCodes.RequestFailed)
        ShowRetryButton(); // completing the same attempt again is safe
    return;
}

ShowContribution(result.Accepted, result.ValueAfter, result.TargetValue, result.MilestonesCrossed);
if (result.ClosedByMe)
    ShowMessage("You landed the final blow!");
```

**Important Notes:**
- All times are UTC
- The last error belongs to the most recent Community Goal call that finished; check it right after the call that returned null

---

## Quests and Loadout Methods

Quests are missions your game describes as data in its quests config: daily orders drawn for each player, career goals, streaks, rank tracks. The server counts what the player does (room, tournament, practice, campaign, Community Goal and ghost results) and the facts your game reports itself, completes quests and pays their rewards: at once, or when the player claims a manual quest. Quests need a signed-in player; for a guest every Quests and Loadout call except `GetLoadouts`, `GetLoadoutsByFunticoIds` and `GetCosmeticCatalog` fails with `GuestNotAllowed` without a request.

Loadout is what a player wears: per slot of the config (a paint, a banner), one owned platform item or one owned **cosmetic**. Cosmetics are game-owned: codes of the game's cosmetic catalog (in its quests config), granted only by the server (quest rewards, support), owned per Funtico account on every device. The game keeps their art; the server knows only the codes. Cosmetics never affect a fight, a score or a reward.

Every method calls the server (nothing is cached) and returns null on failure; `GetLastQuestError` then says why. Failures are logged and do not show an `IErrorHandler` popup.

**Signatures:**
```csharp
public UniTask<QuestsResponse> GetQuests()
public UniTask<QuestClaimResponse> ClaimQuest(string questId, string period = null)
public UniTask<int?> AckQuests(IList<Guid> grantIds)
public UniTask<QuestFactsResponse> ReportQuestFacts(IList<QuestFact> facts, Guid? reportId = null)
public UniTask<LoadoutResponse> GetLoadout()
public UniTask<LoadoutResponse> SetLoadout(string slot, long? itemId)
public UniTask<LoadoutResponse> SetLoadout(string slot, string code)
public UniTask<LoadoutResponse> ClearLoadout(string slot)
public UniTask<LoadoutPlayersResponse> GetLoadouts(IList<int> userIds)
public UniTask<LoadoutPlayersResponse> GetLoadoutsByFunticoIds(IList<int> funticoIds)
public UniTask<CosmeticCatalogResponse> GetCosmeticCatalog()
public QuestErrorResponse GetLastQuestError()
```

### `GetQuests`

The player's boards with every quest's progress, all metric values, and the completions the player has not been shown yet.

**QuestsResponse Properties:**
- `ServerTime` (DateTime)
- `Boards` (List\<QuestBoardDto\>) - `Key`, `Kind` (`QuestBoardKinds.Rotating`: a few quests drawn for each player for every period; `List`: every quest at once; `Track`: quests in order, one tier after another), `Title`, `Period` and `NextResetAt` (rotating boards), `CurrentTier` / `NextTier` (track boards), `Data` (JToken, your own data as configured), `Quests`
- `Quests` (List\<QuestStateDto\>) - `Id`, `Title`, `Text`, `Have` / `Need` (progress; `Have` can be past `Need`, so clamp it for a progress bar), `State` (`QuestStates.Active`, `Claimable`, `Claimed`), `Period` (`"life"`, a day `"d20261204"` or a week `"w20261130"`), `CompletedAt`, `Manual` (the player claims the rewards with `ClaimQuest`), `Rewards` (`Type`, `Amount`, `ItemId`, `Name`, for display; a cosmetic reward has `Type` `"cosmetic"`, its `Code`, and `AlreadyOwned` = the player owns it now), `Data`
- `Metrics` (Dictionary\<string, long\>) - Every metric's current value, by metric id
- `NewGrants` (List\<QuestGrantDto\>) - Completions not shown yet: `Id`, `QuestId`, `Board`, `Period`, `Title`, `State`, `CompletedAt`, `Rewards`, `Delivery` (`QuestDeliveries.None`, `Pending`, `Delivered`, `Failed`). A cosmetic reward is written with the completion, so it is `Delivered` at once; its `AlreadyOwned` is true when the player owned the code before (a repeating quest paying it again): skip its toast

Show each new grant once (a toast), then pass their ids to `AckQuests` so no device of the player shows them again.

### `ClaimQuest`

Claims the rewards of a completed manual quest (`State` = `Claimable`). `period` is the quest's `Period` as `GetQuests` returned it; leave it null for the current one. Claiming a quest that is already claimed returns its grant and pays nothing more. Returns `QuestClaimResponse.Grant`.

### `AckQuests`

Marks grants as shown, by `QuestGrantDto.Id`. Returns how many were marked (0 for an empty list, without a request), or null on failure.

### `ReportQuestFacts`

Reports something that happened in your game for quests to count: facts whose keys your quests config declares (they start with `"game."`). The report is encrypted and signed like other results. Up to 32 facts per report.

**QuestFact Properties:**
- `Key` (string) - 1-64 characters, e.g. `"game.boss_killed"`
- `Value` (long?) - A whole number of 0 or more; 1 when null. Clamped to the config's limit
- `Dims` (Dictionary\<string, object\>) - Details the config's metrics can filter on: strings, numbers or booleans. Only the dims the config declares are kept

Facts over the config's limits (per report and per day) are dropped, not refused: `QuestFactsResponse` returns `Accepted`, `Dropped` and `Completed` (the ids of the quests this report completed). A report counts **once** per report id. The SDK makes the id when `reportId` is null and returns it in `ReportId`; after a failure `GetLastQuestError().ReportId` has it, so send the same facts again with that id.

When a fact belongs to a run, pass it with the run's result instead (`facts` on `CompletePractice`, `CompleteCampaignLevel`, `CompleteGoalAttempt` and `ReportGhostResult`): it is signed together with the result and counts once with it. On those calls invalid facts are left out with a logged error and the result is still sent; `ReportQuestFacts` fails with `InvalidFacts` instead.

**Usage:**
```csharp
var facts = new List<QuestFact>
{
    new QuestFact("game.boss_killed", 1, new Dictionary<string, object> { ["boss"] = "dragon" }),
    new QuestFact("game.modules_crafted", 3)
};

QuestFactsResponse report = await FunticoSDK.Instance.ReportQuestFacts(facts);
if (report == null)
{
    QuestErrorResponse error = FunticoSDK.Instance.GetLastQuestError();
    if (error?.Error == QuestErrorCodes.RequestFailed && error.ReportId != null)
        report = await FunticoSDK.Instance.ReportQuestFacts(facts, error.ReportId); // counts once
}
```

### `GetLoadout`

The player's slots: `LoadoutResponse.Slots`, each with `Slot` (key), `ItemId` (the platform item worn, or null), `Owned` (the items of this slot the player owns), `Code` (the cosmetic worn, or null) and `OwnedCodes` (the cosmetic codes of this slot the player owns and can wear). `LoadoutResponse.Cosmetics` lists every owned cosmetic: `Code`, `Slot`, `Source` (`CosmeticSources.Quest`, `RewardTable`, `Admin`, `Migration`), `SourceRef` (the quest id for `Quest`, else null) and `GrantedAt`, e.g. to show "Earned: Pathfinder" on a tile. Something the player no longer owns is taken off.

Turn your cosmetics screens on only when `GetLoadout` succeeds: `LoadoutDisabled` means the game has no loadout on this environment.

### `SetLoadout`

`SetLoadout(slot, itemId)` wears an owned platform item; `SetLoadout(slot, code)` wears an owned cosmetic in its own slot. `ClearLoadout(slot)` takes the slot off, whatever is worn (a null `code` or `itemId` does the same; pass a typed null, `(string)null`, or the call is ambiguous). Returns the whole loadout. The server checks the slot (`SlotNotFound`), that the cosmetic belongs to it and is enabled (`ItemNotAllowed`) and that the player owns it (`ItemNotOwned`), in that order. At most 10 changes a minute per player (`Busy`).

### `GetLoadouts`

What other players wear, by `UserId` (as the Hall of Fame, the ghost leaderboard and the Community Goal leaderboard show them), at most 100 per call. Works before sign-in. `LoadoutPlayersResponse.Players` lists each player's `UserId`, `Worn` (platform item id by slot key) and `WornCodes` (cosmetic code by slot key: only codes the player owns and that are enabled). Slots with nothing worn are left out.

### `GetLoadoutsByFunticoIds`

The same as `GetLoadouts`, by Funtico account id: for room leaderboards (`LeaderboardItemViewModel.FunticoId`) and tournament leaderboards (`TournamentPlayerViewModel.FunticoId`), which have no `UserId`. At most 100 ids per call (`TooManyPlayers`); ids of 0 (empty seats) are skipped. Each entry of `Players` carries the `FunticoId` it was asked by: find the row by it, not by position. A player the game's server does not know comes back with `UserId` 0 and nothing worn. Do not pass these ids to `GetLoadouts`: a `FunticoId` and a `UserId` are different numbers, and you would show another player's look.

Worn cosmetics in a ghost snapshot (`UploadGhostSnapshot`, `FindGhostOpponent`): put them in the snapshot's top-level `"cosmetics"` object (`{"paint":"paint_pathfinder"}`). The server replaces that object with what the uploader really owns and wears (and removes it when nothing is worn), so opponents never see looks a player has not earned. Keep it out of any checksum of the snapshot.

### `GetCosmeticCatalog`

The game's enabled cosmetics: `CosmeticCatalogResponse.Cosmetics`, each with `Code`, `Slot`, `Name` and `Rarity`. Works before sign-in. Optional: use it to hide a tile the server has disabled. Fails with `LoadoutDisabled` when the game has no cosmetics.

### `GetLastQuestError`

**Returns:** `QuestErrorResponse` - `Error` (string code), `Message` (human-readable, may change) and `ReportId` (Guid?, `ReportQuestFacts` only), or null if the last call succeeded

**Error codes (`QuestErrorCodes`):**
- `QuestsDisabled` - The game has no quests switched on
- `QuestNotFound` - `ClaimQuest`: no quest with this id
- `NotClaimable` - `ClaimQuest`: the quest is not completed in that period, or it pays without a claim
- `InvalidSignature` - `ReportQuestFacts`: the report could not be verified (check the private key passed to `Initialize`)
- `InvalidFacts` - Set by the SDK before sending: a fact without a `Key` or with a longer one, a negative `Value`, no facts or more than 32
- `SlotNotFound` - `SetLoadout`, `ClearLoadout`: the game has no slot with this key
- `ItemNotAllowed` - `SetLoadout`: the item does not go into this slot, or the cosmetic is of another slot, unknown or disabled
- `ItemNotOwned` - `SetLoadout`: the player does not own the item or cosmetic
- `InvalidRequest` - `SetLoadout`: a malformed cosmetic code
- `LoadoutDisabled` - The game has no loadout slots (`GetCosmeticCatalog`: no cosmetics)
- `InventoryUnavailable` - `SetLoadout`: the player's items could not be read just now. Try again
- `TooManyPlayers` - `GetLoadouts`: more than 100 players in one call
- `Busy` - Another update of the same player is running, or `SetLoadout` / `ClearLoadout` more than 10 times a minute. Try again
- `PlayerNotFound` - The player is not known to the game yet
- `GuestNotAllowed` - Set by the SDK: no player is signed in
- `Unauthorized` - Set by the SDK: the player's sign-in is not valid. Call `Authentication` first
- `RequestFailed` - Set by the SDK: no connection, timeout, an unexpected response, or the payload signer could not sign the report (nothing was sent). `Message` has the details

**Usage:**
```csharp
QuestsResponse quests = await FunticoSDK.Instance.GetQuests();
if (quests == null)
    return; // QuestsDisabled, GuestNotAllowed or a network error: hide the quests button

foreach (QuestGrantDto grant in quests.NewGrants)
    ShowToast($"Quest done: {grant.Title}");
await FunticoSDK.Instance.AckQuests(quests.NewGrants.ConvertAll(grant => grant.Id));

foreach (QuestBoardDto board in quests.Boards)
foreach (QuestStateDto quest in board.Quests)
{
    ShowQuest(quest.Title, Math.Min(quest.Have, quest.Need), quest.Need, quest.State);
    if (quest.State == QuestStates.Claimable)
        await FunticoSDK.Instance.ClaimQuest(quest.Id, quest.Period);
}

LoadoutResponse loadout = await FunticoSDK.Instance.SetLoadout("paint", paintItemId);
if (loadout == null && FunticoSDK.Instance.GetLastQuestError()?.Error == QuestErrorCodes.ItemNotOwned)
    ShowMessage("You don't own this paint yet.");

// Cosmetics: a quest reward's toast offers WEAR.
foreach (QuestGrantDto grant in quests.NewGrants)
foreach (QuestRewardDto reward in grant.Rewards)
{
    if (reward.Code == null || reward.AlreadyOwned)
        continue;
    if (await ShowCosmeticToast(reward.Name, offerWear: true))
        await FunticoSDK.Instance.SetLoadout(SlotOf(reward.Code), reward.Code); // SlotOf: your catalog, or GetCosmeticCatalog
}

LoadoutResponse mine = await FunticoSDK.Instance.GetLoadout();
if (mine == null)
    return; // LoadoutDisabled: hide the cosmetics screens
foreach (LoadoutSlotDto slot in mine.Slots)
    ShowSlot(slot.Slot, worn: slot.Code, owned: slot.OwnedCodes);
await FunticoSDK.Instance.ClearLoadout("trail");

LoadoutPlayersResponse others = await FunticoSDK.Instance.GetLoadouts(leaderboardUserIds);
foreach (PlayerLoadoutDto player in others?.Players ?? new List<PlayerLoadoutDto>())
    DrawPlate(player.UserId, player.WornCodes.TryGetValue("banner", out var banner) ? banner : null);
```

**Important Notes:**
- Quest progress is counted by the server; tournament results can reach quests some time after the tournament ends, not at once
- The last error belongs to the most recent Quests or Loadout call that finished; check it right after the call that returned null
- No call lets a game grant a cosmetic: they come from quest rewards and support only

---

## Saves Methods

Your game can keep a player's progress (position, map, inventory, quests) on the Funtico side and read it back on any device. A save is your own JSON text in a named slot, separate for every player and every game. Funtico never reads or changes it: `GetSave` returns exactly the text you wrote, so a hash of it and 64-bit numbers in it stay valid. Saves need no setup. They need a signed-in player; keep a guest's progress on the device.

> **A player can edit their save.** The client writes it, so treat it like any other data from the client: no rewards, currency, items or leaderboard scores may depend on it. If your game has its own server that can check the progress, ask Funtico to accept signed writes only (see [Signed writes](#signed-writes)).

**How writes work:** every write makes a new `Revision`, and the next write names the revision it replaces as `expectedRevision`. If another device or tab saved in between, the write fails with `Conflict` and nothing is lost. There is no way to overwrite without knowing the current revision.

**Limits**, unless Funtico set others for your game:

| Limit | Value |
|---|---|
| Slots per player | 5 |
| Size of one save | 256 KB (UTF-8 bytes of the JSON text) |
| Writes and deletes per player | 30 a minute, all slots together |
| Slot name | 1-32 characters of `a-z`, `0-9`, `_`, `-` |

**Good practice:**
- Save at moments that matter and, if you need it, on a timer of 30 seconds or more. Do not count on saving in `OnApplicationQuit`: a browser may stop the request.
- Send one write of a slot at a time. Two writes with the same `expectedRevision` conflict with each other.
- A `null` response means the call **failed**. An empty slot is a response whose `Save` is `null`. Never start a new game on a failed read.
- Raise `schemaVersion` when the format of your data changes, and check `SchemaVersion` before you use a save. A version newer than your build knows comes from a newer build on another device: ask the player to update, and do not overwrite it.

**Usage:**
```csharp
private const string Slot = "world";
private const int Schema = 3;
private long _revision;   // 0 = the slot is empty
private bool _saving;

public async UniTask<bool> Load()
{
    var response = await FunticoSDK.Instance.GetSave(Slot);
    if (response == null)
        return false;                       // failed: show "try again", do not start a new game
    if (response.Save == null)
    {
        StartNewGame();
        return true;
    }
    if (response.Save.SchemaVersion > Schema)
    {
        AskToUpdateTheGame();
        return false;
    }

    _revision = response.Save.Revision;
    TimeSpan away = response.ServerTime - response.Save.UpdatedAt;   // the server's clock, not the device's
    Restore(response.Save.DataJson, response.Save.SchemaVersion, away);
    return true;
}

public async UniTask<bool> Save(string dataJson)
{
    if (_saving) return false;              // one write at a time
    _saving = true;
    try
    {
        Guid? writeId = null;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var saved = await FunticoSDK.Instance.PutSave(Slot, dataJson, _revision, Schema, writeId);
            if (saved != null)
            {
                _revision = saved.Revision;
                return true;
            }

            var error = FunticoSDK.Instance.GetLastSaveError();
            if (error.Error == SaveErrorCodes.Conflict)
                AskWhichProgressToKeep();   // another device saved: read the slot again first
            if (error.Error != SaveErrorCodes.RequestFailed && error.Error != SaveErrorCodes.Busy)
                return false;

            writeId = error.WriteId;        // the same id: never written twice
            await UniTask.Delay(2000, ignoreTimeScale: true);
        }
        return false;
    }
    finally
    {
        _saving = false;
    }
}
```

### `GetSave`

Reads a save with its data.

**Signature:**
```csharp
public UniTask<SaveResponse> GetSave(string slot)
```

**Returns:** `UniTask<SaveResponse>` - `null` on failure, otherwise:
- `Save` - `null` when the slot is empty, otherwise `Slot`, `DataJson` (exactly the text that was written), `Revision` (the `expectedRevision` of the next write), `SchemaVersion`, `Size` (UTF-8 bytes) and `UpdatedAt` (UTC)
- `ServerTime` - The server's clock when it was read (UTC). `ServerTime - Save.UpdatedAt` is how long the player was away

### `PutSave`

Writes a save.

**Signature:**
```csharp
public UniTask<SavePutResponse> PutSave(string slot, string dataJson, long expectedRevision = 0, int schemaVersion = 1,
    Guid? writeId = null, bool signed = false)
```

**Parameters:**
- `slot` - The slot name
- `dataJson` - Your JSON text, for example from `JsonUtility.ToJson`
- `expectedRevision` - The `Revision` from your last `GetSave` or `PutSave` of this slot. Leave it at 0 only when the slot is empty; if it is not, the call fails with `Conflict`
- `schemaVersion` - Your number for the format of the data, 1 or more
- `writeId` - The id of this one write. The SDK makes one when you leave it out
- `signed` - `true` signs the write with the game's signer

**Returns:** `UniTask<SavePutResponse>` - `Slot`, `Revision`, `UpdatedAt`, or `null` on failure

**Retrying:** after `RequestFailed` or `Busy`, call `PutSave` again with the same arguments and `GetLastSaveError().WriteId`. If the first try did go through, you get the revision it made instead of a `Conflict`.

### `ListSaves`

The player's saves in this game, by slot name, without their data.

**Signature:**
```csharp
public UniTask<SavesResponse> ListSaves()
```

### `DeleteSave`

Deletes a save and its backups. A save that is not at `expectedRevision` is kept, and the call fails with `Conflict`.

**Signature:**
```csharp
public UniTask<SaveDeleteResponse> DeleteSave(string slot, long expectedRevision, Guid? writeId = null, bool signed = false)
```

**Returns:** `UniTask<SaveDeleteResponse>` - `Deleted` is `false` when the slot was already empty. `null` on failure

### `ListSaveBackups` and `GetSaveBackup`

Older versions of a save. While the game saves, a version is kept about once an hour, and always when the `schemaVersion` changes. The 3 newest are kept, plus the newest one from before a `schemaVersion` change. To restore one, write its `DataJson` back with `PutSave` over the current revision.

**Signature:**
```csharp
public UniTask<SaveBackupsResponse> ListSaveBackups(string slot)
public UniTask<SaveResponse> GetSaveBackup(string slot, long revision)
```

`GetSaveBackup` answers with `Save` = `null` when that version is no longer kept.

### `GetPublicSave` and `GetPublicSaveByFunticoId`

Another player's save, for example to show their base in a player profile. Only slots that Funtico opened for your game can be read, and none are open at first: tell Funtico which slot to open. Anyone can then read that slot of any player, so keep nothing personal in it, and no run in progress. Every other slot stays readable by its owner only, and writing always does. Works before sign-in.

**Signature:**
```csharp
public UniTask<PublicSaveResponse> GetPublicSave(int userId, string slot)
public UniTask<PublicSaveResponse> GetPublicSaveByFunticoId(int funticoId, string slot)
```

- `userId` - The player's `UserId`, as the Hall of Fame and the ghost and Community Goal leaderboards show it
- `funticoId` - The Funtico account id of room and tournament leaderboards (`LeaderboardItemViewModel.FunticoId`, `TournamentPlayerViewModel.FunticoId`). Not the same number as `userId`

**Returns:** `UniTask<PublicSaveResponse>` - `ServerTime` and `Save` (`SchemaVersion`, `UpdatedAt`, `DataJson`). `Save` is `null` when that player has saved nothing in the slot. The whole response is `null` when the slot is not open (`SlotNotPublic`) or the call failed: `GetLastSaveError()` says which.

`DataJson` was written by that player's client. Check it like any outside data, and use it for display only.

**Usage:**
```csharp
var answer = await FunticoSDK.Instance.GetPublicSaveByFunticoId(row.FunticoId, "camp");
if (answer == null) ShowCampUnavailable();
else if (answer.Save == null) ShowNoCampYet();
else ShowCamp(answer.Save.DataJson);
```

### Signed writes

Funtico can switch your game to signed writes only. Then a write without `signed: true` fails with `SignatureRequired`, and reading works as before. This protects the save only when the private key is not in the client, that is when you initialize with your own `IPayloadSigner` whose backend checks the progress.

With `signed: true` the SDK calls `Sign` with `PayloadKind.Save`, the write id as the salt id, and this JSON:

```json
{"WriteId":"…","UserId":101,"Action":"put","Slot":"world","ExpectedRevision":12,"SchemaVersion":3,"DataJson":"{…}"}
```

`Action` is `put` or `delete`; a delete has no `SchemaVersion` and no `DataJson`. A signed write is accepted only for that player, slot and revision.

What your backend must do before it signs:
1. Find out from the player's token who the player is, and refuse any other `UserId`.
2. Read the current save itself with that token and refuse when its `Revision` is not `ExpectedRevision` (0 for an empty slot). Never take the previous state from the client.
3. Check that `DataJson` can follow from that save.
4. Refuse `delete`, or a deleted save can be replaced by the player's old first save. To let a player start over, sign a write of a fresh world instead.

### `GetLastSaveError`

Why the last Saves call failed, or `null` if it succeeded. Read it right after the call.

**Signature:**
```csharp
public SaveErrorResponse GetLastSaveError()
```

**Returns:** `Error` (below), `Message`, `CurrentRevision` (with `Conflict`: the slot's revision now, 0 when it is empty), `RetryAfterSeconds` (with `RateLimited`) and `WriteId` (the write that failed; `null` for reads).

**SaveErrorCodes:**
- `Conflict` - The slot is not at `expectedRevision`. Nothing was written. Read the slot again and let the player choose
- `SaveTooLarge` - The save is over the game's size limit
- `TooManySaves` - The player already has as many slots as the game allows
- `RateLimited` - Too many writes in a minute
- `InvalidSlot`, `InvalidData`, `InvalidRequest` - The slot name, the JSON or another argument is not valid, or the `writeId` was already used for other data
- `SignatureRequired`, `InvalidSignature` - The game accepts signed writes only, or the signature does not match the game, player or slot
- `Busy` - Other writes of this player are in progress; try again with the same `writeId`
- `SavesDisabled` - Saves are switched off for this game
- `SlotNotPublic` - `GetPublicSave`: the slot is not open to other players
- `GuestNotAllowed`, `Unauthorized` - No player is signed in, or the sign-in is not valid
- `RequestFailed` - No answer, an unexpected one, or the signer could not sign. Whether the save was written is not known: repeat the write with the same `writeId`

---

## Usage Examples

### Complete Game Flow Example

```csharp
using System;
using System.Collections.Generic;
using FunticoGamesSDK;
using FunticoGamesSDK.ViewModels;
using FunticoGamesSDK.RoomsProviders;
using Cysharp.Threading.Tasks;
using FunticoGamesSDK.APIModels;
using FunticoGamesSDK.APIModels.UserData;
using Newtonsoft.Json;
using UnityEngine;

public class GameFlowExample : MonoBehaviour
{
    private RoomData currentRoomData;
    private int currentScore = 0;
    
    // ===== 1. INITIALIZATION =====
    private async void Start()
    {
        await InitializeSDK();
        await CheckReconnection();
        await LoadGameData();
    }
    
    private async UniTask InitializeSDK()
    {
        await FunticoSDK.Instance.Initialize(
            FunticoSDK.Environment.STAGING,
            "private-key",
            "public-key",
            GetUserToken(),
            new MyErrorHandler()
        );
        Debug.Log("SDK Initialized!");
    }
    
    // ===== 2. CHECK FOR UNFINISHED SESSIONS =====
    private async UniTask CheckReconnection()
    {
        UnfinishedSessionsResponse sessionsResponse = 
            await FunticoSDK.Instance.UserHasUnfinishedSession_Client();
        
        bool hasUnfinished = sessionsResponse != null && sessionsResponse.SavedSessions.Count > 0;
        
        if (hasUnfinished)
        {
            // Show list of unfinished sessions to user or auto-select first
            var session = sessionsResponse.SavedSessions[0];
            
            bool shouldResume = await ShowResumeDialog(session);
            if (shouldResume)
            {
                string sessionData = await FunticoSDK.Instance.ReconnectToUnfinishedSession_Client(session.Id);
                
                // Restore room data from session
                currentRoomData = new RoomData()
                {
                    EventId = session.SessionId,
                    SessionOrMatchId = session.SaveSessionId
                };
                
                RestoreGameState(sessionData);
                return;
            }
        }
        
        ShowMainMenu();
    }
    
    // ===== 3. LOAD GAME DATA =====
    private async UniTask LoadGameData()
    {
        var userTask = await FunticoSDK.Instance.GetUserData();
        var balanceTask = await FunticoSDK.Instance.GetBalance();
        var roomsTask = await FunticoSDK.Instance.GetRooms(null);
        
        DisplayUserInfo(userTask, balanceTask);
        DisplayAvailableRooms(roomsTask);
    }
    
    // ===== 4. JOIN A ROOM =====
    public async void OnJoinRoomButtonClick(string roomGuid)
    {
        // Get room details
        RoomViewModel room = await FunticoSDK.Instance.GetRoom(roomGuid);
        
        // Validate KYC if required
        if (room.RequireKyc)
        {
            UserData userData = FunticoSDK.Instance.GetCachedUserData();
            if (!userData.KYCVerified)
            {
                ShowError("KYC verification required for this room");
                return;
            }
        }

        // Check affordability
        if (!room.IsFree && !room.UserCanJoinWithVoucher && room.Ticket.Type == TicketType.Currency)
        {
            bool canAfford = FunticoSDK.Instance.CanAffordFromCache(
                EntryFeeType.Tico,
                (int)room.EntryFee
            );
            
            if (!canAfford)
            {
                ShowError("Not enough currency!");
                return;
            }
        }
        
        // Join room
        currentRoomData = await FunticoSDK.Instance.JoinRoom(roomGuid);
        
        if (currentRoomData != null)
        {
            await StartGameSession();
        }
        else
        {
            ShowError("Failed to join room");
        }
    }
    
    // ===== 5. CREATE SESSION =====
    private async UniTask StartGameSession()
    {
        var sessionData = new
        {
            eventId = currentRoomData.EventId,
            sessionId = currentRoomData.SessionOrMatchId,
            startTime = DateTime.UtcNow,
            version = Application.version
        };
        
        SavedSessionResponse sessionResponse = await FunticoSDK.Instance.CreateSession_Client(
            JsonConvert.SerializeObject(sessionData),
            GameTypeEnum.Rooms,
            currentRoomData.EventId,
            currentRoomData.SessionOrMatchId
        );
        
        if (sessionResponse != null)
        {
            Debug.Log($"Session created! ID: {sessionResponse.Id}");
            StartGameplay();
        }
        else
        {
            Debug.LogError("Failed to create session");
        }
    }
    
    // ===== 6. GAMEPLAY & EVENT RECORDING =====
    private void StartGameplay()
    {
        currentScore = 0;
        // Start game logic...
    }
    
    public void OnScoreChanged(int newScore)
    {
        currentScore = newScore;
        
        // Record score update event
        RecordGameEvent("score_update", new { score = currentScore });
    }
    
    public void OnLevelComplete(int level)
    {
        RecordGameEvent("level_complete", new { level, score = currentScore });
    }
    
    public void OnPowerUpUsed(string powerUpId)
    {
        RecordGameEvent("powerup_used", new { powerUpId });
    }
    
    private void RecordGameEvent(string eventType, object eventData)
    {
        var gameEvent = new
        {
            type = eventType,
            data = eventData,
            timestamp = DateTime.UtcNow
        };
        
        FunticoSDK.Instance.RecordEvent_Client(
            JsonConvert.SerializeObject(gameEvent)
        );
    }
    
    // ===== 7. UPDATE SESSION (CHECKPOINTS) =====
    public async void OnCheckpointReached(int checkpointId)
    {
        var updateData = new
        {
            checkpoint = checkpointId,
            score = currentScore,
            timestamp = DateTime.UtcNow
        };
        
        await FunticoSDK.Instance.UpdateSession_Client(
            JsonConvert.SerializeObject(updateData)
        );
        
        Debug.Log("Checkpoint saved!");
    }
    
    // ===== 8. FINISH GAME =====
    public async void OnGameComplete()
    {
        bool success = await FunticoSDK.Instance.FinishRoomSession_Client(
            currentRoomData.EventId,
            currentRoomData.SessionOrMatchId,
            currentScore
        );
        
        if (success)
        {
            await ShowResults();
        }
        else
        {
            ShowError("Failed to submit score");
        }
    }
    
    // ===== 9. SHOW LEADERBOARD =====
    private async UniTask ShowResults()
    {
        RoomLeaderboardViewModel leaderboard = await FunticoSDK.Instance.GetLeaderboard(
            currentRoomData.EventId,
            currentRoomData.SessionOrMatchId,
            null
        );
        
        Debug.Log($"Your Place: {leaderboard.UserPlace}");
        Debug.Log($"Your Earnings: {leaderboard.YourTicoEarnings} TICO");
        Debug.Log($"Multiplier: x{leaderboard.Multiplier}");
        
        DisplayLeaderboard(leaderboard);
    }
    
    // Helper methods (implement based on your UI)
    private string GetUserToken() => PlayerPrefs.GetString("UserToken");
    private async UniTask<bool> ShowResumeDialog() { /* Show UI */ return true; }
    private void RestoreGameState(string data) { /* Restore game */ }
    private void ShowMainMenu() { /* Show menu */ }
    private void DisplayUserInfo(UserData user, BalanceResponse balance) { /* Update UI */ }
    private void DisplayAvailableRooms(List<RoomViewModel> rooms) { /* Update UI */ }
    private void ShowError(string message) { /* Show error */ }
    private void DisplayLeaderboard(RoomLeaderboardViewModel leaderboard) { /* Show UI */ }
}

// Example error handler
public class MyErrorHandler : IErrorHandler
{
    public void ShowError(string errorMessage, string errorTitle = "Error", 
        string buttonText = "OK", Action additionalActionOnCloseClick = null)
    {
        Debug.LogError($"{errorTitle}: {errorMessage}");
    }
}
```

---

### Complete Tournament Flow Example

```csharp
using System;
using System.Collections.Generic;
using FunticoGamesSDK;
using FunticoGamesSDK.ViewModels;
using FunticoGamesSDK.APIModels;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

public class TournamentFlowExample : MonoBehaviour
{
    private Guid currentTournamentId;
    private string currentSaveScoreId;
    private int currentScore = 0;

    // ===== 1. BROWSE TOURNAMENTS =====
    public async UniTask LoadTournaments()
    {
        List<TournamentViewModel> tournaments = await FunticoSDK.Instance.GetTournaments(
            filter: TournamentsFilterEnum.OnGoing
        );

        foreach (var t in tournaments)
        {
            Debug.Log($"{t.Name} ({t.Guid}) | Ends: {t.EndDate} | Fee: {t.EntryFee} {t.EntryFeeType}");
        }

        // The tournament methods take a Guid
        if (tournaments.Count > 0)
            currentTournamentId = Guid.Parse(tournaments[0].Guid);
    }

    // ===== 2. VIEW PRIZES =====
    public async UniTask ShowPrizes(Guid tournamentId)
    {
        TournamentPrizesViewModel prizes = await FunticoSDK.Instance.GetPrizes(tournamentId);

        foreach (var range in prizes.Prizes)
        {
            string rewards = string.Join(", ", range.Prizes.ConvertAll(p => $"{p.Amount} {p.Name}"));
            Debug.Log($"Places #{range.From}–{range.To}: {rewards}");
        }
    }

    // ===== 3. CHOOSE A COMMUNITY (optional) =====
    private Guid? currentCommunityId;

    public async UniTask OnTournamentSelected(Guid tournamentId)
    {
        currentTournamentId = tournamentId;

        var communities = await FunticoSDK.Instance.GetTournamentCommunities(tournamentId);
        currentCommunityId = communities.Count > 0 ? Guid.Parse(communities[0].Uuid) : (Guid?)null;

        ShowPlayButton();
    }

    // ===== 4. JOIN + ENTER (every attempt) =====
    public async UniTask OnPlayButtonClick()
    {
        // A join covers one attempt, so join again before every EnterTournament
        bool joined = await FunticoSDK.Instance.JoinTournament(currentTournamentId, currentCommunityId);

        if (!joined)
        {
            Debug.LogError("Failed to join tournament");
            return;
        }

        TournamentEnterData enterData = await FunticoSDK.Instance.EnterTournament(currentTournamentId);

        if (enterData != null)
        {
            // The saveScoreId is TournamentScoreUuid, not LocalTournamentUuid
            currentSaveScoreId = enterData.TournamentScoreUuid;
            Debug.Log($"Entered! SaveScore ID: {currentSaveScoreId}");
            StartGameplay();
        }
        else
        {
            Debug.LogError("Failed to enter tournament");
        }
    }

    // ===== 5. GAMEPLAY =====
    private void StartGameplay()
    {
        currentScore = 0;
        // Start game logic...
    }

    public void OnScoreChanged(int newScore)
    {
        currentScore = newScore;
    }

    // ===== 6. SUBMIT RESULT (client build) =====
    public async void OnGameComplete(bool success)
    {
        var customData = JsonConvert.SerializeObject(new
        {
            timeSeconds = 120,
            levelReached = 5
        });

        bool submitted = await FunticoSDK.Instance.ResultTournament_Client(
            currentTournamentId,
            currentSaveScoreId,
            score: currentScore,
            isSuccess: success,
            customData: customData
        );

        if (submitted)
        {
            Debug.Log("Result submitted!");
            await ShowLeaderboard();
        }
        else
        {
            Debug.LogError("Failed to submit result");
        }
    }

    // ===== 7. VIEW LEADERBOARD =====
    private async UniTask ShowLeaderboard()
    {
        TournamentLeaderboardViewModel leaderboard =
            await FunticoSDK.Instance.GetTournamentLeaderboard(currentTournamentId);

        if (leaderboard == null) return;

        Debug.Log($"Total players: {leaderboard.TotalPlayers}");

        if (leaderboard.CurrentPlayer != null)
            Debug.Log($"My rank: #{leaderboard.CurrentPlayer.Place}, score: {leaderboard.CurrentPlayer.Points}");

        foreach (var player in leaderboard.Players)
            Debug.Log($"#{player.Place} {player.Name} — {player.Points}");
    }

    // ===== 8. VIEW HISTORY =====
    public async UniTask ShowHistory()
    {
        TournamentHistoryViewModel history =
            await FunticoSDK.Instance.GetTournamentsHistory(page: 1, perPage: 10);

        Debug.Log($"Total tournaments played: {history.Meta?.Total}");

        foreach (var entry in history.Entries)
        {
            Debug.Log($"{entry.TournamentName} — Place #{entry.LeaderboardPlace}, Best score: {entry.BestScore}");
        }
    }

    // Helper stubs
    private void ShowPlayButton() { /* Show UI */ }
}
```

---

For more information, see:
- [README](./README.md) - Installation and quick start
- [ARCHITECTURE](./ARCHITECTURE.md) - Internal architecture and services

