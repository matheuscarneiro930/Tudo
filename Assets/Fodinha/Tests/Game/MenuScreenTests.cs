using System.Collections.Generic;
using Fodinha.Core;
using Fodinha.Game.Menu;
using Fodinha.Game.UI;
using Fodinha.Hosting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Fodinha.Game.Tests
{
    public class MenuScreenTests
    {
        private GameObject canvasGo;
        private MenuScreen menu;

        [SetUp]
        public void SetUp()
        {
            canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            menu = UiKit.Rect("Menu", canvasGo.transform).Fill().gameObject.AddComponent<MenuScreen>();
            menu.ShowPage(MenuScreen.Page.Home);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(canvasGo);
        }

        private Button FooterOf(MenuScreen.Page page)
        {
            var pageGo = menu.transform.Find("AreaSegura/Pagina_" + page);
            Assert.That(pageGo, Is.Not.Null, "Página " + page);
            return pageGo.Find("Acao").GetComponent<Button>();
        }

        [Test]
        public void Navegacao_MostraSoAPaginaAtual()
        {
            foreach (MenuScreen.Page page in System.Enum.GetValues(typeof(MenuScreen.Page)))
            {
                menu.ShowPage(page);
                Assert.That(menu.CurrentPage, Is.EqualTo(page));
                var safe = menu.transform.Find("AreaSegura");
                foreach (MenuScreen.Page other in System.Enum.GetValues(typeof(MenuScreen.Page)))
                    Assert.That(safe.Find("Pagina_" + other).gameObject.activeSelf, Is.EqualTo(other == page), other.ToString());
            }
        }

        [Test]
        public void Offline_Comecar_EnviaConfiguracaoComBotsERegras()
        {
            menu.ShowPage(MenuScreen.Page.Offline);
            menu.OfflineRules.PlayersStepper.SetIndex(0);
            menu.OfflineRules.PlayersStepper.Step(+5); // 6 bots

            OfflineMatchConfig received = null;
            menu.OfflineRequested += c => received = c;
            FooterOf(MenuScreen.Page.Offline).onClick.Invoke();

            Assert.That(received, Is.Not.Null);
            Assert.That(received.BotCount, Is.EqualTo(6));
            Assert.That(received.PlayerCount, Is.EqualTo(7));
            Assert.That(received.Rules.IsValid, Is.True);
        }

        [Test]
        public void EditorDeRegras_CarregaEDevolveAsMesmasRegras()
        {
            menu.ShowPage(MenuScreen.Page.Offline);
            var rules = new RuleSet
            {
                StartingLives = 5,
                TurnTimeSeconds = 45,
                ManilhaMode = ManilhaMode.Fixed,
                TieRule = TieRule.SuitBreaksTie,
                LastBidderRestriction = false,
                LifeLossMode = LifeLossMode.Difference,
                Progression = CardProgression.UpAndDown,
                MaxCardsPerPlayer = 7,
                BlindOneCardRounds = false,
                TimeoutsBeforeAutoPlay = 4
            };
            menu.OfflineRules.Load(rules, 9);
            var back = menu.OfflineRules.BuildRules();

            // O editor só muda o que é configurável; as regras fixas voltam sempre como as oficiais.
            Assert.That(JsonUtility.ToJson(back), Is.EqualTo(JsonUtility.ToJson(rules.WithOfficialRules())));
            Assert.That(back.FollowsOfficialRules, Is.True);
            Assert.That(menu.OfflineRules.PlayerOrBotCount, Is.EqualTo(9));
        }

        [Test]
        public void CriarSala_EnviaOpcoes()
        {
            menu.ShowPage(MenuScreen.Page.CreateRoom);
            menu.RoomRules.Load(RuleSet.CreateDefault(), 12, isPublic: false);

            RoomOptions received = null;
            menu.CreateRoomRequested += o => received = o;
            FooterOf(MenuScreen.Page.CreateRoom).onClick.Invoke();

            Assert.That(received, Is.Not.Null);
            Assert.That(received.IsPublic, Is.False);
            Assert.That(received.MaxPlayers, Is.EqualTo(12));
            Assert.That(received.GetValidationErrors(), Is.Empty);
        }

        [TestCase("ab c23-4", "ABC234", true)]
        [TestCase("abc", "ABC", false)]
        [TestCase("ABCDE0", "ABCDE0", false)]
        [TestCase("k7m2qxzz", "K7M2QX", true)]
        public void EntrarComCodigo_NormalizaEValida(string typed, string shown, bool canJoin)
        {
            menu.ShowPage(MenuScreen.Page.JoinRoom);
            menu.CodeField.text = typed;
            Assert.That(menu.CodeField.text, Is.EqualTo(shown));
            Assert.That(menu.JoinButton.interactable, Is.EqualTo(canJoin));

            string requested = null;
            menu.JoinRoomRequested += c => requested = c;
            if (canJoin)
            {
                menu.JoinButton.onClick.Invoke();
                Assert.That(requested, Is.EqualTo(shown));
            }
        }

        [Test]
        public void SalasPublicas_ListaEBotaoEntrar()
        {
            menu.ShowPage(MenuScreen.Page.PublicRooms);
            var rooms = new List<RoomListing>
            {
                new RoomListing { Code = "ABC234", HostName = "Bia", Players = 3, MaxPlayers = 8 },
                new RoomListing { Code = "XYZ789", HostName = "Zé", Players = 8, MaxPlayers = 8 },
                new RoomListing { Code = "QWE456", HostName = "Tião", Players = 4, MaxPlayers = 6, InProgress = true },
            };
            menu.SetPublicRooms(rooms);
            Assert.That(menu.ListedRooms, Is.EqualTo(3));

            var list = menu.transform.Find("AreaSegura/Pagina_PublicRooms/Lista/Conteudo");
            Assert.That(list.childCount, Is.EqualTo(3));
            Assert.That(list.GetChild(0).Find("Entrar").GetComponent<Button>().interactable, Is.True);
            Assert.That(list.GetChild(1).Find("Entrar").GetComponent<Button>().interactable, Is.False, "Sala cheia");
            Assert.That(list.GetChild(2).Find("Entrar").GetComponent<Button>().interactable, Is.False, "Em jogo");

            menu.SetPublicRooms(new List<RoomListing>());
            Assert.That(list.childCount, Is.EqualTo(0));
        }

        [Test]
        public void Moedas_SaldoEBotaoDeGanhar()
        {
            menu.SetCoins(null, false);
            Assert.That(menu.ShownCoins, Is.Null);
            Assert.That(menu.ClaimVisible, Is.False);

            bool claimed = false;
            menu.ClaimRewardRequested += () => claimed = true;
            var claim = menu.transform.Find("AreaSegura/Pagina_Home/Ganhar").GetComponent<Button>();
            Assert.That(UiKit.ButtonLabel(claim).text, Is.EqualTo("+100 moedas"));

            menu.SetCoins(1500, false);
            Assert.That(menu.ShownCoins, Is.EqualTo(1500));
            Assert.That(menu.ClaimVisible, Is.True, "O botão fica sempre à vista na tela inicial.");
            Assert.That(menu.ClaimAvailable, Is.False, "Com 500 ou mais ele fica apagado.");
            claim.onClick.Invoke();
            Assert.That(claimed, Is.False);
            Assert.That(menu.LastToast, Does.Contain("menos de 500"));

            menu.SetCoins(200, true);
            Assert.That(menu.ClaimAvailable, Is.True);
            claim.onClick.Invoke();
            Assert.That(claimed, Is.True);
            Assert.That(MenuScreen.FormatCoins(12345), Is.EqualTo("12.345"));
        }

        [Test]
        public void Ranking_PedeAoAbrir_EMostraLinhas()
        {
            bool asked = false;
            menu.RankingRequested += () => asked = true;
            menu.ShowPage(MenuScreen.Page.Ranking);
            Assert.That(asked, Is.True);

            menu.ShowRanking(new List<MenuScreen.RankingRow>
            {
                new MenuScreen.RankingRow { Position = 1, Name = "Bia", Coins = 900, Wins = 4 },
                new MenuScreen.RankingRow { Position = 2, Name = "Zé", Coins = 600, Wins = 1 }
            }, 2, 600);
            Assert.That(menu.ListedRanking, Is.EqualTo(2));
            var mine = menu.transform.Find("AreaSegura/Pagina_Ranking/Minha").GetComponent<Text>();
            Assert.That(mine.text, Does.Contain("2º").And.Contain("600"));
        }

        [Test]
        public void CriarSala_ComValorDaPartida()
        {
            menu.ShowPage(MenuScreen.Page.CreateRoom);
            menu.RoomRules.Load(RuleSet.CreateDefault(), 4, true, 200);
            RoomOptions received = null;
            menu.CreateRoomRequested += o => received = o;
            FooterOf(MenuScreen.Page.CreateRoom).onClick.Invoke();
            Assert.That(received.Stake, Is.EqualTo(200));

            menu.RoomRules.StakeStepper.SetIndex(0);
            FooterOf(MenuScreen.Page.CreateRoom).onClick.Invoke();
            Assert.That(received.Stake, Is.EqualTo(0), "Grátis.");
        }

        [Test]
        public void CriarSala_ValorSoAparece_EmSalaPublica()
        {
            menu.ShowPage(MenuScreen.Page.CreateRoom);
            var rules = menu.RoomRules;
            rules.Load(RuleSet.CreateDefault(), 4, true, 0);
            Assert.That(rules.StakeStepper.gameObject.activeSelf, Is.True, "Pública: mostra o valor da partida.");
            Assert.That(rules.StakeHintLabel.gameObject.activeSelf, Is.False, "Grátis: sem aviso.");

            rules.StakeStepper.Step(2); // 100
            Assert.That(rules.Stake, Is.EqualTo(100));
            Assert.That(rules.StakeHintLabel.gameObject.activeSelf, Is.True, "Avisa que só vale contra gente.");

            rules.VisibilityStepper.Step(-1); // privada
            Assert.That(rules.IsPublic, Is.False);
            Assert.That(rules.StakeStepper.gameObject.activeSelf, Is.False, "Privada: o valor some.");
            Assert.That(rules.StakeHintLabel.gameObject.activeSelf, Is.False);
            Assert.That(rules.Stake, Is.EqualTo(0), "Sala privada é sempre grátis.");

            rules.VisibilityStepper.Step(1); // pública de novo
            Assert.That(rules.StakeStepper.gameObject.activeSelf, Is.True);
            Assert.That(rules.Stake, Is.EqualTo(0), "Volta grátis; o dono escolhe de novo.");

            // Escolha antiga salva no celular (privada valendo moedas) volta para grátis.
            rules.Load(RuleSet.CreateDefault(), 4, false, 1000);
            Assert.That(rules.Stake, Is.EqualTo(0));
            RoomOptions received = null;
            menu.CreateRoomRequested += o => received = o;
            FooterOf(MenuScreen.Page.CreateRoom).onClick.Invoke();
            Assert.That(received.IsPublic, Is.False);
            Assert.That(received.Stake, Is.EqualTo(0));
        }

        [Test]
        public void ConvidarAmigosIos_PedeConvite_ComLinkDoSite()
        {
            bool asked = false;
            menu.InviteIosRequested += () => asked = true;
            var button = menu.transform.Find("AreaSegura/Pagina_Home/Botao_Convidar amigos iOS").GetComponent<Button>();
            Assert.That(UiKit.ButtonLabel(button).text, Is.EqualTo("Convidar amigos iOS"));
            button.onClick.Invoke();
            Assert.That(asked, Is.True);

            // A mensagem leva para o site, não para uma sala.
            Assert.That(GamePrefs.IosInviteMessage, Does.Contain(GamePrefs.SiteUrl));
            Assert.That(GamePrefs.IosInviteMessage, Does.Not.Contain("sala="));
            Assert.That(ShareService.Share(GamePrefs.IosInviteMessage), Is.EqualTo(ShareService.Result.Copied), "No Editor, copia.");
            Assert.That(ShareService.LastShared, Is.EqualTo(GamePrefs.IosInviteMessage));
        }

        [Test]
        public void NomeDoJogador_EhLimpo()
        {
            Assert.That(GamePrefs.SanitizeName("  <b>Zé</b>  "), Is.EqualTo("bZé/b"));
            Assert.That(GamePrefs.SanitizeName("NomeMuitoGrandeDemais"), Has.Length.EqualTo(GamePrefs.MaxNameLength));
            Assert.That(GamePrefs.SanitizeName("   "), Is.EqualTo(""));
        }

        private Button FindButton(string name)
        {
            foreach (var b in menu.GetComponentsInChildren<Button>(true))
                if (b.name == name) return b;
            Assert.Fail("Botão " + name + " não encontrado.");
            return null;
        }

        [Test]
        public void Configuracoes_ExcluirConta_SoDepoisDeConfirmar()
        {
            menu.ShowPage(MenuScreen.Page.Settings);
            int asked = 0;
            menu.DeleteAccountRequested += () => asked++;

            FindButton("ExcluirConta").onClick.Invoke();
            Assert.That(asked, Is.EqualTo(0), "Primeiro pergunta.");
            var dialog = menu.transform.Find("AreaSegura/Dialogo");
            Assert.That(dialog, Is.Not.Null);
            Assert.That(dialog.GetComponentInChildren<Text>(true).text + dialog.Find("Caixa/Mensagem").GetComponent<Text>().text, Does.Contain("para sempre"));
            dialog.Find("Caixa/Confirmar").GetComponent<Button>().onClick.Invoke();
            Assert.That(asked, Is.EqualTo(1));
        }

        [Test]
        public void Configuracoes_EnviarSugestao_EscreveEEnvia_EAgradece()
        {
            menu.ShowPage(MenuScreen.Page.Settings);
            var sent = new List<string>();
            menu.SuggestionRequested += sent.Add;

            FindButton("Sugestao").onClick.Invoke();
            var dialog = menu.transform.Find("AreaSegura/DialogoSugestao");
            Assert.That(dialog, Is.Not.Null, "Abre a janela de escrever.");
            Assert.That(dialog.Find("Caixa/Ajuda").GetComponent<Text>().text, Does.Contain("dados pessoais"));
            Assert.That(menu.SuggestionField.characterLimit, Is.EqualTo(SuggestionLimits.MaxLength));
            Assert.That(menu.SuggestionField.lineType, Is.EqualTo(InputField.LineType.MultiLineNewline));

            menu.SuggestionField.text = "  Coloquem torneio no sábado!  ";
            Assert.That(menu.SuggestionCounter.text, Is.EqualTo("31/500"));
            dialog.Find("Caixa/Enviar").GetComponent<Button>().onClick.Invoke();

            Assert.That(sent, Is.EqualTo(new[] { "Coloquem torneio no sábado!" }));
            Assert.That(menu.transform.Find("AreaSegura/DialogoSugestao"), Is.Null, "A janela fecha.");
            Assert.That(menu.SuggestionPending, Is.True);
            Assert.That(menu.SuggestionDraft, Is.EqualTo("  Coloquem torneio no sábado!  "), "Só apaga quando o servidor confirmar.");

            menu.SuggestionSent();
            Assert.That(menu.SuggestionPending, Is.False);
            Assert.That(menu.SuggestionDraft, Is.Empty);
            Assert.That(menu.LastToast, Is.EqualTo(MenuScreen.SuggestionThanks));
        }

        [Test]
        public void Sugestao_Curta_NaoEnvia_EAvisa()
        {
            menu.ShowPage(MenuScreen.Page.Settings);
            int sent = 0;
            menu.SuggestionRequested += _ => sent++;
            menu.ShowSuggestionDialog();
            menu.SuggestionField.text = " oi ";
            menu.SubmitSuggestion();
            Assert.That(sent, Is.EqualTo(0));
            Assert.That(menu.LastToast, Is.EqualTo(MenuScreen.SuggestionTooShort));
            Assert.That(menu.SuggestionDialog, Is.Not.Null, "Continua aberta para escrever mais.");
        }

        [Test]
        public void Sugestao_FecharOuFalhar_NaoPerdeOTexto()
        {
            menu.ShowPage(MenuScreen.Page.Settings);
            menu.ShowSuggestionDialog();
            menu.SuggestionField.text = "Rascunho de uma ideia";
            menu.SuggestionDialog.transform.Find("Caixa/Cancelar").GetComponent<Button>().onClick.Invoke();
            Assert.That(menu.SuggestionDialog, Is.Null);

            menu.ShowSuggestionDialog();
            Assert.That(menu.SuggestionField.text, Is.EqualTo("Rascunho de uma ideia"), "Reabriu com o que tinha escrito.");
            menu.SubmitSuggestion();
            menu.SuggestionFailed("Sem internet.");
            Assert.That(menu.SuggestionPending, Is.False);
            Assert.That(menu.LastToast, Is.EqualTo("Sem internet."));

            menu.ShowSuggestionDialog();
            Assert.That(menu.SuggestionField.text, Is.EqualTo("Rascunho de uma ideia"), "Falhou: o texto continua lá.");
        }

        [Test]
        public void Configuracoes_TemTermosEPrivacidade()
        {
            menu.ShowPage(MenuScreen.Page.Settings);
            int terms = 0, privacy = 0;
            menu.TermsRequested += () => terms++;
            menu.PrivacyRequested += () => privacy++;
            FindButton("Termos").onClick.Invoke();
            FindButton("Privacidade").onClick.Invoke();
            Assert.That(terms, Is.EqualTo(1));
            Assert.That(privacy, Is.EqualTo(1));
        }

        [Test]
        public void AvisoDeTermos_LerOsTermos_AbreEVolta_AceitarFecha()
        {
            int accepted = 0, opened = 0;
            menu.TermsRequested += () => opened++;
            menu.ShowTermsNotice(() => accepted++);
            var dialog = menu.transform.Find("AreaSegura/Dialogo");
            Assert.That(dialog.Find("Caixa/Mensagem").GetComponent<Text>().text, Does.Contain("não valem dinheiro"));

            dialog.Find("Caixa/Cancelar").GetComponent<Button>().onClick.Invoke(); // "Ler os termos"
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(accepted, Is.EqualTo(0), "Ler não é aceitar: o aviso volta.");

            Transform again = null;
            foreach (Transform child in menu.transform.Find("AreaSegura"))
                if (child.name == "Dialogo" && child.gameObject.activeSelf && child != dialog) again = child;
            Assert.That(again, Is.Not.Null, "O aviso aparece de novo.");
            again.Find("Caixa/Confirmar").GetComponent<Button>().onClick.Invoke();
            Assert.That(accepted, Is.EqualTo(1));
        }

        [Test]
        public void Loja_AvisaQueMoedaNaoEhDinheiro()
        {
            menu.ShowPage(MenuScreen.Page.Shop);
            var notice = menu.transform.Find("AreaSegura/Pagina_Shop/AvisoMoedas");
            Assert.That(notice, Is.Not.Null);
            Assert.That(notice.GetComponent<Text>().text, Does.Contain("não valem dinheiro"));
        }
    }
}
