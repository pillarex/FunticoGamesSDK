using System;

namespace FunticoGamesSDK
{
    public static class APIConstants
    {
        public const string API_PROD = "https://funtico-sdk.azurewebsites.net";
        public const string API_STAGING = "https://funtico-sdk-staging.azurewebsites.net";
        public const string FUNTICO_BASE_PROD = "https://funtico.com";
        public const string FUNTICO_BASE_STAGING = "https://staging.funtico.com";
        public const string FUNTICO_API_BASE_PROD = "https://api.funtico.com";
        public const string FUNTICO_API_BASE_STAGING = "https://staging.api.funtico.com";
        private static FunticoSDK.Environment _env = FunticoSDK.Environment.STAGING;

        public static string API => _env switch {
            FunticoSDK.Environment.STAGING => API_STAGING,
            FunticoSDK.Environment.PROD => API_PROD,
            _ => throw new ArgumentOutOfRangeException()
        };

        public static string FUNTICO_BASE => _env switch {
            FunticoSDK.Environment.STAGING => FUNTICO_BASE_STAGING,
            FunticoSDK.Environment.PROD => FUNTICO_BASE_PROD,
            _ => throw new ArgumentOutOfRangeException()
        };

        public static string FUNTICO_API_BASE => _env switch {
            FunticoSDK.Environment.STAGING => FUNTICO_API_BASE_STAGING,
            FunticoSDK.Environment.PROD => FUNTICO_API_BASE_PROD,
            _ => throw new ArgumentOutOfRangeException()
        };

        public static void SetupEnvironment(FunticoSDK.Environment env)
        {
            _env = env;
        }

        #region Funtico

        public static string GENERATE_GAME_LINK => FUNTICO_API_BASE + "/api/v1/web/generate-game-link";
        public static string VERIFICATION => FUNTICO_BASE + "/profile/verification";
        public static string USERS_INFO => FUNTICO_API_BASE + "/api/v1/web/users";
        public static string FUNTICO_SHOP => FUNTICO_BASE + "/shop";

        #endregion

        #region Authentication
        public static string GUEST_LOGIN => API + "/Auth/guest-login";
        public static string FUNTICO_LOGIN => API + "/Auth/funtico-auth";
        #endregion
        
        #region User
        public static string USER_BALANCE => API + "/User/get-balance";
        public static string USER_ALL_DATA => API + "/User/get-full-data";
        public static string VOUCHERS => API + "/User/vouchers";
        public static string VOUCHERS_STATIC_DATA => API + "/User/vouchers-data";
        public static string COMPLETE_PRACTICE => API + "/User/complete-practice";
        #endregion

        #region Tournaments

        public static string Get_Tournaments => API + "/SpecialTournaments/all-tournaments";
        public static string Get_Tournament_Details_Light => API + "/SpecialTournaments/light-tournament-details";
        public static string Get_Tournament_Leaderboard => API + "/SpecialTournaments/get-special-tournament-leaderboard";
        public static string Get_Tournament_Communities => API + "/SpecialTournaments/get-tournaments-communities";
        public static string Get_Join_Tournament => API + "/SpecialTournaments/join-tournament";
        public static string Post_Tournament_Result => API + "/SpecialTournaments/result-tournament";
        public static string Post_Tournament_Result_Client => API + "/SpecialTournaments/result-tournament-client";
        public static string Get_Enter_Tournament => API + "/SpecialTournaments/enter-tournament";
        public static string Get_Tournament_Prizes => API + "/SpecialTournaments/get-prizes";
        public static string Get_Tournaments_History => API + "/SpecialTournaments/history";

        #endregion

        #region Rooms

        public static string Get_Room_Public => API + "/Rooms/get-room-public";
        public static string Get_Room => API + "/Rooms/get-room";
        public static string Get_Rooms => API + "/Rooms/get-rooms";
        public static string Post_Join_Room => API + "/Rooms/join-room";
        public static string Post_Room_Started => API + "/Rooms/start-room-sp";
        public static string Post_Score_Match => API + "/Rooms/end-room-sp";
        public static string Get_Pre_Paid => API + "/Rooms/pre-paid";
        public static string Get_Room_Settings => API + "/Rooms/game-settings";
        public static string Get_Room_Settings_Server => API + "/Rooms/game-settings-server";
        public static string Post_Room_Started_Server => API + "/Rooms/start-room-mp";
        public static string Post_Score_Match_Server => API + "/Rooms/end-room-mp";
        public static string Post_Score_List_Match_Server => API + "/Rooms/end-room-all-users";
        public static string Get_Room_Leaders => API + "/Rooms/leaders";
        public static string Get_Rooms_History => API + "/Rooms/history";
        public static string Get_Room_Session_History => API + "/Rooms/get-history";
        public static string Get_Tiers => API + "/Rooms/tiers";

        #endregion

        #region HallOfFame

        public static string Get_Hall_Of_Fame_Global => API + "/HallOfFame/global";
        public static string Get_Hall_Of_Fame_Monthly => API + "/HallOfFame/monthly";
        public static string Get_Hall_Of_Fame_Distribution => API + "/HallOfFame/distribution";

        #endregion

        #region Campaign

        public static string Get_Campaign_Availability => API + "/Campaign/availability";
        public static string Get_Campaign_Levels => API + "/Campaign/levels";
        public static string Post_Campaign_Start_Level => API + "/Campaign/start-level";
        public static string Post_Campaign_Complete_Level => API + "/Campaign/complete-level";
        public static string Get_Campaign_Guest_Config => API + "/Campaign/guest/config";
        public static string Post_Campaign_Guest_Session => API + "/Campaign/guest/session";
        public static string Post_Campaign_Guest_Claim => API + "/Campaign/guest/claim";

        #endregion

        #region Inventory

        public static string Get_Inventory => API + "/Inventory";
        public static string Get_Inventory_Recipes => API + "/Inventory/recipes";
        public static string Post_Inventory_Craft => API + "/Inventory/craft";
        public static string Post_Inventory_Fuse => API + "/Inventory/fuse";
        public static string Get_Recent_Rewards => API + "/Rewards/recent";

        #endregion

        #region Ghost

        public static string Get_Ghost_Pools => API + "/Ghost/pools";
        public static string Get_Ghost_Run => API + "/Ghost/run";
        public static string Post_Ghost_Run_Start => API + "/Ghost/run/start";
        public static string Post_Ghost_Run_Abandon => API + "/Ghost/run/abandon";
        public static string Post_Ghost_Find => API + "/Ghost/find";
        public static string Post_Ghost_Upload => API + "/Ghost/upload";
        public static string Post_Ghost_Report => API + "/Ghost/report";
        public static string Get_Ghost_Report_Summary => API + "/Ghost/report-summary";
        public static string Get_Ghost_History => API + "/Ghost/history";
        public static string Get_Ghost_Leaderboard => API + "/Ghost/leaderboard";

        #endregion

        #region CommunityGoal

        public static string Get_Community_Goal => API + "/CommunityGoal";
        public static string Get_Community_Goal_By_Id => API + "/CommunityGoal/goal";
        public static string Post_Community_Goal_Attempt_Start => API + "/CommunityGoal/attempt/start";
        public static string Post_Community_Goal_Attempt_Complete => API + "/CommunityGoal/attempt/complete";

        #endregion

        #region Purchases

        public static string Get_Purchases_Products => API + "/Purchases/products";
        public static string Post_Purchases_Buy => API + "/Purchases/buy";
        public static string Get_Purchases_History => API + "/Purchases/history";
        public static string Get_Purchase => API + "/Purchases";

        #endregion

        #region Saves

        public static string Saves => API + "/Saves";

        #endregion

        #region Quests

        public static string Get_Quests => API + "/Quests";
        public static string Post_Quests_Claim => API + "/Quests/claim";
        public static string Post_Quests_Ack => API + "/Quests/ack";
        public static string Post_Quests_Fact => API + "/Quests/fact";
        public static string Get_Loadout => API + "/Loadout";
        public static string Put_Loadout => API + "/Loadout";
        public static string Post_Loadout_Players => API + "/Loadout/players";
        public static string Get_Cosmetics_Catalog => API + "/Cosmetics/catalog";

        #endregion

        #region Session

        #region Client

        public static string UNFINISHED_SESSION => API + "/Session/any-unfinished-sessions";
        public static string CREATE_SESSION => API + "/Session/create-session";
        public static string UPDATE_SESSION => API + "/Session/update-session";
        public static string RECONNECT_TO_SESSION => API + "/Session/reconnect-to-session";

        #endregion

        #region Server

        public static string SERVER_CREATE_SESSION => API + "/Session/create-server-session";
        public static string SERVER_CLOSE_SESSION => API + "/Session/close-server-session";
        public static string SERVER_USER_LEAVE_SESSION => API + "/Session/server-session-user-leave";

        #endregion

        #endregion

#if USE_FUNTICO_MATCHMAKING
        #region Matchmaking

        public static string MATCHMAKER_HUB => API + "/matchmaker";

        #endregion
#endif

        public static string WithQuery(string url, params string[] additional) =>
            $"{url}?{string.Join("&", additional)}";
        public static string GetUrlAPIWithId(string urlAPI, string id) => $"{urlAPI}/{id}";
        public static string GetUrlAPIWithId(string urlAPI, float id) => $"{urlAPI}/{id}";
    }
}