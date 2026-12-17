using System;

using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Fodinha.Server
{
    /// <summary>
    /// Páginas legais do site (exigidas pelo Google Play, pela LGPD e pelo ECA Digital): política de privacidade,
    /// termos de uso, exclusão de conta, segurança para pais e o app-ads.txt do AdMob.
    /// O e-mail de contato e o nome do responsável vêm de variáveis do Render (CONTACT_EMAIL e LEGAL_NAME),
    /// nunca do código.
    /// </summary>
    public static class LegalPages
    {
        public const string PrivacyPath = "/privacidade";
        public const string TermsPath = "/termos";
        public const string DeletePath = "/excluir-conta";
        public const string SafetyPath = "/seguranca";
        public const string AppAdsPath = "/app-ads.txt";

        /// <summary>Data da versão atual dos textos (mudou o texto, muda a data).</summary>
        public const string Version = "16/12/2026";

        /// <summary>Conta de editor do AdMob (não é segredo: está no próprio app).</summary>
        public const string AdMobPublisherId = "pub-8252206953228177";

        public static string AppAdsTxt => "google.com, " + AdMobPublisherId + ", DIRECT, f08c47fec0942fa0\n";

        public sealed class Contact
        {
            public string Email;
            public string LegalName;

            public static Contact FromEnvironment() => new Contact
            {
                Email = Clean(Environment.GetEnvironmentVariable("CONTACT_EMAIL")),
                LegalName = Clean(Environment.GetEnvironmentVariable("LEGAL_NAME"))
            };

            private static string Clean(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }

        public static void Map(WebApplication app, Contact contact)
        {
            contact ??= new Contact();
            app.MapGet(PrivacyPath, () => Html(Privacy(contact)));
            app.MapGet(TermsPath, () => Html(Terms(contact)));
            app.MapGet(DeletePath, () => Html(DeleteAccount(contact)));
            app.MapGet(SafetyPath, () => Html(Safety(contact)));
            app.MapGet(AppAdsPath, () => Results.Text(AppAdsTxt, "text/plain; charset=utf-8"));
        }

        private static IResult Html(string body) => Results.Content(body, "text/html; charset=utf-8");

        // ------------------------------------------------------------------ textos

        internal static string Privacy(Contact c)
        {
            var sb = Start("Política de Privacidade");
            sb.Append(P("Esta política explica, de forma simples, quais dados o <b>Fodinha Online</b> (aplicativo e site) usa, para quê e como você controla isso. Ela segue a Lei Geral de Proteção de Dados (Lei 13.709/2018, LGPD) e o Estatuto Digital da Criança e do Adolescente (Lei 15.211/2025)."));

            sb.Append(H2("1. Quem cuida dos seus dados"));
            sb.Append(P("Responsável (controlador): " + Responsible(c) + ". " + ContactSentence(c)));

            sb.Append(H2("2. O que usamos"));
            sb.Append("<ul>")
              .Append(Li("<b>Apelido e avatar</b> que você escolhe. Eles aparecem para os outros jogadores na mesa e no ranking. Não use seu nome completo nem dados pessoais no apelido."))
              .Append(Li("<b>Dados do jogo</b>: moedas, partidas, vitórias, itens comprados com moedas e itens em uso."))
              .Append(Li("<b>Código da conta e uma chave secreta</b> criados automaticamente. A chave fica guardada no seu aparelho; no servidor guardamos só uma versão embaralhada (hash), que não permite descobrir a chave."))
              .Append(Li("<b>Tipo de aparelho</b> (Android, iPhone pelo site ou computador), para estatísticas gerais."))
              .Append(Li("<b>Sugestões que você escrever</b> (Configurações › Enviar sugestão): o texto, com o seu apelido, o código da conta, o tipo de aparelho e a data. Só o desenvolvedor lê; nenhum outro jogador vê. Mandar é opcional. Não escreva dados pessoais na sugestão."))
              .Append(Li("<b>Endereço IP</b>: usado na hora da conexão para proteger o jogo contra abuso (limites de tentativas) e, de forma embaralhada e sem como recuperar, para contar quantas pessoas diferentes entraram no dia. <b>Não guardamos o seu IP.</b>"))
              .Append("</ul>");
            sb.Append(P("<b>Não pedimos</b> nome real, e-mail, telefone, data de nascimento, documentos, localização precisa, contatos, fotos ou microfone. Não existe bate-papo livre: só mensagens prontas, que não são guardadas."));

            sb.Append(H2("3. Anúncios (Google AdMob)"));
            sb.Append(P("O jogo é grátis e se mantém com anúncios do Google AdMob. Pedimos ao Google <b>anúncios não personalizados</b>: eles não são escolhidos pelo seu perfil ou histórico. Mesmo assim, para mostrar o anúncio, medir resultados e evitar fraudes, o Google pode usar o identificador de publicidade do aparelho, o endereço IP e informações técnicas do aparelho. Onde a lei exige, o próprio Google pede o seu consentimento antes. Saiba mais em " + Link("https://policies.google.com/technologies/ads?hl=pt-BR", "Como o Google usa dados em anúncios") + ". No Android, você pode apagar o identificador de publicidade em Configurações › Google › Anúncios."));

            sb.Append(H2("4. Para que e com qual base legal"));
            sb.Append("<ul>")
              .Append(Li("Fazer o jogo funcionar (conta, moedas, mesas, ranking): execução dos termos de uso que você aceita (LGPD, art. 7º, V)."))
              .Append(Li("Segurança, prevenção de fraude e estatísticas gerais sem identificar ninguém: legítimo interesse (art. 7º, IX)."))
              .Append(Li("Ler as sugestões e denúncias que você manda, para melhorar o jogo e mantê-lo seguro: legítimo interesse (art. 7º, IX), só quando você decide mandar."))
              .Append(Li("Anúncios: legítimo interesse, com anúncios não personalizados, e consentimento onde a lei exigir."))
              .Append(Li("Cumprir a lei e ordens de autoridades: obrigação legal (art. 7º, II)."))
              .Append("</ul>");

            sb.Append(H2("5. Com quem compartilhamos"));
            sb.Append(P("Só com os serviços que fazem o jogo funcionar: hospedagem do servidor (Render), banco de dados (Neon), rede e proteção contra ataques (Cloudflare), anúncios e loja (Google). Esses serviços podem guardar dados fora do Brasil (por exemplo, nos Estados Unidos), com contratos e medidas de segurança próprios, como permite a LGPD (art. 33). <b>Não vendemos dados.</b> Podemos informar dados a autoridades quando a lei ou uma ordem judicial exigir."));

            sb.Append(H2("6. Por quanto tempo"));
            sb.Append(P("Enquanto a conta existir. Ao excluir a conta, ela some do banco na hora, junto com as sugestões que você mandou; as cópias de segurança são apagadas em até 14 dias. Guardamos apenas o código da conta excluída (sem nenhum outro dado) por até 400 dias, só para impedir que uma cópia de segurança a traga de volta. As sugestões são apagadas sozinhas depois de " + SuggestionRules.RetentionDays / 30 + " meses."));

            sb.Append(H2("7. Seus direitos"));
            sb.Append(P("Você pode: saber quais dados temos, corrigir (troque o apelido no próprio jogo), excluir a conta (no jogo: Configurações › Excluir minha conta, ou veja " + Link(DeletePath, "como excluir sua conta") + "), pedir informações sobre compartilhamento e reclamar à Autoridade Nacional de Proteção de Dados (ANPD, " + Link("https://www.gov.br/anpd", "gov.br/anpd") + "). " + ContactSentence(c) + " Respondemos em até 15 dias."));

            sb.Append(H2("8. Crianças e adolescentes"));
            sb.Append(P("O jogo não é feito para crianças. Ele não tem bate-papo livre, compras com dinheiro nem caixas-surpresa, e os anúncios são não personalizados para todos. Menores de 18 anos devem jogar com o acompanhamento dos pais ou responsáveis. Veja a página " + Link(SafetyPath, "Segurança para pais e responsáveis") + "."));

            sb.Append(H2("9. Segurança"));
            sb.Append(P("A conexão com o jogo é criptografada (HTTPS/WSS). A chave da conta é guardada no servidor só como hash. O acesso administrativo é protegido por senha e limitado. Fazemos cópias de segurança diárias. Se acontecer um incidente de segurança que possa causar risco ou dano relevante, avisaremos os afetados e a ANPD, como manda a lei."));

            sb.Append(H2("10. Mudanças"));
            sb.Append(P("Se esta política mudar, a data abaixo muda e avisamos no jogo quando a mudança for importante."));
            return End(sb);
        }

        internal static string Terms(Contact c)
        {
            var sb = Start("Termos de Uso");
            sb.Append(P("Ao jogar o <b>Fodinha Online</b> (aplicativo ou site), você concorda com estes termos e com a " + Link(PrivacyPath, "Política de Privacidade") + ". Responsável: " + Responsible(c) + "."));

            sb.Append(H2("1. O jogo"));
            sb.Append(P("Fodinha Online é um jogo de cartas grátis, para jogar contra bots ou com outras pessoas, mantido por anúncios. Menores de 18 anos devem jogar com o acompanhamento dos pais ou responsáveis."));

            sb.Append(H2("2. Moedas e itens: sem valor em dinheiro"));
            sb.Append(P("<b>As moedas do jogo são fictícias e só servem dentro do jogo.</b> Elas não podem ser compradas com dinheiro, vendidas, transferidas, trocadas por prêmios nem sacadas, e não têm nenhum valor em dinheiro. Em uma partida \"valendo moedas\", ganha-se ou perde-se apenas moedas fictícias: <b>nenhum dinheiro de verdade entra ou sai</b>. O mesmo vale para os itens (cores de mesa e de baralho), comprados com moedas. Para manter o jogo equilibrado, podemos ajustar saldos, preços, prêmios e regras das moedas."));

            sb.Append(H2("3. Conduta"));
            sb.Append("<ul>")
              .Append(Li("Não use apelido ofensivo, com ódio, preconceito, conteúdo sexual, ameaça, nem dados pessoais seus ou de outras pessoas."))
              .Append(Li("Não trapaceie, não use programas para jogar por você e não explore falhas. Achou uma falha? Avise-nos."))
              .Append(Li("Não tente atacar, sobrecarregar ou invadir o jogo e o servidor."))
              .Append("</ul>");
            sb.Append(P("Quem descumprir pode ter o apelido removido ou a conta excluída. Denúncias: no próprio jogo (Configurações › Enviar sugestão) ou pelo " + ContactOrGame(c) + "."));

            sb.Append(H2("4. Conta"));
            sb.Append(P("A conta é criada automaticamente e fica ligada ao seu aparelho ou navegador. Se você desinstalar o app ou limpar os dados do navegador, pode perder o acesso a ela. Você pode excluir a conta quando quiser: veja " + Link(DeletePath, "como excluir sua conta") + "."));

            sb.Append(H2("5. Compras com dinheiro"));
            sb.Append(P("Hoje o jogo não vende nada por dinheiro. Se um dia houver (por exemplo, remover anúncios), a compra será feita pela loja oficial (Google Play ou App Store), com as regras de reembolso da loja e os direitos do Código de Defesa do Consumidor, como o de arrependimento quando ele se aplicar."));

            sb.Append(H2("6. Disponibilidade e mudanças"));
            sb.Append(P("Trabalhamos para o jogo ficar sempre no ar, mas ele pode passar por manutenções, falhas ou mudanças de regras e de recursos. Se o jogo for encerrado, avisaremos com antecedência razoável sempre que possível. Nada nestes termos tira os direitos que a lei garante a você."));

            sb.Append(H2("7. Anúncios"));
            sb.Append(P("Os anúncios são de terceiros (Google AdMob). Ver um vídeo premiado é opcional e dá moedas fictícias."));

            sb.Append(H2("8. Lei e foro"));
            sb.Append(P("Valem as leis do Brasil. Eventuais disputas podem ser levadas ao foro do seu domicílio, como garante o Código de Defesa do Consumidor. Antes, fale com a gente: " + ContactOrGame(c) + "."));
            return End(sb);
        }

        internal static string DeleteAccount(Contact c)
        {
            var sb = Start("Excluir sua conta do Fodinha Online");
            sb.Append(P("Aplicativo: <b>Fodinha Online</b>. Responsável: " + Responsible(c) + "."));

            sb.Append(H2("Pelo próprio jogo (na hora)"));
            sb.Append("<ol>")
              .Append(Li("Abra o Fodinha Online."))
              .Append(Li("Toque em <b>Configurações</b>."))
              .Append(Li("Toque em <b>Excluir minha conta</b> e confirme."))
              .Append("</ol>");
            sb.Append(P("Pronto: a conta é excluída na hora. Se você jogar de novo, começa uma conta nova, do zero."));

            sb.Append(H2("Já desinstalou o jogo?"));
            sb.Append(P(c.Email != null
                ? "Mande um e-mail para " + Mail(c.Email) + " com o assunto \"Excluir conta\" e o seu apelido no jogo. Excluímos em até 15 dias e respondemos confirmando."
                : "Reinstale o jogo e siga os passos acima. Se não conseguir, use o contato da página do jogo na loja, informando o seu apelido, que excluímos em até 15 dias."));

            sb.Append(H2("O que é apagado"));
            sb.Append(P("Tudo da conta: apelido, avatar, moedas, itens, partidas, vitórias, o nome no ranking e as sugestões que você mandou. Não há como desfazer."));

            sb.Append(H2("O que fica guardado, e por quanto tempo"));
            sb.Append("<ul>")
              .Append(Li("Cópias de segurança: apagadas automaticamente em até 14 dias."))
              .Append(Li("Somente o código da conta excluída, sem nenhum outro dado, por até 400 dias, para impedir que uma cópia de segurança a traga de volta."))
              .Append("</ul>");
            return End(sb);
        }

        internal static string Safety(Contact c)
        {
            var sb = Start("Segurança: para pais e responsáveis");
            sb.Append(P("Esta página explica como o <b>Fodinha Online</b> funciona e como acompanhar quem é menor de 18 anos, como prevê o Estatuto Digital da Criança e do Adolescente (Lei 15.211/2025)."));

            sb.Append(H2("O que o jogo tem e o que não tem"));
            sb.Append("<ul>")
              .Append(Li("<b>Sem bate-papo livre</b>: na mesa, só existem mensagens prontas (como \"Boa jogada!\"). Ninguém consegue mandar texto, foto, áudio ou link para outro jogador."))
              .Append(Li("<b>Sugestões</b>: o jogador pode escrever uma sugestão ou denúncia em Configurações › Enviar sugestão. Ela vai só para o desenvolvedor; nenhum outro jogador vê."))
              .Append(Li("<b>Sem mensagens privadas</b> e sem lista de amigos."))
              .Append(Li("<b>Sem compras com dinheiro</b> e sem caixas-surpresa."))
              .Append(Li("<b>Moedas fictícias</b>: não se compram, não se vendem e não viram dinheiro. Uma partida \"valendo moedas\" não envolve dinheiro de verdade."))
              .Append(Li("<b>Anúncios não personalizados</b> para todos, com classificação de conteúdo limitada a adolescentes."))
              .Append(Li("O apelido e o avatar aparecem para outros jogadores e no ranking. Oriente a não usar nome completo ou dados pessoais."))
              .Append("</ul>");

            sb.Append(H2("Ferramentas de controle"));
            sb.Append("<ul>")
              .Append(Li("Android: o " + Link("https://families.google/intl/pt-BR_br/familylink/", "Google Family Link") + " limita o tempo de tela, aprova downloads e bloqueia compras."))
              .Append(Li("iPhone: o Tempo de Uso do iOS limita o tempo e os sites."))
              .Append(Li("Você pode excluir a conta a qualquer momento: Configurações › Excluir minha conta."))
              .Append("</ul>");

            sb.Append(H2("Jogue com equilíbrio"));
            sb.Append(P("Combine horários e pausas. As moedas são só um placar: perder moedas não custa nada de verdade."));

            sb.Append(H2("Denúncias"));
            sb.Append(P("Viu um apelido ofensivo ou algo que ponha uma criança ou adolescente em risco? Conte no próprio jogo, em Configurações › Enviar sugestão, com o apelido e o que aconteceu" +
                        (c.Email != null ? ", ou mande um e-mail para " + Mail(c.Email) + ". " : ", ou use o contato da página do jogo na loja. ") +
                        "Analisamos rápido e removemos o que viola a lei ou estes termos. Em caso de crime, procure também a polícia ou o Disque 100."));
            return End(sb);
        }

        // ------------------------------------------------------------------ peças

        private static string Responsible(Contact c) =>
            c.LegalName != null ? Enc(c.LegalName) + ", desenvolvedor do Fodinha Online" : "o desenvolvedor do Fodinha Online";

        private static string ContactSentence(Contact c) =>
            c.Email != null ? "Fale com a gente pelo e-mail " + Mail(c.Email) + "." : "Fale com a gente pelo contato da página do jogo na loja.";

        private static string ContactOrGame(Contact c) =>
            c.Email != null ? "e-mail " + Mail(c.Email) : "contato da página do jogo na loja";

        private static string Mail(string email)
        {
            string e = Enc(email);
            return "<a href=\"mailto:" + e + "\">" + e + "</a>";
        }

        private static string Link(string href, string text) =>
            "<a href=\"" + Enc(href) + "\"" + (href.StartsWith("http") ? " rel=\"noopener\" target=\"_blank\"" : "") + ">" + Enc(text) + "</a>";

        /// <summary>Escapa só o que é perigoso em HTML (mantém acentos legíveis).</summary>
        private static string Enc(string s) =>
            (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

        private static string H2(string text) => "<h2>" + Enc(text) + "</h2>";
        private static string P(string html) => "<p>" + html + "</p>";
        private static string Li(string html) => "<li>" + html + "</li>";

        private static StringBuilder Start(string title)
        {
            var sb = new StringBuilder(16 * 1024);
            sb.Append("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\">")
              .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">")
              .Append("<title>").Append(Enc(title)).Append(" · Fodinha Online</title><style>").Append(Css).Append("</style></head><body><main>")
              .Append("<p class=\"brand\"><a href=\"/\">Fodinha Online</a></p>")
              .Append("<h1>").Append(Enc(title)).Append("</h1>");
            return sb;
        }

        private static string End(StringBuilder sb)
        {
            sb.Append("<p class=\"updated\">Última atualização: ").Append(Version).Append("</p>")
              .Append("<nav>")
              .Append(Link(PrivacyPath, "Privacidade")).Append(" · ")
              .Append(Link(TermsPath, "Termos de uso")).Append(" · ")
              .Append(Link(DeletePath, "Excluir conta")).Append(" · ")
              .Append(Link(SafetyPath, "Para pais"))
              .Append("</nav></main></body></html>");
            return sb.ToString();
        }

        private const string Css =
            ":root{color-scheme:dark}body{margin:0;background:#0f2a1d;color:#e9f1ec;font:17px/1.6 system-ui,-apple-system,Segoe UI,Roboto,sans-serif}" +
            "main{max-width:760px;margin:0 auto;padding:24px 20px 48px}h1{font-size:28px;line-height:1.25;margin:8px 0 16px;color:#ffd166}" +
            "h2{font-size:20px;margin:28px 0 8px;color:#ffd166}a{color:#8fd3ff}ul,ol{padding-left:22px}li{margin:6px 0}" +
            ".brand{margin:0;font-weight:700}.brand a{color:#e9f1ec;text-decoration:none}.updated{margin-top:32px;color:#a9bdb1;font-size:15px}" +
            "nav{margin-top:12px;font-size:15px;color:#a9bdb1}";
    }
}
