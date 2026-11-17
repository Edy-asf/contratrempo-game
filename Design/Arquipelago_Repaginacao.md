# Arquipélago: repaginação (2026-11-16)

O Arquipélago é uma cidade de Kairós que afundou: cada fase é um pedaço dela. Planta: `Design/Arquipelago/planta_v1.png`
(gerada por `planta_v1.py`), aguardando aprovação.

## Decidido pelo usuário

| Sala | Fase | Decisão |
|---|---|---|
| 9 | Anel Partido | cresce (metades de ~110 x 90 m, mais um nível, segunda ponte no canal) |
| 10 | Enseada → **Bairro Inclinado** | troca: quarteirão inteiro afundado torto (~10°), ruas e casas inclinadas, telhados viram rampas e andares de cima passarelas |
| 11 | Ilha da Cratera → **Ilha Rachada** | troca: ilha alta partida em três pedaços inclinados, fendas, pontes naturais de rocha, torre caída atravessada |
| 12 | Farol | cresce (vila do faroleiro na praia, segunda torre partida com passarela, grutas no pé do penhasco) |
| 13 | Estaleiro → **Palácio Afogado** | troca: pátio de honra alagado (água rasa), galerias de dois andares, escadaria até o salão do trono sem teto, torres de canto partidas |
| 14 | Ilhotas → **Santuário dos Guardiões** | troca (eram ilhotas demais): claustro grande em volta de uma bacia alagada, anéis pequenos em pé girando devagar (ensaio do portal), corredores cobertos e terraços em cima |
| 15 | Cemitério de Anéis | fica; mais cobertura no meio (passarelas e ilha central) |
| 16 | Ponte Colossal | fica; o portal fica ~1,5 km mais longe e talvez ganhe um ou dois anéis maiores depois |

- Travessias de 150 a 250 m, sem inimigos, com risco de cair, um momento em cada.
- Ordem de trabalho: planta inteira aprovada antes do código; depois uma fase por vez.

## Implementado (2026-11-16, em código; ainda não gerado nem conferido em jogo)

Planta aprovada ("Está ótimo, pode começar"). Arquivos novos em `Assets/Icaro/Scripts/Editor/Arquipelago/`, partes do
`ArquipelagoBuilder` (partial), cada fase numa malha e num sorteio próprios:

- `ArquipelagoPhaseKit.cs`: áreas reservadas (`Reserve`/`IsReserved`: a cobertura sorteada, os tufos, as ruínas do mar
  e os gigantes de perto não entram nelas), spawns extras por arena (`AddSpawn`, testados antes das células), escada reta
  em qualquer direção com rampa invisível (`Stairs`), guarda-corpo de balaústres (`Railing`), laje (`Slab`), vão escuro
  (`Opening`) e anel em pé que gira (`RotatingRing`, objeto `AnelGirando_*` com `SlowRotation`, sem colisão).
- `ArquipelagoRoutes.cs`: as seis travessias longas (`BuildRoutes`), com dois tipos novos de ligação (recife e rua
  submersa) e um momento em cada: (1) mirante de runas e guardião afundado; (2) anel colossal em pé, partido no alto,
  por dentro do qual o caminho passa; (3) telhados afogados (era o recife com barcos de pedra, recusado em 2026-11-17); (4) a ponte comprida partida, com os vãos caídos;
  (5) a rua submersa entre fachadas afogadas; (6) a calçada até a rampa do Cemitério.
- `ArquipelagoBairro.cs` (sala 10, Bairro Inclinado): quarteirão de 22 x 40 m afundado torto (8°, sobe 5,6 m), fileiras
  de casas, telhados que viram rampas, o casarão com a passarela do alto da laje até o telhado dele, a casa vizinha
  desabada (rampa), a fonte e fachadas soltas.
- `ArquipelagoRachada.cs` (sala 11, Ilha Rachada): três fendas abertas até o mar (100°, 220° e 335°) e três pedaços em
  alturas diferentes (3, 4,5 e 6 m), pontes naturais de rocha, a torre caída atravessada sobre uma fenda, lascas de
  rocha nas beiras e ruínas inclinadas.
- `ArquipelagoPalacio.cs` (sala 13, Palácio Afogado): pátio de 60 x 48 m com o piso de lajes 0,5 m abaixo do mar,
  paredes de cantaria na beira, escada larga de entrada ao sul, fonte partida, estátuas tombadas e colunas afundando;
  galerias de dois andares em U (arcadas, piso a 6,5 m com guarda-corpo, trecho desabado de 3 m na ala sul para pular,
  escadas por fora na ponta norte das alas oeste e leste); escadaria monumental de 12 m até o pódio de 4,5 m; salão do
  trono sem teto (muros partidos, duas fileiras de colunas, estrado e trono), brecha nos fundos com a escada para a
  saída; quatro torres de canto partidas.
- `ArquipelagoSantuario.cs` (sala 14, Santuário dos Guardiões): bacia funda de 48 x 48 m, duas pontes até o pódio do
  meio com um anel de 8 m meio enterrado girando (passa-se por dentro), quatro guardiões afundados nos cantos; claustro
  em volta (colunata, muro de fundo com portas no meio de cada lado, terraço a 6 m com guarda-corpo, escadas por fora no
  sul e no norte); fora, quatro anéis menores girando em berços (os do sul e do norte de frente para o caminho),
  pedestais com estátuas partidas, muros e tambores de cobertura.
- `ArquipelagoGrowth.cs`: a segunda ponte do canal do Anel Partido; no Farol, a vila do faroleiro na praia oeste
  (casinhas, poço, varal, barco de pedra, muretas), a segunda torre partida no platô ligada à varanda do farol por uma
  passarela de pedra (o parapeito da varanda abre para ela; ângulo escolhido no `BuildLighthouse`, do lado oposto à
  chegada da escada) e até quatro grutas no paredão entre a praia e o platô.
- Cemitério: uma segunda passada de cobertura com sorteio próprio (tambores e blocos nos anéis, colunas e muros na ilha
  central).

Consequências: as peças e os ajustes manuais das fases trocadas (Enseada, Cratera, Estaleiro, Ilhotas) somem; a
cobertura sorteada, os tufos e as ruínas do mar mudam de lugar em todo o bioma (agora desviam das áreas reservadas).

## 2026-11-17: chão orgânico e torres da cidade

Pedido do usuário: tirar o quadriculado do solo e pôr torres novas. Escolhas: chão primeiro; todos os tipos (relógio, campanário, anéis, gêmeas, torre-casa, inclinada, vigia, aqueduto, toco oco); em todo canto (fases, ilhas avulsas, mar); feitas no Blender. Código em `ArquipelagoGround.cs` e `ArquipelagoTowers.cs`; modelos em `ArteFonte/Arquipelago/Torres/torres.py`. Ainda não gerado.


## 2026-11-17: Bairro detalhado, telhados afogados e ligação solta

- Bairro Inclinado: casas e construções feitas no Blender (`ArteFonte/Arquipelago/Bairro/bairro.py`): seis casas (duas inteiras de 2 e 3 andares, a estreita com escada de fora, a larga, a aberta com escada por dentro e a partida), mercado coberto, termas de cúpula, templo do bairro e arco da rua; lampiões, estátua, bancos, escombros e telhas; lajes reais na rua inclinada, bueiros, escadaria pública com patamar e calçamento em anéis na pracinha. Escolhas do usuário: casas de 2 e 3 andares, mercado, termas, templo e arco; calçada e meio-fio, lampiões e estátuas, escombros e telhas, escadas públicas; feito no Blender.
- Travessia 3: os barcos de pedra saíram; no lugar, telhados afogados (escolha do usuário entre telhados, muralha do porto, aqueduto e colunata).
- Depois do Farol, uma ponte do caminho parava numa ilha avulsa que ficava na linha entre duas ilhotas; o `EdgePoints` agora só liga à ilha de destino e as ilhas avulsas ficam longe das linhas do caminho.

## 2026-11-17: Ponte Colossal e templo do portal detalhados

- Escolhas do usuário: na ponte, estrutura mais rica, desgaste e ruína e o chão bem mais trabalhado, com runas detalhadas encravadas; no templo, escadaria monumental, faces dos degraus e topo do templo (não quis o berço do portal nem estátuas e marcos ao longo da ponte).
- Feito em `ArquipelagoBridgeDetail.cs` com sorteios próprios: tímpanos, arquivoltas, óculos, cornija com mísulas e quebra-mares; runas de Kairós em faixas, onze medalhões de 8,6 m (mostrador às 11h58, ampulheta, eclipse), faixas transversais e losangos; lajes levantadas, parapeito caído com barreira invisível, cornija caída no mar; banzos em degraus com guardiões de Kairós na escadaria; pilastras, arcadas cegas, nichos com guardiões e friso de runas nas faces dos degraus; arquitraves, pórticos com frontão, medalhões e braseiros no alto.
- Os arcos da ponte desciam do centro e ficavam enterrados (normal do `RichRing` virada); corrigido.

## Ajustes de 2026-11-17 (depois da conferência do usuário)

- O canal do Anel Partido passou de ~14 m para ~30 m (`k_ChannelHalfWidth` 7,5) e as fendas da Ilha Rachada de ~5 m
  para ~11 m (poço do meio de 5 células); as metades e os pedaços quase se encostavam.
- A primeira ilhota depois da praia ficou menor (2,6 x 2,3 células) e a praia recua até 4 células na frente dela.
