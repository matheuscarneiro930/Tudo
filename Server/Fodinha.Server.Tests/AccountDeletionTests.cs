using System.Linq;
using Fodinha.Core;
using Fodinha.Hosting;
using Fodinha.Net;
using NUnit.Framework;

namespace Fodinha.Server.Tests
{
    /// <summary>Exclusão de conta pelo próprio jogador (exigência do Google Play e direito do titular na LGPD).</summary>
    public class AccountDeletionTests
    {
        private MemoryAccountStore store;
        private ServerCore core;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryAccountStore();
            var book = new AccountBook { Persist = a => (a.Deleted ? store.DeleteAsync(a.Id) : store.SaveAsync(a)).Wait() };
            core = new ServerCore(new ServerOptions { Pacing = PacingSettings.Instant, AbandonedMatchSeconds = 30f, MatchReconnectSeconds = 300f },
                                  new SystemRandomSource(21), book);
        }

        private FakeClient Client(string name) => new FakeClient(core, name).Hello();

        [Test]
        public void ExcluirConta_SomeDoBanco_EOTokenAntigoNaoVale()
        {
            var ana = Client("Ana");
            var conta = core.Accounts.FindByToken(ana.Token);
            core.Accounts.AddCoins(conta, 400);
            string tokenAntigo = ana.Token, idAntigo = ana.PlayerId;
            Assert.That(store.LoadAllAsync().Result.Any(a => a.Id == idAntigo), Is.True);

            ana.Do(Protocol.ToServer.DeleteAccount);

            Assert.That(ana.AccountDeleted, Is.True, "O app fica sabendo e esquece o token.");
            Assert.That(ana.Closed, Is.True, "A conexão é encerrada.");
            Assert.That(store.LoadAllAsync().Result.Any(a => a.Id == idAntigo), Is.False, "Apagada do banco.");
            Assert.That(core.Accounts.FindByToken(tokenAntigo), Is.Null);

            // Voltou com o token antigo: conta nova, do zero.
            var volta = new FakeClient(core, "Ana").Hello(tokenAntigo);
            Assert.That(volta.PlayerId, Is.Not.EqualTo(idAntigo));
            Assert.That(volta.Token, Is.Not.EqualTo(tokenAntigo));
            Assert.That(volta.Profile.coins, Is.EqualTo(500));
            Assert.That(volta.Profile.wins, Is.EqualTo(0));
        }

        [Test]
        public void ExcluirConta_SomeDoRanking()
        {
            var ana = Client("Ana");
            var bia = Client("Bia");
            bia.Do(Protocol.ToServer.DeleteAccount);
            ana.Do(Protocol.ToServer.GetRanking);
            Assert.That(ana.LastRanking.top.Select(e => e.name), Is.EqualTo(new[] { "Ana" }));
        }

        [Test]
        public void ExcluirConta_NaSala_SaiDaSala()
        {
            var ana = Client("Ana");
            ana.Create(new RoomOptions());
            var bia = Client("Bia");
            bia.Join(ana.Room.code);
            Assert.That(ana.Room.members.Count, Is.EqualTo(2));

            bia.Do(Protocol.ToServer.DeleteAccount);
            Assert.That(ana.Room.members.Select(m => m.name), Is.EqualTo(new[] { "Ana" }));
        }

        [Test]
        public void ExcluirConta_NoMeioDaPartidaValendo_NaoVoltaParaOBanco()
        {
            var ana = Client("Ana");
            ana.Create(new RoomOptions { Stake = 100, IsPublic = true });
            var bia = Client("Bia");
            bia.Join(ana.Room.code);
            ana.Do(Protocol.ToServer.StartMatch);
            string idBia = bia.PlayerId;

            bia.Do(Protocol.ToServer.DeleteAccount);
            Assert.That(store.LoadAllAsync().Result.Any(a => a.Id == idBia), Is.False);

            // Quem excluiu abandonou a partida. Ao fim (pote ou reembolso), a conta excluída não pode "ressuscitar".
            core.OnDisconnected(ana);
            for (int i = 0; i < 40; i++) core.Tick(1f);
            Assert.That(core.RoomCount, Is.EqualTo(0));
            Assert.That(store.LoadAllAsync().Result.Any(a => a.Id == idBia), Is.False, "Reembolso não regrava conta excluída.");
            Assert.That(core.Accounts.FindByToken(ana.Token).Coins, Is.AnyOf(500, 600), "Quem ficou não perde: leva o pote ou recebe a entrada.");
        }

        [Test]
        public void ExcluirConta_DuasVezes_NaoQuebra()
        {
            var ana = Client("Ana");
            var conta = core.Accounts.FindByToken(ana.Token);
            Assert.That(core.Accounts.Delete(conta), Is.True);
            Assert.That(core.Accounts.Delete(conta), Is.False);
        }
    }
}
