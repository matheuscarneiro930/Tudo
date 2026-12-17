namespace Fodinha.Hosting
{
    /// <summary>Tamanho da sugestão (Configurações → Enviar sugestão). Os mesmos números no app e no servidor.</summary>
    public static class SuggestionLimits
    {
        /// <summary>Máximo de caracteres (o servidor corta o que passar).</summary>
        public const int MaxLength = 500;

        /// <summary>Menos que isso não é sugestão ("oi", "a").</summary>
        public const int MinLength = 5;
    }
}
