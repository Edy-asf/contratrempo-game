# ÍCARO — FPS roguelike em Unity

## O jogo
FPS em primeira pessoa (nome na tela de título: CONTRATEMPO). ÍCARO-9, um autômato forjado pelos descendentes dos que fugiram de Kairós, cai no planeta e segue a Via Aeônida (mapa linear) até a Basílica de Archen Kaedra, para destruir o Ser que se fundiu ao Artefato de cristal e estilhaçou o tempo. A história do grupo (2026-11-15) está em `Design/Historia_Ate_Agora.txt`: o sol morrendo, o cristal lilás das minas, o Projeto Eternidade, os Corrompidos e a doença do cristal que deixou os NPCs imortais; final único, derrotar o Ser. O tempo do planeta acelera em relação ao jogador durante as lutas; matar inimigos faz o tempo voltar (jogo agressivo); fora das lutas o mundo fica congelado em 1,0x.

## Ambiente
- Unity 6.6 (6000.6.0f1), C#, Windows 10.
- Base: template FPS Microgame (movimento, câmera, armas, vida e inimigos já existem).
- Música e ferramentas de áudio ficam em `D:\MusicaTools` (nunca instalar nada no C:). Princípios das faixas em `Design/Musica.md`.

## Como trabalhar neste projeto
- Responder em português. Antes de começar qualquer tarefa, reler este arquivo (pedido do usuário).
- Antes de criar um sistema novo, verificar o que já existe em `Assets/FPS/Scripts/` e em `Assets/Icaro/Scripts/` e estender em vez de duplicar.
- Evitar editar os scripts originais do Microgame; preferir componentes novos que se somam a eles. Exceções já feitas: `WeaponController.ProjectileFactory` (fábrica opcional de projéteis, usada pelo `ProjectileSpawner` para o pool) e `PlayerInputHandler.ScriptedFire`/`ScriptedInput` (gatilho e entrada roteirizados do trailer, `TrailerPlay`).
- Scripts novos em `Assets/Icaro/Scripts/`, prefabs em `Assets/Icaro/Prefabs/`, cenas em `Assets/Icaro/Scenes/`. Um script por arquivo, nome da classe igual ao do arquivo (PascalCase).
- O Microgame usa Assembly Definitions (fps.Game, fps.Gameplay, fps.AI, fps.UI), que não enxergam scripts soltos em Assembly-CSharp. Se um script do Microgame precisar de um script novo, criar uma assembly própria (ex.: `Icaro.asmdef`) e ajustar as referências.
- Nunca editar nem apagar arquivos `.meta` à mão.
- Depois de cada mudança, dizer o que precisa ser feito no Editor (componentes, campos do Inspector, menus a rodar), porque o Editor não é acessível pelo terminal.
- O que falta no jogo fica em `Design/Pendencias.md`; marcar lá o que for feito.
- Documentação detalhada de tudo o que já existe fica em `Design/Referencia/` (ver a tabela no fim). Ler o arquivo do assunto antes de mexer nele e atualizá-lo depois; aqui fica só o resumo.
- Cenas geradas por código: não mudar a ordem dos sorteios nem os nomes das peças sem necessidade (os ajustes manuais do usuário dependem deles; ver Ajustes manuais).

## Skills obrigatórias
Antes de qualquer tarefa de modelagem, materiais, UI, áudio, sprites ou composição de cena, verificar se uma skill se aplica e usá-la. Nunca fazer direto sem checar.
- Blender / 3D: **blender-image-to-3d** (sempre que houver imagem de referência para um asset 3D), **hard-surface** (arquitetura, painéis, bevels), **environment-artist** (composição, layout, instancing, orçamento de polígonos), **blender-3d-modeling** (geração procedural, bmesh, repetição), **blender-sculpting** (formas orgânicas, terreno), **materials** (PBR, shaders), **blender-uv-texturing** e **uv-workflow** (UVs, bake, texel density).
- Unity: **tools-unity-cinemachine** (câmeras, cutscenes), **tools-unity-gameplay-ability-system** (combate, habilidades, status), **tools-unity-wwise** (áudio avançado, mixing), **tools-unity-ugui** (uGUI), **tools-unity-addressables**, **tools-unity-animation**, **tools-unity-navmesh**, **tools-unity-physics**, **tools-unity-vcontainer**, **tools-unity-unitask**, **tools-unity-state-machine**, **tools-unity-behavior-designer**, **tools-unity-profiling**, **tools-unity-sentry**, **tools-unity-test-framework**, **tools-unity-object-pooling**, **tools-unity-flowcanvas**, **tools-unity-memorypack**, **tools-unity-scriptable-objects**, **tools-unity-primetween**, **eng-unity-mobile-optimization**, cada uma sempre que o assunto dela aparecer.
- 2D / UI / áudio: **game-ui-ux** (HUD, menus, overlays, input), **pixel-art-sprites** (sprites, pixel art, quadros), **game-audio** (sound design, música, SFX).

## Assets externos
- Só CC0 ou CC-BY de fontes conhecidas (Poly Haven, Poly Pizza, Kenney, Quaternius, Asset Store). Registrar nome, fonte, autor e licença em `Assets/Icaro/CREDITOS.md`.
- Converter materiais para URP/Lit e conferir a escala (Ícaro tem 2,0 m, olhos a 1,8 m). Organizar em `Assets/Icaro/Models`, `Textures` e `Materials`.

## Estilo visual
- Direção de arte ainda em aberto. Na prática: cenários modelados (código e Blender) com texturas em pixel art de 16 px/m, e inimigos, chefes, NPCs, armas e cenário miúdo (árvores, plantas, chamas) em sprites de pixel art desenhados em código, estilo Doom. Efeitos (habilidades, explosões, impactos, mortes, tiros dos inimigos) desde 2026-11-27 em 3D com volume, movimento e luz, mas com texturas em pixel de bordas duras e degraus (`Scripts/Fx`: `FxLibrary`, `FxSystem`, `FxShell`, `FxLights`; sons em `Resources/Sons`, gerados por `ArteFonte/Sons/gerar_sons.py`). Não misturar estilos.
- Ambiente: floresta alienígena escura e úmida, bioluminescência ciano e âmbar, névoa densa. Paletas: Bosque verde-azulado com âmbar; Arquipélago (cidade de Kairós afundada) verde escuro; Picos neve, eclipse laranja, cristal lilás e gótico com tecnologia.
- Preferências fixas do usuário estão na memória (sem objetos flutuando, sem faces coplanares, uma textura por construção, estrago no lado visível, etc.).

## Regras do jogo (valem para todo código novo)
Detalhes, nomes de campos e o histórico em `Design/Referencia/Sistemas.md`.
- Multiplicador de tempo: `min(1 + t/20, 6)` (+1,0x a cada 20 s de luta, teto 6x). Só anda durante a luta (`TimeManager.Running`); fora dela o mundo fica congelado (`KairosClock`, `WorldFreeze`). Cada abate tira a vida da ficha do inimigo / `HealthPerStep` (2000), x1,25 a partir de 1,5x e x2 a partir de 2,0x (`KillBonus`); chefes por fatias de vida ou só pelos abates dos reforços. O resto do código lê `TimeManager.CurrentMultiplier`/`CurrentMaxMultiplier`, nunca números fixos.
- Ordem de uma sala (`RoomManager.RunRoom`): o mundo acorda, o domo sobe, a faixa da sala some, os inimigos surgem e o multiplicador cresce; no último abate, câmera lenta, "Arena limpa", domo se desfaz, o multiplicador desce a 1,0x, Cronitas voam, o mundo congela, vêm as cartas e "Siga em frente".
- Nunca usar `Time.timeScale` para o multiplicador; o jogador nunca é afetado por ele. Inimigos multiplicam movimento, cadência, projéteis e `Animator.speed`.
- Código de inimigo, chefe, sala, aviso e sprite usa `CombatTiming` (`Now`, `DeltaTime`, `Wait`, `Scaled`, `Warning`), nunca `Time.time`/`Time.deltaTime` direto. Avisos encurtam com o multiplicador até no mínimo 60%; `MovementMultiplierCap` da ficha limita o movimento.
- Todo dano passa por `CombatEvents.ApplyDamage` → `CombatEvents.OnDamage` (`DamageInfo`); feedback e itens só escutam esse evento. Dano de efeito de item usa `item: true`.
- Balanceamento fica em ScriptableObjects (`Assets/Icaro/Balance`: `CombatBalance`, fichas `Inimigo_*`, `Chefe_*`, `Arma_*`, `ItemCatalog`, `ShopSettings`, `MusicSettings`...). Nada de números de balanceamento no código das IAs.
- Inimigo que atira só avisa e dispara de frente para o jogador (`EnemyFacing`, `FaceTurnSpeed`, `FaceAngle`); o aviso e o ataque só são desenhados na vista de frente.
- Inimigos não evoluem nem mudam de forma. Visual num filho "Visual" (sprite `EnemySpriteView`, ações por `ISpriteActionSource`/`ISpriteClipSource`).
- Vida e dano escalam pelo índice global da sala (`HealthByRoom`, `DamageByRoom` no `CombatBalance`). Justiça: sem limite de dano por golpe (desde 2026-11-25 o dano dos inimigos escala normalmente), 0,3 s de invulnerabilidade, jogador com 125 de vida e regeneração de 1/s, sem cura no chão.

## Resumo dos sistemas (detalhes em `Design/Referencia/Sistemas.md`)
- Jogador: 2,0 m, velocidade x0,7, pulo de ~2,4 m, deslize encadeável (`PlayerSlide`), dash F (`PlayerDash`), soco com parry V (`PlayerMelee`: rebate os tiros inimigos para a mira), mira assistida (`AimAssist`, `HomingProjectile`), recuo da mira (`AimRecoil`), modo livre F11 para prints (`PlayerFreeMode`; F3 abre o menu com voar/no chão imortal e qualquer arma, carta ou habilidade, `FreeModeMenu`).
- Habilidades Z/X (`PlayerAbilities`, escolha livre de 2): Retorno de Kairós (volta 4 s), Fôlego de Kairós (câmera lenta), Singularidade (granada que puxa e explode), Disco de Caça (ricocheteia em 4 e volta), Sobrecarga (mira na tela toda, dano x2, munição infinita), Canhão de Plasma (carga, explosão grande), Pisão Sísmico (onda de choque; no ar, investida), Égide (imortal 4 s) e Eco Holográfico (holograma que atrai os inimigos).
- NPCs e diálogos (`Scripts/Dialogue`): sprites em código (Peregrino, Méton, Condutor), língua morta até o tradutor, guarda baixa perto de NPC, conversas em `DialogueDefinition`.
- Menus (`Scripts/Menus`): título CONTRATEMPO em letras finas, menu principal, telas em `ThinText`, configurações (5 abas, mira configurável), pausa, morte, Bestiário e Arsenal (`Scripts/Codex`), save em 3 espaços com checkpoints automáticos (`Scripts/Save`).
- Abertura da run: cutscene da cápsula (`PodCutscene`), terminal estilo ULTRAKILL, câmera do robô ligando (`IntroSequence`).
- Música (`TimeMusic`, `MusicSettings`): no Bosque, em etapas desde 2026-12-10 (`StagedMusic`, `MusicSettings.Staged`): calma abafada fora da luta, etapas pelo progresso da sala e fim ao limpar, trocando na virada do compasso, cortadas das faixas do Bosque (1–2 e 5 "Fighting Through Time and Space 1"; 3–4 e 6–7, como ápice, a "2"; as de "Verdant Dial", "Undergrowth Protocol" e "Almost There But Not Really" ficaram guardadas sem sala desde 2026-12-10; fontes em `D:\MusicaTools\faixas\bosque`); nos outros biomas, faixa por bioma ou por sala em 1,0x; `BossMusic` adaptativa; `PassageMusic` no desfiladeiro; `MenuMusic` ("Endpoint") no título.
- HUD: visor do capacete em World Space (`HelmetVisor`), vida, arma e munição, multiplicador, Cronitas, objetivo, itens, faixas (`VisorBanner`), barra do chefe, setas de ameaça, barras dos inimigos, destaque dos inimigos com contorno.
- Domo da arena (`ArenaDome`): sela a sala, segura jogador e inimigos dentro, se estilhaça ao limpar.
- Inimigos (nome no jogo / no código): Orbe/Cascudo, Flor-canhão/Espinhento, Galhada/Predador, Explorador Tomado/Vagante, Mariposa-lanterna/Zangão, Golem, Carrapato de Cristal (salas 1 a 8 do Bosque desde 2026-12-10). Efeitos e sons dos ataques em pixel art e síntese em código. Elites: Blindado, Veloz, Explosivo.
- Chefes (`Scripts/Bosses`, `BossKit`): Pé-de-Musgo (Bosque, sala 8, luta completa com música adaptativa e troca de fase animada), Sapo Rei (provisório do Arquipélago), Oráculo (Picos), Dragão de Magma (Cratera, ainda 3D).
- Cota das salas (`RoomManager`, `SpawnDirector`): cota e vivos por sala e pelo tamanho do chão; no Bosque os inimigos chegam pela mata ou saem do chão; Flor-canhão só em poleiros (`HighSpawnPoint`). Objetivos de sala (`RoomObjective`: elevador da sala 7, ampulheta da 6; a Pedreira, sala 5, é sala comum desde 2026-12-10, com veios decorativos que dão câmera lenta ao quebrar).
- Removidos (scripts ficaram sem uso): Metrônomo, Orbe do tempo, Rei Fungo, Broto, música composta em código (`MusicComposer`).

## Roguelike (detalhes em `Design/Referencia/Roguelike.md`)
- Itens ao estilo Risk of Rain 2: depois de cada sala, 4 cartas e o jogador escolhe 2 (`ItemDraft`); Comum 70%, Incomum 25%, Raro 5% (dobra no chefe); acumulam; perdidos ao morrer; fichas `ItemDefinition` em `Balance/Itens`, efeitos pelo `PlayerStats`/`ItemProcs`.
- Cronitas (moeda da run) e a loja do Méton (`MerchantNpc`, `ShopUI`) depois dos chefes e das salas 3, 6, 11 e 14: itens, armas, habilidade, tradutor, reparo e ficha de rerrolagem; preços sobem com o multiplicador.
- Armas (até 2; fichas `WeaponDefinition`): Agulha (inicial), Titan, Ion akimbos, Viper, Liberdade. Desenhadas em sprite 2D (`WeaponSpriteHUD`, ajuste no F10) ou com arte pronta em `Resources/Armas/<Chave>/`.
- A fazer: sucata salva entre runs para upgrades permanentes. Ao morrer, volta ao último checkpoint. Final único: derrotar o Ser na Basílica; a chave da mina do Bosque cai do Oren (boss opcional do Bairro Voador).

## Mapa (detalhes nos arquivos de referência de cada bioma)
- Linear, 25 arenas: Bosque (salas 1–8), Arquipélago (9–16, no lugar do Charco), Picos acima das Nuvens (no lugar das Ruínas, da sala 17 em diante; hoje vai até as salas 24–25 de Archen Kaedra), Cratera (planejada; o mapa deve sair). As curvas e tabelas do `CombatBalance` ainda estão na contagem antiga de 20 salas. Um chefe no fim de cada bioma, com loja depois.
- Cenas: `Via_Grade` (o jogo: Bosque + desfiladeiro + Arquipélago, menu "Ícaro > Via > Gerar Bosque e Arquipélago"), `Bosque`, `Arquipelago`, `Picos_Teste`, `Camara_Teste` (teste da Câmara de Cristal, ainda sem decisão), `Sala_Testes` (sala de testes: painel F12 com habilidades, inimigos, chefes, tempo e efeitos; menu "Ícaro > Sala de testes"; detalhes em `Mapa_Geral.md`).
- Bosque (`BosqueBuilder` e parciais): relevo orgânico, 8 salas autorais, área inicial com a cápsula na cratera, escadaria do penhasco, planta v3 com o paredão de 100 m, elevador de cristal, fenda com a ponte, templo dos mineiros e pedreira (várias partes ainda não geradas nem conferidas).
- Arquipélago (`ArquipelagoBuilder` e parciais): cidade de Kairós afundada, fases repaginadas, Ponte Colossal com o portal de dez anéis, mar com shader próprio.
- Picos (`PicosBuilder` e parciais): chegada pelo portal, arenas 17–20, Bairro Voador, Vilas do Alto, Ponte do Reino, Archen Kaedra e a Basílica; montanhas no Blender, mar de nuvens volumétrico.
- Ajustes manuais (`ManualAdjustmentsTool`): todo objeto movido, apagado ou copiado na cena gerada sobrevive a gerar de novo (salvar em "Ícaro > Ajustes manuais"; `AutoSave` e backups). Ajustes de relevo do Bosque à mão (`TerrainPatch`).

## Referência detalhada (`Design/Referencia/`)
| Arquivo | Conteúdo |
|---|---|
| `Sistemas.md` | Tempo, mundo congelado, jogador, mira, habilidades, NPCs e diálogos, menus, Bestiário/Arsenal, save, abertura, modo livre, música, HUD/visor, domo, inimigos e efeitos, sprites dos inimigos, dano, chefes, elites, cota das salas |
| `Roguelike.md` | Itens e cartas, Cronitas e loja, armas e sprites das armas |
| `Mapa_Geral.md` | Visão do mapa, cenas, Via e desfiladeiro, Câmara de Cristal, transformações inválidas, ajustes manuais, céu noturno e partículas |
| `Bosque.md` | Bosque inteiro |
| `Arquipelago.md` | Arquipélago inteiro |
| `Picos.md` | Picos inteiro, desempenho da vista aberta, sprites, escadarias e estragos do ataque |

Outros documentos de design: `Design/Bosque_Caminhos.md`, `Design/Arquipelago_Repaginacao.md`, `Design/Picos_Acima_das_Nuvens.md`, `Design/Historia_e_Sistemas.md`, `Design/Musica.md`, `Design/Pendencias.md`, `Design/Trailer.md` (trailer de 90 s: roteiro e gravação quadro a quadro, `Scripts/Trailer`).
