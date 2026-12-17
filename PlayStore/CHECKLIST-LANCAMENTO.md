# Checklist de lançamento na Play Store

Já está pronto:

- jogo, servidor e site;
- páginas legais;
- exclusão de conta;
- pacote assinado;
- textos e imagens da loja;
- respostas dos formulários.

O que sobra abaixo só você pode fazer, porque envolve contas, documentos e pagamento. Faça na ordem.

## 1. Segurança das contas (30 min, uma vez)
- [ ] Crie um **Gmail só do jogo** (ex.: fodinhaonline.contato@gmail.com). Ele será o e-mail público da loja e o de contato da LGPD. Não use o seu pessoal.
- [ ] Ative a **verificação em duas etapas** em: Google (o seu e o do jogo), GitHub, Render, Neon e Cloudflare. Quem invade uma dessas contas pode apagar o jogo ou roubar o AdMob.
- [ ] Copie a pasta **OneDrive\Fodinha-chave-play** para um pen drive e guarde. É a chave que assina o app. Nunca mande para ninguém.

## 2. Render (5 min)
Render › fodinha-server › **Environment** › Add variable:
- [ ] `CONTACT_EMAIL` = o Gmail do jogo.
- [ ] `LEGAL_NAME` = seu nome completo (ou o nome da empresa, se abrir uma). A LGPD pede que o responsável pelos dados seja identificado. Se preferir não expor, deixe sem; a página fica com "o desenvolvedor do Fodinha Online".
- [ ] `ADMIN_KEY` = uma senha grande (12+ caracteres) para o /painel, se ainda não pôs.
- [ ] **Plano pago "Starter" (US$ 7/mês)**. No grátis, o servidor dorme e o primeiro jogador espera cerca de 50 segundos, e isso vira nota 1 na loja.

## 3. Conta de desenvolvedor do Google Play
- [ ] Acesse https://play.google.com/console e crie a conta.
  - **Pessoal:** US$ 25, uma vez, com verificação de documento. Exige teste fechado com **12 testadores por 14 dias seguidos** antes de liberar o público.
  - **Organização:** precisa de CNPJ e número D-U-N-S, que é grátis mas demora. Não precisa do teste com 12 pessoas.
- [ ] Ainda no cadastro, faça a verificação de desenvolvedor do Android. No Brasil, ela vale desde 30/09/2026.

## 4. Criar o app no Play Console
- [ ] Criar app: nome "Fodinha Online: Jogo de Cartas", idioma Português (Brasil), **Jogo**, **Gratuito**.
- [ ] **Conteúdo do app:** responda tudo como está em `RESPOSTAS-PLAY-CONSOLE.md`.
- [ ] **Página da loja:** copie os textos de `LISTAGEM.md` e envie as imagens da pasta `imagens/`.
- [ ] **Países:** Brasil (depois pode abrir para Portugal e outros).

## 5. Teste fechado (os 14 dias)
- [ ] Testar › **Teste fechado** › criar versão › enviar `Builds/PlayStore/FodinhaOnline-1.0.0.aab`.
- [ ] Aceite a **Assinatura de apps do Google Play**: o Google guarda a chave final e você só usa a de envio.
- [ ] Adicione os e-mails (conta Google) de **pelo menos 12 testadores**. Chame uns 15, porque alguém sempre desiste.
- [ ] Mande o link de participação. Cada um precisa aceitar, instalar pela Play Store e **continuar no teste por 14 dias**.
- [ ] Quem tem o APK antigo instalado precisa **desinstalar antes**, porque a assinatura é diferente.
- [ ] Peça para jogarem de verdade e anote o retorno. Na hora de pedir a produção, o Google pergunta como foi o teste.

## 6. Produção
- [ ] Depois dos 14 dias: Painel › **Solicitar acesso à produção**, e responda o questionário.
- [ ] A análise leva até cerca de 7 dias. Aprovado: crie a versão de produção com o mesmo .aab e publique.
- [ ] **Me avise quando estiver no ar.** Eu coloco o link da Play Store nos convites e no site.

## 7. AdMob (para receber)
- [ ] AdMob › Apps › seu app › **Vincular à loja**, depois de publicado. O app-ads.txt já está no ar no site.
- [ ] AdMob › Pagamentos: cadastre CPF, endereço e conta bancária. O Google paga quando o saldo passa de cerca de US$ 100.
- [ ] Vídeo premiado › Verificação no servidor (SSV): URL `https://fodinha-server-0ccs.onrender.com/admob/ssv`. Depois, no Render, ponha `ADMOB_SSV_REQUIRED` = `1`.
- [ ] **Nunca clique nos seus anúncios** nem peça para alguém clicar: é banimento na hora, com perda do saldo.

## 8. Impostos e marca
- [ ] Dinheiro do AdMob = renda do exterior. Recolha pelo **Carnê-Leão** todo mês (e-CAC) e declare no imposto anual. Na dúvida, um contador resolve em uma consulta.
- [ ] Busque "Fodinha" e "Fodinha Online" em https://busca.inpi.gov.br (grátis) para conferir que ninguém registrou.

## Toda semana (5 min)
- [ ] Abra o painel (https://fodinha-server-0ccs.onrender.com/painel) › **Sugestões dos jogadores** › **Baixar todas (planilha)**. Abre direto no Excel ou no Google Planilhas.
  - Denúncia de apelido ofensivo? Toque em "conta …" na sugestão: o painel já procura a conta para você excluir.
  - Apague as que já resolveu ou que são spam ("Apagar").
  - As sugestões somem sozinhas depois de 12 meses e quando o jogador exclui a conta.

## Toda nova versão
Me peça: eu subo o número da versão, gero o .aab novo e você só envia no Play Console.
