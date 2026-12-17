using System;
using System.Collections.Generic;
using System.Linq;
using Fodinha.Core;
using Fodinha.Hosting;
using Fodinha.Net;

namespace Fodinha.Server
{
    /// <summary>Uma conexão de cliente (WebSocket real ou falsa nos testes).</summary>
    public interface IClientLink
    {
        void Send(string json);
        void Close();

        /// <summary>IP de quem conectou (para os limites de segurança).</summary>
        string Address { get; }
    }

    public sealed class ServerOptions
    {
        /// <summary>Tempo para um jogador desconectado no lobby voltar antes de perder o lugar (5 min).</summary>
        public float LobbyDisconnectGraceSeconds = 300f;

        /// <summary>Tempo para quem caiu no meio da partida voltar (o bot joga por ele). Depois disso, perde o lugar.</summary>
        public float MatchReconnectSeconds = 300f;

        /// <summary>Partida sem nenhum humano conectado por este tempo é encerrada.</summary>
        public float AbandonedMatchSeconds = 300f;

        /// <summary>Jogador sem sala e sem conexão por este tempo é esquecido (token deixa de valer).</summary>
        public float ForgetPlayerSeconds = 1800f;

        public int MaxRooms = 2000;
        public int MaxPublicRoomsListed = 50;

        /// <summary>Moedas por vídeo assistido, até o saldo chegar em <see cref="RewardCap"/>.</summary>
        public int RewardAmount = 100;
        public int RewardCap = AccountBook.StartingCoins;
        /// <summary>Intervalo mínimo entre duas recompensas da mesma conta.</summary>
        public float RewardCooldownSeconds = 20f;
        public int RankingSize = 50;
        /// <summary>Código VIP do dono (variável VIP_CODE no Render): quem digitar fica sem anúncios. Vazio = desligado.</summary>
        public string VipCode = "";
        /// <summary>Tentativas erradas de código antes de bloquear por <see cref="CodeLockSeconds"/>.</summary>
        public int MaxCodeFailures = 5;
        public float CodeLockSeconds = 600f;
        public PacingSettings Pacing = new PacingSettings();

        // ---- Segurança (limites contra robôs e abusos). Valores pensados para não atrapalhar uma turma
        // ---- jogando no mesmo Wi-Fi (mesmo IP), mas barrar scripts.

        /// <summary>Contas novas por IP por hora (o resto recebe "tente mais tarde").</summary>
        public int MaxNewAccountsPerAddress = 20;
        /// <summary>Contas novas no servidor inteiro por hora (protege o banco).</summary>
        public int MaxNewAccountsGlobal = 400;
        public float NewAccountWindowSeconds = 3600f;

        /// <summary>Vídeos premiados por conta e por IP a cada 24 h.</summary>
        public int MaxRewardsPerAccountPerDay = 12;
        public int MaxRewardsPerAddressPerDay = 40;

        /// <summary>Códigos VIP errados por IP por hora (somando todas as contas daquele IP).</summary>
        public int MaxCodeFailuresPerAddress = 10;

        /// <summary>Códigos de sala errados por jogador por minuto (chute de sala privada).</summary>
        public int MaxJoinFailuresPerMinute = 15;

        /// <summary>Sugestões: intervalo mínimo entre duas da mesma conta e máximos por conta, por IP e no servidor a cada 24 h.</summary>
        public float SuggestionCooldownSeconds = 30f;
        public int MaxSuggestionsPerAccountPerDay = 5;
        public int MaxSuggestionsPerAddressPerDay = 20;
        public int MaxSuggestionsPerDay = 1000;

        /// <summary>Quem conecta tem este tempo para se identificar ("hello").</summary>
        public float HelloTimeoutSeconds = 15f;

        /// <summary>Mensagens por conexão: rajada máxima e quantas por segundo depois dela.</summary>
        public int MessageBurst = 40;
        public float MessagesPerSecond = 12f;
        /// <summary>Mensagens ignoradas seguidas até derrubar a conexão.</summary>
        public int MaxDroppedMessages = 200;

        /// <summary>
        /// Vídeo premiado só vale com o aviso assinado do Google (AdMob SSV). Ligar (ADMOB_SSV_REQUIRED=1 no Render)
        /// depois de configurar a URL de verificação no AdMob. Contas VIP (sem anúncios) não precisam.
        /// </summary>
        public bool RequireVerifiedAds;

        /// <summary>Conexões simultâneas por IP e no total (aplicado pelo GameHost).</summary>
        public int MaxConnectionsPerAddress = 30;
        public int MaxConnections = 5000;

        /// <summary>Bots das salas mandam mensagens prontas de vez em quando (provocações, "boa partida").</summary>
        public bool BotChat = true;

        /// <summary>Senha do painel do dono (/painel). Vem da variável ADMIN_KEY no Render; vazia = painel desligado.</summary>
        public string AdminKey = "";
    }

    /// <summary>
    /// Lógica do servidor: jogadores, salas, lobby e partidas. NÃO é thread-safe de propósito:
    /// o host chama todos os métodos a partir de uma única fila (um "ator"), então não há corridas.
    /// As regras do jogo continuam no <see cref="MatchEngine"/>; o ritmo, no <see cref="MatchDirector"/>.
    /// </summary>
    public sealed class ServerCore
    {
        private readonly ServerOptions options;
        private readonly IRandomSource rng;
        private readonly Dictionary<IClientLink, Player> byLink = new Dictionary<IClientLink, Player>();
        private readonly Dictionary<string, Player> byToken = new Dictionary<string, Player>();
        private readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
        private readonly AccountBook accounts;
        private readonly StatsBook stats;
        private double now;
        private int idCounter;

        // Segurança
        private readonly Dictionary<IClientLink, double> awaitingHello = new Dictionary<IClientLink, double>();
        private readonly Dictionary<IClientLink, MessageBucket> buckets = new Dictionary<IClientLink, MessageBucket>();
        private readonly Dictionary<string, AddressGuard> addresses = new Dictionary<string, AddressGuard>();
        private readonly Dictionary<string, SlidingCounter> rewardsByAccount = new Dictionary<string, SlidingCounter>();
        private readonly SlidingCounter newAccountsGlobal = new SlidingCounter();
        private readonly Dictionary<string, SuggestionQuota> suggestionsByAccount = new Dictionary<string, SuggestionQuota>();
        private readonly SlidingCounter suggestionsGlobal = new SlidingCounter();
        private readonly ISuggestionSink suggestions;
        private double nextCleanup;
        private const double Day = 86400.0, Hour = 3600.0;

        public ServerCore(ServerOptions options = null, IRandomSource rng = null, AccountBook accounts = null, StatsBook stats = null,
                          ISuggestionSink suggestions = null)
        {
            this.options = options ?? new ServerOptions();
            this.rng = rng ?? new SystemRandomSource();
            this.accounts = accounts ?? new AccountBook();
            this.stats = stats ?? new StatsBook();
            this.suggestions = suggestions ?? NoSuggestions.Instance;
        }

        public int RoomCount => rooms.Count;
        public int PlayerCount => byToken.Count;
        public int ConnectedCount => byLink.Count;
        public double Now => now;
        public AccountBook Accounts => accounts;
        public StatsBook Stats => stats;

        /// <summary>Partidas em andamento agora e humanos jogando nelas (para o painel).</summary>
        public int MatchesInProgress => rooms.Values.Count(r => r.InMatch);
        public int HumansInMatches => rooms.Values.Where(r => r.InMatch).Sum(r => r.Members.Count(m => !m.IsBot && !m.Left));

        /// <summary>Restaura contas de uma cópia de segurança e manda o saldo novo para quem está conectado.</summary>
        public RestoreResult RestoreAccounts(IEnumerable<Account> backup)
        {
            var result = accounts.Restore(backup);
            foreach (var p in byToken.Values)
                if (p.Link != null) SendProfile(p, 0, null);
            return result;
        }

        internal Room FindRoom(string code) => rooms.TryGetValue(code, out var r) ? r : null;

        // ------------------------------------------------------------------ conexões

        public void OnConnected(IClientLink link)
        {
            // Precisa se identificar ("hello") logo; senão a conexão é fechada (ver Tick).
            if (!byLink.ContainsKey(link)) awaitingHello[link] = now;
        }

        public void OnDisconnected(IClientLink link)
        {
            awaitingHello.Remove(link);
            buckets.Remove(link);
            if (!byLink.TryGetValue(link, out var player)) return;
            byLink.Remove(link);
            if (player.Link != link) return; // já reconectou por outra conexão
            player.Link = null;
            player.DisconnectedAt = now;

            var room = player.Room;
            if (room == null) return;
            if (room.InMatch)
            {
                int seat = room.SeatOf(player);
                if (seat >= 0) room.Engine.SetConnected(seat, false);
                PublishMatch(room);
            }
            BroadcastRoom(room);
        }

        public void OnMessage(IClientLink link, string json)
        {
            if (!AllowMessage(link)) return;
            if (!Protocol.TryDecode(json, out var env))
            {
                SendError(link, ErrorCodes.BadMessage, "Mensagem inválida.");
                return;
            }

            if (env.t == Protocol.ToServer.Hello)
            {
                HandleHello(link, Protocol.Payload<HelloMsg>(env));
                return;
            }
            if (env.t == Protocol.ToServer.Ping)
            {
                link.Send(Protocol.Encode(Protocol.ToClient.Pong));
                return;
            }

            if (!byLink.TryGetValue(link, out var player))
            {
                SendError(link, ErrorCodes.NotHello, "Identifique-se primeiro.");
                return;
            }

            switch (env.t)
            {
                case Protocol.ToServer.ListRooms: HandleListRooms(player); break;
                case Protocol.ToServer.CreateRoom: HandleCreateRoom(player, Protocol.Payload<CreateRoomMsg>(env)); break;
                case Protocol.ToServer.JoinRoom: HandleJoinRoom(player, Protocol.Payload<JoinRoomMsg>(env)); break;
                case Protocol.ToServer.LeaveRoom: HandleLeave(player); break;
                case Protocol.ToServer.UpdateOptions: HandleUpdateOptions(player, Protocol.Payload<UpdateOptionsMsg>(env)); break;
                case Protocol.ToServer.AddBot: HandleAddBot(player); break;
                case Protocol.ToServer.RemoveBot: HandleRemoveBot(player, Protocol.Payload<RemoveBotMsg>(env)); break;
                case Protocol.ToServer.StartMatch: HandleStart(player); break;
                case Protocol.ToServer.Bet: HandleBet(player, Protocol.Payload<BetMsg>(env)); break;
                case Protocol.ToServer.Play: HandlePlay(player, Protocol.Payload<PlayMsg>(env)); break;
                case Protocol.ToServer.Resume: HandleResume(player); break;
                case Protocol.ToServer.GetProfile: SendProfile(player, 0, null); break;
                case Protocol.ToServer.GetRanking: HandleRanking(player); break;
                case Protocol.ToServer.ClaimReward: HandleClaimReward(player); break;
                case Protocol.ToServer.SetAvatar: HandleSetAvatar(player, Protocol.Payload<AvatarMsg>(env)); break;
                case Protocol.ToServer.BuyItem: HandleBuy(player, Protocol.Payload<ItemMsg>(env)); break;
                case Protocol.ToServer.EquipItem: HandleEquip(player, Protocol.Payload<ItemMsg>(env)); break;
                case Protocol.ToServer.RedeemCode: HandleRedeemCode(player, Protocol.Payload<CodeMsg>(env)); break;
                case Protocol.ToServer.Chat: HandleChat(player, Protocol.Payload<ChatMsg>(env)); break;
                case Protocol.ToServer.DeleteAccount: HandleDeleteAccount(player); break;
                case Protocol.ToServer.Suggestion: HandleSuggestion(player, Protocol.Payload<SuggestionMsg>(env)); break;
                default: SendError(link, ErrorCodes.BadMessage, "Tipo de mensagem desconhecido."); break;
            }
        }

        // ------------------------------------------------------------------ relógio

        public void Tick(float dt)
        {
            if (dt < 0f) dt = 0f;
            now += dt;

            foreach (var room in rooms.Values.ToList())
            {
                // Falas dos bots (continuam logo depois do fim, para responder a um "Boa partida!").
                room.Banter?.Tick(dt);

                if (room.InMatch)
                {
                    room.Director.Tick(dt);
                    if (room.Director.Version != room.PublishedVersion) PublishMatch(room);
                    if (room.Engine.Phase == MatchPhase.MatchOver) EndMatch(room);
                    else if (!room.HasConnectedHuman)
                    {
                        if (room.AbandonedSince < 0) room.AbandonedSince = now;
                        else if (now - room.AbandonedSince > options.AbandonedMatchSeconds) DeleteRoom(room, "abandonada");
                    }
                    else room.AbandonedSince = -1;

                    // Quem caiu e não voltou em 5 minutos perde o lugar (eliminado ao fim da mão).
                    foreach (var m in room.Members.ToList())
                    {
                        if (m.IsBot || m.Left || m.Player.Link != null || m.Player.Room != room) continue;
                        if (now - m.Player.DisconnectedAt > options.MatchReconnectSeconds) RemoveFromRoom(m.Player, room, notify: false);
                        if (!rooms.ContainsKey(room.Code)) break;
                    }
                    continue;
                }

                // Lobby: quem caiu e não voltou a tempo perde o lugar.
                foreach (var m in room.Members.ToList())
                {
                    if (m.IsBot || m.Player.Link != null) continue;
                    if (now - m.Player.DisconnectedAt > options.LobbyDisconnectGraceSeconds) RemoveFromRoom(m.Player, room, notify: false);
                }
            }

            // Esquece jogadores sem sala e sem conexão há muito tempo.
            foreach (var p in byToken.Values.ToList())
                if (p.Link == null && p.Room == null && now - p.DisconnectedAt > options.ForgetPlayerSeconds)
                    byToken.Remove(p.Token);

            // Conexões que não se identificaram a tempo.
            if (awaitingHello.Count > 0)
            {
                foreach (var kv in awaitingHello.ToList())
                {
                    if (now - kv.Value <= options.HelloTimeoutSeconds) continue;
                    awaitingHello.Remove(kv.Key);
                    buckets.Remove(kv.Key);
                    kv.Key.Close();
                }
            }

            // De vez em quando, joga fora contadores antigos (não crescer para sempre).
            if (now >= nextCleanup)
            {
                nextCleanup = now + 60.0;
                foreach (var kv in addresses.ToList())
                {
                    var g = kv.Value;
                    g.NewAccounts.Count(now, options.NewAccountWindowSeconds);
                    g.Rewards.Count(now, Day);
                    g.CodeFailures.Count(now, Hour);
                    g.Suggestions.Count(now, Day);
                    if (g.NewAccounts.IsEmpty && g.Rewards.IsEmpty && g.CodeFailures.IsEmpty && g.Suggestions.IsEmpty && now - g.LastSeen > Hour)
                        addresses.Remove(kv.Key);
                }
                foreach (var kv in rewardsByAccount.ToList())
                    if (kv.Value.Count(now, Day) == 0) rewardsByAccount.Remove(kv.Key);
                foreach (var kv in suggestionsByAccount.ToList())
                    if (kv.Value.Day.Count(now, Day) == 0) suggestionsByAccount.Remove(kv.Key);
                newAccountsGlobal.Count(now, options.NewAccountWindowSeconds);
                suggestionsGlobal.Count(now, Day);
            }
        }

        // ------------------------------------------------------------------ segurança

        /// <summary>Limite de mensagens por conexão. Quem inunda tem o excesso ignorado e, se insistir, cai.</summary>
        private bool AllowMessage(IClientLink link)
        {
            if (!buckets.TryGetValue(link, out var bucket))
                buckets[link] = bucket = new MessageBucket(options.MessageBurst, options.MessagesPerSecond, now);
            if (bucket.Kicked) return false;
            if (bucket.Take(now)) return true;
            if (bucket.Dropped == 1) SendError(link, ErrorCodes.TooMany, "Calma! Muitas ações ao mesmo tempo.");
            if (bucket.Dropped > options.MaxDroppedMessages)
            {
                bucket.Kicked = true;
                link.Close();
            }
            return false;
        }

        private AddressGuard GuardFor(IClientLink link)
        {
            string key = string.IsNullOrEmpty(link?.Address) ? "desconhecido" : link.Address;
            if (!addresses.TryGetValue(key, out var g)) addresses[key] = g = new AddressGuard();
            g.LastSeen = now;
            return g;
        }

        // ------------------------------------------------------------------ handlers

        private void HandleHello(IClientLink link, HelloMsg msg)
        {
            if (msg == null) { SendError(link, ErrorCodes.BadMessage, "Hello inválido."); return; }
            if (msg.version != Protocol.Version)
            {
                SendError(link, ErrorCodes.Version, "Versão do app diferente da do servidor. Atualize o app.");
                return;
            }

            string name = SanitizeName(msg.name);
            if (msg.token != null && msg.token.Length > 128) msg.token = null; // token de verdade tem 64 caracteres
            Player player;
            if (!string.IsNullOrEmpty(msg.token) && byToken.TryGetValue(msg.token, out player))
            {
                if (player.Link != null && player.Link != link)
                {
                    var old = player.Link;
                    byLink.Remove(old);
                    old.Close();
                }
                if (player.Room == null || !player.Room.InMatch) player.Name = name;
            }
            else
            {
                // Conta já salva (ex.: o servidor reiniciou) ou conta nova com 500 moedas.
                var account = accounts.FindByToken(msg.token);
                if (account == null)
                {
                    // Conta nova: limite por IP e geral (robô criando contas para juntar moedas ou lotar o banco).
                    var guard = GuardFor(link);
                    if (guard.NewAccounts.Count(now, options.NewAccountWindowSeconds) >= options.MaxNewAccountsPerAddress ||
                        newAccountsGlobal.Count(now, options.NewAccountWindowSeconds) >= options.MaxNewAccountsGlobal)
                    {
                        SendError(link, ErrorCodes.TooMany, "Muitas contas novas criadas nesta rede. Tente de novo mais tarde.");
                        return;
                    }
                    guard.NewAccounts.Add(now);
                    newAccountsGlobal.Add(now);
                    stats.Add(Metric.NewAccounts);
                    stats.Add(Metric.NewAccounts + "_" + Metric.NormalizePlatform(msg.platform));
                }
                string token = account != null ? msg.token : NewSecret(32);
                player = new Player
                {
                    Id = account?.Id ?? "p" + NewSecret(6),
                    Token = token,
                    Name = name
                };
                player.Account = account ?? accounts.Create(player.Id, token, name);
                byToken[player.Token] = player;
            }
            accounts.Rename(player.Account, player.Name);
            accounts.SetAvatar(player.Account, msg.avatar);

            if (byLink.TryGetValue(link, out var previous) && previous != player) previous.Link = null;
            player.Link = link;
            byLink[link] = player;
            awaitingHello.Remove(link);
            player.Platform = Metric.NormalizePlatform(msg.platform);
            CountPlayer(player.Account, msg.platform);

            link.Send(Protocol.Encode(Protocol.ToClient.Welcome, new WelcomeMsg
            {
                playerId = player.Id, token = player.Token, name = player.Name, coins = player.Account.Coins
            }));
            SendProfile(player, 0, null);

            var room = player.Room;
            if (room == null) return;
            if (room.InMatch)
            {
                int seat = room.SeatOf(player);
                if (seat >= 0) room.Engine.SetConnected(seat, true);
            }
            BroadcastRoom(room);
            if (room.InMatch) PublishMatch(room, force: true);
        }

        /// <summary>
        /// Exclusão de conta pedida pelo jogador (exigência do Google Play): sai da sala, a conta some da memória e do
        /// banco e a conexão é encerrada. O app esquece o token; se voltar, começa uma conta nova.
        /// </summary>
        private void HandleDeleteAccount(Player player)
        {
            var link = player.Link;
            LeaveCurrentRoom(player);
            accounts.Delete(player.Account);
            rewardsByAccount.Remove(player.Id);
            suggestionsByAccount.Remove(player.Account.Id);
            suggestions.ForgetAccount(player.Account.Id);
            byToken.Remove(player.Token);
            stats.Add(Metric.DeletedAccounts);
            player.Link = null;
            if (link == null) return;
            byLink.Remove(link);
            link.Send(Protocol.Encode(Protocol.ToClient.AccountDeleted));
            link.Close();
        }

        /// <summary>Linha da busca de contas do painel (moderação e pedidos de exclusão por e-mail).</summary>
        public sealed class AccountRow
        {
            public string Id;
            public string Name;
            public int Coins;
            public int Games;
            public int Wins;
            public DateTime CreatedAt;
            public DateTime UpdatedAt;
            public bool Online;
        }

        /// <summary>Painel: contas cujo nome contém o texto (ou com esse código exato). No máximo <paramref name="max"/>.</summary>
        public List<AccountRow> FindAccounts(string text, int max = 30)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return new List<AccountRow>();
            var online = new HashSet<string>(byToken.Values.Where(p => p.Link != null && p.Account != null).Select(p => p.Account.Id));
            return accounts.All()
                .Where(a => a.Id == text || (a.Name ?? "").IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderByDescending(a => a.UpdatedAt)
                .Take(max)
                .Select(a => new AccountRow
                {
                    Id = a.Id, Name = a.Name, Coins = a.Coins, Games = a.Games, Wins = a.Wins,
                    CreatedAt = a.CreatedAt, UpdatedAt = a.UpdatedAt, Online = online.Contains(a.Id)
                })
                .ToList();
        }

        /// <summary>
        /// Painel: exclui a conta pelo código (denúncia de nome ofensivo ou pedido de exclusão de quem já desinstalou).
        /// Se o dono estiver jogando, sai da sala e a conexão é encerrada, como na exclusão pelo próprio jogo.
        /// </summary>
        public bool AdminDeleteAccount(string id)
        {
            var account = accounts.FindById((id ?? "").Trim());
            if (account == null) return false;
            var player = byToken.Values.FirstOrDefault(p => p.Account == account);
            if (player != null)
            {
                HandleDeleteAccount(player);
                return true;
            }
            if (!accounts.Delete(account)) return false;
            rewardsByAccount.Remove(account.Id);
            suggestionsByAccount.Remove(account.Id);
            suggestions.ForgetAccount(account.Id);
            stats.Add(Metric.DeletedAccounts);
            return true;
        }

        /// <summary>
        /// Sugestão do jogador: texto limpo, guardada para o dono ler no painel (ninguém mais vê). Limites contra
        /// quem tenta lotar o banco: uma a cada 30 s, 5 por conta e 20 por rede a cada 24 h.
        /// </summary>
        private void HandleSuggestion(Player player, SuggestionMsg msg)
        {
            string text = SuggestionText.Clean(msg?.text);
            if (text.Length < SuggestionText.MinLength)
            {
                player.SendError(ErrorCodes.Suggestion, "Escreva um pouco mais para a gente entender a sua ideia.");
                return;
            }
            var guard = GuardFor(player.Link);
            if (!suggestionsByAccount.TryGetValue(player.Account.Id, out var mine))
                suggestionsByAccount[player.Account.Id] = mine = new SuggestionQuota();
            if (now - mine.Last < options.SuggestionCooldownSeconds)
            {
                player.SendError(ErrorCodes.TooMany, "Espere um pouquinho antes de mandar outra sugestão.");
                return;
            }
            if (mine.Day.Count(now, Day) >= options.MaxSuggestionsPerAccountPerDay ||
                guard.Suggestions.Count(now, Day) >= options.MaxSuggestionsPerAddressPerDay ||
                suggestionsGlobal.Count(now, Day) >= options.MaxSuggestionsPerDay)
            {
                player.SendError(ErrorCodes.TooMany, "Você já mandou várias sugestões hoje. Obrigado! Mande as próximas amanhã.");
                return;
            }
            mine.Last = now;
            mine.Day.Add(now);
            guard.Suggestions.Add(now);
            suggestionsGlobal.Add(now);
            suggestions.Add(new Suggestion
            {
                AccountId = player.Account.Id,
                Name = player.Name ?? "",
                Text = text,
                Platform = player.Platform ?? "outro",
                CreatedAt = DateTime.UtcNow
            });
            stats.Add(Metric.Suggestions);
            player.Send(Protocol.Encode(Protocol.ToClient.SuggestionReceived));
        }

        /// <summary>Painel: contas diferentes que jogaram hoje (no total e por plataforma) e o pico de conectados.</summary>
        private void CountPlayer(Account account, string platform)
        {
            if (account == null) return;
            string p = Metric.NormalizePlatform(platform);
            if (stats.FirstToday(Metric.Players, account.Id)) stats.Add(Metric.Players);
            if (stats.FirstToday(Metric.Players + "_" + p, account.Id)) stats.Add(Metric.Players + "_" + p);
            stats.Peak(Metric.PeakOnline, byLink.Count);
        }

        private void HandleListRooms(Player player)
        {
            var list = new RoomListMsg();
            foreach (var r in rooms.Values
                         .Where(r => r.Options.IsPublic)
                         .OrderBy(r => r.InMatch)
                         .ThenByDescending(r => r.Members.Count)
                         .Take(options.MaxPublicRoomsListed))
            {
                list.rooms.Add(new RoomListing
                {
                    Code = r.Code,
                    HostName = r.Owner?.Player?.Name ?? "?",
                    Players = r.Members.Count,
                    MaxPlayers = r.Options.MaxPlayers,
                    InProgress = r.InMatch,
                    StartingLives = r.Options.Rules.StartingLives,
                    Stake = r.Options.Stake
                });
            }
            player.Send(Protocol.Encode(Protocol.ToClient.RoomList, list));
        }

        private void HandleCreateRoom(Player player, CreateRoomMsg msg)
        {
            var opts = OfficialOptions(msg?.options);
            if (opts == null || opts.Rules == null || opts.GetValidationErrors().Count > 0)
            {
                player.SendError(ErrorCodes.InvalidOptions, InvalidOptionsMessage(opts, "Configuração da sala inválida."));
                return;
            }
            if (rooms.Count >= options.MaxRooms)
            {
                player.SendError(ErrorCodes.ServerFull, "Servidor lotado. Tente de novo em instantes.");
                return;
            }
            if (opts.Stake > player.Account.Coins)
            {
                player.SendError(ErrorCodes.NotEnoughCoins, "Você não tem moedas suficientes para uma sala de " + opts.Stake + ".");
                return;
            }

            LeaveCurrentRoom(player);

            string code;
            do code = RoomCode.Generate(rng); while (rooms.ContainsKey(code));

            var room = new Room(code, opts.Clone());
            room.Members.Add(new Member { Player = player, Id = player.Id });
            room.OwnerId = player.Id;
            rooms[code] = room;
            player.Room = room;
            BroadcastRoom(room);
        }

        private void HandleJoinRoom(Player player, JoinRoomMsg msg)
        {
            // Chute de código de sala privada: poucos erros por minuto.
            if (player.JoinFailures.Count(now, 60.0) >= options.MaxJoinFailuresPerMinute)
            {
                player.SendError(ErrorCodes.TooMany, "Muitos códigos errados. Espere um minuto e tente de novo.");
                return;
            }
            string code = RoomCode.Normalize(msg?.code);
            if (!RoomCode.IsValid(code) || !rooms.TryGetValue(code, out var room))
            {
                player.JoinFailures.Add(now);
                player.SendError(ErrorCodes.RoomNotFound, "Sala não encontrada. Confira o código.");
                return;
            }
            if (player.Room == room)
            {
                BroadcastRoom(room);
                if (room.InMatch) PublishMatch(room, force: true);
                return;
            }
            if (room.InMatch)
            {
                player.SendError(ErrorCodes.RoomInMatch, "A partida dessa sala já começou.");
                return;
            }
            if (room.Members.Count >= room.Options.MaxPlayers)
            {
                player.SendError(ErrorCodes.RoomFull, "A sala está cheia.");
                return;
            }
            if (room.Options.Stake > player.Account.Coins)
            {
                player.SendError(ErrorCodes.NotEnoughCoins, "Essa sala vale " + room.Options.Stake + " moedas e você tem " + player.Account.Coins + ".");
                return;
            }

            LeaveCurrentRoom(player);
            room.Members.Add(new Member { Player = player, Id = player.Id });
            player.Room = room;
            BroadcastRoom(room);
        }

        private void HandleLeave(Player player)
        {
            if (player.Room == null)
            {
                player.Send(Protocol.Encode(Protocol.ToClient.LeftRoom, new LeftRoomMsg { reason = "saiu" }));
                return;
            }
            LeaveCurrentRoom(player);
            player.Send(Protocol.Encode(Protocol.ToClient.LeftRoom, new LeftRoomMsg { reason = "saiu" }));
        }

        private void HandleUpdateOptions(Player player, UpdateOptionsMsg msg)
        {
            var room = RequireOwnerInLobby(player);
            if (room == null) return;
            var opts = OfficialOptions(msg?.options);
            if (opts == null || opts.Rules == null || opts.GetValidationErrors().Count > 0 || opts.MaxPlayers < room.Members.Count)
            {
                player.SendError(ErrorCodes.InvalidOptions,
                    InvalidOptionsMessage(opts, "Configuração inválida (o máximo não pode ser menor que os jogadores na sala)."));
                return;
            }
            // Golpe: subir o valor da sala na hora de começar (as moedas dos outros saem sem eles verem).
            // O valor só muda com o dono sozinho na sala (bots não contam).
            if (opts.Stake != room.Options.Stake && room.Members.Any(m => !m.IsBot && m.Player != player))
            {
                player.SendError(ErrorCodes.InvalidOptions, "O valor da sala só pode mudar antes de outros jogadores entrarem.");
                return;
            }
            room.Options = opts.Clone();
            BroadcastRoom(room);
        }

        private void HandleAddBot(Player player)
        {
            var room = RequireOwnerInLobby(player);
            if (room == null) return;
            if (room.Members.Count >= room.Options.MaxPlayers)
            {
                player.SendError(ErrorCodes.RoomFull, "A sala está cheia.");
                return;
            }
            var used = new HashSet<string>(room.Members.Select(m => m.Name));
            string name = BotNames.Pick(1, 0, used)[0];
            room.Members.Add(new Member { IsBot = true, BotName = name, Id = NewId("bot") });
            BroadcastRoom(room);
        }

        private void HandleRemoveBot(Player player, RemoveBotMsg msg)
        {
            var room = RequireOwnerInLobby(player);
            if (room == null) return;
            int index = msg?.index ?? -1;
            if (index < 0 || index >= room.Members.Count || !room.Members[index].IsBot)
            {
                player.SendError(ErrorCodes.BadMessage, "Esse jogador não é um bot.");
                return;
            }
            room.Members.RemoveAt(index);
            BroadcastRoom(room);
        }

        private void HandleStart(Player player)
        {
            var room = RequireOwnerInLobby(player);
            if (room == null) return;
            if (room.Members.Count < RuleSet.MinPlayers)
            {
                player.SendError(ErrorCodes.NeedPlayers, "São necessários pelo menos 2 jogadores (adicione um bot).");
                return;
            }

            // O valor só vale em sala pública e com mais um jogador de verdade (bots não contam): só com bots é grátis.
            int humans = room.Members.Count(m => !m.IsBot);
            int stake = room.Options.EffectiveStakeWith(humans);

            // Sala valendo moedas: todo humano precisa ter o valor; ele sai do saldo agora e vai para o pote.
            if (stake > 0)
            {
                var broke = room.Members.FirstOrDefault(m => !m.IsBot && m.Player.Account.Coins < stake);
                if (broke != null)
                {
                    player.SendError(ErrorCodes.NotEnoughCoins, broke.Name + " não tem " + stake + " moedas para entrar.");
                    return;
                }
            }
            room.Pot = 0;
            foreach (var m in room.Members.Where(m => !m.IsBot))
            {
                if (stake > 0)
                {
                    int paid = -accounts.AddCoins(m.Player.Account, -stake);
                    room.Pot += paid;
                    SendProfile(m.Player, -paid, "entrada");
                }
                m.Stake = stake;
            }
            // Avatar de cada assento, fixo durante a partida.
            room.SeatAvatars = room.Members.Select(m => m.Avatar).ToList();

            var names = room.Members.Select(m => m.Name).ToList();
            var engine = new MatchEngine(room.Options.Rules, names, new SystemRandomSource(rng.Next(int.MaxValue)));
            var director = new MatchDirector(engine, options.Pacing, new SystemRandomSource(rng.Next(int.MaxValue)));
            room.Engine = engine;
            room.Director = director;
            room.PendingEvents.Clear();
            director.EventRaised += room.PendingEvents.Add;

            // Bots da sala soltam mensagens prontas de vez em quando (reagindo aos lances e aos humanos).
            room.Banter = null;
            if (options.BotChat && room.Members.Any(m => m.IsBot))
            {
                var banter = new BotBanter(engine, director.IsBotSeat, new SystemRandomSource(rng.Next(int.MaxValue)));
                banter.Spoke += (seat, id) => BroadcastChat(room, seat, id);
                director.EventRaised += banter.OnEvent;
                room.Banter = banter;
            }

            stats.Add(Metric.Matches);
            stats.Add(Metric.MatchHumans, humans);
            if (stake > 0)
            {
                stats.Add(Metric.StakeMatches);
                stats.Add(Metric.CoinsInPots, room.Pot);
            }

            for (int seat = 0; seat < room.Members.Count; seat++)
            {
                var m = room.Members[seat];
                m.Seat = seat;
                m.Left = false;
                if (m.IsBot) director.SetBotSeat(seat, true);
                else if (m.Player.Link == null) engine.SetConnected(seat, false);
            }

            room.InMatch = true;
            room.AbandonedSince = -1;
            room.PublishedVersion = -1;
            director.Start();
            BroadcastRoom(room);
            PublishMatch(room);
        }

        private void HandleBet(Player player, BetMsg msg)
        {
            var (room, seat) = RequireSeat(player);
            if (room == null) return;
            if (msg == null) { player.SendError(ErrorCodes.BadMessage, "Aposta inválida."); return; }
            Report(player, room.Director.SubmitBet(seat, msg.value));
            PublishMatch(room);
        }

        private void HandlePlay(Player player, PlayMsg msg)
        {
            var (room, seat) = RequireSeat(player);
            if (room == null) return;
            if (msg == null || msg.card < 0 || msg.card >= Card.DeckSize)
            {
                Report(player, ActionResult.CardNotInHand);
                return;
            }
            Report(player, room.Director.SubmitPlay(seat, Card.FromId(msg.card)));
            PublishMatch(room);
        }

        private void HandleResume(Player player)
        {
            var (room, seat) = RequireSeat(player);
            if (room == null) return;
            room.Director.RequestResume(seat);
            PublishMatch(room);
        }

        /// <summary>
        /// Mensagem pronta: só o número (nunca texto), de quem está na sala, com limite por jogador.
        /// Excesso e número inválido são ignorados em silêncio (o app já apaga o botão no intervalo).
        /// </summary>
        private void HandleChat(Player player, ChatMsg msg)
        {
            var room = player.Room;
            if (room == null || msg == null || !QuickChat.IsValid(msg.id)) return;
            var member = room.Members.FirstOrDefault(m => m.Player == player);
            if (member == null || member.Left || member.Seat < 0 || room.Engine == null) return;
            if (!player.Chat.TryAccept(now)) return;
            stats.Add(Metric.Chats);
            BroadcastChat(room, member.Seat, msg.id);
            room.Banter?.OnPlayerChat(member.Seat, msg.id);
        }

        private void BroadcastChat(Room room, int seat, int id)
        {
            if (!rooms.ContainsKey(room.Code)) return;
            string json = Protocol.Encode(Protocol.ToClient.Chat, new ChatDto { seat = seat, id = id });
            foreach (var m in room.Members)
            {
                if (m.IsBot || m.Left || m.Player.Link == null || m.Player.Room != room) continue;
                m.Player.Send(json);
            }
        }

        // ------------------------------------------------------------------ salas

        private Room RequireOwnerInLobby(Player player)
        {
            var room = player.Room;
            if (room == null) { player.SendError(ErrorCodes.NotInRoom, "Você não está numa sala."); return null; }
            if (room.OwnerId != player.Id) { player.SendError(ErrorCodes.NotOwner, "Só o dono da sala pode fazer isso."); return null; }
            if (room.InMatch) { player.SendError(ErrorCodes.RoomInMatch, "A partida já começou."); return null; }
            return room;
        }

        private (Room, int) RequireSeat(Player player)
        {
            var room = player.Room;
            if (room == null || !room.InMatch)
            {
                player.SendError(ErrorCodes.NotInMatch, "Não há partida em andamento.");
                return (null, -1);
            }
            int seat = room.SeatOf(player);
            if (seat < 0)
            {
                player.SendError(ErrorCodes.NotInMatch, "Você não está nesta partida.");
                return (null, -1);
            }
            return (room, seat);
        }

        private static void Report(Player player, ActionResult result)
        {
            if (result == ActionResult.Ok) return;
            player.Send(Protocol.Encode(Protocol.ToClient.Error, new ErrorMsg
            {
                code = ErrorCodes.Action,
                action = (int)result,
                message = result.ToString()
            }));
        }

        private void LeaveCurrentRoom(Player player)
        {
            var room = player.Room;
            if (room == null) return;
            RemoveFromRoom(player, room, notify: true);
        }

        private void RemoveFromRoom(Player player, Room room, bool notify)
        {
            var member = room.Members.FirstOrDefault(m => m.Player == player);
            player.Room = null;
            if (member == null) return;

            if (room.InMatch)
            {
                // Saiu no meio: o bot termina a rodada e ele é eliminado ao fim dela.
                member.Left = true;
                room.Engine.Forfeit(member.Seat);
                room.Engine.SetConnected(member.Seat, false);
            }
            else
            {
                room.Members.Remove(member);
            }

            if (room.OwnerId == player.Id)
            {
                var next = room.Members.FirstOrDefault(m => !m.IsBot && !m.Left);
                room.OwnerId = next?.Id;
            }

            if (!room.Members.Any(m => !m.IsBot && !m.Left))
            {
                DeleteRoom(room, null);
                return;
            }

            // Os que ficaram veem a sala atualizada (quem saiu já não está mais nela).
            BroadcastRoom(room);
            if (room.InMatch) PublishMatch(room, force: notify);
        }

        private void EndMatch(Room room)
        {
            // Acerto: o vencedor (se for humano) leva o pote; todos os humanos contam a partida.
            int winnerSeat = room.Engine.WinnerSeat;
            foreach (var m in room.Members.Where(m => !m.IsBot))
            {
                bool won = m.Seat == winnerSeat;
                accounts.RecordGame(m.Player.Account, won);
                if (won && room.Pot > 0)
                {
                    accounts.AddCoins(m.Player.Account, room.Pot);
                    SendProfile(m.Player, room.Pot, "vitoria");
                }
                else SendProfile(m.Player, 0, null);
            }
            room.Pot = 0;
            stats.Add(Metric.MatchesFinished);

            room.InMatch = false;
            room.Director.EventRaised -= room.PendingEvents.Add;
            // Quem saiu ou não voltou perde o lugar; bots e conectados continuam na sala para a revanche.
            room.Members.RemoveAll(m => m.Left || (!m.IsBot && m.Player.Room != room));
            foreach (var m in room.Members.Where(m => !m.IsBot && m.Player.Link == null).ToList())
            {
                room.Members.Remove(m);
                m.Player.Room = null;
            }
            if (room.OwnerId == null || room.Members.All(m => m.Id != room.OwnerId))
                room.OwnerId = room.Members.FirstOrDefault(m => !m.IsBot)?.Id;

            if (!room.Members.Any(m => !m.IsBot))
            {
                DeleteRoom(room, null);
                return;
            }
            BroadcastRoom(room);
        }

        private void DeleteRoom(Room room, string reason)
        {
            rooms.Remove(room.Code);

            // Partida encerrada antes do fim (ex.: abandonada): quem não saiu recebe a entrada de volta.
            if (room.InMatch && room.Pot > 0)
            {
                foreach (var m in room.Members.Where(m => !m.IsBot && !m.Left && m.Stake > 0))
                {
                    accounts.AddCoins(m.Player.Account, m.Stake);
                    SendProfile(m.Player, m.Stake, "reembolso");
                }
                room.Pot = 0;
            }
            foreach (var m in room.Members)
            {
                if (m.IsBot || m.Player.Room != room) continue;
                m.Player.Room = null;
                if (reason != null)
                    m.Player.Send(Protocol.Encode(Protocol.ToClient.LeftRoom, new LeftRoomMsg { reason = reason }));
            }
        }

        // ------------------------------------------------------------------ envio

        private void BroadcastRoom(Room room)
        {
            foreach (var m in room.Members)
            {
                if (m.IsBot || m.Left || m.Player.Link == null || m.Player.Room != room) continue;
                m.Player.Send(Protocol.Encode(Protocol.ToClient.RoomState, room.ToDto(m.Player.Id)));
            }
        }

        /// <summary>Envia a cada humano conectado SÓ a própria visão (<see cref="MatchEngine.BuildView"/>).</summary>
        private void PublishMatch(Room room, bool force = false)
        {
            if (!room.InMatch || room.Engine == null) return;
            if (!force && room.Director.Version == room.PublishedVersion && room.PendingEvents.Count == 0) return;
            room.PublishedVersion = room.Director.Version;

            var events = room.PendingEvents.Select(ViewMapper.ToDto).ToList();
            room.PendingEvents.Clear();

            foreach (var m in room.Members)
            {
                if (m.IsBot || m.Left || m.Player.Link == null || m.Player.Room != room) continue;
                var update = new MatchUpdateDto
                {
                    view = ViewMapper.ToDto(room.Engine.BuildView(m.Seat)),
                    timerSeat = room.Director.TimerSeat,
                    turnRemaining = room.Director.TurnTimeRemaining,
                    turnTotal = room.Director.TurnTimeTotal,
                    phaseWait = room.Director.PhaseWaitRemaining,
                    events = events,
                    avatars = room.SeatAvatars
                };
                m.Player.Send(Protocol.Encode(Protocol.ToClient.Match, update));
            }
        }

        // ------------------------------------------------------------------ carteira e ranking

        private void SendProfile(Player player, int delta, string reason)
        {
            var a = player.Account;
            if (a == null) return;
            player.Send(Protocol.Encode(Protocol.ToClient.Profile, new ProfileMsg
            {
                coins = a.Coins,
                games = a.Games,
                wins = a.Wins,
                delta = delta,
                reason = reason,
                canClaimReward = a.Coins < options.RewardCap,
                rewardNeedsApp = options.RequireVerifiedAds && !a.NoAds,
                avatar = a.EffectiveAvatar,
                owned = new List<string>(a.Owned),
                table = a.TableTheme,
                deck = a.DeckTheme,
                noAds = a.NoAds
            }));
        }

        private void HandleRanking(Player player)
        {
            var all = accounts.Ranking();
            var msg = new RankingMsg { myCoins = player.Account.Coins };
            for (int i = 0; i < all.Count; i++)
            {
                if (i < options.RankingSize)
                    msg.top.Add(new RankEntry { position = i + 1, name = all[i].Name, coins = all[i].Coins, wins = all[i].Wins });
                if (all[i] == player.Account) msg.myPosition = i + 1;
            }
            player.Send(Protocol.Encode(Protocol.ToClient.Ranking, msg));
        }

        /// <summary>Recompensa por vídeo: +100 moedas, só enquanto o saldo estiver abaixo de 500, com intervalo mínimo.</summary>
        private void HandleClaimReward(Player player)
        {
            var a = player.Account;
            // Com a verificação do Google ligada, o pedido do app não vale sozinho: as moedas chegam quando o
            // Google avisar (CreditVerifiedReward). Conta VIP (sem anúncios) continua pedindo direto.
            if (options.RequireVerifiedAds && !a.NoAds)
            {
                SendProfile(player, 0, null);
                return;
            }
            string refused = GrantReward(a, GuardFor(player.Link));
            if (refused != null) player.SendError(ErrorCodes.RewardUnavailable, refused);
        }

        /// <summary>
        /// Aviso do Google (AdMob SSV, assinatura já conferida): a conta <paramref name="accountId"/> assistiu um vídeo.
        /// Falso se a conta não existe ou não pode receber agora (saldo, intervalo, limite do dia).
        /// </summary>
        public bool CreditVerifiedReward(string accountId)
        {
            var a = accounts.FindById(accountId);
            if (a == null) return false;
            return GrantReward(a, null) == null;
        }

        /// <summary>Dá a recompensa respeitando saldo, intervalo e limites diários. Devolve o motivo da recusa (ou null).</summary>
        private string GrantReward(Account a, AddressGuard guard)
        {
            if (a.Coins >= options.RewardCap) return "Você já tem " + a.Coins + " moedas. O vídeo é para quem tem menos de " + options.RewardCap + ".";
            if (now - a.LastRewardAt < options.RewardCooldownSeconds) return "Aguarde alguns segundos para o próximo vídeo.";
            // Limite diário por conta e por IP (script pedindo moedas sem assistir nada).
            if (!rewardsByAccount.TryGetValue(a.Id, out var mine)) rewardsByAccount[a.Id] = mine = new SlidingCounter();
            if (mine.Count(now, Day) >= options.MaxRewardsPerAccountPerDay ||
                (guard != null && guard.Rewards.Count(now, Day) >= options.MaxRewardsPerAddressPerDay))
                return "Você já pegou todas as recompensas de hoje. Volte amanhã!";
            mine.Add(now);
            guard?.Rewards.Add(now);
            a.LastRewardAt = now;
            stats.Add(Metric.Rewards);
            int gained = accounts.AddCoins(a, Math.Min(options.RewardAmount, options.RewardCap - a.Coins));
            foreach (var p in byToken.Values)
                if (p.Account == a) SendProfile(p, gained, "recompensa");
            return null;
        }

        // ------------------------------------------------------------------ avatar, loja e código VIP

        private void HandleSetAvatar(Player player, AvatarMsg msg)
        {
            if (msg == null || AvatarSpec.Sanitize(msg.avatar).Length == 0)
            {
                player.SendError(ErrorCodes.BadMessage, "Avatar inválido.");
                return;
            }
            accounts.SetAvatar(player.Account, msg.avatar);
            SendProfile(player, 0, null);
            // Na sala (antes da partida) os outros veem o avatar novo na hora.
            if (player.Room != null && !player.Room.InMatch) BroadcastRoom(player.Room);
        }

        private void HandleBuy(Player player, ItemMsg msg)
        {
            var item = ShopCatalog.Find(msg?.item);
            switch (accounts.Buy(player.Account, msg?.item))
            {
                case PurchaseResult.Ok:
                    stats.Add(Metric.ShopPurchases);
                    SendProfile(player, -item.Price, "compra");
                    break;
                case PurchaseResult.AlreadyOwned:
                    player.SendError(ErrorCodes.Shop, "Você já tem esse item.");
                    break;
                case PurchaseResult.NotEnoughCoins:
                    player.SendError(ErrorCodes.NotEnoughCoins, "Faltam " + (item.Price - player.Account.Coins) + " moedas para comprar " + item.Name + ".");
                    break;
                default:
                    player.SendError(ErrorCodes.Shop, "Item não encontrado.");
                    break;
            }
        }

        private void HandleEquip(Player player, ItemMsg msg)
        {
            if (!accounts.Equip(player.Account, msg?.item))
            {
                player.SendError(ErrorCodes.Shop, "Você ainda não tem esse item.");
                return;
            }
            SendProfile(player, 0, null);
        }

        /// <summary>Código VIP: compara sem vazar tempo e bloqueia depois de várias tentativas erradas.</summary>
        private void HandleRedeemCode(Player player, CodeMsg msg)
        {
            var a = player.Account;
            var guard = GuardFor(player.Link);
            // Bloqueio por conta E por IP (senão daria para chutar trocando de conta).
            if (now < a.CodeLockedUntil || guard.CodeFailures.Count(now, Hour) >= options.MaxCodeFailuresPerAddress)
            {
                player.SendError(ErrorCodes.Code, "Muitas tentativas. Tente de novo mais tarde.");
                return;
            }
            if (!VipCodeMatches(msg?.code))
            {
                guard.CodeFailures.Add(now);
                if (++a.CodeFailures >= options.MaxCodeFailures)
                {
                    a.CodeFailures = 0;
                    a.CodeLockedUntil = now + options.CodeLockSeconds;
                }
                player.SendError(ErrorCodes.Code, "Código inválido.");
                return;
            }
            a.CodeFailures = 0;
            if (!a.NoAds) stats.Add(Metric.Vip);
            accounts.SetNoAds(a, true);
            SendProfile(player, 0, "vip");
        }

        private bool VipCodeMatches(string code)
        {
            string expected = NormalizeCode(options.VipCode);
            if (expected.Length < 6) return false; // sem código configurado (ou fraco demais): desligado
            var given = System.Text.Encoding.UTF8.GetBytes(NormalizeCode(code));
            var want = System.Text.Encoding.UTF8.GetBytes(expected);
            return given.Length == want.Length && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(given, want);
        }

        private static string NormalizeCode(string code) =>
            string.IsNullOrWhiteSpace(code) || code.Length > 64 ? "" : code.Trim().ToUpperInvariant();

        private static void SendError(IClientLink link, string code, string message)
        {
            link.Send(Protocol.Encode(Protocol.ToClient.Error, new ErrorMsg { code = code, message = message }));
        }

        private string NewId(string prefix) => prefix + (++idCounter).ToString("x") + rng.Next(1 << 20).ToString("x");

        /// <summary>Explica o motivo quando é sala privada com valor; senão, a mensagem genérica.</summary>
        private static string InvalidOptionsMessage(RoomOptions opts, string fallback) =>
            opts != null && opts.Stake > 0 && !opts.IsPublic ? RoomOptions.StakeNeedsPublic : fallback;

        /// <summary>Opções da sala com as regras oficiais forçadas (o app não consegue criar sala com outras regras).</summary>
        private static RoomOptions OfficialOptions(RoomOptions options)
        {
            if (options?.Rules == null) return options;
            var copy = options.Clone();
            copy.Rules = copy.Rules.WithOfficialRules();
            return copy;
        }

        /// <summary>Nome limpo: sem invisíveis/inversão de texto, sem tags, sem ofensas graves (ver <see cref="NameFilter"/>).</summary>
        public static string SanitizeName(string name) => NameFilter.Clean(name);

        /// <summary>Segredo aleatório criptográfico em hexadecimal (<paramref name="bytes"/> × 2 caracteres).</summary>
        private static string NewSecret(int bytes) =>
            Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(bytes)).ToLowerInvariant();

        // ------------------------------------------------------------------ tipos internos

        internal sealed class Player
        {
            public string Id;
            public string Token;
            public string Name;
            public string Platform;   // de onde joga (vai junto com as sugestões)
            public IClientLink Link;
            public Room Room;
            public double DisconnectedAt;
            public Account Account;   // carteira (persistida)
            public readonly SlidingCounter JoinFailures = new SlidingCounter();
            public readonly QuickChatGate Chat = new QuickChatGate(QuickChatGate.NetworkTolerance);

            public void Send(string json) => Link?.Send(json);

            public void SendError(string code, string message) =>
                Send(Protocol.Encode(Protocol.ToClient.Error, new ErrorMsg { code = code, message = message }));
        }

        /// <summary>Sugestões de uma conta nas últimas 24 h e a hora da última (intervalo mínimo entre duas).</summary>
        private sealed class SuggestionQuota
        {
            public readonly SlidingCounter Day = new SlidingCounter();
            public double Last = double.NegativeInfinity;
        }

        internal sealed class Member
        {
            public string Id;
            public Player Player;     // null para bot
            public bool IsBot;
            public string BotName;
            public int Seat = -1;     // assento na partida atual
            public bool Left;         // saiu no meio da partida
            public int Stake;         // quanto pagou para entrar na partida atual

            public string Name => IsBot ? BotName : Player.Name;

            /// <summary>Bot: avatar sorteado pelo nome (sempre o mesmo). Humano: o da conta.</summary>
            public string Avatar => IsBot ? AvatarSpec.FromSeed(BotName).Encode() : Player.Account?.EffectiveAvatar ?? "";
        }

        internal sealed class Room
        {
            public readonly string Code;
            public RoomOptions Options;
            public string OwnerId;
            public readonly List<Member> Members = new List<Member>();
            public bool InMatch;
            public MatchEngine Engine;
            public MatchDirector Director;
            public int PublishedVersion = -1;
            public readonly List<MatchEvent> PendingEvents = new List<MatchEvent>();
            public double AbandonedSince = -1;
            public int Pot;           // soma das entradas da partida atual
            public List<string> SeatAvatars = new List<string>();
            public BotBanter Banter;  // mensagens prontas dos bots (null = sala sem bots)

            public Room(string code, RoomOptions options)
            {
                Code = code;
                Options = options;
            }

            public Member Owner => Members.FirstOrDefault(m => m.Id == OwnerId);

            public bool HasConnectedHuman => Members.Any(m => !m.IsBot && !m.Left && m.Player.Link != null && m.Player.Room == this);

            public int SeatOf(Player p)
            {
                var m = Members.FirstOrDefault(x => x.Player == p);
                return m != null && InMatch ? m.Seat : -1;
            }

            public RoomStateDto ToDto(string you)
            {
                var dto = new RoomStateDto
                {
                    code = Code,
                    isPublic = Options.IsPublic,
                    maxPlayers = Options.MaxPlayers,
                    rules = Options.Rules,
                    ownerId = OwnerId,
                    you = you,
                    inMatch = InMatch,
                    stake = Options.Stake,
                    pot = Pot
                };
                foreach (var m in Members)
                {
                    if (m.Left) continue;
                    dto.members.Add(new MemberDto
                    {
                        id = m.Id,
                        name = m.Name,
                        bot = m.IsBot,
                        connected = m.IsBot || m.Player.Link != null,
                        owner = m.Id == OwnerId,
                        avatar = m.Avatar
                    });
                }
                return dto;
            }
        }
    }
}
