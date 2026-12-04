# Bosque: área inicial e caminhos

Conversas de 2026-11-15 e 2026-11-16. As salas continuam as mesmas (8: 7 de combate + chefe Pé-de-Musgo); o que muda é
tudo entre elas.

## Decidido

- **A primeira etapa 1 foi recusada** (rastro da queda, cratera em depressão lisa, rochedo-mirante de 3,6 m): pouco
  detalhe e caminhos longos demais sem nada. Antes de codar: pensar, discutir e desenhar.
- **Área inicial nova** (desenhos aprovados: `Design/Bosque/corte_inicial.png` e `planta_inicial.png`):
  - **Platô ~38 m acima do vale**; a cápsula cai nele.
  - **Cratera de verdade** (~24 m de crista a crista, ~4 m de fundo): paredes de terra íngremes, crista levantada, poço
    no meio com a cápsula cravada de bico, chão queimado, terra em camadas, muitos destroços, fogo **laranja** e fumaça.
    **Sem rastro da queda. Sem árvores quebradas nem queimadas.**
  - **O jogador acorda dentro da cratera**, ao lado da cápsula, e sai por uma rampa de terra desabada.
  - **Cápsula refeita**: cara de cápsula de evacuação (sino, escudo de calor na base larga, escotilha, "EV-09"),
    amassada e rasgada.
  - **Tempo no começo:** corre ~10 s (fogo, fumaça, cachoeira, pássaros, vegetação) e então vem o efeito de congelar.
  - ~~Mirante (laje de rocha sobre a beira)~~: tirado pelo usuário em 2026-11-16. **Cachoeira** do riacho do platô, que alimenta o Rio
    Oeste. **Descida:** escadaria antiga (4 lances escavados no penhasco, patamares, parapeito partido, nicho com
    estátua). **Acampamento da missão anterior** ao pé da escada; ruínas de Kairós antes da sala 1.
  - **Coisas que se mexem:** trepadeiras e vegetação ao vento, cachoeira, fogo e fumaça; tudo congela com o tempo.
    **Só pássaros** como animais de ambiente; vaga-lumes = as partículas que já existem.
  - **Chão orgânico:** um shader só com manchas no mundo, sem grade de células, a trilha como terra batida que se
    mistura ao capim.
  - **Moitas ("mato") em sprite**, de tamanhos variados: densas nas bordas, poucas no meio.
  - Ideias de densidade aprovadas, **menos os cristais lilases aflorando**.
- **Caminhos mais curtos** (120 a 200 m entre as salas, cada um com um "momento"); a planta do mapa todo é refeita
  depois da área inicial.
- **Tutorial:** com texto, que aparece quando algo acontece. Fica para depois.
- **Rios:** naturais, correm para o mesmo lado, como se fossem se encontrar mais à frente.
- **Mina:** portão gigante de madeira e ferro, trancado; a chave cai do Oren. Onde fica é decidido depois.
- **Sem combate nos caminhos**, mas com ar misterioso e acontecimentos do Pé-de-Musgo.
- **Ponte do precipício:** de pedra antiga.

## Escolhas minhas (sem resposta do usuário; mudar se ele quiser)

- Cápsula em sino/cone, como as cápsulas espaciais de verdade.
- Os 10 s de tempo correndo só na primeira vez de cada run.
- Vento nas plantas no jogo todo, numa etapa depois.

## Etapas da área inicial

1. **Feita (2026-11-16, a conferir em jogo):** platô e penhasco no relevo, cratera detalhada (`BosqueCrater`), cápsula
   EV-09 e destroços (Blender, `ArteFonte/Bosque/Capsula/capsula.py`), fogo, fumaça e luzes, chão orgânico
   (`Icaro/ForestGround`), trilha do platô até a beira e do pé do penhasco até a sala 1, ruínas do vale, Rio Oeste
   nascendo ao pé do penhasco. O platô ainda não liga com o vale.
2. **Feita (2026-11-16, a conferir em jogo):** escadaria antiga de 4 lances com patamares, guarda-corpo de balaústres (como o da entrada do Arquipélago, também na beira do penhasco ao lado da chegada; pedido do usuário em 2026-11-16) e nicho com coluna; (a laje do mirante saiu em 2026-11-16; o caminho da cratera até a escadaria afundava por um corte errado do relevo, consertado) laje de rocha do mirante; riacho do platô e cachoeira caindo no poço do Rio Oeste; rochas ao pé do paredão. Estátua do nicho feita em código em 2026-11-16 (guardião de manto com ampulheta, a gerar). Falta o tratamento da vista do alto do penhasco (paredes pretas do fundo).
3. **Feita em código (2026-11-16, ainda não gerada nem conferida):** os 10 s de tempo correndo no começo da run
   (`OpeningTimeRun`), vento nos sprites de plantas e árvores (`_Wind` no `Icaro/BillboardSprite`, para com o tempo
   congelado), moitas em três tamanhos densas na beira da mata (`BosqueBushes.cs`), pássaros em bandos sobre a copa
   (`AmbientBirds`, param no ar com o tempo) e o acampamento da missão anterior ao lado da trilha `Queda_1`
   (`BosqueCamp.cs`, modelos em `ArteFonte/Bosque/Acampamento/acampamento.py`). As ruínas de Kairós do vale ganharam piso partido, coluna tombada,
   estátua caída e embasamento (2026-11-16, a gerar).
4. Planta nova (Design/Bosque/planta_v2.png, aprovada em 2026-11-16: mina no candidato A, momentos como desenhados, mapa de ~1,8 km). Por partes: (a) **gerada pelo usuário:** relevo, salas e caminhos nas posições novas; (b) **feita em código, a gerar e conferir:** Rio Oeste até a borda norte, Rio Leste no precipício com a confluência e a ponte de pedra com as estátuas partidas; (c) **feita em código, sem gerar (o usuário gera tudo de uma vez):** cais no Rio Oeste (1→2), ramal e portão da mina (3→4), aqueduto partido (4→5), calçada antiga engolida (5→6), ramal e mirante da confluência (6→7); a água ficou orgânica (margens em rampa, leito de lama e cascalho, sem a textura escura) e o riacho da sala 2 continua até a nascente e até o Rio Oeste.
5. **Feita em código, sem gerar:** vulto do Pé-de-Musgo na outra margem do Rio Oeste (1→2, some quando o jogador desvia o olhar), pegadas com rosnado e baque ao longe (4→5), muros com marcas de garra (7→8) e o Méton esperando no caminho depois das salas 3 e 6.

6. **Detalhe das salas, feito em código, sem gerar (2026-11-16):** chão orgânico nas salas (barrancos naturais no lugar dos degraus de quadradinhos, mesmas alturas e jogabilidade), Templo Engolido (pódio de verdade, cobertura caída, pátio de lajes reais, santuário com a estátua grande), Clareira de Anéis (muro de arrimo curvo, anéis de lajes reais com runas, relógio de sol partido no meio, menires e trílitos, toca do Pé-de-Musgo) e o musgo novo (almofadas e franja escorrendo pela beira, também no Arquipélago). O Arquipélago sem blocos fica para depois.
7. **Acabamento, feito em código, sem gerar (2026-11-17):** o musgo de almofadas foi recusado e voltou o antigo (com máscara de lajes limpas e transições nas ruínas do Bosque, como no Cemitério); escadas sem musgo em todos os biomas; a mancha de lajes roxas saiu do chão; rocha nova em camadas orgânicas (Bosque e Via; os Picos ficam como estão); pilhas de caixas viraram rochedos lascados; avenida do Portal com lajes reais; lados das rampas em encosta de terra; escadaria do penhasco encostada na rocha, com pilastras, arcos cegos, contrafortes e rochedos fechando os vãos. Regras do usuário: mexer no relevo o mínimo possível e deixar as rampas orgânicas.

## Edição à mão (2026-11-16)

- O Bosque é editável como os Picos (Ícaro > Ajustes manuais), no Bosque.unity e na Via com os mesmos ajustes.
- Árvores próximas, plantas e moitas movem uma a uma (clicar no desenho seleciona); o sorteio da floresta passou a ser por célula, então a floresta mudou uma vez.
- Área inicial em peças soltas agora; o resto do Bosque depois da planta nova do mapa.

## Em aberto

- ~~Onde fica a mina~~: candidato A (encosta a leste do caminho 3→4).

## Ajustes de 2026-11-17 (depois da conferência do usuário)

- Os rochedos lascados (`RockShapes`) foram recusados: as rochas voltaram às de antes, com a textura nova.
- Os lados das rampas viraram pedras soltas ao longo da beira (a encosta de terra foi recusada). O usuário pode ajustar
  à mão depois, quando as peças do mapa forem editáveis uma a uma.
- A escadaria do penhasco: o relevo é cortado uma célula além das pontas dos patamares e 4,5 m ao lado dos lances.

## Planta v3: o paredão e o elevador (2026-11-21)

Pedido do usuário: as salas 5, 6 e 7 ficam diferentes das outras e cada uma dura a música inteira; a sala 7 é a do
elevador de carga na beira de um paredão. Desenho: `Design/Bosque/corte_v3.png` (corte) e `planta_v3.png` (planta,
`planta_v3.py`).

- **Ideias aprovadas:** 5 Pedreira de Cristal (veios que aceleram o tempo, quebrar baixa o multiplicador); 6 Templo dos
  Mineiros (defender a ampulheta da estátua enquanto recarrega, inimigo novo Roedor de Cristal que corre para ela);
  7 Elevador de carga (ligar a máquina; a plataforma sobe do fundo durante a música toda; os inimigos só tentam matar o
  jogador). Embaixo, uma trilha até a Clareira de Anéis.
- **Decisões (aprovadas pelo usuário):** o mapa cresce 150 m para o norte e a Clareira de Anéis vai 120 m para o norte,
  para a trilha de baixo ter uns 200 m e um momento próprio (cargas de cristal caídas do alto); na descida, perto do fim
  o cabo arrebenta e a plataforma cai os últimos 10 a 15 m com um baque e a tela tremendo, sem dano; a mata de baixo
  vista do alto ganha um tratamento (copas vistas de cima e a beira com mureta e pedras); os ajustes manuais da sala 7
  se perdem.
- **Como foi feito:** em vez de subir o sul 100 m, o norte desce 100 m (`k_Drop`): as alturas do alto ficam iguais e os
  ajustes manuais do sul continuam valendo (os do norte do paredão e da sala 8 se perdem). Os bosques de espécies
  continuam sorteados no tamanho antigo do mapa (`k_GroveDepth`), para as árvores do sul nascerem iguais. A Via começa
  a -100 m e o Arquipélago desce junto (o jogador só morre abaixo de -260 m: `WorldKillHeight`).

Etapas:

1. **Feita em código (2026-11-21, a gerar e conferir):** paredão (`HighSigned`/`LowMask`: três lances quase verticais
   com dois ressaltos e um talude ao pé, rocha no chão orgânico), chão de baixo a ~-100 m, sala 8 em (420, 1800), mapa de
   2010 m, trilha `Sala7_8` do pé do elevador (`k_LiftFoot`) até a sala 8, o Rio Oeste acabando na beira (`HighEnd`) e o
   `Rio_Baixo` saindo de um poço ao pé do paredão (`Below`) até a borda norte; esporos e oclusão para o chão de baixo.
   Por enquanto não há como descer (só com o F11): o elevador é a etapa 2.
2. **Feita em código (2026-11-21, a gerar e conferir):** sala 7 com o elevador de carga (`BosqueLift.cs`): torre de
   treliça de ferro no talude, ~24 m além da beira, do pé até a altura da sala, com tabuleiro, guarda-corpo, cavalete e a
   roda do cabo; ponte de treliça do fim do caminho `Sala7_Elevador` até o tabuleiro (sem parede invisível nessa faixa);
   escada de pedra do pé da torre até a trilha de baixo; a casa do guincho dentro da sala, a nordeste da avenida, com a
   alavanca, o tambor que gira e o cabo até a roda. Em jogo: ao entrar, a sala espera (mundo parado, sem domo; a aba diz
   "Ligue o guincho do elevador"); [G] na alavanca acorda a sala e a plataforma sobe do pé até o alto junto com a música
   da sala (`LiftObjective`, pela posição da fita: `TimeMusic.RoomTrack`; sem música, 161 s), com inimigos sem fim e a
   aba "Aguente até o elevador chegar" com os segundos que faltam; quando ela chega, os vivos morrem e a sala é limpa
   como as outras. Depois, em pé na plataforma, [G] desce (paredes invisíveis fecham a plataforma); a 12 m do chão o
   cabo arrebenta e ela cai o resto com um baque e a tela tremendo, sem dano (`CargoLift`). Sons em código
   (`LiftSounds`: motor, tranco, sino, cabo, baque). Peças novas e gerais: `RoomObjective` (objetivo próprio de uma sala,
   para as salas 5 e 6 também) e `InteractPrompt` (aviso "[G] ...").
3. Trilha de baixo com o momento das cargas caídas e a cachoeira grande do rio. **Cargas feitas em código (2026-11-21,
   a gerar e conferir):** `BosqueCargo.cs`, peça `Cargas_Cristal`, sorteio 5291: a um terço da trilha `Sala7_8`, 9 m à
   direita de quem desce, uma caçamba da linha de cabo antiga tombada e meio enterrada (carrinho do cabo amassado em
   cima), duas vagonetas reviradas e uma roda solta, caixotes partidos e tábuas, o cabo arrebentado serpenteando pelo
   chão e o cristal lilás espalhado em leque da boca dela até atravessar a trilha (touceiras cravadas com colisão fora da
   trilha, cacos deitados sem colisão), aceso (`Bosque_Cristal_Lilas`), com duas luzes lilases. A cachoeira ficou para
   depois de escolher como fazer (a da área inicial foi recusada). Cachoeira e água realista foram feitas e saíram no mesmo dia (2026-11-21, pedido do usuário): sem cachoeiras, rios com a água antiga.
4. Tratamento da vista do alto. **Feito em código (2026-11-21, a gerar e conferir):** `BosqueCanopy.cs`: cada árvore do chão de baixo ganha a copa vista de cima (disco deitado na altura da copa do sprite, pixel art pintada com as cores dele, shader `Icaro/CanopyTop`, que só aparece para quem olha de cima: da trilha de baixo não existe); além da floresta do fundo a mata continua em copas até a borda do mapa, e a parede preta de baixo fica abaixo delas; na beira, dos dois lados da ponte do elevador (30 m para cada lado), uma mureta de cantaria partida com pedras, e a mata recua ali para abrir a vista (peça `Mureta_Paredao`, sorteio 5307).


## Fenda 2→3 e as paredes pretas (2026-11-21)

Pedido do usuário: a fenda da passagem da sala 2 para a 3 tão funda que não se vê o fundo, mais larga, com a ponte mais longa e névoa embaixo; as laterais da fenda e do paredão da sala 7 (no alto e embaixo) sem fim à vista; tirar as paredes pretas só nessas duas áreas. O Rio Leste saiu (escolha do usuário). **Feito em código, a gerar e conferir:** `BosqueChasm.cs` (fenda de -150 m de fundo vinda de fora da borda leste e fechando ao norte, névoa em camadas `Icaro/ChasmMist`), `ZoneWeight` (sem parede preta e com a mata até a margem do mapa perto da fenda e do paredão), e a Via e o Arquipélago 100 m abaixo (o começo do desfiladeiro estava preso na altura 0).


## Elevador de cristal (2026-11-21)

O elevador de treliça, madeira e cabo foi recusado (a posição e a ponte ficaram). Escolha do usuário entre três ideias: a torre de ressonância (pilares de pedra lavrada com veios lilás, colunas-guia de liga, plataforma de pedra flutuando sobre um cristal com anéis de runas, altar com o cristal na sala 7 e um feixe até a coroa da torre); no fim da descida o cristal falha (pisca, racha e apaga) e a plataforma cai os últimos 12 m. **Feito em código, a gerar e conferir.**

## Templo dos Mineiros, sala 6 (2026-11-21)

O Templo Engolido foi refeito do zero (escolha do usuário: "refazer o templo inteiro"; os ajustes manuais da sala 6 se perdem). Igreja em cruz num pódio de 2,4 m: nave ao sul (fachada partida com portal e rosácea, arcadas, abóbada com um tramo inteiro, dois partidos e um caído), cruzeiro com quatro pilares, arcos, torre e cúpula com o rombo a sudeste, transeptos sem teto (o oeste com a rosácea em pé, o leste com ela caída no pátio, trilhos e uma vagoneta com cristal), abside com o altar das oferendas e escadarias nos quatro braços. Sob a cúpula, o guardião ajoelhado de ~9,6 m erguendo a ampulheta (escolha do usuário entre três esculturas; modelo do Blender `ArteFonte/Bosque/Templo/guardiao.py`, vidro e areia num filho `Ampulheta` para o objetivo acender e esvaziar). Código em `BosqueMinersTemple.cs`, sorteio próprio 5401; os sorteios das salas 7 e 8 mudaram uma vez. **Feito em código, a gerar e conferir.** O objetivo da sala (defender a ampulheta, Roedor de Cristal, barreira de areia) foi feito em código em 2026-11-23 (`HourglassObjective`), a gerar e conferir; a sala 5 também.


## Pedreira de Cristal, sala 5 (2026-11-21)
- Modo escolhido: "veios vivos". Veios de cristal brotam nas faces da pedreira; cada um aceso acelera o tempo, quebrá-lo a tiros baixa o multiplicador. Sobreviver até a música da sala acabar.
- Bicho escolhido: Carrapato de Cristal, em bando, corre para os veios quebrados e os reacende se não for morto a tempo.
- Feito em código: `BosqueQuarry.cs`, `CrystalVein`, `QuarryObjective`, `CarrapatoAI`. Falta gerar e conferir em jogo.
