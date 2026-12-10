# Trailer (90 s)

Estrutura aprovada pelo usuário em 2026-12-07. Mistério: nada é explicado, o Ícaro não sabe por que está ali.
Sem narração (o Ícaro não tem voz): só música e frases curtas na tela. Sem o Ser (ainda não tem visual). Sem
sobrevoos (o mapa não foi feito para ser visto voando): só os pontos mais bonitos e detalhados, câmera parada ou com
movimento curto e lento. Sem o Retorno como transição: cortes normais no ritmo da música. Gameplay simulada por
código (jogador roteirizado + inimigos coreografados) e gravada quadro a quadro; a edição é feita com ffmpeg.

## Estrutura

| Tempo | Bloco | Planos |
|---|---|---|
| 0–6 s | Terminal | Tela preta, o terminal ligando em texto seco. |
| 6–16 s | A queda (curta) | Os momentos fortes da cutscene da cápsula: céu, fogo, impacto. |
| 16–30 s | O despertar | Como o começo da gameplay: a câmera do robô liga, ele se levanta, olha a fumaça da cápsula e os detalhes da cratera; o tempo para bem na frente dele (fumaça e partículas suspensas). |
| 30–42 s | Os lugares | Templo dos Mineiros (sala 6 do Bosque); vista do Arquipélago do alto da escadaria do Peregrino; a curva logo depois da caverna do segundo portal dos Picos (para as Vilas do Alto e Archen Kaedra). Frases curtas entre eles. |
| 42–48 s | A regra | O domo sobe, o multiplicador começa a correr, a música entra. |
| 48–76 s | Combate | Gameplay simulada no ritmo da música, com as habilidades, intercalada com pontos detalhados dos mapas (Kairós afundada, Ponte Colossal, Archen Kaedra). |
| 76–84 s | Ameaça | Pé-de-Musgo, cristal lilás pulsando. |
| 84–90 s | Final | A transição do eclipse e o nome CONTRATEMPO, sem frase. |

## Etapas

1. Prova de qualidade: modo trailer, gravação quadro a quadro, ffmpeg (`D:\MusicaTools\video`), um plano de teste
   (vista do Arquipélago) gravado e editado.
2. Prova da gameplay simulada: um plano da Singularidade puxando um grupo.
3. Todos os planos (~25–30), depois de terminar os efeitos que aparecem (holograma do Eco, rachaduras do Pisão).
4. Música do trailer.
5. Edição, versões com as notas do usuário, final com o eclipse.

## Como gravar

- Planos em `Scripts/Trailer/TrailerShots.cs` (`TrailerShot`: cena, âncora pelo nome, duração, câmera de `From` a
  `To` relativa à âncora). Gravador: `TrailerRecorder` (Play, jogador fora do caminho, câmera do jogador renderizada
  numa textura 1920x1080 a 60 fps fixos via `Time.captureFramerate`).
- No Editor: "Ícaro > Trailer > Prévia/Gravar o plano de teste". Em batch (Unity fechada): escrever
  `Trailer/pedido.txt` e rodar `Unity.exe -batchmode -projectPath <projeto> -executeMethod
  Icaro.EditorTools.TrailerBatch.Run` (ver `Editor/TrailerBatch.cs`).
- Saídas fora do git em `Trailer/` na raiz: `Previas/` (quadros soltos e candidatos de enquadramento),
  `Capturas/<plano>/` (todos os quadros), `feito.txt` (resultado).

## Gameplay simulada (etapa 2, 2026-12-07)

- `TrailerPlay` (jogador roteirizado): `At(x, z)` relativo à âncora e ao `Heading`, `Teleport`, `Spawn` (inimigos de
  verdade, entram em `AimAssist.ExtraTargets` para as habilidades os enxergarem fora de uma sala), `Fight`, `WalkTo`,
  `Look` (mira amortecida com balanço de mão), `NearestAhead` (só inimigos num cone à frente), `Fire` (gatilho
  `PlayerInputHandler.ScriptedFire`: recuo, som e clarão do jogo), `Ability` (sem recarga) e `StartRecording`.
- O jogador fica intocável (camada Ignore Raycast): os tiros dos inimigos passam reto, sem tremor nem respingo na
  câmera. As salas não começam sozinhas (gatilhos desligados); o roteiro chama os inimigos e a luta.
- A gravação de gameplay usa a pilha de câmeras inteira (mundo + arma) renderizada na textura no fim de cada quadro.
- Lições do plano da Singularidade: grupo a 7–10 m (mais longe some, mais perto toma a tela); lugar aberto (na
  ravina os blocos tapavam o grupo); lançar a habilidade logo no começo, com o grupo ainda junto; sem Predador (o
  aviso laranja cobre a tela) nem Cascudos (chegam em cima do jogador em 1,5 s).
- Versão 2 (pedido do usuário, 2026-12-07: "muito robótica"): o jogador roteirizado usa o movimento de verdade por
  um controle virtual do Input System (analógico, correr, pular, agachar/deslizar; `PlayerInputHandler.ScriptedInput`
  aceita a entrada sem o cursor travado) e `PlayerDash.TryDash`; corre 50% mais rápido (`PlayerStats.ScaleBaseSpeed`);
  a mira gira com tempo de virada por alvo (`Look(alvo, 0,07)` = virada rápida) por cima do recuo da arma;
  `Emerge` faz o inimigo sair do chão como nas salas; `LogMap` (plano "mapa") escreve no log o mapa de obstáculos do
  lugar para montar o roteiro. Plano "combate" na Clareira da Queda (faixa limpa x -1..9, z -22..10).
- Correção de jogo: o tiro saía fora do cano quando a câmera renderiza numa textura de outro tamanho
  (`WeaponSpriteHUD.AlignMuzzle` passou a usar coordenadas de viewport).
- Lições: Orbes vão para cima do jogador e tomam a tela (no trailer com vida 0,04, caem com um tiro); vida dos outros
  em 35%; deslize a 20+ m/s atravessa a arena, então grupos a 14 m ou mais.

## Música (2026-12-08)
Recusadas: a "Endpoint" inteira (calma demais) e as emendas de duas músicas (o usuário não quer misturar faixas).
Decisão: **uma música nova só para o trailer, que entra depois do despertar** (trailer 30 s); calmos só os lugares e o
final. v1: `D:/MusicaTools/faixas/trailer/trailer_tema.py` → `Trailer/Musica/Trailer_Tema_v1.wav` (prévia com a linha
do tempo em `previa_Trailer_Tema_v1.mp4`). 174 BPM, 4/4, Fá menor, compasso de 1,379 s; tempo do trailer = 30 s +
tempo da música. Identidade: o relógio (tique-taque em semínimas nos lugares, colcheias e semicolcheias quando o domo
sobe, chimbal no combate, para no nome). Seções em compassos: 0–7 lugares (30–41 s), 8–11 a regra (41–46,5 s; corte seco
no último tempo), 12–27 combate (46,5–68,6 s; drum'n'bass, reese, guitarra, o tema no lead de serra), 28–31 ápice
(68,6–74,1 s), 32–35 ameaça (74,1–79,7 s; meio tempo, Fá–Sol bemol, coro), 36–39 eclipse (79,7–85,2 s), 40 o nome
CONTRATEMPO (85,2 s; o relógio para, acorde final até ~92,7 s). Habilidades do trailer (pedido do usuário): Retorno,
Fôlego, Singularidade, Disco, Pisão e Eco (sem a Égide, a Sobrecarga e o Canhão).
**A v1 foi recusada pelo usuário (2026-12-08: "ficou péssimo"). A música ficou para depois dos planos;** o corte v1
sai sem som e a música será refeita para ele.

## Planos das habilidades e das armas (2026-12-08)

- Habilidades (Clareira da Queda): `retorno`, `folego`, `singularidade`, `disco`, `pisao`, `eco` (sem a Égide, a
  Sobrecarga e o Canhão, pedido do usuário). Armas no Arquipélago (pedido do usuário): `akimbos_bairro` (Ion akimbos,
  Bairro Inclinado), `escopeta_anel` (Liberdade, Anel Partido), `escopeta_ponte` (Liberdade, Ponte Colossal de frente
  para o portal) e `akimbos_cemiterio` (Ion akimbos, Cemitério de Anéis). Revisão: `Trailer/Planos/planos_habilidades_armas_v1.mp4`.
- O Retorno funciona fora de uma sala: `IRewindArena` (a `RoomManager` e o `TrailerPlay` implementam;
  `TimeRewind.ExtraArena`). `TrailerPlay.HurtPlayer` dá um golpe de verdade no jogador (o gravador o deixa invencível;
  só esse golpe passa), para o aviso vermelho antes de voltar.
- `TrailerPlay.Weapon("Arma_...")` põe a arma na mão; `TrailerPlay.Settle(raio, meia largura, atrás, à frente, giro
  preferido)` acha sozinho um trecho livre no NavMesh perto da âncora (o chão de verdade debaixo de cada ponto) e passa
  a contar dele, para lugares que não dá para ver antes de gravar.
- Lições: na inclinação do `LookYaw`, positivo é para baixo; nos planos de arma, andar com `RunTo` até pontos dentro do
  trecho e sem a corrida (correndo 50% mais rápido o jogador sai do trecho e bate em parede); a âncora do Anel Partido
  fica sobre o canal (sem chão embaixo). Gravar só com a Unity fechada (o batch não abre o projeto com o Editor aberto).

## Abertura, lugares, regra, ameaça, final e o corte v1 (2026-12-08)
- Abertura inteira (`abertura`, `Opening = true`, Via_Grade sem âncora): o gravador chama `IntroSequence.Play(true)`
  (cápsula, terminal, câmera ligando) e, quando ela acaba, começa o roteiro `Awakening` (olha a fumaça da cápsula, vira
  e volta; o `OpeningTimeRun` congela o mundo uns 10 s depois). A interface (telas por cima) vai para uma câmera
  própria numa textura transparente (`ConvertCanvases`), juntada por cima do mundo na CPU (`Compose`); dividir a mesma
  textura deixava quadros azuis. Linha do tempo da captura: cápsula 0–15 s, terminal 15–35 s, despertar 36–53 s, mundo
  parado depois. `TrailerRecorder.ScreenWidth/ScreenHeight` dão o tamanho do quadro gravado para a cápsula, a abertura
  e o título (no batch a tela é 640x480).
- Título (`titulo`, `TitleScreen = true`): `GameMenus.ShowTitleScreen()` e `TitleWordmark.HidePrompt` (sem o
  "pressione qualquer tecla"). O gravador desliga o contador de FPS (`GameSettings.ShowFps = false`, sem salvar).
- Lugares: `templo` (fachada do Templo dos Mineiros, câmera alta se aproximando), `arquipelago_vista` e `picos_curva`
  (logo depois da boca do túnel da caverna do portal, em (-440, 262, -4995) no mundo; a câmera anda para o leste com a
  cidade ao fundo).
- Salas de verdade (`LiveRooms = true`: os gatilhos das salas ficam ligados) com o visor (`ShowHud = true`): `regra`
  (entra na Clareira da Queda, o domo sobe, a faixa da sala, o multiplicador correndo e caindo no abate) e `ameaca`
  (Clareira de Anéis, o Pé-de-Musgo com a barra de chefe; o jogador cai no mar uns 8 s depois de entrar, então o corte
  usa de 10 s em diante). O visor é um canvas no espaço do mundo preso à câmera da arma e não aparecia com ela só na
  pilha da câmera principal renderizando numa textura: com `ShowHud` a câmera da arma vira câmera própria numa textura
  transparente juntada por cima (`SplitWeaponCamera`). `TrailerPlay.LogHud()` escreve o estado do visor no log.
- Corte v1 sem som: `Trailer/Planos/corte_v1.mp4` (1080p 60 fps) e `corte_v1_leve.mp4` (720p 30 fps), montado por
  `Trailer/montar.py` (lista de trechos: plano, início, duração, fades; cada trecho vira um mp4 e o ffmpeg emenda).
  0–6 terminal, 6–16 queda, 16–30 despertar e o tempo parando, 30–42 Templo/Arquipélago/Picos, 42–48 a regra,
  48–76 combate (combate, Retorno, akimbos no Bairro, Pisão, escopeta no Anel, Fôlego, akimbos no Cemitério,
  Singularidade, escopeta na Ponte, Eco, Disco), 76–84 o Pé-de-Musgo, 84–90 eclipse e CONTRATEMPO.
- O usuário vai gravar a gameplay dele; os trechos dele entram por cima dos meus no corte final.
- **O corte v1 foi recusado pelo usuário (2026-12-08: "ficou péssimo").** A gameplay simulada foi abandonada; o usuário
  vai gravar todo o material, e o trabalho aqui passa a ser editar o que ele gravar e fazer a música.
