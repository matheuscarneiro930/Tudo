using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using Fodinha.Hosting;
using Microsoft.AspNetCore.Builder;
using NUnit.Framework;

namespace Fodinha.Server.Tests
{
    /// <summary>Páginas legais: existem, abrem sem senha e dizem o que o Google Play e a lei pedem.</summary>
    public class LegalPagesTests
    {
        private WebApplication app;
        private string baseUrl;
        private HttpClient http;

        [OneTimeSetUp]
        public void StartServer()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            baseUrl = "http://127.0.0.1:" + port;
            app = Program.BuildApp(Array.Empty<string>(), new ServerOptions { Pacing = PacingSettings.Instant }, baseUrl,
                                   new MemoryAccountStore(), null, new MemoryStatsStore(), new MemoryBackupStore(),
                                   new LegalPages.Contact { Email = "contato@exemplo.com", LegalName = "Fulano <Teste>" });
            app.StartAsync().GetAwaiter().GetResult();
            http = new HttpClient();
        }

        [OneTimeTearDown]
        public async Task StopServer()
        {
            http.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }

        private async Task<string> Get(string path)
        {
            var res = await http.GetAsync(baseUrl + path);
            Assert.That(res.StatusCode, Is.EqualTo(HttpStatusCode.OK), path);
            return await res.Content.ReadAsStringAsync();
        }

        [Test]
        public async Task Privacidade_ExplicaDadosAnunciosEDireitos()
        {
            string html = await Get(LegalPages.PrivacyPath);
            Assert.That(html, Does.Contain("Política de Privacidade"));
            Assert.That(html, Does.Contain("não personalizados"));
            Assert.That(html, Does.Contain("Não guardamos o seu IP"));
            Assert.That(html, Does.Contain("Sugestões que você escrever"), "Diz que guarda as sugestões e para quê.");
            Assert.That(html, Does.Contain("apagadas sozinhas depois de 12 meses"));
            Assert.That(html, Does.Contain("ANPD"));
            Assert.That(html, Does.Contain("mailto:contato@exemplo.com"));
            Assert.That(html, Does.Contain("Fulano &lt;Teste&gt;"), "Nome vem do Render e é escapado.");
            Assert.That(html, Does.Not.Contain("Fulano <Teste>"));
        }

        [Test]
        public async Task Termos_DeixamClaroQueMoedaNaoEhDinheiro()
        {
            string html = await Get(LegalPages.TermsPath);
            Assert.That(html, Does.Contain("não têm nenhum valor em dinheiro"));
            Assert.That(html, Does.Contain("nenhum dinheiro de verdade entra ou sai"));
            Assert.That(html, Does.Contain("Código de Defesa do Consumidor"));
        }

        [Test]
        public async Task ExcluirConta_TemPassosEOQueFicaGuardado()
        {
            string html = await Get(LegalPages.DeletePath);
            Assert.That(html, Does.Contain("Fodinha Online"));
            Assert.That(html, Does.Contain("Excluir minha conta"));
            Assert.That(html, Does.Contain("14 dias"));
            Assert.That(html, Does.Contain("as sugestões que você mandou"));
            Assert.That(html, Does.Contain("contato@exemplo.com"));
        }

        [Test]
        public async Task Seguranca_ParaPais()
        {
            string html = await Get(LegalPages.SafetyPath);
            Assert.That(html, Does.Contain("Sem bate-papo livre"));
            Assert.That(html, Does.Contain("nenhum outro jogador vê"));
            Assert.That(html, Does.Contain("Family Link"));
        }

        [Test]
        public async Task AppAdsTxt_ComOEditorDoAdMob()
        {
            string txt = await Get(LegalPages.AppAdsPath);
            Assert.That(txt.Trim(), Is.EqualTo("google.com, pub-8252206953228177, DIRECT, f08c47fec0942fa0"));
        }

        [Test]
        public void SemEmailConfigurado_NaoQuebra()
        {
            var empty = new LegalPages.Contact();
            Assert.That(LegalPages.Privacy(empty), Does.Contain("o desenvolvedor do Fodinha Online"));
            Assert.That(LegalPages.DeleteAccount(empty), Does.Contain("Configurações"));
            Assert.That(LegalPages.Safety(empty), Does.Not.Contain("mailto:"));
        }
    }
}
