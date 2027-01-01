using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Fodinha.Server
{
    /// <summary>
    /// "Impostor da Bola": outro jogo, hospedado no mesmo servidor em /impostor. Não usa contas, banco, salas nem
    /// regras do Fodinha. As salas ficam só na memória: somem quando o servidor reinicia.
    /// Para tirar do ar: apagar esta pasta, a linha ImpostorSite.Map no Program.cs e o EmbeddedResource no .csproj.
    /// </summary>
    public static class ImpostorSite
    {
        public static void Map(WebApplication app, bool trustProxy)
        {
            // Cada versão da página tem um número. Quem estiver com uma antiga aberta é avisado e ela se atualiza.
            string html = ReadResource("index.html");
            string version = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(html)))[..10];
            byte[] page = Encoding.UTF8.GetBytes(html.Replace("__VERSAO__", version));
            var game = new ImpostorGame(ReadResource("jogadores.txt"), ReadResource("clubes.txt"), ReadResource("marvel.txt"), ReadResource("fotos.txt"), ReadResource("times.txt"));

            async Task Page(HttpContext ctx)
            {
                var h = ctx.Response.Headers;
                h["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; img-src https://upload.wikimedia.org; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
                h["X-Frame-Options"] = "DENY";
                h["Cache-Control"] = "no-store";
                h["X-Robots-Tag"] = "noindex";
                ctx.Response.ContentType = "text/html; charset=utf-8";
                await ctx.Response.Body.WriteAsync(page);
            }
            app.MapGet("/impostor", Page);
            app.MapGet("/impostor/{code:length(4):alpha}", Page);

            app.MapPost("/impostor/api", async (HttpContext ctx) =>
            {
                // O cabeçalho próprio impede que outro site mande pedidos em nome de quem está jogando.
                if (ctx.Request.Headers["X-Jogo"] != "1" || !ctx.Request.HasFormContentType ||
                    ctx.Request.ContentLength is null or > 2000)
                {
                    ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }
                IFormCollection form;
                try { form = await ctx.Request.ReadFormAsync(ctx.RequestAborted); }
                catch (Exception e) when (e is InvalidDataException or BadHttpRequestException)
                {
                    ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }
                string address = ClientAddress.Resolve(name => ctx.Request.Headers[name], ctx.Connection.RemoteIpAddress, trustProxy);
                string reply = form["ver"] == version
                    ? game.Handle(key => form[key].ToString(), address)
                    : "{\"nova\":1,\"fora\":1,\"erro\":\"O jogo foi atualizado. Atualize a página para jogar.\"}";
                ctx.Response.Headers["Cache-Control"] = "no-store";
                ctx.Response.ContentType = "application/json; charset=utf-8";
                await ctx.Response.WriteAsync(reply);
            });
        }

        public static string ReadResource(string name)
        {
            using var stream = typeof(ImpostorSite).Assembly.GetManifestResourceStream("Impostor." + name)
                               ?? throw new InvalidOperationException("Falta o arquivo do Impostor: " + name);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }

    /// <summary>Salas e sorteio. Cada aparelho recebe só o próprio nome (ou as dicas, se for o impostor nesse modo).</summary>
    public sealed class ImpostorGame
    {
        public const int MaxPlayers = 15, MaxRooms = 500, RoomsPerHour = 40, WrongCodesPerMinute = 20;
        private const string Letters = "ABCDEFGHJKLMNPRSTUVXZ";

        /// <summary>Jogadores parecidos entre si. Os três fatos valem para todos e são as dicas do impostor.</summary>
        private sealed record Group(string[] Facts, string[] Names, string[] Labels, Club Club = null, bool Recent = false);
        private sealed record Club(string Name, string Region, string[] Colors);

        private static readonly string[] CountryLabels = { "Posição", "País ou região", "Detalhe" }, ClubLabels = { "Posição", "Clube", "Época" }, MarvelLabels = { "Tipo", "Grupo", "Dica" };
        /// <summary>"Só os famosos": quantos de cada posição entram por clube e época (o arquivo vem do mais famoso para o menos).</summary>
        private static readonly Dictionary<string, int> FamousCut = new Dictionary<string, int>
            { ["Goleiro"] = 2, ["Zagueiro"] = 3, ["Lateral"] = 3, ["Meio-campista"] = 5, ["Atacante"] = 6 };

        private sealed class Player
        {
            public int Id;
            public string Token, Name;
            public double Seen;
            public bool Online = true;
        }

        private sealed class Round
        {
            public string Right, Other;
            public Group Group;
            public bool Hints;
            public int Impostor;
            public List<int> Order;
        }

        private sealed class Room
        {
            public string Code, Phase = "sala", Notice = "", List = "liga", Era = "todos";
            public int Version = 1, NextId, Owner, Rounds;
            public bool Hints, AllNames;
            public double Used;
            public readonly List<Player> Players = new List<Player>();
            public readonly HashSet<Theme> Themes = new HashSet<Theme>();
            /// <summary>Clubes escolhidos. Vazio = todos.</summary>
            public readonly HashSet<Club> Clubs = new HashSet<Club>();
            public readonly HashSet<string> Drawn = new HashSet<string>();
            public Round Round;
        }

        private sealed class Visitor
        {
            public readonly SlidingCounter Rooms = new SlidingCounter(), WrongCodes = new SlidingCounter();
            public MessageBucket Bucket;
            public double Seen;
        }

        private readonly object gate = new object();
        /// <summary>Um filtro da sala: "Lendas do Brasileirão", "Brasileiros de hoje"... Famous é o corte dos mais conhecidos.</summary>
        private sealed record Theme(string Name, string Note, bool Recent, string Kind, List<Group> All, List<Group> Famous);

        private readonly List<Theme> themes = new List<Theme>();
        private readonly List<Club> clubs = new List<Club>();
        private readonly List<Group> squads = new List<Group>(), famous = new List<Group>();
        private readonly Dictionary<string, string[]> photos = new Dictionary<string, string[]>();
        private readonly Dictionary<string, (string Now, string Longest)> teams = new Dictionary<string, (string, string)>();
        private readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
        private readonly Dictionary<string, Visitor> visitors = new Dictionary<string, Visitor>();
        private readonly Func<double> clock;
        private double lastSweep;

        public ImpostorGame(string playersFile, string clubsFile, string marvelFile, string photosFile, string teamsFile, Func<double> clock = null)
        {
            this.clock = clock ?? (() => Environment.TickCount64 / 1000.0);
            foreach (var p in Rows(photosFile, 5)) photos[p[0] + "|" + p[1]] = new[] { p[2], p[3], p[4] };
            foreach (var p in Rows(teamsFile, 3)) teams[p[0]] = (p[1], p[2]);
            ReadClubs(clubsFile);
            foreach (var region in clubs.GroupBy(c => c.Region))
                foreach (bool recent in new[] { true, false })
                {
                    string of = region.Key == "Premier League" ? " da " : region.Key == "Bayern e PSG" ? " de " : " do ";
                    string note = region.Key switch { "Premier League" => "Big Six", "Espanhol" => "Real, Barça, Atlético", "Italiano" => "Milan e Inter", "Bayern e PSG" => "Alemanha e França", _ => region.Count() + " clubes" };
                    bool Mine(Group g) => g.Club.Region == region.Key && g.Recent == recent;
                    themes.Add(new Theme((recent ? "Recentes" : "Lendas") + of + region.Key, note, recent, "liga", squads.Where(Mine).ToList(), famous.Where(Mine).ToList()));
                }
            ReadThemes(playersFile, "pais", "de qualquer clube", CountryLabels);
            ReadThemes(marvelFile, "marvel", null, MarvelLabels);
        }

        private static IEnumerable<string[]> Rows(string file, int columns) =>
            file.Split('\n').Select(l => l.Trim('\r')).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('|')).Where(p => p.Length == columns);

        /// <summary>O que aparece no cartão: nome, time e foto (endereço, autor e licença), quando existe.</summary>
        private object Card(Group group, string name)
        {
            photos.TryGetValue((group.Club?.Name ?? "*") + "|" + name, out var photo);
            string team = group.Club?.Name;
            if (team == null && teams.TryGetValue(name, out var t)) team = group.Recent && t.Now != "" ? t.Now : t.Longest;
            return new { nome = name, time = team ?? "", foto = photo };
        }

        private void ReadThemes(string file, string kind, string note, string[] labels)
        {
            List<Group> theme = null;
            bool recent = false;
            foreach (var raw in file.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line[0] == '[')
                {
                    string name = line.Trim('[', ']');
                    theme = new List<Group>();
                    recent = !name.StartsWith("Lendas");
                    themes.Add(new Theme(name, note, recent, kind, theme, theme));
                    continue;
                }
                var parts = line.Split('|');
                var names = parts.Length == 4 ? parts[3].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : null;
                if (theme == null || names == null || names.Length < 2) throw new FormatException("Linha errada na lista do Impostor: " + line);
                theme.Add(new Group(parts[..3], names, labels, null, recent));
            }
            if (theme == null) throw new FormatException("Lista do Impostor vazia: " + kind);
        }

        private void ReadClubs(string file)
        {
            Club club = null;
            foreach (var raw in file.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = line.Trim('[', ']').Split('|');
                if (line[0] == '[' && parts.Length == 5)
                {
                    clubs.Add(club = new Club(parts[0], parts[1], parts[2..]));
                    continue;
                }
                var names = parts.Length == 3 ? parts[2].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : null;
                if (club == null || names == null || names.Length < 2 || parts[0] is not ("R" or "L") || !FamousCut.TryGetValue(parts[1], out int cut))
                    throw new FormatException("Linha errada em clubes.txt: " + line);
                bool recent = parts[0] == "R";
                var squad = new Group(new[] { parts[1], club.Name, recent ? "De 2015 para cá" : "Antes de 2015" }, names, ClubLabels, club, recent);
                squads.Add(squad);
                famous.Add(squad with { Names = names.Take(cut).ToArray() });
            }
            if (clubs.Count == 0) throw new FormatException("clubes.txt está vazio.");
        }

        /// <summary>A aba aberta (futebol ou Marvel) mostra e sorteia só os filtros dela.</summary>
        private static bool Shows(Room room, Theme theme) => (theme.Kind == "marvel") == (room.List == "marvel");

        /// <summary>Grupos que entram no sorteio da sala, conforme os filtros por liga ou os clubes e a época.</summary>
        private List<Group> Open(Room room) => room.List != "clube"
            ? room.Themes.Where(t => Shows(room, t)).SelectMany(t => room.AllNames ? t.All : t.Famous).ToList()
            : (room.AllNames ? squads : famous).Where(g => (room.Clubs.Count == 0 || room.Clubs.Contains(g.Club)) &&
                (room.Era == "todos" || g.Recent == (room.Era == "recentes"))).ToList();

        public int RoomCount { get { lock (gate) return rooms.Count; } }

        public string Handle(Func<string, string> field, string address)
        {
            lock (gate)
            {
                double now = clock();
                Sweep(now);
                if (!visitors.TryGetValue(address, out var visitor))
                    visitors[address] = visitor = new Visitor { Bucket = new MessageBucket(150, 30f, now) };
                visitor.Seen = now;
                if (!visitor.Bucket.Take(now)) return Error("Muitos pedidos. Espere um pouco.");
                return Act(field, visitor, now);
            }
        }

        private string Act(Func<string, string> field, Visitor visitor, double now)
        {
            string action = field("a");
            if (action == "criar")
            {
                if (string.IsNullOrWhiteSpace(field("nome"))) return Error("Escreva o seu nome.");
                if (rooms.Count >= MaxRooms || visitor.Rooms.Count(now, 3600) >= RoomsPerHour) return Error("Muitas salas abertas. Tente mais tarde.");
                visitor.Rooms.Add(now);
                string code;
                do code = new string(Enumerable.Range(0, 4).Select(_ => Letters[Pick(Letters.Length)]).ToArray()); while (rooms.ContainsKey(code));
                var created = new Room { Code = code, Hints = field("d") == "dica", Used = now };
                created.Themes.UnionWith(themes.Where(t => t.Kind != "pais"));
                rooms[code] = created;
                var owner = Join(created, NameFilter.Clean(field("nome")), now);
                created.Owner = owner.Id;
                return JsonSerializer.Serialize(new { sala = code, tok = owner.Token });
            }

            if (visitor.WrongCodes.Count(now, 60) >= WrongCodesPerMinute) return Error("Muitas tentativas. Espere um minuto.");
            if (!rooms.TryGetValue(field("s").ToUpperInvariant(), out var room))
            {
                visitor.WrongCodes.Add(now);
                return Gone("Essa sala não existe mais.");
            }
            room.Used = now;

            if (action == "entrar")
            {
                if (string.IsNullOrWhiteSpace(field("nome"))) return Error("Escreva o seu nome.");
                if (room.Players.Count >= MaxPlayers) return Error("A sala está cheia.");
                string name = NameFilter.Clean(field("nome"));
                if (room.Players.Any(p => Plain(p.Name) == Plain(name))) return Error("Já tem alguém com esse nome. Escolha outro.");
                return JsonSerializer.Serialize(new { sala = room.Code, tok = Join(room, name, now).Token });
            }

            string token = field("t");
            var me = token.Length == 0 ? null : room.Players.Find(p => p.Token == token);
            if (me == null) return Gone("Você não está mais nessa sala.");
            me.Seen = now;
            if (!me.Online) { me.Online = true; room.Version++; }
            int.TryParse(field("id"), out int id);

            if (action == "estado")
            {
                if (field("v") == room.Version.ToString()) return JsonSerializer.Serialize(new { v = room.Version });
            }
            else if (action == "sair")
            {
                Remove(room, me.Id);
                return "{\"fora\":1}";
            }
            else if (room.Owner == me.Id)
            {
                string error = OwnerAct(room, action, field, id, me);
                if (error != null) return Error(error);
            }
            return State(room, me);
        }

        private string OwnerAct(Room room, string action, Func<string, string> field, int id, Player me)
        {
            bool playing = room.Phase == "rodada";
            switch (action)
            {
                case "tema" when !playing && id >= 0 && id < themes.Count:
                    if (!room.Themes.Remove(themes[id])) room.Themes.Add(themes[id]);
                    break;
                case "tipo" when !playing:
                    room.Hints = field("d") == "dica";
                    break;
                case "atalho" when !playing:
                    room.Themes.RemoveWhere(t => Shows(room, t));
                    if (field("d") != "nada") room.Themes.UnionWith(themes.Where(t => Shows(room, t) && (field("d") == "tudo" || t.Recent == (field("d") == "recentes"))));
                    break;
                case "nomes" when !playing:
                    room.AllNames = field("d") == "todos";
                    break;
                case "lista" when !playing && field("d") is "liga" or "clube" or "marvel":
                    room.List = field("d");
                    break;
                case "era" when !playing && field("d") is "todos" or "recentes" or "lendas":
                    room.Era = field("d");
                    break;
                case "clube" when !playing && id >= 0 && id < clubs.Count:
                    if (!room.Clubs.Remove(clubs[id])) room.Clubs.Add(clubs[id]);
                    break;
                case "regiao" when !playing:
                    var region = clubs.Where(c => c.Region == field("d")).ToList();
                    if (region.Count == 0) room.Clubs.Clear();
                    else if (region.All(room.Clubs.Contains)) room.Clubs.ExceptWith(region);
                    else room.Clubs.UnionWith(region);
                    break;
                case "comecar":
                    if (room.Players.Count < 3) return "Precisa de pelo menos 3 pessoas.";
                    // Toque duplo: o segundo pedido ainda fala da rodada anterior e é ignorado.
                    if (room.Phase != "sala" && field("n") != room.Rounds.ToString()) return null;
                    if (Open(room).Count == 0) return "Escolha pelo menos um filtro.";
                    room.Rounds++;
                    Draw(room);
                    break;
                case "revelar" when playing:
                    room.Phase = "fim";
                    break;
                case "lobby":
                    room.Phase = "sala";
                    room.Round = null;
                    room.Notice = "";
                    break;
                case "tirar" when id != me.Id && room.Players.Any(p => p.Id == id):
                    Remove(room, id);
                    return null;
                default:
                    return null;
            }
            room.Version++;
            return null;
        }

        /// <summary>Sorteia um jogador que ainda não saiu nessa sala; depois, outro do mesmo grupo.</summary>
        private void Draw(Room room)
        {
            var open = Open(room);
            List<(Group Group, string Name)> Fresh() => open.SelectMany(g => g.Names.Where(n => !room.Drawn.Contains(n)).Select(n => (g, n))).ToList();
            var fresh = Fresh();
            if (fresh.Count == 0) { room.Drawn.Clear(); fresh = Fresh(); }
            var (group, right) = fresh[Pick(fresh.Count)];
            var others = group.Names.Where(n => n != right).ToList();
            var freshOthers = others.Where(n => !room.Drawn.Contains(n)).ToList();
            if (freshOthers.Count > 0) others = freshOthers;
            string other = others[Pick(others.Count)];
            room.Drawn.Add(right);
            if (!room.Hints) room.Drawn.Add(other);

            var order = room.Players.Select(p => p.Id).ToList();
            for (int i = order.Count - 1; i > 0; i--) { int j = Pick(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            room.Round = new Round { Right = right, Other = other, Group = group, Hints = room.Hints, Impostor = order[Pick(order.Count)], Order = order };
            room.Phase = "rodada";
            room.Notice = "";
        }

        private static Player Join(Room room, string name, double now)
        {
            var player = new Player { Id = ++room.NextId, Name = name, Seen = now, Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)) };
            room.Players.Add(player);
            room.Version++;
            return player;
        }

        private void Remove(Room room, int id)
        {
            room.Players.RemoveAll(p => p.Id == id);
            room.Version++;
            if (room.Players.Count == 0) { rooms.Remove(room.Code); return; }
            if (room.Owner == id) room.Owner = (room.Players.Find(p => p.Online) ?? room.Players[0]).Id;
            var round = room.Round;
            if (room.Phase != "rodada" || !round.Order.Remove(id)) return;
            if (id == round.Impostor || round.Order.Count < 3)
            {
                room.Phase = "sala";
                room.Round = null;
                room.Notice = "Alguém saiu e a rodada foi cancelada.";
            }
        }

        private void Sweep(double now)
        {
            if (now - lastSweep < 1) return;
            lastSweep = now;
            foreach (var room in rooms.Values.ToList())
            {
                if (now - room.Used > 3 * 3600) { rooms.Remove(room.Code); continue; }
                foreach (var p in room.Players)
                    if (p.Online && now - p.Seen > 12) { p.Online = false; room.Version++; }
                // Dono sumiu (celular sem bateria, por exemplo): passa para alguém que está na sala.
                var owner = room.Players.Find(p => p.Id == room.Owner);
                var next = room.Players.Find(p => p.Online);
                if (next != null && (owner == null || now - owner.Seen > 40)) { room.Owner = next.Id; room.Version++; }
            }
            if (visitors.Count > 2000)
                foreach (var key in visitors.Where(v => now - v.Value.Seen > 3600).Select(v => v.Key).ToList()) visitors.Remove(key);
        }

        private string State(Room room, Player me)
        {
            var state = new Dictionary<string, object>
            {
                ["v"] = room.Version, ["cod"] = room.Code, ["fase"] = room.Phase, ["eu"] = me.Id, ["dono"] = room.Owner,
                ["tipo"] = room.Hints ? "dica" : "parecido", ["aviso"] = room.Notice,
                ["lista"] = room.List, ["nomes"] = room.AllNames ? "todos" : "famosos", ["era"] = room.Era, ["qtd"] = Open(room).SelectMany(g => g.Names).Distinct().Count(),
                ["clubes"] = clubs.Select(c => new object[] { c.Name, room.Clubs.Contains(c) ? 1 : 0, c.Region }),
                ["temas"] = themes.Select(t => new object[] { t.Name, room.Themes.Contains(t) ? 1 : 0, t.Note ?? t.All.Sum(g => g.Names.Length) + " nomes", t.Kind }),
                ["jog"] = room.Players.Select(p => new { id = p.Id, n = p.Name, on = p.Online ? 1 : 0 })
            };
            var round = room.Round;
            if (round == null || room.Phase == "sala") return JsonSerializer.Serialize(state);

            bool inside = round.Order.Contains(me.Id), impostor = me.Id == round.Impostor;
            string[] facts = round.Group.Facts;
            var club = round.Group.Club;
            var r = new Dictionary<string, object>
            {
                ["tipo"] = round.Hints ? "dica" : "parecido", ["comeca"] = round.Order[0], ["num"] = room.Rounds, ["dentro"] = inside ? 1 : 0,
                ["rot"] = round.Group.Labels, ["marvel"] = round.Group.Labels == MarvelLabels ? 1 : 0
            };
            // No modo "parecido" nada aqui avisa quem é o impostor: nem ele fica sabendo.
            if (round.Hints && impostor) { r["souImp"] = 1; r["dica"] = facts; }
            else if (inside)
            {
                r["nome"] = impostor ? round.Other : round.Right;
                r["cartao"] = Card(round.Group, impostor ? round.Other : round.Right);
            }
            if (room.Phase == "fim")
            {
                r["imp"] = round.Impostor;
                r["certa"] = round.Right;
                r["comum"] = facts;
                r["cartaoCerta"] = Card(round.Group, round.Right);
                if (!round.Hints) { r["outra"] = round.Other; r["cartaoOutra"] = Card(round.Group, round.Other); }
            }
            // O clube é o mesmo para os dois jogadores, então mostrar não entrega ninguém.
            if (club != null && (inside || room.Phase == "fim")) { r["clube"] = club.Name; r["cores"] = club.Colors; }
            state["r"] = r;
            return JsonSerializer.Serialize(state);
        }

        private static int Pick(int count) => RandomNumberGenerator.GetInt32(count);

        /// <summary>Nome sem acento e sem maiúsculas, para não deixar dois iguais na sala.</summary>
        private static string Plain(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in name.ToLowerInvariant().Normalize(NormalizationForm.FormD))
                if (char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark && !char.IsWhiteSpace(c)) sb.Append(c);
            return sb.ToString();
        }

        private static string Error(string text) => JsonSerializer.Serialize(new { erro = text });
        private static string Gone(string text) => JsonSerializer.Serialize(new { erro = text, fora = 1 });
    }
}
