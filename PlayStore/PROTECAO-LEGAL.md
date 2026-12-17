# Proteção legal do Fodinha Online

Esta é uma leitura das leis feita sobre o texto delas. Não é parecer de advogado. Quando o jogo começar a dar dinheiro de verdade, vale uma consulta com um advogado de direito digital.

## A ideia central

Um aviso dizendo "estamos de acordo com todas as leis" **não protege ninguém**: um juiz olha o que o app faz, não o que ele diz. O que protege é:

1. Fazer certo de verdade.
2. Avisar de forma clara e específica (moedas sem valor, dados usados, como excluir).
3. Conseguir mostrar isso (páginas públicas com data, testes automáticos, painel).

Foi isso que eu fiz, lei por lei.

## 1. Jogo de azar (Decreto-Lei 3.688/1941, art. 50) e apostas (Lei 14.790/2023)

**O risco:** "partida valendo moedas" parecer aposta.

**Por que não é jogo de azar:** a contravenção exige jogo que depende principalmente da sorte e que envolve valor econômico. No Fodinha:

- **Nenhum dinheiro entra:** as moedas não se compram.
- **Nenhum dinheiro sai:** as moedas não se vendem, não se transferem e não se sacam.
- Fodinha é jogo de habilidade: prever as vazas e jogar bem as cartas.
- A Lei 14.790 regula apostas de quota fixa com dinheiro, que não é o caso.

**O que já está no jogo:**

- Termos de uso (/termos) dizendo isso com todas as letras.
- Aviso na loja do jogo: "Moedas são fictícias: não valem dinheiro, não se compram e não se sacam".
- O mesmo aviso nas boas-vindas.

**⚠ Regra de ouro, para nunca quebrar:** **nunca venda moedas por dinheiro** enquanto existir partida valendo moedas. No dia em que moeda puder ser comprada, o jogo passa a ser um "cassino social". Isso é outro nível de risco legal e de regra do Google. Para faturar, venda coisas que não são moeda: tirar anúncios, cores de mesa e baralho.

## 2. ECA Digital (Lei 15.211/2025, em vigor desde 17/03/2026)

É a lei mais nova e a que mais pesa. Ela vale para jogos "de acesso provável" por menores, mesmo que não sejam feitos para eles. Um jogo de cartas grátis pode entrar nisso.

Multa: até R$ 50 milhões. Mas a primeira sanção prevista é advertência com 30 dias para corrigir (art. 35).

| Artigo | O que exige | Situação |
|---|---|---|
| 20 | Proibidas caixas-surpresa (loot boxes) | ✅ Não existem. A loja vende itens fixos, sem sorteio. |
| 21 | Cuidado com interação entre usuários (texto, áudio, vídeo) | ✅ Não há chat livre: só 16 mensagens prontas, sem mensagem privada nem troca de fotos, áudio ou links. |
| 22 e 26 | Proibido anúncio por perfil (perfilamento) para menores | ✅ **Feito agora:** todo anúncio é não personalizado, para todos, e limitado à classificação "adolescente". |
| 9 | Conteúdo impróprio para menores exige verificação de idade confiável (proibida a autodeclaração) | ✅ O jogo **não** se declara 18+. Por isso o app **não tem** a caixinha "tenho 18 anos", que a própria lei proíbe como prova de idade. Público-alvo na Play Store: 16+. |
| 16 e 17 | Informação e ferramentas para pais | ✅ **Feito agora:** página /seguranca para pais, com orientação de Family Link e Tempo de Uso. Exclusão de conta a qualquer hora. |
| 18 | Restringir compras de menores | ✅ Não há compras. Quando houver, serão pela Play Store, que já bloqueia com o Family Link. |
| 28 a 30 | Canal de denúncia e retirada de conteúdo | ✅ **Feito agora:** e-mail de denúncia nas páginas. No painel, você procura a conta pelo apelido e exclui. |
| 6, IV | Não expor menores a jogo de azar | ✅ Ver item 1: moeda sem valor e público-alvo 16+. |

**Ponto que fica em aberto:** o art. 24 manda ligar contas de menores de 16 anos à conta dos pais, e não está claro se vale para jogos ou só para redes sociais. Hoje o jogo não pede idade nem dados de ninguém. Se a autoridade (ANPD) publicar regra dizendo que vale para jogos, o caminho é usar o "sinal de idade" da Play Store (art. 12 e 14), quando o Google liberar no Brasil.

## 3. LGPD (Lei 13.709/2018)

| Exigência | Situação |
|---|---|
| Transparência (art. 9): dizer quais dados usa e para quê | ✅ /privacidade, escrita a partir do que o código realmente faz |
| Base legal (art. 7) | ✅ Indicada na política |
| Direitos do titular (art. 18), inclusive exclusão | ✅ Excluir minha conta, dentro do jogo; /excluir-conta; e-mail de contato |
| Exclusão de verdade (art. 16) | ✅ Apaga do banco na hora e das cópias de segurança em até 14 dias. **Feito agora:** restaurar uma cópia não traz de volta conta excluída. |
| Canal de contato (Res. ANPD 2/2022, art. 11: pequeno porte pode dispensar o encarregado, mas não o canal) | ⚠ **Falta você:** criar o e-mail do jogo e pôr na variável CONTACT_EMAIL do Render |
| Identificar o controlador (art. 9, III) | ⚠ **Opcional, recomendado:** pôr seu nome (ou o da empresa) na variável LEGAL_NAME |
| Dados mínimos | ✅ Não pede nome real, e-mail, telefone nem documento. Não guarda IP. A chave da conta fica só como hash. |
| Segurança (art. 46) | ✅ HTTPS/WSS, limites contra abuso, painel com senha e bloqueio, cópias diárias |

## 4. Código de Defesa do Consumidor

- Termos sem cláusula abusiva (art. 51): os termos **não** dizem "não nos responsabilizamos por nada", porque o juiz anula esse tipo de cláusula e ela ainda pega mal. O foro é o do consumidor (art. 101).
- Publicidade sem exagero (art. 37): a descrição da loja não promete "o melhor" nem "ninguém trapaceia"; só diz o que é verdade.
- Arrependimento (art. 49): quando houver compra (tirar anúncios), ela será pela Play Store, que tem reembolso.

## 5. Marco Civil da Internet (Lei 12.965/2014)

O art. 15 obriga a guardar registros de acesso (IP, data e hora) por 6 meses. Mas a obrigação é de **pessoa jurídica** que atua com fins econômicos. Como pessoa física, você não é obrigado, e por isso o jogo hoje **não guarda IP** (melhor para a LGPD).

**Se abrir CNPJ, me avise:** aí passa a ser obrigatório e eu ligo a guarda de 6 meses.

## 6. Regras do Google Play

- Jogo de azar com dinheiro real: não tem.
- Simulado: tem, e foi declarado com honestidade no questionário. Por isso não pode haver público infantil.
- Exclusão de conta dentro do app e por link: ✅.
- Política de privacidade: ✅.
- Android 16 (API 36), obrigatório para apps novos desde 31/08/2026: ✅ o pacote já sai assim.
- Anúncios: nunca clique nos seus próprios anúncios nem peça para alguém clicar. É o motivo nº 1 de banimento no AdMob, com perda de todo o saldo.

## 7. Impostos (para não perder dinheiro)

- O dinheiro do AdMob vem do exterior (Google). Como pessoa física, é renda tributável, recolhida **todo mês pelo Carnê-Leão** (no e-CAC, como rendimento recebido do exterior), somada aos seus outros rendimentos.
- Em 2026, a renda mensal total até R$ 5 mil ficou isenta. Mesmo isento, declare no ajuste anual.
- Se passar de uns R$ 5 a 6 mil por mês, converse com um contador sobre abrir empresa (ME no Simples). Receita de serviço vinda do exterior tem benefícios de PIS, COFINS e ISS. O MEI provavelmente não permite a atividade de desenvolvimento de jogos.

## 8. Marca

"Fodinha" é o nome tradicional do jogo. Pela Lei de Propriedade Industrial (art. 124, VI), ninguém consegue registrar nome comum do próprio produto como marca. Por isso o risco de alguém proibir o nome é baixo.

Antes do lançamento, faça uma busca grátis em https://busca.inpi.gov.br pelos termos "Fodinha" e "Fodinha Online" (classes 9, 28 e 41) para garantir.

## Fontes
- Lei 15.211/2025 (ECA Digital): https://www.planalto.gov.br/ccivil_03/_ato2023-2026/2025/lei/L15211.htm
- Resolução CD/ANPD nº 2/2022: https://www.gov.br/palmares/pt-br/midias/arquivos-menu-acesso-a-informacao/legislacao/resolucao-cd-anpd-n2-2022.pdf
- Lei 14.790/2023: https://www.planalto.gov.br/ccivil_03/_ato2023-2026/2023/lei/l14790.htm
- Marco Civil, art. 15: https://modeloinicial.com.br/lei/L-12965-2014/array-0x555df98cb400/art-15
- Política do Google Play sobre jogos de azar: https://support.google.com/googleplay/android-developer/answer/9877032
- Público-alvo no Google Play: https://support.google.com/googleplay/android-developer/answer/9867159
- Política para famílias: https://support.google.com/googleplay/android-developer/answer/9893335
- Classificação de conteúdo: https://support.google.com/googleplay/android-developer/answer/9859655
- Exclusão de conta (Google Play): https://support.google.com/googleplay/android-developer/answer/13327111
- Carnê-leão e receitas do Google: https://www.remessaonline.com.br/blog/ganhos-do-google-adsense-no-irpf/
