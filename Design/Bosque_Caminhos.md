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
