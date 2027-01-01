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
            game = new ImpostorGame(file, () => now);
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

        private (string Code, string[] Tokens) Room(string mode)
        {
            var r = Ask("1", "a", "criar", "nome", "Ana", "d", mode);
            string code = r.GetProperty("sala").GetString();
            var tokens = new List<string> { r.GetProperty("tok").GetString() };
            foreach (var n in new[] { "Bia", "Caio" }) tokens.Add(Ask("1", "a", "entrar", "s", code.ToLower(), "nome", n).GetProperty("tok").GetString());
            return (code, tokens.ToArray());
        }

        private static bool Has(JsonElement e, string name) => e.TryGetProperty(name, out _);

        [TestCase("parecido")]
        [TestCase("dica")]
        public void CadaUmRecebeSoOSeu(string mode)
        {
            var (code, tokens) = Room(mode);
            var impostors = new int[3];
            var seen = new HashSet<string>();
            for (int k = 1; k <= 400; k++)
            {
                string before = (k - 1).ToString();
                Assert.That(Ask("1", "a", "comecar", "s", code, "t", tokens[0], "n", before).GetProperty("r").GetProperty("num").GetInt32(), Is.EqualTo(k));
                if (k > 1) Assert.That(Ask("1", "a", "comecar", "s", code, "t", tokens[0], "n", before).GetProperty("r").GetProperty("num").GetInt32(), Is.EqualTo(k), "toque duplo");
                var views = tokens.Select(t => Ask("1", "a", "estado", "s", code, "t", t, "v", "0").GetProperty("r")).ToArray();
                foreach (var v in views) foreach (var secret in new[] { "imp", "certa", "outra", "comum" }) Assert.That(Has(v, secret), Is.False);
                var names = views.Select(v => Has(v, "nome") ? v.GetProperty("nome").GetString() : "").ToArray();
                string right = names.GroupBy(n => n).Single(g => g.Count() == 2).Key;
                int odd = Array.FindIndex(names, n => n != right);
                impostors[odd]++;
                Assert.That(views.Count(v => Has(v, "souImp")), Is.EqualTo(mode == "dica" ? 1 : 0));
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

                FormUrlEncodedContent Form() => new FormUrlEncodedContent(new Dictionary<string, string> { ["a"] = "criar", ["nome"] = "Zé" });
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
