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

Para o número de jogadores, usei como comparação jogos de cartas brasileiros parecidos na Play Store:

- Pontinho e Cacheta (Bodega): cerca de 320 mil e 180 mil instalações acumuladas ([Pontinho](https://appgoblin.info/apps/com.tobias.pontinho), [Cacheta](https://appgoblin.info/apps/com.tobias.cacheta)).
- Os truco grandes falam em milhões de jogadores ([Truco Brasil](https://apps.apple.com/BR/app/id1123052458)).

Em jogos assim, os jogadores ativos por dia costumam ficar em torno de 5% das instalações acumuladas.

| Cenário (após cerca de 6 meses) | Downloads | Ativos por dia (Android) | Ganho com anúncios por mês |
|---|---|---|---|
| Devagar (só amigos e família) | 3 mil | ~150 | R$ 90 a 140 |
| **Realista** (WhatsApp + busca "fodinha" na loja) | 20 mil | ~1.000 | **R$ 600 a 900** |
| Muito bom (vira "a" Fodinha da Play Store) | 100 mil | ~5.000 | R$ 3.000 a 4.500 |

**Custos por mês:**

- Render Starter: cerca de R$ 40. Com mais de cerca de 3 mil jogadores ao mesmo tempo, o plano de cerca de R$ 140.
- Banco Neon: grátis até 0,5 GB.
- Play Console: US$ 25 uma vez só.

**Somando os extras da lista abaixo** (tirar anúncios + mediação), o cenário realista vai para algo como **R$ 1.000 a 1.400 por mês**.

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
9. **Abrir para outros países de língua portuguesa** (Portugal, Angola, Moçambique) depois do Brasil: custa só marcar os países no Play Console.
