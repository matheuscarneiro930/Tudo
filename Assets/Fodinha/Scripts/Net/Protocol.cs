using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Fodinha.Net
{
    /// <summary>
    /// Protocolo entre o app e o servidor: mensagens JSON em WebSocket, no formato {"t": tipo, "d": dados}.
    /// O cliente só envia PEDIDOS; o servidor valida tudo e responde com estado (sala) e visão filtrada (partida).
    /// </summary>
    public static class Protocol
    {
        /// <summary>Muda quando o formato das mensagens muda de forma incompatível.</summary>
        public const int Version = 1;

        /// <summary>Caminho do WebSocket no servidor.</summary>
        public const string Path = "/ws";

        /// <summary>Tamanho máximo de uma mensagem do cliente (proteção do servidor).</summary>
        public const int MaxClientMessageBytes = 16 * 1024;

        /// <summary>Pedidos do cliente para o servidor.</summary>
        public static class ToServer
        {
            public const string Hello = "hello";
            public const string ListRooms = "list_rooms";
            public const string CreateRoom = "create_room";
            public const string JoinRoom = "join_room";
            public const string LeaveRoom = "leave_room";
            public const string UpdateOptions = "update_options";
            public const string AddBot = "add_bot";
            public const string RemoveBot = "remove_bot";
            public const string StartMatch = "start_match";
            public const string Bet = "bet";
            public const string Play = "play";
            public const string Resume = "resume";
            public const string Ping = "ping";
            public const string GetProfile = "get_profile";
            public const string GetRanking = "get_ranking";
            public const string ClaimReward = "claim_reward";
            public const string SetAvatar = "set_avatar";
            public const string BuyItem = "buy_item";
            public const string EquipItem = "equip_item";
            public const string RedeemCode = "redeem_code";
            /// <summary>Mensagem pronta na partida (<see cref="ChatMsg"/>: só o número da mensagem).</summary>
            public const string Chat = "chat";
            /// <summary>Excluir a própria conta (moedas, itens, vitórias e nome no ranking) para sempre.</summary>
            public const string DeleteAccount = "delete_account";
            /// <summary>Sugestão escrita pelo jogador (<see cref="SuggestionMsg"/>). Vai só para o dono do jogo, ninguém mais vê.</summary>
            public const string Suggestion = "suggestion";
        }

        /// <summary>Mensagens do servidor para o cliente.</summary>
        public static class ToClient
        {
            public const string Welcome = "welcome";
            public const string RoomList = "room_list";
            public const string RoomState = "room_state";
            public const string Match = "match";
            public const string LeftRoom = "left_room";
            public const string Error = "error";
            public const string Pong = "pong";
            public const string Profile = "profile";
            public const string Ranking = "ranking";
            /// <summary>Alguém da sala mandou uma mensagem pronta (<see cref="ChatDto"/>).</summary>
            public const string Chat = "chat";
            /// <summary>A conta foi excluída: o app esquece o token (a próxima conexão cria uma conta nova).</summary>
            public const string AccountDeleted = "account_deleted";
            /// <summary>A sugestão chegou e foi guardada.</summary>
            public const string SuggestionReceived = "suggestion_received";
        }

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            Formatting = Formatting.None
        };

        private static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);

        public static string Encode(string type, object payload = null)
        {
            var env = new Envelope { t = type, d = payload != null ? JToken.FromObject(payload, Serializer) : null };
            return JsonConvert.SerializeObject(env, Settings);
        }

        public static bool TryDecode(string json, out Envelope envelope)
        {
            envelope = null;
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                envelope = JsonConvert.DeserializeObject<Envelope>(json, Settings);
                return envelope != null && !string.IsNullOrEmpty(envelope.t);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        /// <summary>Lê os dados da mensagem. Retorna null se não houver ou se forem inválidos.</summary>
        public static T Payload<T>(Envelope envelope) where T : class
        {
            if (envelope?.d == null || envelope.d.Type == JTokenType.Null) return null;
            try
            {
                return envelope.d.ToObject<T>(Serializer);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>Envelope de toda mensagem.</summary>
    public sealed class Envelope
    {
        public string t;
        public JToken d;
    }

    /// <summary>Códigos de erro enviados pelo servidor.</summary>
    public static class ErrorCodes
    {
        public const string BadMessage = "bad_message";
        public const string Version = "version";
        public const string NotHello = "not_hello";
        public const string RoomNotFound = "room_not_found";
        public const string RoomFull = "room_full";
        public const string RoomInMatch = "room_in_match";
        public const string NotInRoom = "not_in_room";
        public const string NotOwner = "not_owner";
        public const string InvalidOptions = "invalid_options";
        public const string NeedPlayers = "need_players";
        public const string NotInMatch = "not_in_match";
        public const string Action = "action";
        public const string ServerFull = "server_full";
        public const string NotEnoughCoins = "not_enough_coins";
        public const string RewardUnavailable = "reward_unavailable";
        public const string Shop = "shop";
        public const string Code = "code";
        /// <summary>Limite de segurança atingido (muitas contas, tentativas ou mensagens). Tente mais tarde.</summary>
        public const string TooMany = "too_many";
        /// <summary>Sugestão vazia ou curta demais.</summary>
        public const string Suggestion = "suggestion";
    }
}
