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

## 7. Música

- [x] Título e menu: "Endpoint" (2026-11-20, no lugar da "The End of Time and Space"; dois pianos, cordas e harpa,
  inspirada em "The Fire Is Gone"; `MenuMusic`, ainda a conferir em jogo).
- [x] Chefe do Bosque (Pé-de-Musgo): drum'n'bass em trechos, adaptativa pelo `BossMusic`, com a troca de fase animada e o ataque de volta na batida (2026-11-20; ainda a conferir em jogo).
- Bosque: as duas faixas escolhidas (a 4i e a 6e Riff C, em `D:\MusicaTools\faixas\bosque`) ainda não entraram no jogo.
- Faixas em laço com o BPM para o `TimeMusic` (`MusicSettings.Tracks`): Bosque, Arquipélago, Picos, chefes e, talvez,
  uma faixa baixa para o mundo congelado. A Faixa 2 (92 BPM, Fá# menor) espera a opinião do usuário; as músicas do
  grupo em `ArteFonte/Musica` podem ser remixadas (ferramentas em `D:\MusicaTools`).
- Em aberto: compostas pelo grupo ou faixas CC0/CC-BY (registrar no `CREDITOS.md`).
