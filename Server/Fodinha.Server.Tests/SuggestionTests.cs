using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Fodinha.Core;
using Fodinha.Hosting;
using Fodinha.Net;
using NUnit.Framework;

namespace Fodinha.Server.Tests
{
    /// <summary>Destino falso: guarda direto na memória (sem a fila em segundo plano).</summary>
    internal sealed class SuggestionList : ISuggestionSink
    {
        public readonly MemorySuggestionStore Store = new MemorySuggestionStore();
        public readonly List<string> Forgotten = new List<string>();

        public void Add(Suggestion suggestion) => Store.AddAsync(suggestion).Wait();

        public void ForgetAccount(string accountId)
        {
            Forgotten.Add(accountId);
            Store.DeleteByAccountAsync(accountId).Wait();
        }

        public List<Suggestion> All => Store.ListAsync(0).Result;
    }

    /// <summary>Sugestões dos jogadores: só o dono lê; texto limpo; limites contra quem tenta lotar o banco.</summary>
    public class SuggestionTests
    {
        private SuggestionList box;
        private ServerCore core;

        [SetUp]
        public void SetUp()
        {
            box = new SuggestionList();
            core = new ServerCore(new ServerOptions { Pacing = PacingSettings.Instant }, new SystemRandomSource(31), null, null, box);
        }

        private FakeClient Client(string name, string address = null, string platform = "android") =>
            new FakeClient(core, name, address).Hello(platform: platform);

        private static void Suggest(FakeClient c, string text) =>
            c.Do(Protocol.ToServer.Suggestion, new SuggestionMsg { text = text });

        [Test]
        public void EnviarSugestao_GuardaComApelidoContaEPlataforma_EAgradece()
        {
            var ana = Client("Ana", platform: "site-pc");
            Suggest(ana, "  Coloquem um modo torneio\r\ncom ranking semanal!  ");

            Assert.That(ana.SuggestionsReceived, Is.EqualTo(1));
            Assert.That(ana.LastError, Is.Null);
            var s = box.All.Single();
            Assert.That(s.Text, Is.EqualTo("Coloquem um modo torneio\ncom ranking semanal!"));
            Assert.That(s.Name, Is.EqualTo("Ana"));
            Assert.That(s.AccountId, Is.EqualTo(ana.PlayerId));
            Assert.That(s.Platform, Is.EqualTo("site-pc"));
            Assert.That(s.CreatedAt, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromMinutes(1)));
            Assert.That(s.Id, Is.GreaterThan(0));
        }

        [Test]
        public void Sugestao_NinguemMaisRecebe()
        {
            var ana = Client("Ana");
            var bia = Client("Bia");
            ana.Create();
            bia.Join(ana.Room.code);
            int before = bia.Inbox.Count;
            Suggest(ana, "Uma ideia bem legal para o jogo");
            Assert.That(bia.Inbox.Count, Is.EqualTo(before), "Sugestão não vai para a sala nem para ninguém.");
        }

        [Test]
        public void Sugestao_VaziaOuCurta_Recusa()
        {
            var ana = Client("Ana");
            foreach (var text in new[] { null, "", "   ", "oi", "​​​​​ok" })
            {
                ana.LastError = null;
                Suggest(ana, text);
                Assert.That(ana.LastError?.code, Is.EqualTo(ErrorCodes.Suggestion), "Texto: " + text);
            }
            ana.LastError = null;
            ana.Do(Protocol.ToServer.Suggestion); // sem dados
            Assert.That(ana.LastError?.code, Is.EqualTo(ErrorCodes.Suggestion));
            Assert.That(box.All, Is.Empty);
            Assert.That(ana.SuggestionsReceived, Is.EqualTo(0));
        }

        [Test]
        public void Sugestao_UmaACada30Segundos()
        {
            var ana = Client("Ana");
            Suggest(ana, "Primeira sugestão");
            Suggest(ana, "Segunda sugestão logo em seguida");
            Assert.That(ana.LastError?.code, Is.EqualTo(ErrorCodes.TooMany));
            Assert.That(box.All.Count, Is.EqualTo(1));

            core.Tick(31f);
            ana.LastError = null;
            Suggest(ana, "Segunda sugestão depois de esperar");
            Assert.That(ana.LastError, Is.Null);
            Assert.That(box.All.Count, Is.EqualTo(2));
        }

        [Test]
        public void Sugestao_NoMaximo5PorContaPorDia_DepoisVoltaAoNormal()
        {
            var ana = Client("Ana");
            for (int i = 0; i < 5; i++)
            {
                Suggest(ana, "Sugestão número " + i);
                core.Tick(31f);
            }
            Assert.That(box.All.Count, Is.EqualTo(5));
            Suggest(ana, "Sexta sugestão do dia");
            Assert.That(ana.LastError?.code, Is.EqualTo(ErrorCodes.TooMany));
            Assert.That(ana.LastError.message, Does.Contain("amanhã"));
            Assert.That(box.All.Count, Is.EqualTo(5));

            for (int i = 0; i < 25; i++) core.Tick(3600f); // passou um dia
            ana = new FakeClient(core, "Ana").Hello(ana.Token);
            ana.LastError = null;
            Suggest(ana, "Sugestão do dia seguinte");
            Assert.That(ana.LastError, Is.Null);
            Assert.That(box.All.Count, Is.EqualTo(6));
        }

        [Test]
        public void Sugestao_LimitePorRede_MesmoTrocandoDeConta()
        {
            core = new ServerCore(new ServerOptions { Pacing = PacingSettings.Instant, MaxSuggestionsPerAddressPerDay = 3 },
                                  new SystemRandomSource(32), null, null, box);
            for (int i = 0; i < 3; i++) Suggest(Client("Conta" + i, "200.1.1.1"), "Sugestão da conta " + i);
            var quarta = Client("Conta3", "200.1.1.1");
            Suggest(quarta, "Sugestão da quarta conta");
            Assert.That(quarta.LastError?.code, Is.EqualTo(ErrorCodes.TooMany));
            Suggest(Client("OutraRede", "200.1.1.2"), "Sugestão de outra rede");
            Assert.That(box.All.Count, Is.EqualTo(4));
        }

        [Test]
        public void Sugestao_LimiteDoServidorInteiro()
        {
            core = new ServerCore(new ServerOptions { Pacing = PacingSettings.Instant, MaxSuggestionsPerDay = 2 },
                                  new SystemRandomSource(33), null, null, box);
            Suggest(Client("A"), "Sugestão da conta A");
            Suggest(Client("B"), "Sugestão da conta B");
            var c = Client("C");
            Suggest(c, "Sugestão da conta C");
            Assert.That(c.LastError?.code, Is.EqualTo(ErrorCodes.TooMany));
            Assert.That(box.All.Count, Is.EqualTo(2));
        }

        [Test]
        public void ExcluirConta_ApagaAsSugestoesDela()
        {
            var ana = Client("Ana");
            var bia = Client("Bia");
            Suggest(ana, "Sugestão da Ana");
            Suggest(bia, "Sugestão da Bia");
            string anaId = ana.PlayerId;

            ana.Do(Protocol.ToServer.DeleteAccount);

            Assert.That(box.Forgotten, Is.EqualTo(new[] { anaId }));
            Assert.That(box.All.Select(s => s.Name), Is.EqualTo(new[] { "Bia" }));
        }

        [Test]
        public void ExcluirContaPeloPainel_ApagaAsSugestoesDela()
        {
            var ana = Client("Ana");
            Suggest(ana, "Sugestão da Ana");
            string id = ana.PlayerId;
            Assert.That(core.AdminDeleteAccount(id), Is.True);
            Assert.That(box.All, Is.Empty);

            // Conta de quem já saiu há tempo (ex.: pedido por e-mail de quem desinstalou).
            var bia = Client("Bia");
            Suggest(bia, "Sugestão da Bia");
            core.OnDisconnected(bia);
            for (int i = 0; i < 3; i++) core.Tick(1000f); // o servidor já esqueceu a conexão; a conta continua no banco
            Assert.That(core.Accounts.FindById(bia.PlayerId), Is.Not.Null);
            Assert.That(core.AdminDeleteAccount(bia.PlayerId), Is.True);
            Assert.That(box.All, Is.Empty);
        }

        // ---------------------------------------------------------------- limpeza do texto

        [Test]
        public void Texto_TiraInvisiveisEInversao_MantemAcentosEEmojis()
        {
            string dirty = "Mais​ salas‮ públicas\u0000 \U0001F600\t\tpor favor";
            Assert.That(SuggestionText.Clean(dirty), Is.EqualTo("Mais salas públicas \U0001F600 por favor"));
        }

        [Test]
        public void Texto_NoMaximoUmaLinhaEmBrancoSeguida()
        {
            Assert.That(SuggestionText.Clean("linha 1   \n\n\n\n\nlinha 2\r\rlinha 3\n"), Is.EqualTo("linha 1\n\nlinha 2\n\nlinha 3"));
        }

        [Test]
        public void Texto_CortaEm500_SemQuebrarEmoji()
        {
            string longo = new string('a', 499) + "\U0001F600" + new string('b', 100);
            string clean = SuggestionText.Clean(longo);
            Assert.That(clean.Length, Is.LessThanOrEqualTo(SuggestionMsg.MaxLength));
            Assert.That(clean, Is.EqualTo(new string('a', 499)), "O emoji não cabe inteiro: fica de fora, sem metade.");
            Assert.That(SuggestionText.Clean(new string('x', 100000)).Length, Is.EqualTo(500));
        }

        [Test]
        public void Texto_PedacoDeEmojiQuebradoSome()
        {
            Assert.That(SuggestionText.Clean("ideia \uD83D boa"), Is.EqualTo("ideia boa"));
        }

        [Test]
        public void Texto_SemZalgo()
        {
            string zalgo = "o" + new string('́', 30) + "i tudo bem";
            Assert.That(SuggestionText.Clean(zalgo), Is.EqualTo("ó́i tudo bem"));
        }

        // ---------------------------------------------------------------- planilha

        [Test]
        public void Planilha_AbreNoExcelComAcentos_ENaoExecutaFormula()
        {
            var list = new List<Suggestion>
            {
                new Suggestion { Id = 2, AccountId = "pabc", Name = "Zé", Platform = "android", Text = "=HYPERLINK(\"http://x\";\"clique\")",
                                 CreatedAt = new DateTime(2026, 12, 16, 15, 30, 0, DateTimeKind.Utc) },
                new Suggestion { Id = 1, AccountId = "pdef", Name = "Ana; Bia", Platform = "site-pc", Text = "Duas linhas\ncom \"aspas\"",
                                 CreatedAt = new DateTime(2026, 12, 16, 2, 0, 0, DateTimeKind.Utc) }
            };
            byte[] bytes = SuggestionCsv.Build(list, -3);
            Assert.That(bytes.Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "Com BOM: o Excel lê os acentos certo.");
            string csv = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            var lines = csv.Split("\r\n");
            Assert.That(lines[0], Is.EqualTo("Nº;Data (Brasília);Apelido;Conta;Onde;Sugestão"));
            Assert.That(lines[1], Is.EqualTo("2;16/12/2026 12:30;Zé;pabc;App Android;\"'=HYPERLINK(\"\"http://x\"\";\"\"clique\"\")\""));
            Assert.That(csv, Does.Contain("1;15/12/2026 23:00;\"Ana; Bia\";pdef;Site no computador;\"Duas linhas\ncom \"\"aspas\"\"\""));
        }

        [Test]
        public void Planilha_CelulasPerigosas()
        {
            Assert.That(SuggestionCsv.Cell("+55 11"), Is.EqualTo("'+55 11"));
            Assert.That(SuggestionCsv.Cell("-1"), Is.EqualTo("'-1"));
            Assert.That(SuggestionCsv.Cell("@SUM(A1)"), Is.EqualTo("'@SUM(A1)"));
            Assert.That(SuggestionCsv.Cell("normal"), Is.EqualTo("normal"));
            Assert.That(SuggestionCsv.Cell(null), Is.EqualTo(""));
        }

        [Test]
        public void Guardadas_SomemDepoisDeUmAno()
        {
            var store = new MemorySuggestionStore();
            store.AddAsync(new Suggestion { AccountId = "p1", Text = "velha", CreatedAt = DateTime.UtcNow.AddDays(-SuggestionRules.RetentionDays - 1) }).Wait();
            store.AddAsync(new Suggestion { AccountId = "p2", Text = "nova" }).Wait();
            Assert.That(store.ListAsync(0).Result.Select(s => s.Text), Is.EqualTo(new[] { "nova" }));
        }
    }
}
