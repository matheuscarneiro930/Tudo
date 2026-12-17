# Estimativa de ganho e como crescer

## Estimativa de ganho mensal (só anúncios, Android)

**Premissas.** São estimativas, não promessa:

- Quem joga pelo site (iPhone e PC) não vê anúncio. Só o Android gera receita.
- Um jogador ativo faz em média 2 a 3 partidas por dia. Cada uma termina com 1 anúncio de tela cheia, e ele assiste a cerca de 0,7 vídeo premiado por dia (o vídeo só libera com menos de 500 moedas).
- Valor por mil anúncios no Brasil, Android:
  - tela cheia: cerca de US$ 2 ([Statista, 2024](https://statista.com/statistics/1400843/ecpm-ad-type-ios-android-brazil));
  - vídeo premiado: cerca de US$ 4.
  - Como os anúncios são não personalizados (exigência do ECA Digital), conto **30% a menos**, e 85% dos pedidos atendidos.
- Câmbio usado: US$ 1 = R$ 5,50.

**Resultado:** cada jogador ativo por dia rende cerca de **R$ 0,60 a R$ 0,90 por mês**.

### Como foram os jogos parecidos (números de sites que estimam lojas, não oficiais)

| Jogo | Instalações | Como está hoje | O que ensina |
|---|---|---|---|
| Pontinho (Bodega) | ~319 mil no total | ~290 novas por mês, "estável" | Jogo de cartas brasileiro chega a centenas de milhares, mas para de crescer sem novidade e divulgação ([AppGoblin](https://appgoblin.info/apps/com.tobias.pontinho)) |
| Cacheta (Bodega) | ~180 mil no total | ~60 novas por mês | Mesmo padrão ([AppGoblin](https://appgoblin.info/apps/com.tobias.cacheta)) |
| Truco Brasil | 1 milhão+ (diz ter 4 milhões de jogadores) | ativo | O teto de um jogo tradicional brasileiro bem divulgado ([App Store](https://apps.apple.com/BR/app/id1123052458)) |
| Buraco Jogatina | ~16 milhões no total | ~40 mil novas por mês | Empresa grande, com marketing pago. Não é a nossa comparação ([AppBrain](https://www.appbrain.com/app/buraco-canasta-jogatina-card-games-for-free/com.jogatina.buraco)) |
| "Fodinha: Jogo de Cartas" (outro desenvolvedor) | 100+ | — | **A busca "fodinha" na Play Store está praticamente vazia**: dá para ser "o" Fodinha da loja ([Google Play](https://play.google.com/store/apps/details?id=br.app.fodinha)) |

Jogos de cartas seguram jogadores melhor que a média dos jogos (estudos da GameAnalytics). Usei: 35% voltam no dia seguinte, 7% ainda jogam depois de 1 mês e cerca de 2% depois de 1 ano.

### Previsão mês a mês (1º ano, só anúncios no Android)

| Cenário | Mês 1 | Mês 3 | Mês 6 | Mês 12 | **Total do 1º ano** |
|---|---|---|---|---|---|
| Devagar (só amigos e família, ~300 instalações por mês, como o Pontinho hoje) | R$ 30–50 | R$ 50–70 | R$ 60–90 | R$ 85–130 | **R$ 750 a 1.100** |
| **Realista** (WhatsApp + evento semanal + busca "fodinha"; 1.500 subindo para 4 mil instalações por mês) | R$ 120–180 | R$ 280–420 | R$ 540–810 | R$ 960–1.430 | **R$ 6.700 a 10.000** |
| Muito bom (vídeo que viraliza; até 15 mil instalações por mês) | R$ 230–350 | R$ 1.000–1.500 | R$ 2.350–3.500 | R$ 3.800–5.700 | **R$ 27 mil a 41 mil** |

Jogadores ativos por dia no mês 12: ~140 (devagar), ~1.600 (realista), ~6.300 (muito bom). Instalações no fim do ano: ~3.750, ~37 mil e ~150 mil.

**O que decide o cenário não é o jogo, é a divulgação.** Fodinha se joga em grupo: cada pessoa que chama a turma para uma sala traz de 3 a 8 jogadores. Por isso o convite pelo WhatsApp e o horário marcado valem mais que qualquer anúncio pago.

**Lembretes práticos:**

- O AdMob só paga quando junta US$ 100 (cerca de R$ 550). No cenário devagar, o primeiro pagamento leva uns 6 meses.
- Lucro do 1º ano, já tirando os custos (cerca de R$ 640): devagar, de R$ 100 a 500; realista, de R$ 6 mil a 9.400; muito bom, de R$ 26 mil a 39 mil (aí o servidor precisa de um plano maior).

**Custos por mês:**

- Render Starter: cerca de R$ 40. Com mais de cerca de 3 mil jogadores ao mesmo tempo, o plano de cerca de R$ 140.
- Banco Neon: grátis até 0,5 GB.
- Play Console: US$ 25 uma vez só.

**Somando os extras da lista abaixo** (tirar anúncios + mediação), o cenário realista no mês 12 vai para algo como **R$ 1.300 a 2.300 por mês**.

## O que mais aumenta o faturamento (sem risco legal)

1. **"Remover anúncios" por R$ 9,90, compra única pela Play Store (Google Play Billing).**
   - É o que mais rende fora os anúncios: normalmente compram 1% a 3% dos ativos por mês.
   - É legal e seguro: não é moeda, a loja cuida do reembolso e o Family Link bloqueia compra de menor.
   - O Google fica com 15%.
   - *Eu implemento quando você tiver a conta do Play Console* (precisa criar o produto lá).
2. **Mediação de anúncios (AdMob bidding com AppLovin, Meta, Unity Ads):** redes competindo pelo mesmo anúncio. Costuma dar de 20% a 40% a mais, sem mudar nada para o jogador.
3. **Pacotes de cores de mesa e baralho por dinheiro**, pela Play Store, depois que o "remover anúncios" estiver rodando. Sempre item fixo, nunca sorteio.
4. **Anúncio personalizado só para adultos com idade confirmada pela Play Store**, quando o Google liberar o "sinal de idade" no Brasil. Rende de 30% a 50% a mais nesses jogadores, dentro da lei.
5. **Versão iPhone na App Store** (US$ 99 por ano): o iPhone é cerca de 15 a 20% dos celulares no Brasil e paga anúncio melhor. Hoje quem tem iPhone joga pelo site, sem anúncio.

**O que NÃO fazer:**

- Vender moedas: vira "cassino social" (ver `PROTECAO-LEGAL.md`).
- Caixa-surpresa: proibida pelo ECA Digital.
- Anúncio com perfil sem saber a idade.
- Clicar nos próprios anúncios.

## Como atrair muitos jogadores

1. **Nome na loja com a palavra que as pessoas buscam:** "Fodinha Online: Jogo de Cartas" já está assim. As 3 primeiras linhas da descrição são as que mais contam.
2. **Os primeiros 20 a 30 comentários com nota 5** fazem o jogo subir na busca.
   - Peça aos testadores e amigos para avaliar (avaliar, nunca clicar em anúncio).
   - *Posso pôr no jogo o pedido de avaliação oficial do Google*, que aparece depois de uma vitória.
3. **WhatsApp é o canal nº 1.** O botão "Convidar amigos" já existe; quando o app estiver na loja, eu ponho o link da Play Store no convite.
   - Divulgue em grupos de família, de baralho, de bairro e de trabalho: "bora uma Fodinha hoje às 21h?".
4. **Horário marcado:** um evento fixo ("Fodinha de sexta, 21h, sala pública") enche as salas públicas. Sala cheia segura quem chega.
5. **Vídeo curto (TikTok, Reels, Shorts)** mostrando a rodada de 1 carta, em que você vê a carta de todo mundo menos a sua. É o momento mais engraçado do jogo e viraliza bem.
6. **Torneio semanal valendo só ranking e moedas fictícias, nunca dinheiro:** dá motivo para voltar. *Posso implementar.*
7. **Desafio diário** (ex.: "acerte 3 apostas seguidas") com moedas fictícias de prêmio: aumenta a volta no dia seguinte. *Posso implementar.*
   - Sem prêmio por tempo de jogo, para não esbarrar no ECA Digital.
8. **Responda todos os comentários da loja**, principalmente os ruins. O Google mostra isso e as pessoas confiam mais.
   - Use a caixa de sugestões do jogo: quando fizer algo que pediram, escreva nas novidades da versão "Vocês pediram, a gente fez: …". Quem sugeriu volta e conta para os amigos.
   - Quem reclama pela caixa de sugestões reclama menos com nota 1 na loja.
9. **Abrir para outros países de língua portuguesa** (Portugal, Angola, Moçambique) depois do Brasil: custa só marcar os países no Play Console.
