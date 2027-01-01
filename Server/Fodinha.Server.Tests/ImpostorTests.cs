using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using NUnit.Framework;

namespace Fodinha.Server.Tests
{
    /// <summary>"Impostor da Bola" (/impostor): jogo separado, no mesmo servidor.</summary>
    public class ImpostorTests
    {
        private double now = 1000;
        private ImpostorGame game;
        private Dictionary<string, List<string>> groupsOf;

        [SetUp]
        public void SetUp()
        {
            now = 1000;
            string file = ImpostorSite.ReadResource("jogadores.txt");
            string clubs = ImpostorSite.ReadResource("clubes.txt");
            game = new ImpostorGame(file, clubs, ImpostorSite.ReadResource("marvel.txt"), ImpostorSite.ReadResource("fotos.txt"), ImpostorSite.ReadResource("times.txt"), () => now);
            groupsOf = new Dictionary<string, List<string>>();
            foreach (var line in file.Split('\n').Select(l => l.Trim()).Where(l => l.Contains('|') && l[0] != '#'))
                foreach (var name in line.Split('|')[3].Split(',').Select(n => n.Trim()))
                    (groupsOf.TryGetValue(name, out var g) ? g : groupsOf[name] = new List<string>()).Add(line);
        }

        private JsonElement Ask(string address, params string[] pairs)
        {
            now += 0.05;
            var d = new Dictionary<string, string>();
            for (int i = 0; i < pairs.Length; i += 2) d[pairs[i]] = pairs[i + 1];
            return JsonDocument.Parse(game.Handle(k => d.TryGetValue(k, out var v) ? v : "", address)).RootElement;
        }

        private (string Code, string[] Tokens) Room(string mode, string list = "famosos")
        {
            var r = Ask("1", "a", "criar", "nome", "Ana", "d", mode);
            string code = r.GetProperty("sala").GetString();
            var tokens = new List<string> { r.GetProperty("tok").GetString() };
            foreach (var n in new[] { "Bia", "Caio" }) tokens.Add(Ask("1", "a", "entrar", "s", code.ToLower(), "nome", n).GetProperty("tok").GetString());
            void Do(string a, string k, string v) => Ask("1", "a", a, "s", code, "t", tokens[0], k, v);
            if (list == "geral") { Do("atalho", "d", "nada"); for (int i = 10; i < 14; i++) Do("tema", "id", i.ToString()); }
            else Do("lista", "d", "clube");
            if (list == "clubes") Do("nomes", "d", "todos");
            return (code, tokens.ToArray());
        }

        private static bool Has(JsonElement e, string name) => e.TryGetProperty(name, out _);

        [TestCase("parecido")]
        [TestCase("dica")]
        public void CadaUmRecebeSoOSeu(string mode)
        {
            var (code, tokens) = Room(mode, "geral");
            var impostors = new int[3];
            var seen = new HashSet<string>();
            for (int k = 1; k <= 400; k++)
            {
                string before = (k - 1).ToString();
                Assert.That(Ask("1", "a", "comecar", "s", code, "t", tokens[0], "n", before).GetProperty("r").GetProperty("num").GetInt32(), Is.EqualTo(k));
                if (k > 1) Assert.That(Ask("1", "a", "comecar", "s", code, "t", tokens[0], "n", before).GetProperty("r").GetProperty("num").GetInt32(), Is.EqualTo(k), "toque duplo");
                var views = tokens.Select(t => Ask("1", "a", "estado", "s", code, "t", t, "v", "0").GetProperty("r")).ToArray();
                foreach (var v in views) foreach (var secret in new[] { "imp", "certa", "outra", "comum", "cartaoCerta", "cartaoOutra" }) Assert.That(Has(v, secret), Is.False);
                var names = views.Select(v => Has(v, "nome") ? v.GetProperty("nome").GetString() : "").ToArray();
                string right = names.GroupBy(n => n).Single(g => g.Count() == 2).Key;
                int odd = Array.FindIndex(names, n => n != right);
                impostors[odd]++;
                Assert.That(views.Count(v => Has(v, "souImp")), Is.EqualTo(mode == "dica" ? 1 : 0));
                foreach (var v in views) Assert.That(Has(v, "cartao"), Is.EqualTo(Has(v, "nome")), "o impostor com dicas não recebe foto");
                foreach (var v in views.Where(v => Has(v, "cartao"))) Assert.That(v.GetProperty("cartao").GetProperty("nome").GetString(), Is.EqualTo(v.GetProperty("nome").GetString()));
                if (mode == "dica") Assert.That(views[odd].GetProperty("dica").GetArrayLength(), Is.EqualTo(3));
                else Assert.That(groupsOf[right].Intersect(groupsOf[names[odd]]), Is.Not.Empty, right + " / " + names[odd]);
                if (k <= 250) Assert.That(seen.Add(right), right + " repetiu");
                Assert.That(Ask("1", "a", "revelar", "s", code, "t", tokens[1]).GetProperty("fase").GetString(), Is.EqualTo("rodada"), "só o dono revela");
                var end = Ask("1", "a", "revelar", "s", code, "t", tokens[0]).GetProperty("r");
                Assert.That(end.GetProperty("imp").GetInt32(), Is.EqualTo(odd + 1));
                Assert.That(end.GetProperty("certa").GetString(), Is.EqualTo(right));
            }
            Assert.That(impostors.Min(), Is.GreaterThan(80), "todo mundo tem que ser impostor");
        }

        private static readonly string[] BigSix = { "Arsenal", "Chelsea", "Liverpool", "Manchester City", "Manchester United", "Tottenham" };

        /// <summary>Por clube: os dois jogadores sempre do mesmo clube, posição e época, e só do que o dono escolheu.</summary>
        [TestCase("famosos", "recentes", "Premier League", "parecido")]
        [TestCase("famosos", "lendas", "Brasileirão", "dica")]
        [TestCase("famosos", "todos", "", "parecido")]
        [TestCase("clubes", "recentes", "Espanhol", "parecido")]
        public void PorClube(string list, string era, string region, string mode)
        {
            var squads = new Dictionary<string, string[]>();
            string club = "", reg = "";
            foreach (var l in ImpostorSite.ReadResource("clubes.txt").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#'))
            {
                var p = l.Trim('[', ']').Split('|');
                if (l[0] == '[') { club = p[0]; reg = p[1]; if (reg == "Premier League") Assert.That(BigSix, Does.Contain(club)); continue; }
                squads[p[1] + "|" + club + "|" + (p[0] == "R" ? "De 2015 para cá" : "Antes de 2015") + "|" + reg] = p[2].Split(',').Select(n => n.Trim()).ToArray();
            }
            var (code, tokens) = Room(mode, list);
            Ask("1", "a", "era", "s", code, "t", tokens[1], "d", "lendas");
            Assert.That(Ask("1", "a", "era", "s", code, "t", tokens[0], "d", "qualquer").GetProperty("era").GetString(), Is.EqualTo("todos"), "só o dono muda, e só para valor certo");
            Ask("1", "a", "era", "s", code, "t", tokens[0], "d", era);
            if (region != "") Ask("1", "a", "regiao", "s", code, "t", tokens[0], "d", region);
            var clubsSeen = new HashSet<string>();
            for (int k = 1; k <= 300; k++)
            {
                Ask("1", "a", "comecar", "s", code, "t", tokens[0], "n", (k - 1).ToString());
                Assert.That(Ask("1", "a", "era", "s", code, "t", tokens[0], "d", "todos").GetProperty("era").GetString(), Is.EqualTo(era), "não muda durante a rodada");
                var views = tokens.Select(t => Ask("1", "a", "estado", "s", code, "t", t, "v", "0").GetProperty("r")).ToArray();
                Assert.That(views.Select(v => v.GetProperty("clube").GetString()).Distinct().Count(), Is.EqualTo(1));
                foreach (var v in views) foreach (var secret in new[] { "imp", "certa", "outra", "comum" }) Assert.That(Has(v, secret), Is.False);
                var end = Ask("1", "a", "revelar", "s", code, "t", tokens[0]).GetProperty("r");
                var facts = end.GetProperty("comum").EnumerateArray().Select(f => f.GetString()).ToArray();
                var (key, names) = squads.Single(q => q.Key.StartsWith(string.Join("|", facts) + "|"));
                if (region != "") Assert.That(key, Does.EndWith("|" + region));
                if (era != "todos") Assert.That(facts[2], Is.EqualTo(era == "recentes" ? "De 2015 para cá" : "Antes de 2015"));
                var pool = list == "famosos" ? names.Take(6).ToArray() : names;
                string right = end.GetProperty("certa").GetString();
                Assert.That(pool, Does.Contain(right));
                if (mode == "parecido") Assert.That(pool.Where(n => n != right), Does.Contain(end.GetProperty("outra").GetString()));
                clubsSeen.Add(facts[1]);
            }
            if (region == "Premier League") Assert.That(clubsSeen, Is.EquivalentTo(BigSix));
            if (region == "") Assert.That(clubsSeen.Count, Is.EqualTo(24));
        }

        [Test]
        public void EscolhaDeClubes()
        {
            var (code, t) = Room("parecido");
            JsonElement Do(string a, string k, string v) => Ask("1", "a", a, "s", code, "t", t[0], k, v);
            int On(JsonElement s) => s.GetProperty("clubes").EnumerateArray().Count(c => c[1].GetInt32() == 1);
            int all = Do("estado", "v", "0").GetProperty("qtd").GetInt32();
            Assert.That(all, Is.GreaterThan(400));
            var one = Do("clube", "id", "0");
            Assert.That((On(one), one.GetProperty("qtd").GetInt32() < 40), Is.EqualTo((1, true)));
            Assert.That(On(Do("regiao", "d", "Brasileirão")), Is.EqualTo(11));
            Assert.That(On(Do("regiao", "d", "Premier League")), Is.EqualTo(17));
            Assert.That(On(Do("regiao", "d", "Brasileirão")), Is.EqualTo(6));
            Assert.That(On(Do("clube", "id", "99")), Is.EqualTo(6));
            var clear = Do("regiao", "d", "");
            Assert.That((On(clear), clear.GetProperty("qtd").GetInt32()), Is.EqualTo((0, all)));
            TestContext.Out.WriteLine("famosos: " + all + ", recentes: " + Do("era", "d", "recentes").GetProperty("qtd") + ", lendas: " + Do("era", "d", "lendas").GetProperty("qtd"));
        }

        [Test]
        public void FiltrosPorLiga()
        {
            var r = Ask("1", "a", "criar", "nome", "Ana", "d", "parecido");
            string code = r.GetProperty("sala").GetString(), t = r.GetProperty("tok").GetString();
            foreach (var n in new[] { "Bia", "Caio" }) Ask("1", "a", "entrar", "s", code, "nome", n);
            JsonElement Do(string a, string k = "x", string v = "") => Ask("1", "a", a, "s", code, "t", t, k, v);
            string[] On(JsonElement s) => s.GetProperty("temas").EnumerateArray().Where(c => c[3].GetString() != "marvel" && c[1].GetInt32() == 1).Select(c => c[0].GetString()).ToArray();
            var all = Do("estado", "v", "0").GetProperty("temas").EnumerateArray().Where(c => c[3].GetString() != "marvel").Select(c => c[0].GetString()).ToArray();
            Assert.That(all, Is.EqualTo(new[] { "Recentes do Brasileirão", "Lendas do Brasileirão", "Recentes da Premier League", "Lendas da Premier League", "Recentes do Espanhol", "Lendas do Espanhol",
                "Recentes de Bayern e PSG", "Lendas de Bayern e PSG", "Recentes do Italiano", "Lendas do Italiano", "Brasileiros de hoje", "Lendas do Brasil", "Gringos de hoje", "Lendas gringas" }));
            Assert.That(On(Do("atalho", "d", "tudo")).Length, Is.EqualTo(14));
            Assert.That(On(Do("atalho", "d", "lendas")), Is.EqualTo(all.Where(n => n.StartsWith("Lendas"))));
            Assert.That(On(Do("atalho", "d", "recentes")), Is.EqualTo(all.Where(n => !n.StartsWith("Lendas"))));
            Assert.That(On(Do("atalho", "d", "nada")), Is.Empty);
            Assert.That(Has(Do("comecar"), "erro"), "sem filtro não começa");
            string[] leagues = { "Brasileirão", "Premier League", "Espanhol", "Bayern e PSG", "Italiano" };
            var regionOf = ImpostorSite.ReadResource("clubes.txt").Split('\n').Where(l => l.StartsWith("[")).Select(l => l.Trim().Trim('[').Split('|')).ToDictionary(p => p[0], p => p[1]);
            int num = 0;
            for (int i = 0; i < 10; i++)
            {
                Do("atalho", "d", "nada");
                int few = Do("tema", "id", i.ToString()).GetProperty("qtd").GetInt32();
                Assert.That(Do("nomes", "d", "todos").GetProperty("qtd").GetInt32(), Is.GreaterThan(few));
                Do("nomes", "d", "famosos");
                for (int k = 0; k < 25; k++)
                {
                    Do("comecar", "n", (num++).ToString());
                    var f = Do("revelar").GetProperty("r").GetProperty("comum");
                    Assert.That(regionOf[f[1].GetString()], Is.EqualTo(leagues[i / 2]));
                    Assert.That(f[2].GetString(), Is.EqualTo(i % 2 == 0 ? "De 2015 para cá" : "Antes de 2015"));
                }
                Do("lobby");
            }
        }

        [TestCase("parecido")]
        [TestCase("dica")]
        public void Marvel(string mode)
        {
            var lines = ImpostorSite.ReadResource("marvel.txt").Split('\n').Select(l => l.Trim()).Where(l => l.Contains('|') && l[0] != '#').Select(l => l.Split('|')).ToArray();
            var (code, t) = Room(mode, "geral");
            JsonElement Do(string a, string k = "x", string v = "") => Ask("1", "a", a, "s", code, "t", t[0], k, v);
            int football = Do("estado", "v", "0").GetProperty("qtd").GetInt32();
            Do("lista", "d", "marvel");
            Assert.That(Do("atalho", "d", "nada").GetProperty("qtd").GetInt32(), Is.Zero);
            Assert.That(Do("atalho", "d", "tudo").GetProperty("qtd").GetInt32(), Is.GreaterThan(150));
            for (int k = 0; k < 250; k++)
            {
                Do("comecar", "n", k.ToString());
                var views = t.Select(x => Ask("1", "a", "estado", "s", code, "t", x, "v", "0").GetProperty("r")).ToArray();
                Assert.That(views.Count(v => Has(v, "souImp")), Is.EqualTo(mode == "dica" ? 1 : 0));
                Assert.That(views.All(v => v.GetProperty("marvel").GetInt32() == 1 && !Has(v, "certa") && !Has(v, "comum")));
                var end = Do("revelar").GetProperty("r");
                var facts = end.GetProperty("comum").EnumerateArray().Select(f => f.GetString()).ToArray();
                var names = lines.Single(l => l.Take(3).SequenceEqual(facts))[3].Split(',').Select(n => n.Trim()).ToArray();
                Assert.That(names, Does.Contain(end.GetProperty("certa").GetString()));
                if (mode == "parecido") Assert.That(names.Where(n => n != end.GetProperty("certa").GetString()), Does.Contain(end.GetProperty("outra").GetString()));
            }
            Do("lobby");
            Assert.That(Do("lista", "d", "liga").GetProperty("qtd").GetInt32(), Is.EqualTo(football), "a Marvel não mexe nos filtros do futebol");
        }

        [Test]
        public void FotosETimes()
        {
            var photos = ImpostorSite.ReadResource("fotos.txt").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('|')).ToArray();
            Assert.That(photos.Length, Is.GreaterThan(2000));
            foreach (var p in photos)
            {
                Assert.That(p.Length, Is.EqualTo(5), string.Join("|", p));
                Assert.That(p[2], Does.Match("^(thumb/)?[0-9a-f]/[0-9a-f]{2}/[^<>\" ]+$"), p[1]);
                Assert.That(p[3], Is.Not.Empty, "crédito de " + p[1]);
                Assert.That(p[3] + p[4], Does.Not.Contain("<"));
            }
        }

        [Test]
        public void SaidasEDono()
        {
            var (code, tokens) = Room("parecido");
            Assert.That(Has(Ask("1", "a", "entrar", "s", code, "nome", "bía"), "erro"), "nome repetido");
            Assert.That(Has(Ask("1", "a", "estado", "s", code, "t", "x"), "fora"), "chave falsa");
            Ask("1", "a", "comecar", "s", code, "t", tokens[0]);
            Ask("1", "a", "sair", "s", code, "t", tokens[2]);
            var s = Ask("1", "a", "estado", "s", code, "t", tokens[1]);
            Assert.That(s.GetProperty("fase").GetString(), Is.EqualTo("sala"));
            Assert.That(s.GetProperty("aviso").GetString(), Does.Contain("cancelada"));
            for (int i = 0; i < 50; i++) { now += 1; s = Ask("1", "a", "estado", "s", code, "t", tokens[1], "v", "0"); }
            Assert.That(s.GetProperty("dono").GetInt32(), Is.EqualTo(2), "dono sumiu: passa para quem está");
            Ask("1", "a", "sair", "s", code, "t", tokens[0]);
            Ask("1", "a", "sair", "s", code, "t", tokens[1]);
            Assert.That(game.RoomCount, Is.Zero);
        }

        [Test]
        public void Limites()
        {
            for (int i = 0; i < ImpostorGame.RoomsPerHour; i++) { now += 1; Assert.That(Has(Ask("9", "a", "criar", "nome", "A"), "sala")); }
            Assert.That(Has(Ask("9", "a", "criar", "nome", "A"), "erro"), "salas demais do mesmo endereço");
            Assert.That(Has(Ask("8", "a", "criar", "nome", "A"), "sala"), "outro endereço continua");
            for (int i = 0; i < ImpostorGame.WrongCodesPerMinute; i++) Ask("7", "a", "entrar", "s", "0000", "nome", "A");
            Assert.That(Ask("7", "a", "entrar", "s", "0000", "nome", "A").GetProperty("erro").GetString(), Does.Contain("tentativas"));
            string last = "";
            for (int i = 0; i < 400; i++) { now -= 0.05; last = Ask("6", "a", "x").GetRawText(); }
            Assert.That(last, Does.Contain("Muitos pedidos"));
            now += 4 * 3600;
            Ask("5", "a", "x");
            Assert.That(game.RoomCount, Is.Zero, "salas paradas somem");
        }

        [Test]
        public async Task ConviveComOFodinha()
        {
            WebApplication app = Program.BuildApp(Array.Empty<string>(), new ServerOptions(), "http://127.0.0.1:0");
            await app.StartAsync();
            try
            {
                using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
                foreach (var path in new[] { "/impostor", "/impostor/", "/impostor/ABCD", "/impostor/ABCD?x=1" })
                {
                    var page = await http.GetAsync(path);
                    Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.OK), path);
                    Assert.That(await page.Content.ReadAsStringAsync(), Does.Contain("Impostor da Bola"));
                    Assert.That(page.Headers.GetValues("Content-Security-Policy").Single(), Does.Contain("default-src 'none'"));
                }
                Assert.That((await http.GetAsync("/impostor/jogadores.txt")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

                string version = System.Text.RegularExpressions.Regex.Match(await http.GetStringAsync("/impostor"), "d\\.ver = \"([0-9A-F]{10})\"").Groups[1].Value;
                FormUrlEncodedContent Form(string ver = null) => new FormUrlEncodedContent(new Dictionary<string, string> { ["a"] = "criar", ["nome"] = "Zé", ["ver"] = ver ?? version });
                var old = new HttpRequestMessage(HttpMethod.Post, "/impostor/api") { Content = Form("velha") };
                old.Headers.Add("X-Jogo", "1");
                Assert.That(await (await http.SendAsync(old)).Content.ReadAsStringAsync(), Does.Contain("\"nova\":1").And.Not.Contain("\"sala\""), "página antiga é avisada");
                Assert.That((await http.PostAsync("/impostor/api", Form())).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "sem o cabeçalho do jogo");
                var ask = new HttpRequestMessage(HttpMethod.Post, "/impostor/api") { Content = Form() };
                ask.Headers.Add("X-Jogo", "1");
                Assert.That(await (await http.SendAsync(ask)).Content.ReadAsStringAsync(), Does.Contain("\"sala\""));

                var health = await http.GetStringAsync("/health");
                Assert.That(health, Does.Contain("\"ok\":true").And.Contain("\"rooms\":0").And.Contain("\"accounts\":0"), "o Impostor não mexe nas salas nem contas");
                Assert.That((await http.GetAsync("/privacidade")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }
            finally { await app.StopAsync(); }
        }
    }
}
