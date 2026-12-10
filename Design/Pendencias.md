# Pendências do jogo (anotado em 2026-11-17)

Lista do que falta, pedida pelo usuário. Ordem combinada: primeiro o visual novo do ÍCARO-9, depois a arte do menu e a
HUD do menu (com a tela da retícula), depois NPCs, inimigos e música.

## 1. Visual novo do ÍCARO-9 (antes da arte do menu)

- Um cristal no meio do peito.
- Algo que lembre asas, como o V1 do ULTRAKILL (só como inspiração: a forma geral, sem copiar o desenho).
- Hoje o Ícaro aparece pouco: a mão e o braço robóticos nos sprites das armas (`WeaponSpritePainter`), os textos da
  abertura e o nome nos menus. Ainda não há um desenho dele inteiro.
- Em aberto: a cor do cristal (lilás, como o Artefato e o cristal das minas, ou ciano, como o núcleo temporal), se as
  "asas" são aletas ou placas nas costas ou uma peça que abre, e onde o visual novo aparece no jogo (menu, cutscene,
  sombra, reflexo, mão das armas).

## 2. Arte nova do menu

- Uma arte nova na frente do menu principal, com o ÍCARO-9 no visual novo. Por isso o visual dele vem primeiro.
- 2026-11-18: o logotipo em pixel art e o fundo da cápsula foram recusados; a tela de início virou só o nome
  CONTRATEMPO branco de traço fino, sem animação, com o último O sendo o eclipse, sobre um céu em pixels com o sol
  eclipsado e Kairós na lateral (`TitleWordmark`, `TitleSkyBackdrop`; ainda a conferir em jogo). Falta a tela nova das
  opções e a transição para ela (por enquanto entram as faixas de antes), e decidir onde o ÍCARO-9 aparece no menu
  quando a arte dele estiver pronta.

## 3. Melhorar a HUD do menu

- Melhorar o menu em si (`GameMenus`, `MenuKit`, `MenuArt`): faixas, painéis, transições e organização. Falta o
  usuário dizer o que mais incomoda hoje.
- [x] 2026-11-19: menu principal em lista sob o título e todas as outras telas (Jogar, Configurações, Bestiário,
  Arsenal, Créditos, Pausa e Morte) nas letras finas do título, sem vidro nem faixas (`ThinText`). A conferir em jogo.

## 4. Configurações da retícula (aba nova nas Configurações)

- Protótipo feito em 2026-11-18 (ainda a conferir em jogo): aba Mira com a mira assistida ligada ou não, estilo (colchetes do
  Ícaro, cruz, cruz em T, círculo, só o ponto), cor, opacidade, comprimento, espessura, espaço/raio, ponto e
  tamanho, contorno e detecção de inimigos (âmbar com alvo, com ou sem assistência), com a prévia ao lado (fundo escuro, claro e ampliada 4x). Os colchetes
  viraram um dos estilos. Falta: misturar mais de um tipo ao mesmo tempo (ex.: cruz e círculo), retícula
  abrindo com o recuo, predefinições prontas e a prévia sobre uma imagem do jogo.

- Uma parte do menu de configurações só para o visual da retícula (a mira), com várias opções:
  - tipos: ponto, setas, círculo, cruz etc., podendo misturar um ou mais tipos ao mesmo tempo;
  - tamanho de cada um, para mais ou para menos;
  - cor.
- Notas para implementar:
  - salvar em `GameSettings` (PlayerPrefs), como as outras opções, com "Restaurar padrão" da aba;
  - mostrar uma prévia da retícula na própria tela, sobre um fundo do jogo;
  - hoje a mira são os colchetes da assistência de mira (`AimAssistHUD`, que crescem e ficam âmbar com alvo) no
    lugar da mira por sprite do Microgame. Falta decidir com o usuário se a retícula nova substitui os colchetes,
    convive com eles ou vira mais um tipo da lista.
  - ideias de opções extras para sugerir: espessura, contorno, opacidade, espaço no meio, retícula abrindo com o
    recuo ou a dispersão (`AimRecoil`), cor mudando sobre um inimigo, predefinições prontas.

## 5. NPCs

- Desenhar o Arquiteto e o Oren (pixel art, mesmo padrão do Peregrino, do Méton e do Condutor).
- Pôr os NPCs nos mapas (hoje só os atalhos de teste e o Méton, que surge sozinho).
- Eventos sem ninguém escutando: `chefe_secreto` (boss do Oren) e `apontar_portoes`.

## 6. Inimigos

- Arquipélago: inimigos próprios (hoje usa os do Bosque) e o chefe da Ponte Colossal (hoje o Sapo Rei provisório).
- Picos: inimigos das salas (hoje sem inimigos, por decisão do usuário) e rever o Oráculo.
- Oren, o boss opcional do Bairro Voador.
- Dragão de Magma ainda em 3D (a Cratera deve sair).

- [x] Roedor de Cristal e a ampulheta da sala 6 do Bosque (2026-11-23, em código; falta gerar e conferir em jogo).
- [x] Salas 5 (veios explosivos, Roedor e Carrapato caçando), 6 (esperar a música, com o Golem) e 7 (Golem Ancião) revistas em 2026-11-25; falta gerar e conferir.
- [x] Golem Ancião com visual próprio (pedra escura rachada, cristal lilás) e chuva de cristais (2026-11-25); falta desenhar os sprites, gerar o prefab e conferir em jogo.
- [x] Sem limite de dano por golpe para todos os inimigos (2026-11-25); conferir se o jogo ficou justo.

## 6b. Habilidades

- [x] 2026-11-26: sete habilidades de combate novas (Singularidade, Disco de Caça, Sobrecarga, Canhão de Plasma, Pisão
  Sísmico, Égide, Eco Holográfico), à venda na loja e no menu de teste. Falta conferir em jogo cada uma, os números,
  a arte em pixel (esfera, disco, plasma, explosões, anel, holograma e ícones) e os sons (por enquanto reaproveitados
  dos inimigos e do elevador; sons próprios a fazer).
- [x] 2026-11-27: efeitos e sons das habilidades refeitos em 3D com textura em pixel (`Scripts/Fx`): disco de metal
  de verdade com lâminas e anel aceso, Singularidade (núcleo escuro, anéis de acreção, redemoinho, colapso), Canhão de
  Plasma (carga na mão, esfera com rastro, explosão grande com onda), Pisão (rastro do mergulho, onda no chão),
  Égide (escudo de hexágonos na borda da tela, onda em cada golpe barrado), Sobrecarga (arcos na arma, estalo nos
  acertos), Eco (emissor, varredura, dissolução em pixels); sons próprios (bases Kenney CC0 processadas em
  `ArteFonte/Sons/gerar_sons.py`), sem os "plins" agudos. Também trocados: impacto dos tiros do jogador por
  superfície, morte dos inimigos, tiros, morteiros e pisões dos inimigos e do Pé-de-Musgo. Falta conferir tudo em
  jogo e ajustar cores, tamanhos e volumes.
- [x] 2026-11-28: aviso de dano rápido (`RewindHint`) refeito só como visual forte (borda vermelha pulsando, sem dica escrita nem som); falta conferir em jogo o limiar (30% da vida em 4 s) e a força da borda.
- [x] 2026-12-03: sala de testes (`Sala_Testes`, menu "Ícaro > Sala de testes", painel F12 com habilidades, jogador, inimigos, chefes, tempo e efeitos); falta gerar a cena e conferir em jogo, principalmente os chefes fora de uma sala de verdade.
- [ ] 2026-12-07: trailer de 90 s (`Design/Trailer.md`): etapas 1 e 2 feitas (gravação quadro a quadro, ffmpeg, plano do Arquipélago, gameplay simulada com a Singularidade); faltam os outros planos, a música e a edição.
- [x] 2026-11-27: loja do Méton com 3 habilidades à venda (escolha da tecla quando as duas estão ocupadas), Matriz tradutora a 80, cartas e armas mais caras e a tela em grupos (cartas; armas, habilidades e serviços); falta conferir em jogo a disposição e se as Cronitas da sala 3 pagam a Matriz.
- [x] 2026-12-08: soco com parry (tecla V, `PlayerMelee`): braço esquerdo no estilo do soco do ULTRAKILL, rebate os tiros dos inimigos e dos chefes de volta para a mira. Desenho único do soco esticado (`Maos/soco_estendido.png`) com o movimento todo por código; falta conferir em jogo os números, a janela do parry e a congelada.
- Falta a tela de troca entre os espaços e o inventário de habilidades (`PlayerAbilities.Swap`, na transição de biomas).

## 7. Música

- [x] Título e menu: "Endpoint" (2026-11-20, no lugar da "The End of Time and Space"; dois pianos, cordas e harpa,
  inspirada em "The Fire Is Gone"; `MenuMusic`, ainda a conferir em jogo).
- [x] Chefe do Bosque (Pé-de-Musgo): drum'n'bass em trechos, adaptativa pelo `BossMusic`, com a troca de fase animada e o ataque de volta na batida (2026-11-20; ainda a conferir em jogo).
- Bosque: as duas faixas escolhidas (a 4i e a 6e Riff C, em `D:\MusicaTools\faixas\bosque`) ainda não entraram no jogo.
- Faixas em laço com o BPM para o `TimeMusic` (`MusicSettings.Tracks`): Bosque, Arquipélago, Picos, chefes e, talvez,
  uma faixa baixa para o mundo congelado. A Faixa 2 (92 BPM, Fá# menor) espera a opinião do usuário; as músicas do
  grupo em `ArteFonte/Musica` podem ser remixadas (ferramentas em `D:\MusicaTools`).
- Em aberto: compostas pelo grupo ou faixas CC0/CC-BY (registrar no `CREDITOS.md`).
- [x] Fenda do Bosque prolongada até o paredão da sala 7 e com curva a leste; árvores fora da beira (2026-11-26); falta gerar e conferir.
- [ ] 2026-12-07: mão das habilidades (`AbilityHand`): feita com a arte do usuário (`Resources/Maos/palma.png`, fundo verde recortado); Disco de Caça feito (arremesso e pegada, desenhos do usuário); falta conferir no jogo.
- [x] 2026-12-08: rampas invisíveis das escadas revistas em todos os mapas (`StairScan`, menu "Ícaro > Diagnóstico > Escadas sem rampa"). Corrigidas as que ficavam um espelho abaixo das quinas (escadaria do penhasco do Bosque, becos de Archen Kaedra, `StairBridge` das Vilas do Alto, degraus flutuantes da ilha suspensa); falta gerar a Via e os Picos e rodar a varredura de novo. Fachada da basílica e Bairro Voador vêm de modelo/layout e não foram medidos (a cena salva dos Picos é de 16/11).
- [x] 2026-12-08: lajes do chão das salas 6 (pátio e pódio do templo) e 7 (avenida) sem colisão (`_Ladrilhos` de cada peça); falta gerar e conferir.
- [x] 2026-12-08: elevador da transição 7→8 sem o efeito de quebrar (`CargoLift.BreaksOnDescent` desligado); desce e sobe normalmente. Falta conferir no jogo.
- [ ] 2026-12-08: Mariposa e Carrapato maiores (`BodyScale` 1,5 e 1,6 nas fichas) e voo novo da Mariposa (órbita lenta num sentido, para no ar ao atirar, a 18–24 m). Falta testar no jogo (plano de teste "pequenos" no `TrailerShots`).
- [ ] 2026-12-08: tiro da Flor-canhão refeito (veneno verde-neon fraco, 25 m/s, leque de 3, aparável). Falta testar no jogo; som próprio de cuspe ainda a gerar (hoje usa o da Mariposa mais grave).
- [ ] 2026-12-08: Golem Ancião com o dobro da vida (5200) e laser em rajada de 5 tiros a cada 2 s (`GolemDefinition.LaserBurst`), recarga de 9 s. Falta testar no jogo e ver se o dano da rajada (5 x 55) não fica pesado demais.
- [ ] 2026-12-09: efeitos do elevador da sala 7 (feixes altar → coroa → plataforma feitos em jogo, seguindo o altar movido) e da ampulheta da sala 6 (areia enchendo de verdade, pulsos a cada quarto, poeira em espiral). Falta testar no jogo; conferir se a areia nova cabe dentro do vidro do guardião.
- [ ] 2026-12-09: morte nova do ÍCARO-9 (queda da câmera, rachadura, pane do visor e do terminal, monitor desligando, relatório de falha em terminal, R reinicia). Falta testar no jogo; ideia guardada: rebobinar o tempo ao voltar ao checkpoint.
- [ ] 2026-12-09: símbolo de Kairós (eclipse + relógio rachado) no visor, no abate, no Retorno de Kairós e no ícone; lascas do abate voando até o visor, sequência de abates, âmbar com o bônus, símbolo grande no último abate. Falta conferir no jogo.
