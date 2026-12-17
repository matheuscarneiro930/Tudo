using System;
using Fodinha.Game.UI;
using Fodinha.Hosting;
using UnityEngine;
using UnityEngine.UI;

namespace Fodinha.Game.Menu
{
    /// <summary>Menu: "Enviar sugestão" (Configurações). O texto vai só para o dono do jogo, que lê no painel.</summary>
    public sealed partial class MenuScreen
    {
        /// <summary>O jogador escreveu e tocou em "Enviar" (texto já sem espaços nas pontas).</summary>
        public event Action<string> SuggestionRequested;

        public const string SuggestionHelp =
            "O que você mudaria ou colocaria no jogo? Só o desenvolvedor lê. " +
            "Não escreva telefone, endereço nem outros dados pessoais.";

        public const string SuggestionTooShort = "Escreva um pouco mais para a gente entender a sua ideia.";
        public const string SuggestionThanks = "Obrigado! Sua sugestão chegou. A gente lê todas.";

        private string suggestionDraft = "";
        private GameObject suggestionDialog;
        private InputField suggestionField;
        private Text suggestionCounter;

        /// <summary>Enviada, esperando o "chegou" do servidor.</summary>
        public bool SuggestionPending { get; private set; }

        /// <summary>Texto guardado (se fechar a janela ou o envio falhar, nada se perde).</summary>
        public string SuggestionDraft => suggestionDraft;

        public GameObject SuggestionDialog => suggestionDialog;
        public InputField SuggestionField => suggestionField;
        public Text SuggestionCounter => suggestionCounter;

        /// <summary>Abre a janela de escrever (com o rascunho, se houver).</summary>
        public void ShowSuggestionDialog()
        {
            EnsureBuilt();
            if (suggestionDialog != null) return;

            var overlay = UiKit.Image("DialogoSugestao", safeRoot, new Color(0f, 0f, 0f, 0.75f));
            overlay.rectTransform.Fill();
            suggestionDialog = overlay.gameObject;
            var box = UiKit.Image("Caixa", overlay.transform, Palette.PanelStrong, SpriteFactory.RoundedRect, 0.8f);
            box.rectTransform.Anchor(0.05f, 0.24f, 0.95f, 0.86f);
            var border = UiKit.Image("Borda", box.transform, Palette.Accent, SpriteFactory.RoundedOutline, 0.8f);
            border.rectTransform.Fill();
            border.raycastTarget = false;

            var title = UiKit.Label("Titulo", box.transform, "Enviar sugestão", 52, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            title.rectTransform.Anchor(0.05f, 0.88f, 0.95f, 0.97f);
            var help = UiKit.Label("Ajuda", box.transform, SuggestionHelp, 34, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            help.rectTransform.Anchor(0.06f, 0.72f, 0.94f, 0.88f);

            suggestionField = UiControls.TextField("Texto", box.transform, "Ex.: queria um torneio no sábado à noite", 38, SuggestionLimits.MaxLength);
            suggestionField.GetComponent<RectTransform>().Anchor(0.06f, 0.25f, 0.94f, 0.71f);
            suggestionField.lineType = InputField.LineType.MultiLineNewline;
            foreach (var t in new[] { suggestionField.textComponent, (Text)suggestionField.placeholder })
            {
                t.alignment = TextAnchor.UpperLeft;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.rectTransform.offsetMin = new Vector2(24f, 18f);
                t.rectTransform.offsetMax = new Vector2(-24f, -18f);
            }
            suggestionField.text = suggestionDraft;

            suggestionCounter = UiKit.Label("Contador", box.transform, "", 30, Palette.TextMuted, TextAnchor.MiddleRight, FontStyle.Normal);
            suggestionCounter.rectTransform.Anchor(0.06f, 0.18f, 0.94f, 0.245f);
            UpdateSuggestionCounter(suggestionDraft);
            suggestionField.onValueChanged.AddListener(UpdateSuggestionCounter);

            var cancel = UiKit.Button("Cancelar", box.transform, "Cancelar", CloseSuggestionDialog, Palette.ButtonSecondary, Palette.Text, 40);
            cancel.GetComponent<RectTransform>().Anchor(0.05f, 0.04f, 0.48f, 0.16f);
            var send = UiKit.Button("Enviar", box.transform, "Enviar", SubmitSuggestion, Palette.Button, Palette.ButtonText, 40);
            send.GetComponent<RectTransform>().Anchor(0.52f, 0.04f, 0.95f, 0.16f);
        }

        /// <summary>Fecha sem enviar (o texto fica guardado para depois).</summary>
        public void CloseSuggestionDialog()
        {
            if (suggestionField != null) suggestionDraft = suggestionField.text;
            if (suggestionDialog != null) UiKit.SafeDestroy(suggestionDialog);
            suggestionDialog = null;
            suggestionField = null;
            suggestionCounter = null;
        }

        /// <summary>"Enviar": confere o tamanho, fecha a janela e pede o envio. O rascunho só some quando o servidor confirmar.</summary>
        public void SubmitSuggestion()
        {
            if (suggestionField == null) return;
            string text = (suggestionField.text ?? "").Trim();
            if (text.Length < SuggestionLimits.MinLength)
            {
                ShowToast(SuggestionTooShort, 3f);
                return;
            }
            CloseSuggestionDialog();
            SuggestionPending = true;
            ShowToast("Enviando sua sugestão…", 6f);
            SuggestionRequested?.Invoke(text);
        }

        /// <summary>O servidor confirmou: agradece e apaga o rascunho.</summary>
        public void SuggestionSent()
        {
            SuggestionPending = false;
            suggestionDraft = "";
            ShowToast(SuggestionThanks, 3.5f);
        }

        /// <summary>Não foi: avisa o motivo; o rascunho continua guardado para tentar de novo.</summary>
        public void SuggestionFailed(string message)
        {
            SuggestionPending = false;
            ShowToast(message, 4f);
        }

        private void UpdateSuggestionCounter(string text)
        {
            if (suggestionCounter != null) suggestionCounter.text = (text ?? "").Length + "/" + SuggestionLimits.MaxLength;
        }
    }
}
