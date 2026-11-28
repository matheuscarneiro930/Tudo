using System;
using Fodinha.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Fodinha.Game.UI
{
    /// <summary>
    /// Formulário das regras configuráveis (<see cref="RuleSet"/>), para a partida offline ou para criar uma sala.
    /// Só monta o objeto de regras; quem valida é o <see cref="RuleSet"/>/<see cref="MatchEngine"/>.
    /// </summary>
    public sealed class RulesEditor : MonoBehaviour
    {
        public enum Mode { Offline, Room }

        private static readonly int[] TurnTimes = { 20, 25, 30, 35, 40, 45, 50, 55, 60 };

        private Mode mode;
        private OptionStepper players;
        private OptionStepper visibility;
        private OptionStepper turnTime;
        private OptionStepper timeouts;
        private OptionStepper stake;
        private Text stakeHint;

        public Mode EditorMode => mode;

        public static RulesEditor Create(Transform parent, Mode mode)
        {
            var content = UiControls.ScrollArea("Regras", parent, 14f);
            var editor = content.parent.gameObject.AddComponent<RulesEditor>();
            editor.Build(content, mode);
            return editor;
        }

        private void Build(RectTransform content, Mode editorMode)
        {
            mode = editorMode;
            if (mode == Mode.Offline)
            {
                players = OptionStepper.Create(content, "Bots na mesa", Range(OfflineMatchConfig.MinBots, OfflineMatchConfig.MaxBots, ""), 2);
            }
            else
            {
                visibility = OptionStepper.Create(content, "Sala", new[] { "Privada", "Pública" }, 1);
                // Valor da partida só aparece em sala pública (sala privada é sempre grátis).
                stake = OptionStepper.Create(content, "Valor da partida",
                                             Map(Hosting.RoomOptions.AllowedStakes, v => v == 0 ? "Grátis" : v + " moedas"), 0);
                stakeHint = UiKit.Label("AvisoValor", content, StakeHint, 30, Palette.Accent, TextAnchor.MiddleLeft, FontStyle.Normal, true);
                UiControls.SetHeight(stakeHint, 100f);
                players = OptionStepper.Create(content, "Máx. jogadores", Range(RuleSet.MinPlayers, RuleSet.MaxPlayers, ""), 6);

                visibility.Changed += _ => RefreshStake();
                stake.Changed += _ => RefreshStake();
                RefreshStake();
            }

            turnTime = OptionStepper.Create(content, "Tempo para jogar a carta", Map(TurnTimes, v => v + " s"), 2);
            timeouts = OptionStepper.Create(content, "Tempo esgotado: bot assume após",
                                            new[] { "1 vez", "2 vezes", "3 vezes", "4 vezes", "5 vezes" }, 1);

            // As demais regras são fixas (regras oficiais): só informa.
            var info = UiKit.Label("RegrasOficiais", content, OfficialRulesText, 30, Palette.TextMuted, TextAnchor.UpperLeft);
            UiControls.SetHeight(info, 420f);
        }

        /// <summary>Texto com as regras fixas do jogo.</summary>
        public const string OfficialRulesText =
            "<b>Regras oficiais (sempre valem):</b>\n" +
            "• 3 vidas para cada jogador\n" +
            "• 30 segundos para apostar\n" +
            "• Manilha pela vira (o valor seguinte à carta virada)\n" +
            "• Empate: o naipe desempata (Paus > Copas > Espadas > Ouros)\n" +
            "• O pé não pode apostar o número que fecha a soma\n" +
            "• Errou a aposta: perde 1 vida\n" +
            "• A cada mão, 1 carta a mais, até o baralho permitir\n" +
            "• A 1ª mão (1 carta) é cega";

        // ------------------------------------------------------------------ leitura/escrita

        public void Load(RuleSet rules, int playerOrBotCount, bool isPublic = true, int stakeValue = 0)
        {
            rules = rules ?? RuleSet.CreateDefault();
            if (mode == Mode.Offline) players.SetIndex(playerOrBotCount - OfflineMatchConfig.MinBots);
            else
            {
                players.SetIndex(playerOrBotCount - RuleSet.MinPlayers);
                visibility.SetIndex(isPublic ? 1 : 0);
                stake.SetIndex(IndexOf(Hosting.RoomOptions.AllowedStakes, stakeValue, 0));
                RefreshStake(); // escolha antiga (privada valendo moedas) volta para grátis
            }

            turnTime.SetIndex(IndexOf(TurnTimes, rules.TurnTimeSeconds, 2));
            timeouts.SetIndex(rules.TimeoutsBeforeAutoPlay - 1);
        }

        /// <summary>Regras escolhidas + regras oficiais fixas.</summary>
        public RuleSet BuildRules()
        {
            return new RuleSet
            {
                TurnTimeSeconds = TurnTimes[turnTime.Index],
                TimeoutsBeforeAutoPlay = 1 + timeouts.Index
            }.WithOfficialRules();
        }

        /// <summary>Offline: número de bots. Sala: máximo de jogadores.</summary>
        public int PlayerOrBotCount => mode == Mode.Offline
            ? OfflineMatchConfig.MinBots + players.Index
            : RuleSet.MinPlayers + players.Index;

        public bool IsPublic => mode == Mode.Room && visibility.Index == 1;

        /// <summary>Sala: valor da partida em moedas (0 = grátis).</summary>
        public int Stake => mode == Mode.Room ? Hosting.RoomOptions.AllowedStakes[stake.Index] : 0;

        public OptionStepper StakeStepper => stake;

        public OptionStepper VisibilityStepper => visibility;

        /// <summary>Aviso de que o valor só vale contra gente (aparece em sala pública valendo moedas).</summary>
        public Text StakeHintLabel => stakeHint;

        public const string StakeHint =
            "Só vale moedas com mais um jogador de verdade na sala. Só com bots, a partida é grátis.";

        /// <summary>Sala privada: sem valor (grátis) e sem a opção na tela. Pública: mostra o valor e o aviso.</summary>
        private void RefreshStake()
        {
            if (stake == null) return;
            bool isPublic = IsPublic;
            if (!isPublic) stake.SetIndex(0);
            stake.gameObject.SetActive(isPublic);
            stakeHint.gameObject.SetActive(isPublic && Stake > 0);
        }

        public OptionStepper PlayersStepper => players;

        // ------------------------------------------------------------------ utilitários

        private static string[] Range(int min, int max, string suffix)
        {
            var result = new string[max - min + 1];
            for (int i = 0; i < result.Length; i++) result[i] = (min + i) + suffix;
            return result;
        }

        private static string[] Map(int[] values, Func<int, string> f)
        {
            var result = new string[values.Length];
            for (int i = 0; i < values.Length; i++) result[i] = f(values[i]);
            return result;
        }

        private static int IndexOf(int[] values, int value, int fallback)
        {
            int i = Array.IndexOf(values, value);
            return i >= 0 ? i : fallback;
        }
    }
}
