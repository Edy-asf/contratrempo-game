using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using CollectObjects = Unity.AI.Navigation.CollectObjects;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using NavMeshSurface = Unity.AI.Navigation.NavMeshSurface;

namespace Icaro.EditorTools
{
    // "Ícaro > Bosque > Gerar Bosque": o Bosque novo, com salas desenhadas à mão e relevo (substitui o Bosque gerado
    // em grade; feito por etapas, numa cena própria, Scenes/Bosque.unity). Grade de 2 m com altura por célula:
    // terraços com barrancos de rocha, rampas de terra, riacho raso, trilhas entre as salas e a floresta de sprites
    // em volta (as mesmas espécies do Bosque em grade). A cobertura é de rochas irregulares (pilhas tortas com musgo
    // e trepadeiras, pedras soltas) e ruínas engolidas pela mata (colunas, muros); os barrancos ganham pilhas de
    // rocha encostadas. Sem troncos nem raízes (não combinam com as árvores em sprite). Salas (8 no total; feitas por
    // etapas):
    // - 1 Clareira da Queda: entrada, com um terraço baixo a oeste e uma rampa.
    // - 2 Riacho Raso: um riacho atravessa a arena (água rasa, deixa lento), com uma laje de pedra servindo de ponte
    //   e pedras no leito; ao norte, dois terraços com rampas e um corredor baixo no meio até a saída.
    // - 3 Ravina das Lajes: uma ravina corta a arena de sul a norte entre dois platôs de 3,2 m, ligados por uma laje
    //   de pedra; rampas dos platôs para as bacias da entrada e da saída.
    // - 4 Lago: lago raso (inteiro andável) com duas ilhotas e colunas afundando; um terraço a noroeste com rampa.
    // - 5 Pedreira de Cristal: pedreira em três bancadas de 2,4 m com veios de cristal vivos (QuarryObjective) e o
    //   Carrapato de Cristal, BosqueQuarry.
    // - 6 Templo dos Mineiros: igreja em cruz num pódio de 2,4 m (nave, transepto, cúpula partida e o guardião ajoelhado com a ampulheta), BosqueMinersTemple.
    // - 7 Portal: muralha baixa cortada por uma passagem de lajes sob um arco colossal, avenida de colunas até a saída.
    // - 8 Clareira de Anéis (chefe, Rei Fungo): clareira plana com anéis de lajes, degrau de ruína em volta e pedras em
    //   pé; a saída do chefe segue até a borda norte do mapa (OpenEndStart/OpenEndPoint).
    // Cada sala tem RoomManager, portas, NavMesh próprio, pontos de spawn escondidos da entrada e poleiros do
    // Espinhento (rochas altas de topo plano). Rodar de novo refaz a cena.
    public static partial class BosqueBuilder
    {
        const string k_SceneName = "Bosque";
        const float k_Cell = GridSceneKit.Cell;
        // Mapa da planta aprovada em 2026-11-15 (Design/Bosque/planta_v1.png, Design/Bosque_Caminhos.md): 760 x 2600 m.
        // As salas ficam nas posições da planta, cada uma na altura do relevo em volta (Arena.Base); fora delas o chão
        // é um relevo suave (BaseTerrain: os morros da planta, ruído e a cratera da queda) e os caminhos são curvas de
        // 6 m que acompanham o relevo com inclinação limitada (CarvePath).
        const int k_Width = 380;
        const int k_MapDepth = 1005;  // planta v3 (2026-11-21): ~2 km de fundo (150 m a mais ao norte para a trilha de baixo)
        // Fundo da planta v2: os bosques de espécies (Groves) são sorteados nesse tamanho, para as árvores do sul (e os
        // ajustes manuais delas) nascerem iguais; o trecho novo ao norte fica com a mata misturada
        const int k_GroveDepth = 930;
        const float k_PlanSouth = 40f;  // a planta começa 40 m ao norte da borda sul (o rastro da queda vai até lá)
        const float k_PathGrade = 0.12f;
        const float k_PathRadius = 1.55f;
        const int k_ForestDepth = 30;   // árvores de perto: sprites que olham para o jogador, na cor normal
        const int k_DarkDepth = 60;     // daí até aqui, cartas fixas escurecendo até o preto
        const int k_FloorDepth = 62;    // quanto o chão continua além da borda
        const int k_Margin = 64;        // células além da grade (a floresta de fundo, o chão e a parede preta)
        const int k_DarkSteps = 8;      // passos de cor das árvores do fundo
        const float k_WallHeight = 34f; // parede preta no fim da floresta (da altura das árvores)
        const float k_Barrier = 20f;    // altura da parede invisível da borda
        const float k_RiverBed = -0.45f;
        const float k_RiverSurface = -0.12f;

        // Cena da geração atual (a própria do Bosque ou a da Via) e o prefixo das malhas (cada cena tem as suas: na
        // Via o norte do mapa fica aberto para o desfiladeiro, então o desenho muda)
        static string s_SceneName = k_SceneName, s_Prefix = k_SceneName;
        static bool s_OpenNorth;
        static string ScenePath => $"{IcaroAssetUtility.ScenesFolder}/{s_SceneName}.unity";
        static string NavMeshFolder => $"{IcaroAssetUtility.ScenesFolder}/{s_SceneName}_NavMesh";

        // Tema e materiais da geração atual (a Via usa no desfiladeiro)
        public static GridTheme Theme => s_Theme;
        public static GridTextureKit.Set Materials => s_Forest;

        enum Kind : byte
        {
            Void,     // fora do espaço andável (chão da floresta, árvores)
            Floor,
            Path,     // trilha (chão de terra)
            Shallow,  // água rasa: anda, mais lento
            Deep,     // água fora das salas: mesma cara da rasa, mas não passa (parede invisível)
            Stone,    // lajes de pedra (pátio e pódio do templo)
        }

        class Arena
        {
            public string Name;
            public int Number;
            public Vector2 Center;     // células, na planta nova
            public Vector2 Origin;     // centro onde a sala foi desenhada (o relevo das salas usa coordenadas daí)
            public float RadiusX, RadiusZ, Noise, Phase;
            public int EntranceDX, ExitDX;   // coluna das portas a partir do centro (entrada ao sul, saída ao norte)
            public bool Boss;

            // Altura do chão da sala (o relevo em volta) e deslocamento do desenho original até a posição nova
            public float Base;
            public Vector2 Shift => Center - Origin;
            public Vector3 Approach;   // ponto no caminho logo antes da entrada (teleporte de teste)
            public System.Action<Arena> Shape;     // relevo e água (antes do terreno)
            public System.Action<Arena> Dress;     // cobertura, poleiros e árvores (depois do terreno)

            // Preenchidos na geração
            public int Index;
            public Vector2Int Entrance, Exit;
            public RectInt Bounds;
            public readonly List<Vector3> Perches = new List<Vector3>();
            // Peça de cada poleiro (null se fazia parte de outra peça) e o topo nas coordenadas dela: o ponto alto
            // acompanha o poleiro movido à mão e some com o poleiro apagado
            public readonly List<(bool piece, Transform root, Vector3 local)> PerchPieces =
                new List<(bool, Transform, Vector3)>();
            public readonly List<Vector3> Reserved = new List<Vector3>();   // onde não pôr árvores nem cobertura
        }

        class Ramp
        {
            public Vector2Int Edge;    // última célula do terraço na faixa do meio
            public Vector2Int Dir;     // para onde a rampa desce
            public int Length, HalfWidth;
            public float Low, High;
            public bool Path;
        }

        static int s_Depth;
        static Kind[,] s_Kind;
        static float[,] s_Height;      // chão (na água, o leito)
        static int[,] s_Owner;         // arena + 1
        static int[,] s_Ramp;          // rampa + 1
        static int[,] s_Distance;      // células até o espaço andável (com a margem: índice + k_Margin)
        static Vector2Int[,] s_Nearest;
        static bool[,] s_Fixed;        // fora das salas, mas em degrau (o rochedo do mirante)
        static bool[,] s_Clear;        // sem plantas nem peças soltas (debaixo de escadas)
        static bool[,] s_NoBarrier;    // sem a parede invisível (debaixo das pontes: o tabuleiro tem o guarda-corpo)
        static bool[,] s_CanyonCell;   // cavada pelo precipício (com a margem): paredes de rocha, sem caminho por cima
        static float[,] s_Terrain;     // relevo fora das salas (com a margem), já com os vales dos rios
        static float[,] s_WaterSurf;   // superfície dos rios (NaN fora deles)
        static float[,] s_Ground;      // chão de cada célula com a margem (a floresta na altura do relevo)
        static float[,] s_CornerLand, s_CornerWater;   // alturas dos cantos do relevo suave (com a margem)
        static readonly List<(Vector2 position, float radius)> s_TreeBlocks = new List<(Vector2, float)>();
        static readonly List<River> s_Rivers = new List<River>();
        static readonly List<Ramp> s_Ramps = new List<Ramp>();
        static Arena[] s_Arenas;
        static GridTheme s_Theme;
        static GridTextureKit.Set s_Forest;
        static ArquipelagoTextureKit.Set s_Stone;
        static RuinMesh s_Rocks, s_Ruins;
        static Transform s_World;
        static System.Random s_Random;

        // Cratera da queda, no platô (células: P(330, 95) da planta), e onde o jogador acorda, dentro dela
        static readonly Vector2 k_Crater = new Vector2(165f, 67.5f);
        static readonly Vector2 k_StartCenter = new Vector2(167f, 65.5f);

        // Ponto da planta (metros, y a partir do começo da planta) em células
        static Vector2 P(float x, float y) => new Vector2(x / k_Cell, (y + k_PlanSouth) / k_Cell);

        class River
        {
            public string Name;
            public List<Vector2> Points;   // células, a cada 0,5 célula
            public float[] Surface;        // altura da água em cada ponto
            public float HalfWidth;        // metros
            public bool Plateau;           // corre no platô e acaba na beira do penhasco (a cachoeira)
            public bool HighEnd;           // acaba na beira do paredão da planta v3 (a cachoeira grande)
            public bool Below;             // corre no chão de baixo, ao pé do paredão
            public float Pool;             // raio do poço na nascente (m), 0 = sem
            public bool Canyon;            // corre no fundo do precipício (paredes quase verticais até o planalto)
            public float CanyonEndY;       // y da planta onde o precipício acaba (vira um vale comum em 120 m)
            public Vector2 Levels;         // altura da água na nascente e no fim (NaN = pelo relevo)
            public bool OpenEnd;           // sem estreitar no fim (deságua em outro rio)
            public bool OpenStart;         // sem estreitar no começo (sai de uma sala)
            public bool WideEnd;           // sem estreitar no fim (entra numa sala)
            public float PinStart = float.NaN, PinEnd = float.NaN;   // água em reta entre estas alturas (o riacho da sala)
        }

        class PathSpec
        {
            public string Name;
            public Vector2[] Points;       // pontos de controle (células)
            public Arena From, To;         // salas das pontas (null = ponto solto, na altura do relevo)
            public bool Decorate;          // pedras e ruínas na beira (etapa 1: os caminhos já detalhados)
            public float? EndHeight;       // altura fixa no fim (a borda norte da Via)
            public List<Vector2> Samples;  // preenchidos ao abrir o caminho
            public float[] Heights;
            public readonly List<Vector2Int> Gaps = new List<Vector2Int>();   // amostras sobre o precipício (a ponte)
        }

        static readonly List<PathSpec> s_Paths = new List<PathSpec>();

        // Morros da planta (x, y, raio, altura; metros da planta): o relevo de fundo do Bosque
        static readonly Vector4[] k_Hills =
        {
            // Planta v2 (Design/Bosque/planta_v2.png): planalto da ravina, encosta da mina a leste, o lago num baixio,
            // o morro da encosta em terraços, o do templo e os do fundo
            new Vector4(560, 820, 120, 12), new Vector4(420, 790, 70, 10), new Vector4(640, 980, 110, 16),
            new Vector4(470, 1140, 90, 14), new Vector4(580, 1320, 110, 20), new Vector4(120, 1000, 150, 12),
            new Vector4(160, 1500, 120, 14), new Vector4(430, 1470, 80, 6), new Vector4(640, 1600, 140, 18),
            new Vector4(560, 960, 60, -6),
            // Planalto cortado pelo precipício (a ponte fica ~17 m acima da água)
            new Vector4(380, 690, 110, 10), new Vector4(520, 620, 120, 10), new Vector4(330, 850, 90, 6),
        };

        // Fim aberto: começo (porta de saída do chefe) e fim (borda norte do mapa) da trilha por onde a Via continua
        public static Vector3 OpenEndStart { get; private set; }
        public static Vector3 OpenEndPoint { get; private set; }

        static Vector2Int V(int x, int z) => new Vector2Int(x, z);
        static float R(float min, float max) => min + (float)s_Random.NextDouble() * (max - min);

        // ---------- salas ----------

        // Salas nas posições da planta (Center, em células; Origin = onde o relevo de cada uma foi desenhado). As portas
        // continuam ao sul (entrada) e ao norte (saída), e os caminhos chegam nelas.
        static Arena[] Arenas() => new[]
        {
            new Arena
            {
                Name = "Clareira da Queda", Number = 1, Center = new Vector2(190f, 235f), Origin = new Vector2(85f, 48f),
                RadiusX = 14f, RadiusZ = 12f, Noise = 0.08f, Phase = 0.4f, Shape = ShapeClearing, Dress = DressClearing,
            },
            new Arena
            {
                Name = "Riacho Raso", Number = 2, Center = new Vector2(117.5f, 322.5f), Origin = new Vector2(70f, 92f),
                RadiusX = 16f, RadiusZ = 13f, Noise = 0.07f, Phase = 1.9f, Shape = ShapeCreek, Dress = DressCreek,
            },
            new Arena
            {
                Name = "Ravina das Lajes", Number = 3, Center = new Vector2(215f, 415f), Origin = new Vector2(100f, 136f),
                RadiusX = 17f, RadiusZ = 15f, Noise = 0.06f, Phase = 3.1f, Shape = ShapeRavine, Dress = DressRavine,
            },
            new Arena
            {
                Name = "Lago", Number = 4, Center = new Vector2(280f, 500f), Origin = new Vector2(78f, 182f),
                RadiusX = 18f, RadiusZ = 15f, Noise = 0.06f, Phase = 4.4f, ExitDX = 10, Shape = ShapeLake,
                Dress = DressLake,
            },
            new Arena
            {
                Name = "Pedreira de Cristal", Number = 5, Center = new Vector2(230f, 590f),
                Origin = new Vector2(104f, 226f), RadiusX = 17f, RadiusZ = 15f, Noise = 0.06f, Phase = 5.6f,
                EntranceDX = -11, ExitDX = -11, Shape = ShapeQuarry, Dress = DressQuarry,
            },
            new Arena
            {
                Name = "Templo dos Mineiros", Number = 6, Center = new Vector2(285f, 675f), Origin = new Vector2(84f, 270f),
                RadiusX = 18f, RadiusZ = 16f, Noise = 0.05f, Phase = 0.9f, Shape = ShapeTemple, Dress = DressTemple,
            },
            new Arena
            {
                Name = "Portal", Number = 7, Center = new Vector2(215f, 755f), Origin = new Vector2(104f, 318f),
                RadiusX = 17f, RadiusZ = 15f, Noise = 0.05f, Phase = 2.4f, Shape = ShapePortal, Dress = DressPortal,
            },
            new Arena
            {
                Name = "Clareira de Anéis", Number = 8, Boss = true, Center = new Vector2(210f, 920f),
                Origin = new Vector2(104f, 362f), RadiusX = 22f, RadiusZ = 20f, Noise = 0.03f, Phase = 1.3f,
                Shape = ShapeRings, Dress = DressRings,
            },
        };

        // Caminhos da planta (pontos de controle em metros da planta; as pontas nas portas das salas). Saem retos da
        // porta por 8 m e seguem em curva pelos pontos.
        static List<PathSpec> Paths(Arena[] a)
        {
            Vector2 Out(Arena arena) => new Vector2(arena.Exit.x + 0.5f, arena.Exit.y + 1.5f);
            Vector2 Out2(Arena arena) => new Vector2(arena.Exit.x + 0.5f, arena.Exit.y + 5.5f);
            Vector2 In(Arena arena) => new Vector2(arena.Entrance.x + 0.5f, arena.Entrance.y - 0.5f);
            Vector2 In2(Arena arena) => new Vector2(arena.Entrance.x + 0.5f, arena.Entrance.y - 4.5f);
            PathSpec Between(string name, int from, int to, bool decorate, params Vector2[] middle)
            {
                var points = new List<Vector2> { Out(a[from]), Out2(a[from]) };
                points.AddRange(middle);
                points.Add(In2(a[to]));
                points.Add(In(a[to]));
                return new PathSpec { Name = name, Points = points.ToArray(), From = a[from], To = a[to], Decorate = decorate };
            }

            return new List<PathSpec>
            {
                // Platô: do alto da rampa da cratera até a chegada da escadaria, na beira do penhasco
                new PathSpec
                {
                    Name = "Area_Inicial", Decorate = true,
                    Points = new[]
                    {
                        P(331.5f, 109), P(330, 124), P(326, 142), P(317, 160), P(312, 176), P(313, 188),
                        P(317, 194.5f),
                    },
                },
                // Vale: do pé da escadaria, pelas ruínas, até a sala 1
                new PathSpec
                {
                    Name = "Queda_1", Decorate = true, To = a[0],
                    Points = new[]
                    {
                        P(317.5f, 212), P(321, 226), P(333, 244), P(346, 262), P(356, 288), P(360, 306), P(366, 340),
                        P(374, 372),
                        In2(a[0]), In(a[0]),
                    },
                },
                // Desce ao Rio Oeste e segue a margem até a sala 2
                Between("Sala1_2", 0, 1, true, P(345, 488), P(275, 512), P(184, 538), P(222, 563)),
                Between("Sala2_3", 1, 2, false, P(262, 672), P(335, 705), P(400, 732)),
                Between("Sala3_4", 2, 3, false, P(470, 860), P(530, 892)),
                Between("Sala4_5", 3, 4, false, P(565, 1040), P(485, 1072)),
                Between("Sala5_6", 4, 5, false, P(470, 1212), P(540, 1242)),
                Between("Sala6_7", 5, 6, false, P(545, 1382), P(470, 1410)),
                // Planta v3: da saída da sala 7 até a ponte da torre do elevador de carga, na beira do paredão (BosqueLift)
                new PathSpec
                {
                    Name = "Sala7_Elevador", From = a[6],
                    Points = new[] { Out(a[6]), new Vector2(k_LiftTop.x + 0.5f, Mathf.Max(k_LiftTop.y, Out(a[6]).y + 3f)) },
                },
                // Planta v3: a sala 7 fica no alto do paredão e o elevador de carga desce até o pé dele; a trilha de
                // baixo vai do pé do elevador até a Clareira de Anéis (uns 200 m, com a curva para leste)
                new PathSpec
                {
                    Name = "Sala7_8", To = a[7],
                    Points = new[]
                    {
                        k_LiftFoot, k_LiftFoot + new Vector2(0f, 4f), P(440, 1590), P(458, 1630), P(452, 1680),
                        P(432, 1722), In2(a[7]), In(a[7]),
                    },
                },
                // Ramais (pontas soltas, na altura do relevo): até o portão da mina, na encosta a leste do caminho 3→4,
                // e até o mirante da confluência, no caminho 6→7 (BosqueMoments)
                new PathSpec { Name = "Mina", Points = new[] { P(500, 876), P(532, 874), P(568, 865), P(612, 843), P(645, 826) } },
                new PathSpec { Name = "Mirante", Points = new[] { P(509, 1395), P(501, 1399.5f), P(493, 1404) } },
                // Saída do chefe até a borda norte do mapa (onde o desfiladeiro da Via continua), descendo até o 0:
                // reta para o norte desde a porta, sem curva (pedido do usuário em 2026-11-17; antes virava para oeste
                // perto da borda); a boca do desfiladeiro acompanha (OpenEndPoint)
                new PathSpec
                {
                    Name = "Saida", From = a[7], EndHeight = -k_Drop,
                    Points = new[]
                    {
                        Out(a[7]), Out2(a[7]), new Vector2(Out(a[7]).x, (Out2(a[7]).y + k_MapDepth) * 0.5f),
                        new Vector2(Out(a[7]).x, k_MapDepth - 0.5f),
                    },
                },
            };
        }

        // 1 Clareira da Queda: terraço baixo a oeste com uma rampa para o leste
        static void ShapeClearing(Arena a)
        {
            Terrace(a, a.Center + new Vector2(-8f, 3f), 7f, 7f, 1.6f, 11);
            AddRamp(a, a.Center + new Vector2(-8f, 3f), V(1, 0), 4, 1, 0f, 1.6f, false);
        }

        static void DressClearing(Arena a)
        {
            float floor = 0f;
            RockPile(Spot(a, 5f, -3f, floor), R(2.2f, 3f), R(2.5f, 3.5f), V3(1, 0, 0));
            RockPile(Spot(a, 8f, 5f, floor), R(2.5f, 3.2f), R(3f, 4f), V3(-1, 0, 0));
            RockCluster(Spot(a, -2f, -5f, floor), 3f, 4);
            RockCluster(Spot(a, 10f, -1f, floor), 2.5f, 3);
            RockPile(Spot(a, 6f, 9f, floor), R(2.2f, 2.8f), R(2.2f, 3f), V3(0, 0, -1));
            BrokenColumn(Spot(a, -9f, 2f, 1.6f), 3f);
            RuinWall(Spot(a, -6f, 7f, 1.6f), 15f, 5f, 2.2f);
            Perch(a, Spot(a, 11f, 7f, floor), floor);
            Perch(a, Spot(a, -10f, -6f, floor), floor);
            Perch(a, Spot(a, -11f, 5f, 1.6f), floor);
            ArenaTrees(a, 6);
        }

        // 2 Riacho Raso: o riacho atravessa a arena; fora dela é um rio (AddCreekRivers): a oeste deságua no Rio Oeste, a
        // leste nasce num poço na encosta. Ao norte, dois terraços com rampas para o corredor do meio, que leva à saída
        static float CreekZ(Arena a, float x)
        {
            float d = x - a.Shift.x;
            return a.Center.y + 2.2f * Mathf.Sin(d * 0.23f) + 0.8f * Mathf.Sin(d * 0.61f + 1f);
        }

        static void ShapeCreek(Arena a)
        {
            // Só dentro da sala: fora dela o riacho é um rio (BuildRivers: a leste até a nascente, a oeste até o Oeste)
            for (int x = Mathf.RoundToInt(a.Center.x - a.RadiusX * 1.3f); x <= a.Center.x + a.RadiusX * 1.3f; x++)
            for (int z = Mathf.FloorToInt(CreekZ(a, x)) - 3; z <= CreekZ(a, x) + 3; z++)
            {
                if (!InMap(x, z) || Mathf.Abs(z + 0.5f - CreekZ(a, x + 0.5f)) > 2.1f || s_Owner[x, z] != a.Index + 1)
                    continue;
                s_Kind[x, z] = Kind.Shallow;
                s_Height[x, z] = k_RiverBed;
            }

            Terrace(a, a.Center + new Vector2(-11f, 8f), 5.5f, 4.5f, 1.6f, 21);
            Terrace(a, a.Center + new Vector2(11f, 8f), 5.5f, 4.5f, 1.6f, 22);
            AddRamp(a, a.Center + new Vector2(-11f, 8f), V(1, 0), 4, 1, 0f, 1.6f, false);
            AddRamp(a, a.Center + new Vector2(11f, 8f), V(-1, 0), 4, 1, 0f, 1.6f, false);
        }

        static void DressCreek(Arena a)
        {
            // Laje de pedra atravessando o riacho (dá para passar por cima) e pedras no leito
            float bridgeX = (a.Center.x - 8f + 0.5f) * k_Cell, creek = CreekZ(a, a.Center.x - 8f) * k_Cell;
            StoneSlab(new Vector3(bridgeX, a.Base, creek - 5.5f), new Vector3(bridgeX, a.Base, creek + 5.5f), 3f,
                a.Base + 0.35f);
            ReserveLine(a, new Vector3(bridgeX, 0f, creek - 6f), new Vector3(bridgeX, 0f, creek + 6f));
            for (int i = 0; i < 4; i++)
            {
                float x = a.Center.x + 2f + i * 2.2f;
                LooseRock(new Vector3(x * k_Cell + R(-0.5f, 0.5f),
                    a.Base + k_RiverBed + 0.3f, CreekZ(a, x) * k_Cell + R(-1f, 1f)), R(1.2f, 1.8f));
            }

            RockPile(Spot(a, -3f, -6f, 0f), R(2.4f, 3.2f), R(2.5f, 3.5f), V3(0, 0, 1));
            RockPile(Spot(a, 10f, -5f, 0f), R(2.2f, 3f), R(2.5f, 3.2f), V3(-1, 0, 1));
            RockCluster(Spot(a, 4f, -8f, 0f), 2.5f, 3);
            BrokenColumn(Spot(a, -13f, 7f, 1.6f), 4f);
            RuinWall(Spot(a, 11f, 9f, 1.6f), 0f, 5f, 2.4f);
            RockPile(Spot(a, -9f, 10f, 1.6f), R(2f, 2.6f), R(2f, 2.8f), V3(0, 0, -1));
            Perch(a, Spot(a, -13f, -4f, 0f), 0f);
            Perch(a, Spot(a, 14f, -2f, 0f), 0f);
            Perch(a, Spot(a, -11f, 11f, 1.6f), 0f);
            Perch(a, Spot(a, 12f, 7f, 1.6f), 0f);
            ArenaTrees(a, 8);
        }

        // 3 Ravina das Lajes: platôs de 3,2 m (24 m de sul a norte) dos dois lados de uma ravina que corta a arena, com
        // bacias baixas na entrada e na saída e rampas dos platôs para elas
        const float k_Plateau = 3.2f;
        static float RavineX(Arena a, float z) => a.Center.x + 2f * Mathf.Sin((z - a.Shift.y) * 0.2f);

        static void ShapeRavine(Arena a)
        {
            float south = a.Center.y - 6f, north = a.Center.y + 6f;
            foreach (Vector2Int cell in Cells(a))
            {
                float z = cell.y + 0.5f;
                if (z > south && z < north && Mathf.Abs(cell.x + 0.5f - RavineX(a, z)) > 3.5f)
                    s_Height[cell.x, cell.y] = k_Plateau;
            }

            AddRamp(a, new Vector2(a.Center.x - 10f, a.Center.y), V(0, -1), 5, 1, 0f, k_Plateau, false);
            AddRamp(a, new Vector2(a.Center.x + 10f, a.Center.y), V(0, -1), 5, 1, 0f, k_Plateau, false);
            AddRamp(a, new Vector2(a.Center.x - 8f, a.Center.y), V(0, 1), 5, 1, 0f, k_Plateau, false);
            AddRamp(a, new Vector2(a.Center.x + 8f, a.Center.y), V(0, 1), 5, 1, 0f, k_Plateau, false);
        }

        static void DressRavine(Arena a)
        {
            // Uma laje de pedra caída atravessando a ravina na altura dos platôs (dá para andar em cima)
            float slabZ = a.Center.y - 3f;
            Vector3 SideOf(float z, float side) =>
                new Vector3((RavineX(a, z) + side * 6f) * k_Cell, a.Base + k_Plateau, z * k_Cell);
            StoneSlab(SideOf(slabZ, -1f), SideOf(slabZ, 1f), 3.2f, a.Base + k_Plateau);
            ReserveLine(a, SideOf(slabZ, -1f), SideOf(slabZ, 1f));

            // Trepadeiras penduradas nas paredes da ravina e cobertura nos platôs e no fundo
            WallVines(a, k_Plateau, 0.5f);

            RockPile(Spot(a, -12f, 2f, k_Plateau), R(2.4f, 3.2f), R(2.5f, 3.5f), V3(1, 0, 0));
            RockPile(Spot(a, 12f, -2f, k_Plateau), R(2.4f, 3.2f), R(2.5f, 3.5f), V3(-1, 0, 0));
            RockCluster(Spot(a, -10f, 3f, k_Plateau), 2.5f, 3);
            BrokenColumn(Spot(a, 10f, 2f, k_Plateau), 3.5f);
            RuinWall(Spot(a, -13f, -4f, k_Plateau), 90f, 5f, 2.2f);
            LooseRock(Spot(a, 0.5f, 0f, 0.6f), 2.2f);
            LooseRock(Spot(a, -0.5f, 7f, 0.5f), 1.8f);
            Perch(a, Spot(a, -14f, 0f, k_Plateau), 0f);
            Perch(a, Spot(a, 14f, 3f, k_Plateau), 0f);
            Perch(a, Spot(a, 6f, -10f, 0f), 0f);
            Perch(a, Spot(a, 12f, 8f, 0f), 0f);
            ArenaTrees(a, 6);
        }

        // 4 Lago: lago raso no meio (deixa lento, dá para atravessar inteiro) com duas ilhotas; a noroeste, um terraço de
        // 3,2 m com uma rampa para o leste

        static void ShapeLake(Arena a)
        {
            Vector2 lake = a.Center + new Vector2(0f, -2f);
            foreach (Vector2Int cell in Cells(a))
            {
                var c = new Vector2(cell.x + 0.5f, cell.y + 0.5f);
                if (InEllipse(c, lake, 10f, 6.5f, 0.1f, 2.2f))
                {
                    s_Kind[cell.x, cell.y] = Kind.Shallow;
                    s_Height[cell.x, cell.y] = k_RiverBed;
                }

                if (InEllipse(c, a.Center + new Vector2(-6f, 0f), 1.7f, 1.5f, 0.1f, 3f) ||
                    InEllipse(c, a.Center + new Vector2(7f, -4f), 1.6f, 1.6f, 0.1f, 4f))
                {
                    s_Kind[cell.x, cell.y] = Kind.Floor;
                    s_Height[cell.x, cell.y] = 0f;
                }
            }

            Terrace(a, a.Center + new Vector2(-10f, 9f), 7.5f, 4.5f, k_Plateau, 41);
            AddRamp(a, a.Center + new Vector2(-10f, 9f), V(1, 0), 6, 1, 0f, k_Plateau, false);

        }

        static void DressLake(Arena a)
        {
            // Ruína afundando no lago, pedras nas ilhotas e nas margens
            BrokenColumn(Spot(a, -3f, -1f, k_RiverBed), 3.5f);
            BrokenColumn(Spot(a, 5f, -4f, k_RiverBed), 2.5f);
            LooseRock(Spot(a, -6f, 0f, 0.4f), 1.6f);
            LooseRock(Spot(a, 7f, -4f, 0.4f), 1.4f);
            RockPile(Spot(a, 12f, -4f, 0f), R(2.4f, 3f), R(2.6f, 3.4f), V3(-1, 0, 0));
            RockPile(Spot(a, -12f, -6f, 0f), R(2.2f, 3f), R(2.4f, 3.2f), V3(1, 0, 0));
            RockCluster(Spot(a, 6f, 8f, 0f), 2.5f, 3);
            RockCluster(Spot(a, -6f, -10f, 0f), 2.5f, 3);
            RuinWall(Spot(a, -10f, 10f, k_Plateau), 80f, 4.5f, 2.4f);
            BrokenColumn(Spot(a, -14f, 7f, k_Plateau), 3f);
            Perch(a, Spot(a, -15f, -3f, 0f), 0f);
            Perch(a, Spot(a, 15f, 4f, 0f), 0f);
            Perch(a, Spot(a, -11f, 9f, k_Plateau), 0f);
            Perch(a, Spot(a, 10f, -10f, 0f), 0f);
            ArenaTrees(a, 6);
        }

        // 5 Pedreira de Cristal (refeita em 2026-11-21, no lugar da Encosta em Terraços): em BosqueQuarry

        // 6 Templo dos Mineiros (refeito em 2026-11-21): igreja em cruz num pódio de 2,4 m, em BosqueMinersTemple
        const float k_Podium = 2.4f;

        // 7 Portal: uma muralha baixa de terra e pedra (1,6 m) atravessa a arena de leste a oeste, cortada no meio por
        // uma passagem de lajes sob um arco colossal inteiro; duas rampas sobem do sul para cima da muralha. Ao norte, a
        // passagem segue como uma avenida de lajes entre colunas partidas até a saída, que leva ao chefe.
        const float k_Ridge = 1.6f;

        static void ShapePortal(Arena a)
        {
            float south = a.Center.y - 3f, north = a.Center.y + 4f;
            foreach (Vector2Int cell in Cells(a))
            {
                float x = cell.x + 0.5f, z = cell.y + 0.5f;
                bool passage = Mathf.Abs(x - a.Center.x - 0.5f) <= 3.5f;
                float xd = x - a.Shift.x;
                bool ridge = z > south + 0.8f * Mathf.Sin(xd * 0.4f) && z < north + 0.8f * Mathf.Sin(xd * 0.33f + 1f);
                // A avenida é chão de trilha (orgânico: a muralha desce em barranco até ela) com lajes reais por
                // cima, postas no DressPortal (antes eram células de laje, quadradas)
                if (passage && z > south - 1f)
                    s_Kind[cell.x, cell.y] = Kind.Path;
                else if (ridge)
                    s_Height[cell.x, cell.y] = k_Ridge;
            }

            AddRamp(a, a.Center + new Vector2(-11f, 0f), V(0, -1), 4, 1, 0f, k_Ridge, false);
            AddRamp(a, a.Center + new Vector2(11f, 0f), V(0, -1), 4, 1, 0f, k_Ridge, false);
        }

        static void DressPortal(Arena a)
        {
            // Arco colossal inteiro sobre a passagem: dois pilares na muralha e o arco de blocos por cima
            var gate = CellToWorld(a.Center + new Vector2(0.5f, 0.5f), a.Base + k_Ridge);
            const float span = 15f, pillar = 4f, height = 15f;
            Piece("Arco_Portal", gate, () =>
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 foot = gate + Vector3.right * side * (span * 0.5f + pillar * 0.5f) + Vector3.down * 0.6f;
                    ArquipelagoRuinKit.Pillar(s_Ruins.Pick(), foot + Vector3.up * (height * 0.5f),
                        new Vector2(pillar, pillar * 1.2f), height, Quaternion.identity, pillar * 0.08f);
                    ArquipelagoRuinKit.Pillar(s_Ruins.Pick(), foot + Vector3.up * 1.6f,
                        new Vector2(pillar * 1.3f, pillar * 1.5f), 1.4f, Quaternion.identity, pillar * 0.1f);
                    ArquipelagoRuinKit.Pillar(s_Ruins.Pick(), foot + Vector3.up * (height - 0.6f),
                        new Vector2(pillar * 1.3f, pillar * 1.5f), 1.2f, Quaternion.identity, pillar * 0.1f);
                    ArquipelagoRuinKit.VinesOnBlock(foot + Vector3.up * (height * 0.5f), new Vector2(pillar, pillar * 1.2f),
                        height, Quaternion.identity, Vector3.back, s_Random, 0.8f);
                    a.Reserved.Add(new Vector3(foot.x, gate.y, foot.z));
                }

                ArquipelagoRuinKit.RichRing(s_Ruins, gate + Vector3.up * (height - 0.6f), Vector3.forward, Vector3.right,
                    span * 0.5f + pillar * 0.5f, pillar, pillar * 1.2f, 0f, 180f, s_Random, false, false, 0f, 4);
            });

            // Lajes reais da avenida, de tamanhos variados e algumas faltando (sorteio próprio)
            System.Random savedRandom = s_Random;
            s_Random = new System.Random(5241);
            float avenueX = (a.Center.x + 0.5f) * k_Cell, avenueSouth = (a.Center.y - 4f) * k_Cell;
            Piece("Avenida_Lajes", new Vector3(avenueX, a.Base, avenueSouth), () =>
                Pave(avenueX - 3.5f * k_Cell, avenueX + 3.5f * k_Cell, avenueSouth, a.Bounds.yMax * k_Cell, 0f, 0.12f, c =>
                {
                    int x = Mathf.FloorToInt(c.x / k_Cell), z = Mathf.FloorToInt(c.z / k_Cell);
                    return InMap(x, z) && s_Owner[x, z] == a.Index + 1 && s_Kind[x, z] == Kind.Path &&
                           Mathf.Abs(GroundAt(x, z) - a.Base) < 0.05f;
                }, true));
            s_Random = savedRandom;

            // Muros partidos em cima da muralha e colunas partidas ladeando a avenida até a saída
            RuinWall(Spot(a, -8f, 0.5f, k_Ridge), 90f, 6f, 2.4f);
            RuinWall(Spot(a, 8f, 0.5f, k_Ridge), 90f, 6f, 2.4f);
            RuinWall(Spot(a, -14f, 1f, k_Ridge), 90f, 4f, 1.8f);
            for (float dz = 6f; dz < 13f; dz += 3f)
            foreach (float side in new[] { -1f, 1f })
                ColumnPiece(Spot(a, side * 4.6f + 0.5f, dz, 0f), s_Random.NextDouble() < 0.5 ? R(2f, 4f) : 6f, 0.7f, true);

            RockPile(Spot(a, -9f, -8f, 0f), R(2.4f, 3f), R(2.6f, 3.4f), V3(1, 0, 0));
            RockPile(Spot(a, 10f, -9f, 0f), R(2.4f, 3f), R(2.6f, 3.4f), V3(-1, 0, 0));
            RockCluster(Spot(a, -11f, 8f, 0f), 2.5f, 3);
            RockCluster(Spot(a, 12f, 9f, 0f), 2.5f, 3);
            Perch(a, Spot(a, -15f, -4f, 0f), 0f);
            Perch(a, Spot(a, 15f, -3f, 0f), 0f);
            Perch(a, Spot(a, -12f, 2f, k_Ridge), 0f);
            Perch(a, Spot(a, 13f, 2f, k_Ridge), 0f);
            ArenaTrees(a, 6);
        }

        // 8 Clareira de Anéis (chefe, Rei Fungo): clareira redonda e plana (as ondas de choque do chefe cruzam o chão),
        // com anéis de lajes no chão e um degrau de ruína de 1,2 m em volta (duas rampas) e pedras em pé formando um
        // círculo em cima dele; portas ao sul e ao norte (a saída segue até a borda norte do mapa)
        static float RingDistance(Arena a, Vector2Int cell)
        {
            var d = new Vector2((cell.x + 0.5f - a.Center.x) / a.RadiusX, (cell.y + 0.5f - a.Center.y) / a.RadiusZ);
            return d.magnitude;
        }

        const float k_RingStep = 1.2f;

        static void ShapeRings(Arena a)
        {
            foreach (Vector2Int cell in Cells(a))
            {
                float q = RingDistance(a, cell);
                bool door = Mathf.Abs(cell.x + 0.5f - a.Center.x - 0.5f) <= 2.5f;
                if (q > 0.84f && !door)
                {
                    s_Kind[cell.x, cell.y] = Kind.Stone;
                    s_Height[cell.x, cell.y] = k_RingStep;
                }
                else if (q < 0.12f || q > 0.3f && q < 0.36f || q > 0.6f && q < 0.66f)
                    s_Kind[cell.x, cell.y] = Kind.Stone;
            }

            AddRamp(a, a.Center + new Vector2(-a.RadiusX * 0.95f, 0f), V(1, 0), 3, 1, 0f, k_RingStep, false);
            AddRamp(a, a.Center + new Vector2(a.RadiusX * 0.95f, 0f), V(-1, 0), 3, 1, 0f, k_RingStep, false);
            CoverRings(a);
        }

        static void DressRings(Arena a)
        {
            // Pedras em pé de antes (2026-11-16: viraram o círculo de menires do DetailRings): sorteadas numa malha
            // descartada, para o resto do mapa nascer igual
            RuinMesh keptRocks = s_Rocks;
            GridSceneKit.Cards keptVines = ArquipelagoRuinKit.Vines;
            s_Rocks = new RuinMesh(41, 1);
            ArquipelagoRuinKit.Vines = new GridSceneKit.Cards();
            for (int i = 0; i < 18; i++)
            {
                float angle = i * 20f + R(-4f, 4f);
                if (Mathf.Abs(Mathf.DeltaAngle(angle, 90f)) < 14f || Mathf.Abs(Mathf.DeltaAngle(angle, 270f)) < 14f ||
                    Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 12f || Mathf.Abs(Mathf.DeltaAngle(angle, 180f)) < 12f)
                    continue;
                float t = angle * Mathf.Deg2Rad;
                Vector3 foot = Spot(a, Mathf.Cos(t) * a.RadiusX * 0.92f, Mathf.Sin(t) * a.RadiusZ * 0.92f, k_RingStep);
                float height = R(3.5f, 6.5f);
                Quaternion yaw = Quaternion.Euler(R(-4f, 4f), -angle + R(-10f, 10f), R(-4f, 4f));
                var footprint = new Vector2(R(1.6f, 2.2f), R(1f, 1.4f));
                if (s_Random.NextDouble() < 0.25)
                {
                    // Caída
                    BlockMesh.ChamferBox(s_Rocks.Pick(), foot + Vector3.up * 0.5f, new Vector3(footprint.x, 1f, height),
                        yaw * Quaternion.Euler(0f, 90f, 0f), 0.15f);
                    continue;
                }

                ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), foot + Vector3.up * (height * 0.5f - 0.3f), footprint, height,
                    yaw, 0.18f);
                ArquipelagoRuinKit.VinesOnBlock(foot + Vector3.up * (height * 0.5f), footprint, height, yaw,
                    Spot(a, 0f, 0f, 0f) - foot, s_Random, 0.6f);
            }

            s_Rocks = keptRocks;
            ArquipelagoRuinKit.Vines = keptVines;

            Perch(a, Spot(a, -a.RadiusX * 0.9f, a.RadiusZ * 0.35f, k_RingStep), 0f);
            Perch(a, Spot(a, a.RadiusX * 0.9f, -a.RadiusZ * 0.35f, k_RingStep), 0f);
            Perch(a, Spot(a, a.RadiusX * 0.62f, a.RadiusZ * 0.7f, k_RingStep), 0f);
            // quarto poleiro (pedido do usuário em 2026-11-13: os reforços do chefe são só Flores-canhão)
            Perch(a, Spot(a, -a.RadiusX * 0.62f, -a.RadiusZ * 0.7f, k_RingStep), 0f);
            DetailRings(a);
        }

        // ---------- geração ----------

        [MenuItem("Ícaro/Bosque/Gerar Bosque", priority = 43)]
        static void GenerateScene() => Generate(k_SceneName, k_SceneName, false, null);

        // Gera o Bosque na cena 'sceneName' (malhas com o prefixo 'prefix'). Com 'openNorth', a trilha da saída do
        // chefe chega à borda norte do mapa sem parede nem floresta na frente (OpenEndPoint: o próximo trecho da Via
        // continua dali) e a parede preta do fundo fecha a borda norte nos dois lados. 'extend' monta mais coisas na
        // mesma cena antes de salvar (o desfiladeiro e o Arquipélago).
        public static void Generate(string sceneName, string prefix, bool openNorth,
            System.Action<Scene, Transform> extend)
        {
            s_SceneName = sceneName;
            // Guarda os ajustes de relevo e o que o usuário mexeu na cena aberta antes de apagá-la (ajustes manuais)
            BosqueTerrainPatches.BeginGeneration();
            ManualAdjustmentsTool.AutoSave(ScenePath);
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            s_Prefix = prefix;
            s_OpenNorth = openNorth;

            try
            {
                ManualAdjustmentsTool.Begin("Bosque");
                RuinMesh.ClearNoMoss();
                EditorUtility.DisplayProgressBar("Bosque", "Texturas", 0.1f);
                s_Theme = GridThemes.Bosque();
                s_Theme.SceneName = s_SceneName;
                s_Forest = s_Theme.Materials;
                CharcoTextureKit.AddWater(s_Forest);
                s_Stone = ArquipelagoTextureKit.Build();
                ArquipelagoBuilder.UseMaterials(s_Stone);
                Material sky = GridSceneKit.NightSkyMaterial(s_Theme);
                s_Random = new System.Random(2027);

                // Os troncos e raízes saíram: apaga as malhas que as gerações anteriores deixaram
                foreach (string guid in AssetDatabase.FindAssets("Arquipelago_Bosque_Troncos", new[] { GridSceneKit.MeshFolder }))
                    AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));

                EditorUtility.DisplayProgressBar("Bosque", "Mapa", 0.2f);
                BuildMap();

                EditorUtility.DisplayProgressBar("Bosque", "Cena", 0.3f);
                BiomePalettes.Current = BiomePalettes.Bosque;
                VisualSettingsBuilder.Result visuals = VisualSettingsBuilder.Apply(BiomePalettes.Bosque);
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Transform systems = SceneSystemsBuilder.BuildSystems(scene, visuals);
                GridSceneKit.ApplyNight(s_Theme, sky, systems);

                s_World = new GameObject("Mapa").transform;
                GridSceneKit.ActiveBatch = new GridSceneKit.BillboardBatch(s_World);
                s_Rocks = new RuinMesh(41, 1);
                s_Ruins = new RuinMesh(42);
                ArquipelagoRuinKit.Vines = new GridSceneKit.Cards();
                ArquipelagoRuinKit.VineMaterial = s_Stone.Vine;
                ArquipelagoRuinKit.VineSize = s_Stone.VineSize;

                ClearPieceMeshes();   // peças soltas (BosquePieces): as malhas da geração anterior saem
                BuildTerrain();
                BuildRamps();
                AddWaterMap();
                BankRocks();
                // Da sala 5 em diante, cada sala com o próprio sorteio (2026-11-21): refazer uma sala não muda as outras
                // nem o que vem depois delas. As salas 1 a 4 continuam no sorteio de antes.
                System.Random shared = null;
                foreach (Arena arena in s_Arenas)
                {
                    if (arena.Number >= 5)
                    {
                        shared ??= s_Random;
                        s_Random = new System.Random(5000 + arena.Number * 101);
                    }

                    arena.Dress(arena);
                }

                if (shared != null)
                    s_Random = shared;
                BuildStart();
                BuildLift();   // planta v3: torre, ponte, plataforma e casa do guincho da sala 7
                BuildChasmMist();   // névoa dentro da fenda funda (BosqueChasm)

                EditorUtility.DisplayProgressBar("Bosque", "Floresta", 0.45f);
                int forest = PlaceForest();
                ArquipelagoBuilder.CreateRuin(s_Prefix + "_Rochas", s_Rocks, new[] { s_Forest.Rock }, s_World, true, -100f);
                ArquipelagoBuilder.CreateRuin(s_Prefix + "_Ruinas", s_Ruins, s_Stone.StoneTones, s_World, true, -100f,
                    mossMask: RuinMoss, maskSmall: true);
                ArquipelagoRuinKit.Vines.Build(s_Prefix + "_Trepadeiras", s_World);
                ArquipelagoRuinKit.Vines = null;
                // Ajustes manuais: peças, árvores, moitas e cópias feitas à mão (antes das salas, do NavMesh e do lote)
                ManualAdjustmentsTool.Apply(s_World, null);

                var arenasRoot = new GameObject("Arenas").transform;
                arenasRoot.SetParent(s_World, false);
                var rooms = new List<(Arena arena, RoomManager room, NavMeshSurface surface)>();
                foreach (Arena arena in s_Arenas)
                {
                    RoomManager room = BuildRoom(arena, arenasRoot, out NavMeshSurface surface);
                    AttachLiftObjective(arena, room);
                    AttachQuarryObjective(arena, room);
                    AttachTempleObjective(arena, room);
                    rooms.Add((arena, room, surface));
                }

                PlacePlayer(scene);
                BiomeZone zone = GridSceneKit.AddBiomeZone(s_Theme,
                    OnSurface(CraterPoint(BosqueCrater.RampTop + 1.5f, BosqueCrater.RampAngle * Mathf.Rad2Deg)),
                    new Vector3(20f, 12f, 2f), s_World);
                AddDebugTeleport(systems, zone);
                extend?.Invoke(scene, s_World);
                // O que nasceu depois dos ajustes (salas, jogador; na Via, o desfiladeiro e o Arquipélago); o lote dos
                // sprites é montado depois, já com as árvores movidas, apagadas e copiadas
                ManualAdjustmentsTool.ApplyLate();

                GridSceneKit.ActiveBatch.Build(s_Prefix + "_Sprite");
                GridSceneKit.ActiveBatch = null;
                // Do chão de baixo (100 m abaixo, planta v3) até o alto do platô
                GridSceneKit.AddOcclusionArea("Oclusao_Bosque", s_World,
                    new Vector3(k_Width * k_Cell * 0.5f, 25f - k_Drop * 0.5f, s_Depth * k_Cell * 0.5f),
                    new Vector3(k_Width * k_Cell, 110f + k_Drop, s_Depth * k_Cell));
                // O jogador do Microgame morre abaixo de -50 m; o chão de baixo fica a -100 m (e, na Via, o mar do
                // Arquipélago mais abaixo)
                var kill = new GameObject("Altura_Queda").AddComponent<WorldKillHeight>();
                kill.transform.SetParent(s_World, false);
                kill.Height = -k_Drop - 160f;
                GridSceneKit.AddDistanceCulling(s_World, 300f, "Mar", "Gigantes_Fundo", "Feixe_Farol", "Destroco_",
                    "AnelGirando");

                Physics.SyncTransforms();
                int perches = 0, valid = 0;
                foreach ((Arena arena, RoomManager room, NavMeshSurface _) in rooms)
                    room.HighSpawnPoints = PlaceHighPoints(arena, room.transform, ref perches, ref valid);

                EditorSceneManager.SaveScene(scene, ScenePath);
                int spawns = 0;
                for (int i = 0; i < rooms.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Bosque", $"NavMesh e spawns: {rooms[i].arena.Name}",
                        0.6f + 0.35f * i / rooms.Count);
                    GridSceneKit.BakeNavMesh(rooms[i].surface, NavMeshFolder, $"Arena_{rooms[i].arena.Number}");
                    spawns += PlaceSpawns(rooms[i].arena, rooms[i].room);
                }

                BosqueTerrainPatches.PlaceInScene();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                EditorUtility.DisplayProgressBar("Bosque", "Oclusão (alguns minutos)", 0.97f);
                GridSceneKit.BakeOcclusion();
                EditorSceneManager.SaveScene(scene);
                ManualAdjustmentsTool.TakeSnapshot(scene);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Ícaro] Bosque gerado em {ScenePath}: {s_Arenas.Length} salas, {forest} árvores no cerco, " +
                          $"{valid} de {perches} poleiros com linha de visão, {spawns} pontos de spawn. Dê Play nessa " +
                          "cena (F6/F7 pulam entre as salas).");
            }
            finally
            {
                ManualAdjustmentsTool.End();
                BosqueTerrainPatches.EndGeneration();
                GridSceneKit.ActiveBatch = null;
                ArquipelagoRuinKit.Vines = null;
                EditorUtility.ClearProgressBar();
            }
        }

        // ---------- mapa ----------

        static bool InMap(int x, int z) => x >= 0 && z >= 0 && x < k_Width && z < s_Depth;

        static Vector3 CellToWorld(Vector2 cell, float y = 0f) => new Vector3(cell.x * k_Cell, y, cell.y * k_Cell);

        static Vector3 CellCenter(Vector2Int cell) =>
            GridSceneKit.CellCenter(cell.x, cell.y) + Vector3.up * s_Height[cell.x, cell.y];

        static Vector3 V3(float x, float y, float z) => new Vector3(x, y, z);

        // Ponto da sala em células a partir do centro, na altura dada
        static Vector3 Spot(Arena a, float dx, float dz, float y) =>
            CellToWorld(a.Center + new Vector2(dx, dz), a.Base + y);

        static bool InEllipse(Vector2 cell, Vector2 center, float rx, float rz, float noise, float phase)
        {
            Vector2 d = cell - center;
            var q = new Vector2(d.x / rx, d.y / rz);
            float angle = Mathf.Atan2(q.y, q.x);
            float limit = 1f + noise * (Mathf.Sin(3f * angle + phase) + 0.7f * Mathf.Sin(5f * angle + 2f * phase));
            return q.magnitude <= limit;
        }

        static IEnumerable<Vector2Int> Cells(Arena a)
        {
            for (int x = a.Bounds.xMin; x < a.Bounds.xMax; x++)
            for (int z = a.Bounds.yMin; z < a.Bounds.yMax; z++)
            {
                if (s_Owner[x, z] == a.Index + 1)
                    yield return V(x, z);
            }
        }

        static bool IsWalkable(Kind kind) =>
            kind == Kind.Floor || kind == Kind.Path || kind == Kind.Shallow || kind == Kind.Stone;

        static bool Walkable(int x, int z) => InMap(x, z) && IsWalkable(s_Kind[x, z]);

        static bool IsWater(Kind kind) => kind == Kind.Shallow || kind == Kind.Deep;

        static void BuildMap()
        {
            s_Arenas = Arenas();
            s_Depth = k_MapDepth;
            s_Kind = new Kind[k_Width, s_Depth];
            s_Height = new float[k_Width, s_Depth];
            s_Owner = new int[k_Width, s_Depth];
            s_Ramp = new int[k_Width, s_Depth];
            s_Fixed = new bool[k_Width, s_Depth];
            s_Covered = null;
            s_Turned.Clear();
            s_Clear = new bool[k_Width, s_Depth];
            s_NoBarrier = new bool[k_Width, s_Depth];
            s_WaterSurf = new float[k_Width, s_Depth];
            for (int x = 0; x < k_Width; x++)
            for (int z = 0; z < s_Depth; z++)
                s_WaterSurf[x, z] = float.NaN;
            s_Ramps.Clear();
            s_Rivers.Clear();
            s_Paths.Clear();
            s_TreeBlocks.Clear();
            MarkLiftBridge();   // planta v3: a ponte do elevador sai do fim do caminho sem parede invisível

            // Salas: elipses com o contorno ondulado, na altura do relevo em volta; entrada e saída nas colunas das
            // portas; o relevo de dentro de cada uma (terraços, água, rampas) sobe junto com a altura dela
            for (int i = 0; i < s_Arenas.Length; i++)
            {
                Arena a = s_Arenas[i];
                a.Index = i;
                a.Base = Mathf.Round(BaseTerrain(a.Center.x * k_Cell, a.Center.y * k_Cell) * 10f) / 10f;
                int reachX = Mathf.CeilToInt(a.RadiusX * 1.3f), reachZ = Mathf.CeilToInt(a.RadiusZ * 1.3f);
                a.Bounds = new RectInt(Mathf.FloorToInt(a.Center.x) - reachX, Mathf.FloorToInt(a.Center.y) - reachZ,
                    reachX * 2 + 1, reachZ * 2 + 1);
                for (int x = a.Bounds.xMin; x < a.Bounds.xMax; x++)
                for (int z = a.Bounds.yMin; z < a.Bounds.yMax; z++)
                {
                    if (!InMap(x, z) ||
                        !InEllipse(new Vector2(x + 0.5f, z + 0.5f), a.Center, a.RadiusX, a.RadiusZ, a.Noise, a.Phase))
                        continue;
                    s_Kind[x, z] = Kind.Floor;
                    s_Owner[x, z] = i + 1;
                }

                int entranceX = Mathf.FloorToInt(a.Center.x) + a.EntranceDX;
                int exitX = Mathf.FloorToInt(a.Center.x) + a.ExitDX;
                int ez = Mathf.FloorToInt(a.Center.y);
                while (s_Owner[entranceX, ez - 1] == i + 1)
                    ez--;
                a.Entrance = V(entranceX, ez);
                int xz = Mathf.FloorToInt(a.Center.y);
                while (s_Owner[exitX, xz + 1] == i + 1)
                    xz++;
                a.Exit = V(exitX, xz);

                int ramps = s_Ramps.Count;
                a.Shape(a);
                foreach (Vector2Int cell in Cells(a))
                    s_Height[cell.x, cell.y] += a.Base;
                for (int r = ramps; r < s_Ramps.Count; r++)
                {
                    s_Ramps[r].Low += a.Base;
                    s_Ramps[r].High += a.Base;
                }
            }

            BuildRivers();
            BuildStartFeatures();
            BuildTerrainField();

            // Clareiras e margens fora das salas: na altura do relevo
            for (int x = 0; x < k_Width; x++)
            for (int z = 0; z < s_Depth; z++)
            {
                if (s_Owner[x, z] == 0 && !s_Fixed[x, z] && s_Kind[x, z] == Kind.Floor)
                    s_Height[x, z] = TerrainCell(x, z);
            }

            // Caminhos
            s_Paths.AddRange(Paths(s_Arenas));
            foreach (PathSpec path in s_Paths)
                CarvePath(path);

            Arena boss = s_Arenas[s_Arenas.Length - 1];
            PathSpec exit = s_Paths[s_Paths.Count - 1];
            int endX = Mathf.FloorToInt(exit.Samples[exit.Samples.Count - 1].x);
            OpenEndStart = CellCenter(boss.Exit);
            // Na altura do fim da trilha (planta v3: -100 m; antes ficava em 0 e a Via e o Arquipélago não desciam)
            OpenEndPoint = GridSceneKit.CellCenter(endX, s_Depth - 1) + Vector3.forward * (k_Cell * 0.5f) +
                           Vector3.up * (exit.Heights != null && exit.Heights.Length > 0
                               ? exit.Heights[exit.Heights.Length - 1]
                               : GroundAt(endX, s_Depth - 1));

            ComputeDistances();
            ComputeCorners();
            ComputeTrail();
        }

        // ---------- relevo ----------

        // Penhasco (planta, metros): ao sul dele fica o platô onde a cápsula caiu, 38 m acima do vale
        const float k_PlateauHeight = 38f;

        static readonly Vector2[] k_CliffLine =
        {
            new Vector2(-300, 150), new Vector2(150, 175), new Vector2(210, 192), new Vector2(262, 200),
            new Vector2(300, 202), new Vector2(340, 198), new Vector2(380, 205), new Vector2(430, 196),
            new Vector2(480, 185), new Vector2(1100, 165),
        };

        // Paredão da planta v3 (pedido do usuário em 2026-11-21): tudo até a sala 7 fica no alto e, ao norte dela, o
        // chão cai uns 100 m até o chão de baixo, onde ficam a trilha até a Clareira de Anéis e a saída para a Via. O
        // alto mantém as alturas de antes (as peças e os ajustes manuais do sul continuam no lugar); quem desce é o
        // chão do norte. A linha passa logo ao norte da sala 7 (o elevador de carga fica na beira) e, a oeste, depois
        // do encontro dos rios (o rio junto despenca do paredão)
        const float k_Drop = 100f;

        static readonly Vector2[] k_HighCliffLine =
        {
            new Vector2(-300, 1520), new Vector2(120, 1545), new Vector2(230, 1556), new Vector2(300, 1560),
            new Vector2(355, 1543), new Vector2(400, 1520), new Vector2(430, 1513), new Vector2(465, 1516),
            new Vector2(530, 1530), new Vector2(640, 1548), new Vector2(1100, 1560),
        };

        // Pé do elevador de carga (planta), no chão de baixo, de frente para a saída da sala 7
        static readonly Vector2 k_LiftFoot = P(430, 1540);

        // Distância (m) até a linha do paredão, torta por ruído: positiva no alto, negativa no chão de baixo
        static float HighSigned(float wx, float wz)
        {
            float py = wz - k_PlanSouth;
            if (py < 1440f)
                return 99f;
            if (py > 1640f)
                return -99f;
            var point = new Vector2(wx, py);
            float best = float.MaxValue, sign = 1f;
            for (int i = 0; i + 1 < k_HighCliffLine.Length; i++)
            {
                Vector2 a = k_HighCliffLine[i], b = k_HighCliffLine[i + 1];
                float t = Mathf.Clamp01(Vector2.Dot(point - a, b - a) / (b - a).sqrMagnitude);
                float d = (point - Vector2.Lerp(a, b, t)).sqrMagnitude;
                if (d >= best)
                    continue;
                best = d;
                sign = (b.x - a.x) * (point.y - a.y) - (b.y - a.y) * (point.x - a.x) < 0f ? 1f : -1f;
            }

            return Mathf.Sqrt(best) * sign + (Mathf.PerlinNoise(wx * 0.04f + 71.3f, wz * 0.04f + 19.6f) - 0.5f) * 6f +
                   (Mathf.PerlinNoise(wx * 0.15f + 13.1f, wz * 0.15f + 44.7f) - 0.5f) * 2f;
        }

        // Quanto do desnível do paredão (0 no alto, 1 no chão de baixo): três lances quase verticais com dois
        // ressaltos em alturas variadas e um talude de pedra e terra ao pé
        static float LowMask(float wx, float wz)
        {
            float d = HighSigned(wx, wz);
            if (d >= 0f)
                return 0f;
            float t = -d;
            if (t >= 26f)
                return 1f;
            float ledge1 = 0.3f + (Mathf.PerlinNoise(wx * 0.025f + 9.5f, wz * 0.025f + 3.2f) - 0.5f) * 0.16f;
            float ledge2 = 0.66f + (Mathf.PerlinNoise(wx * 0.025f + 2.5f, wz * 0.025f + 7.7f) - 0.5f) * 0.14f;
            if (t < 2.5f)
                return Mathf.Lerp(0f, ledge1 - 0.02f, Mathf.SmoothStep(0f, 1f, t / 2.5f));
            if (t < 4f)
                return Mathf.Lerp(ledge1 - 0.02f, ledge1 + 0.02f, (t - 2.5f) / 1.5f);
            if (t < 7f)
                return Mathf.Lerp(ledge1 + 0.02f, ledge2 - 0.02f, Mathf.SmoothStep(0f, 1f, (t - 4f) / 3f));
            if (t < 8.5f)
                return Mathf.Lerp(ledge2 - 0.02f, ledge2 + 0.02f, (t - 7f) / 1.5f);
            if (t < 12f)
                return Mathf.Lerp(ledge2 + 0.02f, 0.94f, Mathf.SmoothStep(0f, 1f, (t - 8.5f) / 3.5f));
            float k = (t - 12f) / 14f;
            return Mathf.Lerp(0.94f, 1f, 1f - (1f - k) * (1f - k));
        }

        // Distância (m) até a linha do penhasco, com a linha torta por ruído: positiva no platô, negativa no vale
        static float CliffSigned(float wx, float wz)
        {
            float py = wz - k_PlanSouth;
            if (py > 250f)
                return -99f;
            if (py < 110f)
                return 99f;
            var point = new Vector2(wx, py);
            float best = float.MaxValue, sign = 1f;
            for (int i = 0; i + 1 < k_CliffLine.Length; i++)
            {
                Vector2 a = k_CliffLine[i], b = k_CliffLine[i + 1];
                float t = Mathf.Clamp01(Vector2.Dot(point - a, b - a) / (b - a).sqrMagnitude);
                float d = (point - Vector2.Lerp(a, b, t)).sqrMagnitude;
                if (d >= best)
                    continue;
                best = d;
                sign = (b.x - a.x) * (point.y - a.y) - (b.y - a.y) * (point.x - a.x) < 0f ? 1f : -1f;
            }

            return Mathf.Sqrt(best) * sign + (Mathf.PerlinNoise(wx * 0.05f + 31.7f, wz * 0.05f + 8.2f) - 0.5f) * 5f +
                   (Mathf.PerlinNoise(wx * 0.17f + 3.3f, wz * 0.17f + 14.1f) - 0.5f) * 1.6f;
        }

        // Quanto do platô (0 no vale, 1 em cima): a face desce em dois lances quase verticais com um ressalto no meio
        // (em altura variada) e um talude de terra ao pé
        static float PlateauMask(float wx, float wz)
        {
            float d = CliffSigned(wx, wz);
            if (d >= 0f)
                return 1f;
            float t = -d;
            if (t >= 22f)
                return 0f;
            float ledge = 0.5f + (Mathf.PerlinNoise(wx * 0.03f + 5.5f, wz * 0.03f + 1.2f) - 0.5f) * 0.3f;
            if (t < 3f)
                return Mathf.Lerp(1f, ledge + 0.03f, Mathf.SmoothStep(0f, 1f, t / 3f));
            if (t < 4.6f)
                return Mathf.Lerp(ledge + 0.03f, ledge - 0.03f, (t - 3f) / 1.6f);
            if (t < 8f)
                return Mathf.Lerp(ledge - 0.03f, 0.07f, Mathf.SmoothStep(0f, 1f, (t - 4.6f) / 3.4f));
            float k = 1f - (t - 8f) / 14f;
            return 0.07f * k * k;
        }

        // Na face de rocha do penhasco (o chão orgânico pinta rocha nas faces íngremes dali)
        static bool OnCliff(float wx, float wz)
        {
            float high = HighSigned(wx, wz);
            if (high > -13f && high < 1.5f)
                return true;
            float d = CliffSigned(wx, wz);
            if (d > -10.5f && d < 2.5f || wx > 309f && wx < 353f && wz > 228f && wz < 256f)
                return true;
            // As paredes do precipício (o canto é de rocha se uma das quatro células em volta é do precipício)
            int x = Mathf.RoundToInt(wx / k_Cell), z = Mathf.RoundToInt(wz / k_Cell);
            return CanyonAt(x, z) || CanyonAt(x - 1, z) || CanyonAt(x, z - 1) || CanyonAt(x - 1, z - 1);
        }

        // Relevo de fundo (metros): o platô da queda ao sul, os morros da planta e duas camadas de ruído; perto da
        // borda norte desce ao 0 (o desfiladeiro da Via começa nessa altura). A cratera não entra aqui: é somada
        // depois, em detalhe (BosqueCrater). Por cima, o corte da escadaria e os ajustes de relevo à mão (BosqueTerrainPatches)
        static float BaseTerrain(float wx, float wz) =>
            BosqueTerrainPatches.Apply(wx, wz, StairCut(wx, wz, RawTerrain(wx, wz)));

        static float RawTerrain(float wx, float wz)
        {
            float px = wx, py = wz - k_PlanSouth, h = 0f;
            foreach (Vector4 hill in k_Hills)
            {
                float dx = px - hill.x, dy = py - hill.y;
                h += hill.w * Mathf.Exp(-(dx * dx + dy * dy) / (2f * hill.z * hill.z));
            }

            h += (Mathf.PerlinNoise(wx * 0.009f + 11.3f, wz * 0.009f + 4.7f) - 0.5f) * 5f;
            h += (Mathf.PerlinNoise(wx * 0.045f + 2.1f, wz * 0.045f + 9.4f) - 0.5f) * 0.9f;
            float north = k_MapDepth * k_Cell;
            h *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(north - 120f, north - 16f, wz));
            return h + k_PlateauHeight * PlateauMask(wx, wz) - k_Drop * LowMask(wx, wz);
        }

        static bool InExt(int x, int z) =>
            x >= -k_Margin && z >= -k_Margin && x < k_Width + k_Margin && z < s_Depth + k_Margin;

        // Relevo (com os vales dos rios) no centro da célula, também além da grade
        static float TerrainCell(int x, int z) =>
            InExt(x, z) ? s_Terrain[x + k_Margin, z + k_Margin] : BaseTerrain((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell);

        // Relevo num ponto qualquer (células), interpolado entre os centros
        static float TerrainAt(Vector2 cell)
        {
            float fx = cell.x - 0.5f, fz = cell.y - 0.5f;
            int x = Mathf.FloorToInt(fx), z = Mathf.FloorToInt(fz);
            float tx = fx - x, tz = fz - z;
            return Mathf.Lerp(Mathf.Lerp(TerrainCell(x, z), TerrainCell(x + 1, z), tx),
                Mathf.Lerp(TerrainCell(x, z + 1), TerrainCell(x + 1, z + 1), tx), tz);
        }

        static void BuildTerrainField()
        {
            int w = k_Width + 2 * k_Margin, d = s_Depth + 2 * k_Margin;
            s_Terrain = new float[w, d];
            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++)
                s_Terrain[x, z] = BaseTerrain((x - k_Margin + 0.5f) * k_Cell, (z - k_Margin + 0.5f) * k_Cell);

            // Vale de cada rio: o chão desce até a margem (0,6 m acima da água) e sobe com 45% de inclinação; no
            // precipício, uma faixa de margem de 2 m de cada lado e paredes quase verticais (400%) até o planalto
            s_CanyonCell = new bool[w, d];
            var before = (float[,])s_Terrain.Clone();
            foreach (River river in s_Rivers)
            {
                int reach = Mathf.CeilToInt((river.HalfWidth + 40f) / k_Cell);
                for (int i = 0; i < river.Points.Count; i += river.Canyon ? 1 : 2)
                {
                    Vector2 p = river.Points[i];
                    float surface = river.Surface[i];
                    float canyon = CanyonWeight(river, p);
                    int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.y);
                    for (int x = cx - reach; x <= cx + reach; x++)
                    for (int z = cz - reach; z <= cz + reach; z++)
                    {
                        // O vale do rio não corta o penhasco (nem o do riacho do platô passa da beira)
                        if (!InExt(x, z))
                            continue;
                        float cliff = CliffSigned((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell);
                        if (river.Plateau ? cliff < -1f : cliff > -9f)
                            continue;
                        if (HighSide(river, x, z, -1f, -14f))
                            continue;
                        float meters = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), p) * k_Cell;
                        float floor = river.HalfWidth + 2f * canyon;
                        float limit = surface + 0.6f + Mathf.Lerp(0.45f, 4f, canyon) * Mathf.Max(0f, meters - floor);
                        ref float t = ref s_Terrain[x + k_Margin, z + k_Margin];
                        if (limit < t)
                            t = limit;
                    }
                }
            }

            // Células do precipício: onde o relevo desceu mais de 2,5 m pelo rio do precipício
            foreach (River river in s_Rivers)
            {
                if (!river.Canyon)
                    continue;
                int reach = Mathf.CeilToInt((river.HalfWidth + 12f) / k_Cell);
                for (int i = 0; i < river.Points.Count; i += 2)
                {
                    Vector2 p = river.Points[i];
                    if (CanyonWeight(river, p) < 0.5f)
                        continue;
                    int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.y);
                    for (int x = cx - reach; x <= cx + reach; x++)
                    for (int z = cz - reach; z <= cz + reach; z++)
                    {
                        if (InExt(x, z) && before[x + k_Margin, z + k_Margin] - s_Terrain[x + k_Margin, z + k_Margin] > 2.5f)
                            s_CanyonCell[x + k_Margin, z + k_Margin] = true;
                    }
                }
            }

            CarveChasm(before);   // a fenda funda da passagem 2→3 (BosqueChasm)
        }

        // Célula fora do lado do paredão de um rio: o do alto não passa da beira (menos de 'top' m dela) e o de baixo
        // não sobe na face (mais de 'below' m da beira, para o lado do alto)
        static bool HighSide(River river, int x, int z, float top, float below)
        {
            if (!river.HighEnd && !river.Below)
                return false;
            float high = HighSigned((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell);
            return river.HighEnd ? high < top : high > below;
        }

        // Quanto do precipício num ponto do rio (1 nele, 0 no vale comum)
        static float CanyonWeight(River river, Vector2 cell)
        {
            if (!river.Canyon)
                return 0f;
            float planY = cell.y * k_Cell - k_PlanSouth;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(river.CanyonEndY, river.CanyonEndY + 120f, planY));
        }

        // Duas células em volta da beira da fenda ou do precipício: a árvore sorteada mais para o lado da célula e a
        // copa larga ficavam flutuando por cima do corte (pedido do usuário em 2026-11-26)
        static bool NearChasmRim(int x, int z)
        {
            if (ChasmDistance((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell) > 70f)
                return false;
            for (int dx = -2; dx <= 2; dx++)
            for (int dz = -2; dz <= 2; dz++)
                if (CanyonAt(x + dx, z + dz))
                    return true;
            return false;
        }

        static bool CanyonAt(int x, int z) =>
            s_CanyonCell != null && InExt(x, z) && s_CanyonCell[x + k_Margin, z + k_Margin];

        // ---------- curvas ----------

        static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                           (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        // Curva pelos pontos de controle, refeita com pontos a cada 'step' (mesma unidade dos pontos)
        static List<Vector2> Spline(Vector2[] control, float step)
        {
            var dense = new List<Vector2>();
            for (int i = 0; i + 1 < control.Length; i++)
            {
                Vector2 p0 = control[Mathf.Max(i - 1, 0)], p1 = control[i], p2 = control[i + 1];
                Vector2 p3 = control[Mathf.Min(i + 2, control.Length - 1)];
                int n = Mathf.Max(4, Mathf.CeilToInt(Vector2.Distance(p1, p2) / step * 3f));
                for (int k = 0; k < n; k++)
                    dense.Add(CatmullRom(p0, p1, p2, p3, (float)k / n));
            }

            dense.Add(control[control.Length - 1]);
            var result = new List<Vector2> { dense[0] };
            float carry = 0f;
            for (int i = 1; i < dense.Count; i++)
            {
                Vector2 a = dense[i - 1], b = dense[i];
                float segment = Vector2.Distance(a, b);
                while (carry + segment >= step && segment > 1e-5f)
                {
                    a = Vector2.Lerp(a, b, (step - carry) / segment);
                    result.Add(a);
                    segment = Vector2.Distance(a, b);
                    carry = 0f;
                }

                carry += segment;
            }

            Vector2 last = dense[dense.Count - 1];
            if (Vector2.Distance(result[result.Count - 1], last) > step * 0.3f)
                result.Add(last);
            else
                result[result.Count - 1] = last;
            return result;
        }

        // Média móvel de 'radius' amostras para cada lado
        static float[] SmoothValues(float[] values, int radius)
        {
            var result = new float[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                float sum = 0f;
                int count = 0;
                for (int k = Mathf.Max(0, i - radius); k <= Mathf.Min(values.Length - 1, i + radius); k++)
                {
                    sum += values[k];
                    count++;
                }

                result[i] = sum / count;
            }

            return result;
        }

        // ---------- rios ----------

        // Rios da planta v2 (Design/Bosque/planta_v2.png): o Rio Oeste nasce ao pé do penhasco (no poço da cachoeira
        // do platô), margeia as salas 1 e 2 e corre para o norte até sair pela borda; o Rio Leste nasce a leste, corre no
        // fundo do precipício (atravessado pela ponte de pedra entre as salas 2 e 3), vira um vale comum e deságua no
        // Oeste antes da sala do chefe (a confluência)
        static void BuildRivers()
        {
            s_Rivers.Add(new River
            {
                Name = "Rio_Oeste", HalfWidth = 4.5f, Pool = 7.5f, Levels = new Vector2(float.NaN, float.NaN),
                Points = Spline(new[]
                {
                    P(262, 218), P(258, 250), P(250, 300), P(238, 360), P(222, 420), P(192, 480), P(170, 530),
                    P(155, 620), P(142, 780), P(150, 960), P(170, 1150), P(210, 1330), P(270, 1460), P(300, 1520),
                    P(298, 1556),
                }, 0.5f),
                HighEnd = true,
            });

            // Planta v3: o rio junto despenca do paredão num poço e segue pelo chão de baixo até sair pela borda norte
            s_Rivers.Add(new River
            {
                Name = "Rio_Baixo", HalfWidth = 5f, Pool = 9f, Below = true, Levels = new Vector2(float.NaN, float.NaN),
                Points = Spline(new[]
                {
                    P(296, 1592), P(290, 1640), P(276, 1720), P(262, 1820), P(256, 1920), P(252, 2020),
                }, 0.5f),
            });

            // O Rio Leste saiu em 2026-11-21 (pedido do usuário): o precipício dele virou a fenda funda (BosqueChasm)

            // Riacho do platô: vem do sul e despenca do penhasco no poço onde o Rio Oeste nasce
            s_Rivers.Add(new River
            {
                Name = "Riacho_Plato", HalfWidth = 2.4f, Plateau = true, Levels = new Vector2(float.NaN, float.NaN),
                Points = Spline(new[] { P(205, 70), P(225, 105), P(240, 150), P(255, 182), P(261.5f, 198) }, 0.5f),
            });

            AddCreekRivers();

            foreach (River river in s_Rivers)
            {
                int n = river.Points.Count;
                var raw = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float wx = river.Points[i].x * k_Cell, wz = river.Points[i].y * k_Cell;
                    // O rio do alto corre até a beira na altura do alto (o desnível do paredão não entra na média)
                    raw[i] = BaseTerrain(wx, wz) + (river.HighEnd ? k_Drop * LowMask(wx, wz) : 0f);
                }
                float[] smooth = SmoothValues(raw, 20);
                // A água só desce: o rio cava um vale onde o relevo sobe; com alturas dadas (o precipício), nunca acima
                // da reta entre elas
                river.Surface = new float[n];
                if (!float.IsNaN(river.PinStart))
                {
                    float end = float.IsNaN(river.PinEnd) ? river.PinStart : river.PinEnd;
                    for (int i = 0; i < n; i++)
                        river.Surface[i] = Mathf.Lerp(river.PinStart, end, n > 1 ? (float)i / (n - 1) : 0f);
                    continue;
                }

                for (int i = 0; i < n; i++)
                {
                    float level = smooth[i] - 1f;
                    if (!float.IsNaN(river.Levels.x))
                        level = Mathf.Min(level, Mathf.Lerp(river.Levels.x, river.Levels.y, n > 1 ? (float)i / (n - 1) : 0f));
                    river.Surface[i] = i == 0 ? level : Mathf.Min(river.Surface[i - 1] - 0.002f, level);
                }
            }

            // Confluência: o rio que deságua e o outro na mesma altura no encontro (os dois descem até ela em 2%)
            foreach (River river in s_Rivers)
            {
                if (!river.OpenEnd)
                    continue;
                River into = null;
                int at = -1;
                float near = float.MaxValue;
                Vector2 mouth = river.Points[river.Points.Count - 1];
                foreach (River other in s_Rivers)
                {
                    if (other == river || other.Plateau)
                        continue;
                    for (int i = 0; i < other.Points.Count; i++)
                    {
                        float dd = (other.Points[i] - mouth).sqrMagnitude;
                        if (dd < near)
                        {
                            near = dd;
                            into = other;
                            at = i;
                        }
                    }
                }

                if (into == null)
                    continue;
                // Riacho preso na sala: desce em reta da sala até a água do outro rio (o outro não muda)
                if (!float.IsNaN(river.PinStart))
                {
                    float to = Mathf.Min(river.PinStart, into.Surface[at]);
                    for (int i = 0; i < river.Surface.Length; i++)
                        river.Surface[i] = Mathf.Lerp(river.PinStart, to, (float)i / Mathf.Max(1, river.Surface.Length - 1));
                    continue;
                }

                float level = Mathf.Min(river.Surface[river.Surface.Length - 1], into.Surface[at]);
                for (int i = river.Surface.Length - 1, k = 0; i >= 0; i--, k++)
                    river.Surface[i] = Mathf.Min(river.Surface[i], level + k * 0.5f * k_Cell * 0.02f);
                for (int i = at, k = 0; i >= 0; i--, k++)
                    into.Surface[i] = Mathf.Min(into.Surface[i], level + k * 0.5f * k_Cell * 0.02f);
                for (int i = at + 1; i < into.Surface.Length; i++)
                    into.Surface[i] = Mathf.Min(into.Surface[i], into.Surface[i - 1] - 0.002f);
            }

            foreach (River river in s_Rivers)
            {
                int n = river.Points.Count;
                // Células: o leito, mais estreito na nascente e no fim
                var best = new Dictionary<Vector2Int, (float distance, int index)>();
                float length = n * 0.5f * k_Cell;
                for (int i = 0; i < n; i++)
                {
                    float along = i * 0.5f * k_Cell;
                    float width = river.HalfWidth * Mathf.Lerp(0.35f, 1f,
                        Mathf.SmoothStep(0f, 1f, Mathf.Min(river.OpenStart ? 1f : along / 60f,
                            river.Plateau || river.HighEnd || river.OpenEnd || river.WideEnd ? 1f : (length - along) / 40f)));
                    if (river.Pool > 0f)
                        width = Mathf.Max(width, river.Pool * Mathf.Clamp01(1.15f - along / (river.Pool * 2f)));
                    float radius = width / k_Cell;
                    Vector2 p = river.Points[i];
                    for (int x = Mathf.FloorToInt(p.x - radius) - 1; x <= p.x + radius + 1; x++)
                    for (int z = Mathf.FloorToInt(p.y - radius) - 1; z <= p.y + radius + 1; z++)
                    {
                        if (!InMap(x, z) || s_Owner[x, z] != 0)
                            continue;
                        float distance = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), p);
                        float cliff = CliffSigned((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell);
                        if (river.Plateau ? cliff < 0.5f : cliff > -9f)
                            continue;
                        if (HighSide(river, x, z, 0.5f, -14f))
                            continue;
                        if (distance > radius || best.TryGetValue(V(x, z), out var old) && old.distance <= distance)
                            continue;
                        best[V(x, z)] = (distance, i);
                    }
                }

                foreach (KeyValuePair<Vector2Int, (float distance, int index)> cell in best)
                {
                    Vector2Int c = cell.Key;
                    if (s_Kind[c.x, c.y] != Kind.Void && s_Kind[c.x, c.y] != Kind.Deep)
                        continue;
                    float surface = river.Surface[cell.Value.index];
                    s_Kind[c.x, c.y] = Kind.Deep;
                    s_Height[c.x, c.y] = surface - (k_RiverSurface - k_RiverBed);
                    s_WaterSurf[c.x, c.y] = surface;
                }
            }
        }

        // Riacho da sala 2 fora dela (pedido do usuário em 2026-11-16: ele sumia nas duas bordas da sala): a leste nasce
        // num poço na encosta e desce até a sala; a oeste sai da sala e deságua no Rio Oeste. Os dois na altura da água
        // da sala onde encostam nela
        static void AddCreekRivers()
        {
            Arena a = System.Array.Find(s_Arenas, arena => arena.Shape == ShapeCreek);
            if (a == null)
                return;
            float room = a.Base + k_RiverSurface;
            Vector2 C(float x) => new Vector2(x, CreekZ(a, x));
            float east = a.Center.x + a.RadiusX, west = a.Center.x - a.RadiusX;

            s_Rivers.Add(new River
            {
                Name = "Riacho_Nascente", HalfWidth = 3f, Pool = 4.5f, WideEnd = true,
                PinStart = room + 1.4f, PinEnd = room,
                Points = Spline(new[]
                {
                    C(east + 24f) + new Vector2(0f, 5f), C(east + 17f) + new Vector2(0f, 3.5f),
                    C(east + 10f) + new Vector2(0f, 0.8f), C(east + 4f), C(east - 1f),
                }, 0.5f),
            });

            // Até o ponto do Rio Oeste mais perto da saída do riacho
            Vector2 start = C(west + 1f), mouth = s_Rivers[0].Points[0];
            foreach (Vector2 p in s_Rivers[0].Points)
            {
                if ((p - C(west - 14f)).sqrMagnitude < (mouth - C(west - 14f)).sqrMagnitude)
                    mouth = p;
            }

            Vector2 mid = Vector2.Lerp(C(west - 6f), mouth, 0.5f) + new Vector2(0f, -3f);
            s_Rivers.Add(new River
            {
                Name = "Riacho_Foz", HalfWidth = 3.2f, OpenStart = true, OpenEnd = true, PinStart = room,
                Points = Spline(new[] { start, C(west - 5f), mid, mouth }, 0.5f),
            });
        }

        // ---------- área inicial ----------

        static Vector2 k_RuinsGlade => P(362, 292);

        // Clareiras e margens fora das salas (chão andável na altura do relevo): a clareira da cratera no platô, a
        // clareira das ruínas no vale e a margem do Rio Oeste
        static void BuildStartFeatures()
        {
            Glade(k_Crater, 10.5f, 10.5f, 0.06f, 0.5f);

            // Na cratera e na terra jogada em volta, sem plantas nem peças sorteadas
            for (int x = Mathf.FloorToInt(k_Crater.x) - 11; x <= k_Crater.x + 11; x++)
            for (int z = Mathf.FloorToInt(k_Crater.y) - 11; z <= k_Crater.y + 11; z++)
            {
                if (InMap(x, z) && Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), k_Crater) * k_Cell <= 19.5f)
                    s_Clear[x, z] = true;
            }

            CliffWalkable();

            // Clareira das ruínas, no vale (o caminho até a sala 1 passa por ela)
            Glade(k_RuinsGlade, 9f, 12f, 0.12f, 2.6f);
        }

        static void Glade(Vector2 center, float rx, float rz, float noise, float phase)
        {
            for (int x = Mathf.FloorToInt(center.x - rx * 1.4f); x <= center.x + rx * 1.4f; x++)
            for (int z = Mathf.FloorToInt(center.y - rz * 1.4f); z <= center.y + rz * 1.4f; z++)
            {
                if (InEllipse(new Vector2(x + 0.5f, z + 0.5f), center, rx, rz, noise, phase))
                    SetGlade(x, z);
            }
        }

        static void SetGlade(int x, int z)
        {
            if (InMap(x, z) && s_Owner[x, z] == 0 && s_Kind[x, z] == Kind.Void)
                s_Kind[x, z] = Kind.Floor;
        }

        // ---------- caminhos ----------

        // Abre um caminho de 6 m pela curva dos pontos: a altura segue o relevo (média de 15 m para cada lado) sem
        // passar de 12% de inclinação, presa nas portas das salas; onde cruza um rio vira um vau (água rasa)
        static void CarvePath(PathSpec path)
        {
            List<Vector2> points = Spline(path.Points, 0.25f);
            int n = points.Count;
            var along = new float[n];
            for (int i = 1; i < n; i++)
                along[i] = along[i - 1] + Vector2.Distance(points[i - 1], points[i]) * k_Cell;
            var raw = new float[n];
            for (int i = 0; i < n; i++)
                raw[i] = TerrainAt(points[i]);

            // Sobre o precipício (a ponte): a altura vai em reta de uma beira à outra, sem seguir o fundo
            var gap = new bool[n];
            for (int i = 0; i < n; i++)
                gap[i] = CanyonAt(Mathf.FloorToInt(points[i].x), Mathf.FloorToInt(points[i].y));
            path.Gaps.Clear();
            for (int i = 0; i < n; i++)
            {
                if (!gap[i])
                    continue;
                int j = i;
                while (j + 1 < n && gap[j + 1])
                    j++;
                int a = Mathf.Max(0, i - 1), b = Mathf.Min(n - 1, j + 1);
                for (int k = i; k <= j; k++)
                    raw[k] = Mathf.Lerp(raw[a], raw[b], (along[k] - along[a]) / Mathf.Max(0.01f, along[b] - along[a]));
                if (along[j] - along[i] > 1.5f)
                    path.Gaps.Add(new Vector2Int(i, j));
                i = j;
            }

            float[] target = SmoothValues(raw, 30);

            float start = path.From != null ? s_Height[path.From.Exit.x, path.From.Exit.y] : GroundOf(points[0]);
            float end = path.EndHeight ?? (path.To != null
                ? s_Height[path.To.Entrance.x, path.To.Entrance.y]
                : GroundOf(points[n - 1]));
            var pins = new List<(float along, float height)> { (0f, start), (along[n - 1], end) };
            for (int i = 0; i < n; i++)
            {
                int x = Mathf.FloorToInt(points[i].x), z = Mathf.FloorToInt(points[i].y);
                if (!gap[i] && InMap(x, z) && s_Kind[x, z] == Kind.Deep && !float.IsNaN(s_WaterSurf[x, z]))
                    pins.Add((along[i], s_WaterSurf[x, z] + 0.12f));
            }

            float[] heights = FitPins(target, along, pins);
            heights = FitPins(SmoothValues(heights, 8), along, pins);
            // A ponte é reta: de 3 m antes a 3 m depois do vão
            foreach (Vector2Int g in path.Gaps)
            {
                int a = Mathf.Max(0, g.x - 6), b = Mathf.Min(n - 1, g.y + 6);
                for (int k = a + 1; k < b; k++)
                    heights[k] = Mathf.Lerp(heights[a], heights[b], (along[k] - along[a]) / Mathf.Max(0.01f, along[b] - along[a]));
            }
            path.Samples = points;
            path.Heights = heights;

            var best = new Dictionary<Vector2Int, (float distance, int index)>();
            for (int i = 0; i < n; i++)
            {
                Vector2 p = points[i];
                for (int x = Mathf.FloorToInt(p.x - k_PathRadius) - 1; x <= p.x + k_PathRadius + 1; x++)
                for (int z = Mathf.FloorToInt(p.y - k_PathRadius) - 1; z <= p.y + k_PathRadius + 1; z++)
                {
                    if (!InMap(x, z) || s_Owner[x, z] != 0 || s_Fixed[x, z])
                        continue;
                    Kind kind = s_Kind[x, z];
                    if (kind != Kind.Void && kind != Kind.Floor && kind != Kind.Path && kind != Kind.Deep)
                        continue;
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), p);
                    if (distance > k_PathRadius || best.TryGetValue(V(x, z), out var old) && old.distance <= distance)
                        continue;
                    best[V(x, z)] = (distance, i);
                }
            }

            foreach (KeyValuePair<Vector2Int, (float distance, int index)> cell in best)
            {
                Vector2Int c = cell.Key;
                float h = heights[cell.Value.index];
                // Debaixo da ponte o precipício fica como está (sem parede invisível: o guarda-corpo segura)
                if (gap[cell.Value.index] || CanyonAt(c.x, c.y) && h - TerrainCell(c.x, c.y) > 2.5f)
                {
                    s_NoBarrier[c.x, c.y] = true;
                    s_Clear[c.x, c.y] = true;
                    continue;
                }

                if (s_Kind[c.x, c.y] == Kind.Deep)
                {
                    s_Kind[c.x, c.y] = Kind.Shallow;
                    s_Height[c.x, c.y] = h + k_RiverBed;
                }
                else
                {
                    s_Kind[c.x, c.y] = Kind.Path;
                    s_Height[c.x, c.y] = h;
                }
            }

            if (path.To != null)
            {
                int i = Mathf.Max(0, n - 1 - 20);
                path.To.Approach = CellToWorld(points[i], heights[i]);
            }
        }

        // Altura de um ponto solto de caminho: a da clareira em que ele está ou a do relevo
        static float GroundOf(Vector2 cell)
        {
            int x = Mathf.FloorToInt(cell.x), z = Mathf.FloorToInt(cell.y);
            return InMap(x, z) && s_Kind[x, z] == Kind.Floor ? s_Height[x, z] : TerrainAt(cell);
        }

        // Prende a curva de alturas nos pinos: cada ponto fica entre (pino - inclinação x distância) e
        // (pino + inclinação x distância) de todos os pinos
        static float[] FitPins(float[] target, float[] along, List<(float along, float height)> pins)
        {
            var result = new float[target.Length];
            for (int i = 0; i < target.Length; i++)
            {
                float low = float.MinValue, high = float.MaxValue;
                foreach ((float s, float h) in pins)
                {
                    float d = Mathf.Abs(along[i] - s) * k_PathGrade;
                    low = Mathf.Max(low, h - d);
                    high = Mathf.Min(high, h + d);
                }

                result[i] = low > high ? (low + high) * 0.5f : Mathf.Clamp(target[i], low, high);
            }

            return result;
        }

        // Terraço numa elipse dentro da sala (só as células da sala)
        static void Terrace(Arena a, Vector2 center, float rx, float rz, float height, int seed)
        {
            foreach (Vector2Int cell in Cells(a))
            {
                if (s_Kind[cell.x, cell.y] == Kind.Floor &&
                    InEllipse(new Vector2(cell.x + 0.5f, cell.y + 0.5f), center, rx, rz, 0.08f, seed))
                    s_Height[cell.x, cell.y] = height;
            }
        }

        // Rampa de terra descendo de um terraço: anda do 'center' na direção 'dir' até a beira, e dali a rampa ocupa
        // 'length' células (largura de 2 x halfWidth + 1). A beira fica reta na largura da rampa (as células do
        // terraço que passam dela viram rampa; as que faltam são preenchidas), e as faixas dos lados ficam no nível
        // de baixo.
        static void AddRamp(Arena a, Vector2 center, Vector2Int dir, int length, int halfWidth, float low, float high,
            bool path)
        {
            var side = new Vector2Int(-dir.y, dir.x);
            var start = new Vector2Int(Mathf.FloorToInt(center.x), Mathf.FloorToInt(center.y));
            int edge = 0;
            while (edge < 60 && s_Height[start.x + dir.x * (edge + 1), start.y + dir.y * (edge + 1)] >= high - 0.01f)
                edge++;
            var ramp = new Ramp
            {
                Edge = start + dir * edge, Dir = dir, Length = length, HalfWidth = halfWidth, Low = low, High = high,
                Path = path,
            };
            s_Ramps.Add(ramp);
            int index = s_Ramps.Count;
            for (int k = -halfWidth - 1; k <= halfWidth + 1; k++)
            {
                Vector2Int lane = ramp.Edge + side * k;
                bool inRamp = Mathf.Abs(k) <= halfWidth;
                // Beira reta: as duas células antes da beira no nível de cima (só na largura da rampa)
                for (int r = -1; r <= 0 && inRamp; r++)
                {
                    Vector2Int c = lane + dir * r;
                    if (InMap(c.x, c.y) && s_Owner[c.x, c.y] == a.Index + 1)
                        s_Height[c.x, c.y] = high;
                }

                for (int r = 1; r <= length + 1; r++)
                {
                    Vector2Int c = lane + dir * r;
                    if (!InMap(c.x, c.y) || s_Owner[c.x, c.y] != a.Index + 1)
                        continue;
                    s_Height[c.x, c.y] = low;
                    if (s_Kind[c.x, c.y] != Kind.Floor && s_Kind[c.x, c.y] != Kind.Path)
                        s_Kind[c.x, c.y] = Kind.Floor;
                    if (inRamp && r <= length)
                        s_Ramp[c.x, c.y] = index;
                }
            }

            a.Reserved.Add(CellToWorld(ramp.Edge + new Vector2(0.5f, 0.5f) + (Vector2)dir * (length * 0.5f + 0.5f),
                (low + high) * 0.5f));
        }

        // Distância de cada célula até o espaço andável e a célula andável mais próxima; depois o chão da floresta
        // (s_Ground): perto do espaço andável na altura dele, passando para o relevo em 24 m
        static void ComputeDistances()
        {
            int w = k_Width + 2 * k_Margin, d = s_Depth + 2 * k_Margin;
            s_Distance = new int[w, d];
            s_Nearest = new Vector2Int[w, d];
            var queue = new Queue<Vector2Int>();
            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++)
            {
                s_Distance[x, z] = int.MaxValue;
                int mx = x - k_Margin, mz = z - k_Margin;
                if (!InMap(mx, mz) || !IsWalkable(s_Kind[mx, mz]))
                    continue;
                s_Distance[x, z] = 0;
                s_Nearest[x, z] = V(mx, mz);
                queue.Enqueue(V(x, z));
            }

            Vector2Int[] dirs = { V(1, 0), V(-1, 0), V(0, 1), V(0, -1) };
            while (queue.Count > 0)
            {
                Vector2Int c = queue.Dequeue();
                foreach (Vector2Int step in dirs)
                {
                    Vector2Int n = c + step;
                    if (n.x < 0 || n.y < 0 || n.x >= w || n.y >= d ||
                        s_Distance[n.x, n.y] <= s_Distance[c.x, c.y] + 1)
                        continue;
                    s_Distance[n.x, n.y] = s_Distance[c.x, c.y] + 1;
                    s_Nearest[n.x, n.y] = s_Nearest[c.x, c.y];
                    queue.Enqueue(n);
                }
            }

            s_Ground = new float[w, d];
            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++)
            {
                int mx = x - k_Margin, mz = z - k_Margin;
                if (InMap(mx, mz) && s_Kind[mx, mz] != Kind.Void)
                {
                    s_Ground[x, z] = s_Height[mx, mz];
                    continue;
                }

                float terrain = s_Terrain[x, z];
                int distance = s_Distance[x, z];
                if (distance == int.MaxValue)
                {
                    s_Ground[x, z] = terrain;
                    continue;
                }

                // Perto de um desnível grande (o penhasco) o relevo manda: a floresta não vira rampa até lá
                float near = NearestGround(s_Nearest[x, z]);
                float blend = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 12f, distance)),
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 10f, Mathf.Abs(near - terrain))));
                s_Ground[x, z] = Mathf.Lerp(near, terrain, blend);
            }

            for (int x = 0; x < k_Width; x++)
            for (int z = 0; z < s_Depth; z++)
            {
                if (s_Kind[x, z] == Kind.Void)
                    s_Height[x, z] = s_Ground[x + k_Margin, z + k_Margin];
            }
        }

        // Altura do chão da floresta perto de uma célula andável: a da célula (a água vale como a margem; o rochedo
        // do mirante, como o relevo em volta dele)
        static float NearestGround(Vector2Int walkable)
        {
            if (s_Fixed[walkable.x, walkable.y])
                return TerrainCell(walkable.x, walkable.y);
            float h = s_Height[walkable.x, walkable.y];
            return s_Kind[walkable.x, walkable.y] == Kind.Shallow ? h - k_RiverBed : h;
        }

        // Distância (células) até o espaço andável, também além da grade
        static int Dist(int x, int z)
        {
            int i = x + k_Margin, j = z + k_Margin;
            return i < 0 || j < 0 || i >= s_Distance.GetLength(0) || j >= s_Distance.GetLength(1)
                ? int.MaxValue
                : s_Distance[i, j];
        }

        static Vector2Int NearestOf(int x, int z) => s_Nearest[x + k_Margin, z + k_Margin];

        static Kind KindAt(int x, int z) => InMap(x, z) ? s_Kind[x, z] : Kind.Void;

        static bool RampAt(int x, int z) => InMap(x, z) && s_Ramp[x, z] != 0;

        // Além da borda norte, com o norte aberto (ali fica o desfiladeiro da Via)
        static bool Beyond(int z) => s_OpenNorth && z >= s_Depth;

        // Altura do chão da célula (o centro), também além da grade
        static float GroundAt(int x, int z) =>
            InExt(x, z) ? s_Ground[x + k_Margin, z + k_Margin] : BaseTerrain((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell);

        // ---------- relevo suave ----------

        // Células de relevo suave: tudo fora das salas, menos o rochedo do mirante e as lajes (essas ficam em degrau)
        static bool Smooth(int x, int z) =>
            !InMap(x, z) || s_Owner[x, z] == 0 && !s_Fixed[x, z] && s_Kind[x, z] != Kind.Stone;

        // Alturas dos cantos (com a margem; canto (i, j) = canto sudoeste da célula (i, j)): a média das células
        // suaves em volta, separada em chão seco e leito; perto de uma célula em degrau na mesma classe, até 0,9 m de
        // diferença, o canto encosta na altura dela (sem fresta na beira das salas)
        static void ComputeCorners()
        {
            int w = k_Width + 2 * k_Margin + 1, d = s_Depth + 2 * k_Margin + 1;
            s_CornerLand = new float[w, d];
            s_CornerWater = new float[w, d];
            for (int i = 0; i < w; i++)
            for (int j = 0; j < d; j++)
            {
                float landSum = 0f, waterSum = 0f;
                int landCount = 0, waterCount = 0;
                float landSnap = float.NaN, waterSnap = float.NaN;
                for (int k = 0; k < 4; k++)
                {
                    int x = i - k_Margin - 1 + (k & 1), z = j - k_Margin - 1 + (k >> 1);
                    if (!InExt(x, z))
                        continue;
                    bool water = IsWater(KindAt(x, z));
                    float h = GroundAt(x, z);
                    if (Smooth(x, z))
                    {
                        if (water)
                        {
                            waterSum += h;
                            waterCount++;
                        }
                        else
                        {
                            landSum += h;
                            landCount++;
                        }
                    }
                    else if (water)
                        waterSnap = float.IsNaN(waterSnap) ? h : Mathf.Max(waterSnap, h);
                    else
                        landSnap = float.IsNaN(landSnap) ? h : Mathf.Max(landSnap, h);
                }

                s_CornerLand[i, j] = Snapped(landCount > 0 ? landSum / landCount : float.NaN, landSnap);
                s_CornerWater[i, j] = Snapped(waterCount > 0 ? waterSum / waterCount : float.NaN, waterSnap);
            }

            ComputeShore(w, d);
        }

        // Margens da água (pedido do usuário em 2026-11-16: as beiras quadriculadas dos rios ficavam estranhas no meio
        // do resto orgânico): num canto que toca água, o leito e a terra baixa em volta (até 2 m acima da água; terraços,
        // rampas e lajes ficam de fora) dividem a mesma altura, a média deles com um tremido. A margem vira uma rampa
        // lisa e a beira da água é onde a superfície corta essa rampa, não a borda da célula
        static float[,] s_CornerShore, s_ShoreTop;
        const float k_ShoreReach = 2f;

        static void ComputeShore(int w, int d)
        {
            s_CornerShore = new float[w, d];
            s_ShoreTop = new float[w, d];
            for (int i = 0; i < w; i++)
            for (int j = 0; j < d; j++)
            {
                s_CornerShore[i, j] = float.NaN;
                float lowest = float.MaxValue;
                int water = 0;
                for (int k = 0; k < 4; k++)
                {
                    int x = i - k_Margin - 1 + (k & 1), z = j - k_Margin - 1 + (k >> 1);
                    if (!InExt(x, z) || !IsWater(KindAt(x, z)))
                        continue;
                    water++;
                    lowest = Mathf.Min(lowest, WaterLevel(x, z));
                }

                if (water == 0)
                    continue;
                float top = lowest + k_ShoreReach, sum = 0f;
                int count = 0;
                for (int k = 0; k < 4; k++)
                {
                    int x = i - k_Margin - 1 + (k & 1), z = j - k_Margin - 1 + (k >> 1);
                    if (!InExt(x, z) || !ShoreJoins(x, z, top))
                        continue;
                    sum += GroundAt(x, z);
                    count++;
                }

                float shore = sum / count;
                // Tremido só na beira (onde há terra), para a linha da água não seguir as diagonais da grade
                if (count > water)
                    shore += (BosqueGroundArt.Hash(i, j, 733) - 0.5f) * 0.3f;
                s_CornerShore[i, j] = shore;
                s_ShoreTop[i, j] = top;
            }
        }

        // A célula entra na margem: água, ou terra comum até 'top' (sem rampa nem laje)
        static bool ShoreJoins(int x, int z, float top)
        {
            Kind kind = KindAt(x, z);
            if (IsWater(kind))
                return true;
            return kind != Kind.Stone && !RampAt(x, z) && GroundAt(x, z) <= top;
        }

        // Nível da água numa célula de água (rios pela superfície deles; a água rasa das salas pelo leito)
        static float WaterLevel(int x, int z) =>
            InMap(x, z) && !float.IsNaN(s_WaterSurf[x, z]) ? s_WaterSurf[x, z] : GroundAt(x, z) + k_RiverSurface - k_RiverBed;

        static float ShoreOf(int x, int z, int cx, int cz)
        {
            int i = cx + k_Margin, j = cz + k_Margin;
            if (s_CornerShore == null || i < 0 || j < 0 || i >= s_CornerShore.GetLength(0) || j >= s_CornerShore.GetLength(1))
                return float.NaN;
            float shore = s_CornerShore[i, j];
            return !float.IsNaN(shore) && ShoreJoins(x, z, s_ShoreTop[i, j]) ? shore : float.NaN;
        }

        static bool TouchesShore(int x, int z) =>
            !float.IsNaN(ShoreOf(x, z, x, z)) || !float.IsNaN(ShoreOf(x, z, x + 1, z)) ||
            !float.IsNaN(ShoreOf(x, z, x + 1, z + 1)) || !float.IsNaN(ShoreOf(x, z, x, z + 1));

        // Quanto o canto está molhado (0 seco; 0,5 a 1 na beira e no leito): o chão orgânico vira lama e cascalho
        static float WetAt(int cx, int cz)
        {
            int water = 0;
            for (int k = 0; k < 4; k++)
            {
                int x = cx - 1 + (k & 1), z = cz - 1 + (k >> 1);
                if (InExt(x, z) && IsWater(KindAt(x, z)))
                    water++;
            }

            return water == 0 ? 0f : 0.5f + 0.125f * water;
        }

        static float Snapped(float average, float snap)
        {
            if (float.IsNaN(average))
                return float.NaN;
            return !float.IsNaN(snap) && Mathf.Abs(snap - average) <= 0.9f ? snap : average;
        }

        // Altura do canto (cx, cz) da célula (x, z): nas células suaves a média da classe dela, nas outras a altura da
        // própria célula
        static float CornerOf(int x, int z, int cx, int cz)
        {
            float own = GroundAt(x, z);
            float shore = ShoreOf(x, z, cx, cz);
            if (!float.IsNaN(shore))
                return shore;
            int i = cx + k_Margin, j = cz + k_Margin;
            if (!Smooth(x, z) || i < 0 || j < 0 || i >= s_CornerLand.GetLength(0) || j >= s_CornerLand.GetLength(1))
                return own;
            float v = (IsWater(KindAt(x, z)) ? s_CornerWater : s_CornerLand)[i, j];
            return float.IsNaN(v) ? own : v;
        }

        // Cantos da célula: sudoeste, sudeste, nordeste e noroeste
        static (float sw, float se, float ne, float nw) Corners(int x, int z) =>
            (CornerOf(x, z, x, z), CornerOf(x, z, x + 1, z), CornerOf(x, z, x + 1, z + 1), CornerOf(x, z, x, z + 1));

        // Normal do relevo num canto (para a luz ficar lisa entre as células)
        static Vector3 CornerNormal(int cx, int cz)
        {
            float H(int i, int j)
            {
                i = Mathf.Clamp(i + k_Margin, 0, s_CornerLand.GetLength(0) - 1);
                j = Mathf.Clamp(j + k_Margin, 0, s_CornerLand.GetLength(1) - 1);
                float v = s_CornerLand[i, j];
                return float.IsNaN(v) ? s_CornerWater[i, j] : v;
            }

            float c = H(cx, cz);
            float l = H(cx - 1, cz), r = H(cx + 1, cz), b = H(cx, cz - 1), t = H(cx, cz + 1);
            if (float.IsNaN(l)) l = c;
            if (float.IsNaN(r)) r = c;
            if (float.IsNaN(b)) b = c;
            if (float.IsNaN(t)) t = c;
            if (float.IsNaN(c))
                return Vector3.up;
            return new Vector3(l - r, 2f * k_Cell, b - t).normalized;
        }

        // Altura do chão visível num ponto do mundo (o relevo suave interpolado entre os cantos)
        static float SurfaceAt(float wx, float wz)
        {
            int x = Mathf.FloorToInt(wx / k_Cell), z = Mathf.FloorToInt(wz / k_Cell);
            if (Organic(x, z))
                return OrganicHeight(x, z, wx, wz);
            if (!InExt(x, z) || !Smooth(x, z) && !TouchesShore(x, z))
                return GroundAt(x, z);
            float tx = wx / k_Cell - x, tz = wz / k_Cell - z;
            (float sw, float se, float ne, float nw) = Corners(x, z);
            return Mathf.Lerp(Mathf.Lerp(sw, se, tx), Mathf.Lerp(nw, ne, tx), tz) + CraterOffset(wx, wz);
        }

        static Vector3 OnSurface(Vector3 p) => new Vector3(p.x, SurfaceAt(p.x, p.z), p.z);

        // Topo da célula com os quatro cantos (a textura pela posição, como as células planas)
        static void AddTop(MeshData mesh, int x, int z, float sw, float se, float ne, float nw, bool flat)
        {
            float x0 = x * k_Cell, x1 = x0 + k_Cell, z0 = z * k_Cell, z1 = z0 + k_Cell;
            int start = mesh.Vertices.Count;
            mesh.Vertices.Add(new Vector3(x0, sw, z0));
            mesh.Vertices.Add(new Vector3(x0, nw, z1));
            mesh.Vertices.Add(new Vector3(x1, ne, z1));
            mesh.Vertices.Add(new Vector3(x1, se, z0));
            mesh.Normals.Add(flat ? Vector3.up : CornerNormal(x, z));
            mesh.Normals.Add(flat ? Vector3.up : CornerNormal(x, z + 1));
            mesh.Normals.Add(flat ? Vector3.up : CornerNormal(x + 1, z + 1));
            mesh.Normals.Add(flat ? Vector3.up : CornerNormal(x + 1, z));
            mesh.Uvs.Add(new Vector2(0f, 0f));
            mesh.Uvs.Add(new Vector2(0f, 1f));
            mesh.Uvs.Add(new Vector2(1f, 1f));
            mesh.Uvs.Add(new Vector2(1f, 0f));
            // A diagonal entre os cantos mais parecidos (o quadrado não dobra ao contrário do relevo)
            if (Mathf.Abs(sw - ne) <= Mathf.Abs(se - nw))
            {
                mesh.Triangles.Add(start);
                mesh.Triangles.Add(start + 1);
                mesh.Triangles.Add(start + 2);
                mesh.Triangles.Add(start);
                mesh.Triangles.Add(start + 2);
                mesh.Triangles.Add(start + 3);
            }
            else
            {
                mesh.Triangles.Add(start);
                mesh.Triangles.Add(start + 1);
                mesh.Triangles.Add(start + 3);
                mesh.Triangles.Add(start + 1);
                mesh.Triangles.Add(start + 2);
                mesh.Triangles.Add(start + 3);
            }
        }

        // Cantos da aresta da célula na direção d (na ordem: os dois cantos dela)
        static (Vector2Int a, Vector2Int b) EdgeCorners(int x, int z, Vector2Int d)
        {
            if (d.x == 1) return (V(x + 1, z), V(x + 1, z + 1));
            if (d.x == -1) return (V(x, z), V(x, z + 1));
            if (d.y == 1) return (V(x, z + 1), V(x + 1, z + 1));
            return (V(x, z), V(x + 1, z));
        }

        // ---------- terreno ----------

        static void BuildTerrain()
        {
            var grass = new MeshData();
            var farGrass = new MeshData();
            var crater = new MeshData();
            var cliffs = new MeshData();
            var bed = new MeshData();
            var banks = new MeshData();
            var shallow = new MeshData();
            var barrier = new MeshData();
            var stone = new MeshData();
            var stoneSides = new MeshData();
            Vector2Int[] dirs = { V(1, 0), V(-1, 0), V(0, 1), V(0, -1) };
            for (int x = -k_Margin; x < k_Width + k_Margin; x++)
            for (int z = -k_Margin; z < s_Depth + k_Margin; z++)
            {
                Kind kind = KindAt(x, z);
                if (kind == Kind.Void && Floorless(x, z) || Beyond(z))
                    continue;
                if (RampAt(x, z))
                    continue;
                bool smooth = Smooth(x, z);
                (float sw, float se, float ne, float nw) = Corners(x, z);
                float h = GroundAt(x, z);
                if (IsWater(kind))
                    AddGround(grass, x, z, sw, se, ne, nw, !smooth);   // o leito no chão orgânico (lama e cascalho)
                else if (kind == Kind.Stone && CoveredAt(x, z) == 2)
                {
                    // O topo é da construção (pódio do templo, degrau dos anéis)
                }
                else if (kind == Kind.Stone && CoveredAt(x, z) == 1)
                    AddGround(grass, x, z, sw, se, ne, nw, !smooth);   // capim por baixo das lajes de verdade
                else if (kind == Kind.Stone)
                    AddTop(stone, x, z, sw, se, ne, nw, !smooth);
                else if (smooth && InCrater(x, z))
                    AddCraterCell(crater, x, z, sw, se, ne, nw);
                else if (Organic(x, z) && !OrganicFlat(x, z))
                    AddOrganicCell(grass, x, z);
                else
                    AddGround(kind != Kind.Void || Dist(x, z) <= 2 ? grass : farGrass, x, z, sw, se, ne, nw, !smooth);

                foreach (Vector2Int d in dirs)
                {
                    int nx = x + d.x, nz = z + d.y;
                    Kind neighborKind = KindAt(nx, nz);
                    if (neighborKind == Kind.Void && Floorless(nx, nz) || Beyond(nz))
                        continue;
                    // As rampas fazem os próprios lados
                    if (RampAt(nx, nz))
                        continue;
                    (Vector2Int ca, Vector2Int cb) = EdgeCorners(x, z, d);
                    float myA = CornerOf(x, z, ca.x, ca.y), myB = CornerOf(x, z, cb.x, cb.y);
                    float nA = CornerOf(nx, nz, ca.x, ca.y), nB = CornerOf(nx, nz, cb.x, cb.y);
                    bool organicPair = Organic(x, z) && Organic(nx, nz);
                    if (organicPair)
                        AddOrganicSkirt(cliffs, x, z, d);   // entre chão orgânico o barranco está na própria malha
                    else if (CoveredAt(x, z) != 2 && myA + myB > nA + nB + 0.02f)
                    {
                        bool steep = Mathf.Max(myA - nA, myB - nB) > 0.8f;
                        MeshData sides = !smooth && kind == Kind.Stone ? stoneSides :
                            IsWater(kind) || IsWater(neighborKind) || !steep ? banks : cliffs;
                        var p0 = new Vector3(ca.x * k_Cell, Mathf.Min(nA, myA), ca.y * k_Cell);
                        var p1 = new Vector3(ca.x * k_Cell, myA, ca.y * k_Cell);
                        var p2 = new Vector3(cb.x * k_Cell, myB, cb.y * k_Cell);
                        var p3 = new Vector3(cb.x * k_Cell, Mathf.Min(nB, myB), cb.y * k_Cell);
                        var normal = new Vector3(d.x, 0f, d.y);
                        if (myA - nA > 0.005f)
                            sides.AddTriangleAuto(p0, p1, p2, normal);
                        if (myB - nB > 0.005f)
                            sides.AddTriangleAuto(p0, p2, p3, normal);
                        else if (myA - nA > 0.005f)
                            sides.AddTriangleAuto(p0, p2, p3, normal);
                    }

                    // Borda invisível entre o espaço andável e o resto (faces dos dois lados)
                    if (IsWalkable(kind) && !IsWalkable(neighborKind) && !(InMap(nx, nz) && s_NoBarrier[nx, nz]))
                    {
                        float neighbor = GroundAt(nx, nz);
                        float bottom = Mathf.Min(Mathf.Min(myA, myB), Mathf.Min(nA, nB)) - 1f;
                        float topY = Mathf.Max(Mathf.Max(myA, myB), Mathf.Max(h, neighbor)) + k_Barrier;
                        barrier.AddSideRange(x, z, d, bottom, topY);
                        barrier.AddSideRange(nx, nz, -d, bottom, topY);
                    }
                }
            }

            AddWaterSurface(shallow);

            // Chão orgânico: capim, trilha (pela cor do vértice) e a cratera num material só. A malha da trilha das
            // gerações anteriores saiu
            Material ground = GroundMaterial();
            foreach (string guid in AssetDatabase.FindAssets(s_Prefix + "_Trilha", new[] { GridSceneKit.MeshFolder }))
            {
                string old = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(old).StartsWith(s_Prefix + "_Trilha"))
                    AssetDatabase.DeleteAsset(old);
            }

            GridSceneKit.CreateObject(s_Prefix + "_Grama", "Chao", grass, ground, s_World, true);
            GridSceneKit.CreateObject(s_Prefix + "_Grama_Longe", "Chao_Longe", farGrass, ground, s_World, false);
            GridSceneKit.CreateObject(s_Prefix + "_Cratera", "Cratera", crater, ground, s_World, true);
            GridSceneKit.CreateObject(s_Prefix + "_Barrancos", "Barrancos", cliffs, s_Forest.Rock, s_World, true);
            GridSceneKit.CreateObject(s_Prefix + "_Lajes", "Lajes", stone, s_Stone.Stone, s_World, true);
            GridSceneKit.CreateObject(s_Prefix + "_Lajes_Lados", "Lajes_Lados", stoneSides, s_Stone.Stone, s_World,
                true);
            // O leito virou parte do chão orgânico e os lados das margens viraram rocha (a textura escura saiu)
            GridSceneKit.CreateObject(s_Prefix + "_Leito", "Leito", bed, s_Forest.WaterBed, s_World, true);
            GridSceneKit.CreateObject(s_Prefix + "_Margens", "Margens", banks, s_Forest.Rock, s_World, true);
            GameObject shallowSurface = GridSceneKit.CreateObject(s_Prefix + "_Agua_Rasa", "Agua_Rasa", shallow,
                s_Forest.WaterSurface, s_World, false, false, false);
            if (shallowSurface)
                shallowSurface.AddComponent<WaterRipple>();
            GameObject edge = GridSceneKit.CreateObject(s_Prefix + "_Borda", "Borda_Invisivel", barrier, null,
                s_World, true, true, false);
            if (edge)
                edge.AddComponent<IgnoreHitDetection>();
        }

        // Superfície da água: uma malha contínua sobre o leito e um anel de células em volta, com a altura de cada
        // canto pela água das células vizinhas. Fica por baixo da margem onde ela sobe, então a beira que se vê é o
        // corte da água na rampa da margem (curva), não a borda das células
        static void AddWaterSurface(MeshData surface)
        {
            for (int x = -k_Margin; x < k_Width + k_Margin; x++)
            for (int z = -k_Margin; z < s_Depth + k_Margin; z++)
            {
                float cell = NearbyWater(x, z, 1);
                if (float.IsNaN(cell))
                    continue;
                float Level(int cx, int cz)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = cx - 1 + (k & 1), nz = cz - 1 + (k >> 1);
                        if (!InExt(nx, nz) || !IsWater(KindAt(nx, nz)))
                            continue;
                        sum += WaterLevel(nx, nz);
                        count++;
                    }

                    return count > 0 ? sum / count : cell;
                }

                float a = Level(x, z), b = Level(x, z + 1), c = Level(x + 1, z + 1), d = Level(x + 1, z);
                if (!IsWater(KindAt(x, z)))
                {
                    // Terra em volta: só onde o chão desce abaixo da água em algum canto
                    (float sw, float se, float ne, float nw) = Corners(x, z);
                    if (sw > a + 0.02f && nw > b + 0.02f && ne > c + 0.02f && se > d + 0.02f)
                        continue;
                }

                float x0 = x * k_Cell, x1 = x0 + k_Cell, z0 = z * k_Cell, z1 = z0 + k_Cell;
                surface.AddQuadAuto(new Vector3(x0, a, z0), new Vector3(x0, b, z1), new Vector3(x1, c, z1),
                    new Vector3(x1, d, z0), Vector3.up, k_Cell);
            }
        }

        // Nível da água da célula (ela mesma, se for água, ou a média das de água a até "reach" células); NaN sem água
        static float NearbyWater(int x, int z, int reach)
        {
            if (InExt(x, z) && IsWater(KindAt(x, z)))
                return WaterLevel(x, z);
            float sum = 0f;
            int count = 0;
            for (int dx = -reach; dx <= reach; dx++)
            for (int dz = -reach; dz <= reach; dz++)
            {
                if (!InExt(x + dx, z + dz) || !IsWater(KindAt(x + dx, z + dz)))
                    continue;
                sum += WaterLevel(x + dx, z + dz);
                count++;
            }

            return count > 0 ? sum / count : float.NaN;
        }

        // Rampas: topo inclinado no chão orgânico (capim com as manchas, ou terra batida da trilha pela cor do vértice,
        // como o resto do chão) e os lados em rocha até o nível de baixo
        static void BuildRamps()
        {
            var tops = new MeshData();
            var sides = new MeshData();
            // As rampas de trilha viraram parte da malha das rampas: apaga as malhas antigas
            foreach (string guid in AssetDatabase.FindAssets(s_Prefix + "_Rampas_Trilha", new[] { GridSceneKit.MeshFolder }))
            {
                string old = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(old).StartsWith(s_Prefix + "_Rampas_Trilha"))
                    AssetDatabase.DeleteAsset(old);
            }
            foreach (Ramp r in s_Ramps)
            {
                var dir = new Vector3(r.Dir.x, 0f, r.Dir.y);
                Vector3 side = Vector3.Cross(Vector3.up, dir) * ((r.HalfWidth + 0.5f) * k_Cell);
                Vector3 top = GridSceneKit.CellCenter(r.Edge.x, r.Edge.y) + dir * (k_Cell * 0.5f);
                Vector3 bottom = top + dir * (r.Length * k_Cell);
                Vector3 a = top - side + Vector3.up * r.High, b = top + side + Vector3.up * r.High;
                Vector3 c = bottom + side + Vector3.up * r.Low, d = bottom - side + Vector3.up * r.Low;
                Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
                if (normal.y < 0f)
                    normal = -normal;
                // UV (0, 0): sem camadas de terra nem rocha do penhasco; vermelho 0 = trilha
                var color = new Color(r.Path ? 0f : 1f, 1f, 1f, 1f);
                int start = tops.Vertices.Count;
                foreach (Vector3 v in new[] { a, b, c, d })
                {
                    tops.Vertices.Add(v);
                    tops.Normals.Add(normal);
                    tops.Uvs.Add(Vector2.zero);
                    tops.Colors.Add(color);
                }

                bool up = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
                foreach (int k in up ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 })
                    tops.Triangles.Add(start + k);
                // Lados (pedido do usuário em 2026-11-17: a encosta de terra ficava estranha): a face de rocha em pé um
                // pouco para dentro, escondida por pedras soltas ao longo da beira, maiores onde a rampa é alta
                // (sorteio próprio de cada rampa, pela posição)
                var stones = new System.Random(Mathf.RoundToInt(top.x * 7.3f) * 7919 + Mathf.RoundToInt(top.z * 3.1f));
                foreach (float s in new[] { -1f, 1f })
                    RampSide(sides, stones, top + side * s, bottom + side * s, side.normalized * s, r.High, r.Low);
            }

            GridSceneKit.CreateObject(s_Prefix + "_Rampas", "Rampas", tops, GroundMaterial(), s_World, true);
            GridSceneKit.CreateObject(s_Prefix + "_Rampas_Lados", "Rampas_Lados", sides, s_Forest.Rock, s_World,
                true);
        }

        // Lado da rampa: triângulo de rocha em pé 0,15 m para dentro da beira (fecha o vão embaixo dela) e pedras
        // irregulares ao longo da beira, do tamanho da altura em cada ponto, com o pé no chão de baixo
        static void RampSide(MeshData mesh, System.Random random, Vector3 top, Vector3 bottom, Vector3 outward,
            float high, float low)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Vector3 inset = -outward * 0.15f;
            Vector3 a = new Vector3(top.x, high, top.z) + inset, b = new Vector3(bottom.x, low, bottom.z) + inset;
            Vector3 c = new Vector3(top.x, low - 0.3f, top.z) + inset;
            int start = mesh.Vertices.Count;
            foreach (Vector3 v in new[] { a, b, c })
            {
                mesh.Vertices.Add(v);
                mesh.Normals.Add(outward);
                mesh.Uvs.Add(new Vector2(v.x * 0.5f + v.z * 0.5f, v.y) * 0.25f);
            }

            bool facing = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) > 0f;
            mesh.Triangles.AddRange(facing ? new[] { start, start + 1, start + 2 } : new[] { start, start + 2, start + 1 });

            float length = Vector3.Distance(new Vector3(top.x, 0f, top.z), new Vector3(bottom.x, 0f, bottom.z));
            Vector3 along = (bottom - top);
            along.y = 0f;
            along.Normalize();
            for (float d = R(0.2f, 0.6f); d < length - 0.3f; d += R(0.9f, 1.4f))
            {
                float y = Mathf.Lerp(high, low, d / length), drop = y - low;
                if (drop < 0.25f)
                    continue;
                float size = Mathf.Clamp(drop * R(0.85f, 1.15f) + 0.35f, 0.6f, 2.4f);
                Vector3 foot = top + along * d + outward * (size * R(0.15f, 0.35f));
                ArquipelagoRuinKit.IrregularRock(s_Rocks, new Vector3(foot.x, low + size * 0.3f, foot.z), size, random);
                if (random.NextDouble() < 0.4)
                {
                    float small = size * R(0.4f, 0.6f);
                    Vector3 extra = foot + outward * (size * 0.6f) + along * R(-0.5f, 0.5f);
                    ArquipelagoRuinKit.IrregularRock(s_Rocks, new Vector3(extra.x, low + small * 0.3f, extra.z), small,
                        random);
                }
            }
        }

        static void AddWaterMap()
        {
            var shallow = new bool[k_Width * s_Depth];
            var beds = new float[k_Width * s_Depth];
            bool any = false;
            for (int x = 0; x < k_Width; x++)
            for (int z = 0; z < s_Depth; z++)
            {
                if (s_Kind[x, z] != Kind.Shallow)
                    continue;
                shallow[z * k_Width + x] = true;
                beds[z * k_Width + x] = s_Height[x, z];
                any = true;
            }

            if (!any)
                return;
            var map = new GameObject("AguaRasa").AddComponent<WaterMap>();
            map.transform.SetParent(s_World, false);
            map.Origin = Vector3.zero;
            map.Bed = beds;
            map.CellSize = k_Cell;
            map.Width = k_Width;
            map.Depth = s_Depth;
            map.Shallow = shallow;
            map.SlowFactor = s_Theme.WaterSlow;
        }

        // Pilhas de rocha encostadas nos barrancos dentro das salas (de 1,2 m para cima), longe das rampas, das
        // portas e do que já foi reservado
        static void BankRocks()
        {
            foreach (Arena a in s_Arenas)
            {
                Vector3 entrance = CellCenter(a.Entrance), exit = CellCenter(a.Exit);
                foreach (Vector2Int cell in Cells(a))
                {
                    if (s_Ramp[cell.x, cell.y] != 0 || s_Kind[cell.x, cell.y] == Kind.Stone || s_Random.NextDouble() > 0.4)
                        continue;
                    float h = s_Height[cell.x, cell.y];
                    foreach (Vector2Int d in new[] { V(1, 0), V(-1, 0), V(0, 1), V(0, -1) })
                    {
                        Vector2Int n = cell + d;
                        if (!InMap(n.x, n.y) || s_Owner[n.x, n.y] != a.Index + 1 || s_Ramp[n.x, n.y] != 0 ||
                            s_Kind[n.x, n.y] != Kind.Floor)
                            continue;
                        float low = s_Height[n.x, n.y];
                        if (h - low < 1.2f)
                            continue;
                        Vector3 face = GridSceneKit.CellCenter(cell.x, cell.y) + new Vector3(d.x, 0f, d.y) * k_Cell * 0.5f;
                        var foot = new Vector3(face.x, low, face.z) + new Vector3(d.x, 0f, d.y) * R(0.2f, 0.7f) +
                                   new Vector3(d.y, 0f, d.x) * R(-0.6f, 0.6f);
                        if (Vector3.Distance(foot, entrance) < 8f || Vector3.Distance(foot, exit) < 8f ||
                            NearReserved(a, foot, 5f))
                            continue;
                        float width = R(1.8f, 3.2f);
                        RockPile(foot, width, h - low + R(0.2f, 1.4f), new Vector3(d.x, 0f, d.y));
                        break;
                    }
                }
            }
        }

        // Trepadeiras penduradas nas faces dos barrancos da sala com 'height' de altura (na face, a partir da beira de
        // cima, viradas para o lado de baixo), numa fração 'chance' das células da beira. Com o chão orgânico (2026-11-16)
        // a face reta saiu e as cartas ficariam enterradas ou soltas no ar: vão para uma lista descartada, com o mesmo
        // sorteio (o resto do mapa nasce igual)
        static void WallVines(Arena a, float height, float chance)
        {
            GridSceneKit.Cards kept = ArquipelagoRuinKit.Vines;
            ArquipelagoRuinKit.Vines = new GridSceneKit.Cards();
            try
            {
                WallVinesInto(a, height, chance);
            }
            finally
            {
                ArquipelagoRuinKit.Vines = kept;
            }
        }

        static void WallVinesInto(Arena a, float height, float chance)
        {
            foreach (Vector2Int cell in Cells(a))
            {
                if (Mathf.Abs(s_Height[cell.x, cell.y] - a.Base - height) > 0.01f || s_Ramp[cell.x, cell.y] != 0)
                    continue;
                foreach (Vector2Int d in new[] { V(1, 0), V(-1, 0), V(0, 1), V(0, -1) })
                {
                    Vector2Int n = cell + d;
                    if (!InMap(n.x, n.y) || s_Owner[n.x, n.y] != a.Index + 1 || s_Ramp[n.x, n.y] != 0 ||
                        a.Base + height - s_Height[n.x, n.y] < 1.2f || s_Random.NextDouble() > chance)
                        continue;
                    var normal = new Vector3(d.x, 0f, d.y);
                    Vector3 top = GridSceneKit.CellCenter(cell.x, cell.y) + normal * (k_Cell * 0.5f + 0.04f) +
                                  Vector3.Cross(Vector3.up, normal) * R(-0.6f, 0.6f) + Vector3.up * (a.Base + height);
                    ArquipelagoRuinKit.HangVine(top, normal, s_Random, R(0.8f, 1.1f));
                }
            }
        }

        // Reserva a linha inteira de uma peça (ponte): pontos a cada 3 m
        static void ReserveLine(Arena a, Vector3 from, Vector3 to)
        {
            int count = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / 3f));
            for (int i = 0; i <= count; i++)
                a.Reserved.Add(Vector3.Lerp(from, to, (float)i / count));
        }

        static bool NearReserved(Arena a, Vector3 p, float distance)
        {
            foreach (Vector3 r in a.Reserved)
            {
                if (Vector2.Distance(new Vector2(r.x, r.z), new Vector2(p.x, p.z)) < distance)
                    return true;
            }

            return false;
        }

        // ---------- peças ----------

        // Pilha de rocha irregular: dois ou três blocos tortos que afinam para cima, a partir de 'foot', com musgo em
        // cima e trepadeiras nas faces viradas para 'view'
        static void RockPile(Vector3 foot, float width, float height, Vector3 view) =>
            AutoPiece("Pilha_Rocha", foot, () => RockPileBody(foot, width, height, view));

        static void RockPileBody(Vector3 foot, float width, float height, Vector3 view)
        {
            // Blocos de rocha empilhados que afinam para cima (as rochas de antes: o rochedo lascado de 2026-11-17 foi
            // recusado pelo usuário), com trepadeiras na face de 'view' e uma pedra solta ao pé
            float y = foot.y - 0.6f;
            int parts = 2 + s_Random.Next(2);
            for (int i = 0; i < parts; i++)
            {
                float h = (height + 0.6f) / parts * R(0.8f, 1.2f);
                Quaternion tilt = Quaternion.Euler(R(-5f, 5f), R(0f, 360f), R(-5f, 5f));
                var center = new Vector3(foot.x + R(-0.3f, 0.3f), y + h * 0.5f, foot.z + R(-0.3f, 0.3f));
                var footprint = new Vector2(width, width * R(0.75f, 1.1f));
                ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), center, footprint, h, tilt, width * 0.15f);
                ArquipelagoRuinKit.VinesOnBlock(center, footprint, h, tilt, view, s_Random, 0.7f);
                y += h * 0.9f;
                width *= 0.75f;
            }

            ArquipelagoRuinKit.IrregularRock(s_Rocks, foot + new Vector3(R(-1f, 1f), 0.25f, R(-1f, 1f)) +
                                                      view.normalized * width, R(0.8f, 1.4f), s_Random);
        }

        // Três ou mais pedras irregulares juntas no chão (cobertura baixa)
        static void RockCluster(Vector3 center, float spread, int count) =>
            AutoPiece("Pedras", center, () => RockClusterBody(center, spread, count));

        // Pedra solta (uma peça)
        static void LooseRock(Vector3 center, float size) =>
            AutoPiece("Pedra", center, () => ArquipelagoRuinKit.IrregularRock(s_Rocks, center, size, s_Random));

        // Coluna (inteira ou partida) como peça
        static void ColumnPiece(Vector3 foot, float height, float radius, bool broken) =>
            AutoPiece(broken ? "Coluna_Partida" : "Coluna", foot,
                () => ArquipelagoRuinKit.Column(s_Ruins, foot, height, radius, s_Random, broken));

        static void RockClusterBody(Vector3 center, float spread, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float size = i == 0 ? R(1.4f, 2f) : R(0.8f, 1.4f);
                Vector3 offset = i == 0 ? Vector3.zero : new Vector3(R(-spread, spread), 0f, R(-spread, spread));
                ArquipelagoRuinKit.IrregularRock(s_Rocks, center + offset + Vector3.up * (size * 0.3f), size,
                    s_Random);
            }
        }

        // Laje de pedra atravessando um vão (de 'from' a 'to', com o topo em 'top'; dá para andar em cima), com as pontas
        // apoiadas em pedras irregulares e um pedaço partido por baixo
        static void StoneSlab(Vector3 from, Vector3 to, float width, float top) =>
            AutoPiece("Laje_Ponte", new Vector3((from.x + to.x) * 0.5f, top, (from.z + to.z) * 0.5f),
                () => StoneSlabBody(from, to, width, top));

        static void StoneSlabBody(Vector3 from, Vector3 to, float width, float top)
        {
            Vector3 axis = to - from;
            axis.y = 0f;
            float length = axis.magnitude + 4f;
            axis.Normalize();
            const float thickness = 1.3f;
            Vector3 middle = (from + to) * 0.5f;
            middle.y = top - thickness * 0.5f;
            Quaternion rotation = Quaternion.LookRotation(axis) * Quaternion.Euler(0f, 0f, R(-2f, 2f));
            BlockMesh.ChamferBox(s_Rocks.Pick(), middle, new Vector3(width, thickness, length), rotation, 0.25f);
            BlockMesh.ChamferBox(s_Rocks.Pick(), middle + axis * R(-2f, 2f) - Vector3.up * (thickness * 0.7f),
                new Vector3(width * 0.7f, thickness * 0.6f, length * 0.35f), rotation * Quaternion.Euler(6f, 10f, 0f),
                0.2f);
            foreach (float s in new[] { -1f, 1f })
                ArquipelagoRuinKit.IrregularRock(s_Rocks, middle + axis * (s * length * 0.5f) + Vector3.down * 0.4f,
                    R(1.6f, 2.2f), s_Random);
        }

        // Musgo das ruínas do Bosque pela máscara (pedido do usuário em 2026-11-17, como no Cemitério e na Ponte
        // Colossal do Arquipélago): os topos grandes (mais de 6 m²) são cortados em quadrados de 4 m e viram laje
        // limpa, um passo de transição ou musgo pelas manchas de ruído no mundo; os pequenos (as lajes soltas do
        // templo, do pátio e dos anéis, capas de muro) ficam de pedra limpa ou com musgo inteiro pelas mesmas manchas,
        // um pouco mais de musgo perto do chão. As escadas ficam sem musgo (RuinMesh.AddNoMoss).
        internal static float RuinMoss(Vector3 p)
        {
            float low = Mathf.InverseLerp(4f, 0.5f, p.y - SurfaceAt(p.x, p.z));
            return 0.3f + low * 0.2f + (ArquipelagoBuilder.MossNoise(p) - 0.5f) * 1.1f;
        }

        // Escadaria de pedra descendo da beira de um pódio ('top' = meio da beira de cima, 'dir' = para onde desce):
        // degraus de 0,27 m com muretas dos lados e uma rampa invisível rente às quinas (a subida fica lisa)
        static void StoneStairs(Vector3 top, Vector3 dir, float low, float high, float width) =>
            AutoPiece("Escada_Pedra", top, () => StoneStairsBody(top, dir, low, high, width));

        static void StoneStairsBody(Vector3 top, Vector3 dir, float low, float high, float width)
        {
            int steps = Mathf.Max(2, Mathf.RoundToInt((high - low) / 0.27f));
            float rise = (high - low) / steps, depth = 0.42f;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Quaternion rotation = Quaternion.LookRotation(dir);
            for (int k = 0; k < steps - 1; k++)
            {
                float y = high - (k + 1) * rise;
                Vector3 c = top + dir * (depth * (k + 0.5f));
                BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(c.x, (y + low - 0.3f) * 0.5f, c.z),
                    new Vector3(width, y - low + 0.3f, depth), rotation, 0.05f);
            }

            float run = depth * steps;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 side = right * s * (width * 0.5f + 0.3f);
                for (int k = 0; k < steps; k++)
                {
                    float y = high - k * rise;
                    Vector3 c = top + dir * (depth * (k + 0.5f)) + side;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(c.x, (y + 0.5f + low - 0.3f) * 0.5f, c.z),
                        new Vector3(0.6f, y + 0.5f - low + 0.3f, depth + 0.02f), rotation, 0.05f);
                }
            }

            // Rampa invisível (só colisor), toda abaixo da linha das quinas
            Vector3 bottom = top + dir * run + Vector3.up * (low - high);
            RuinMesh.AddNoMoss(top, bottom, width + 1.2f);
            Vector3 along = top - bottom;
            Vector3 normal = Vector3.Cross(along, Vector3.Cross(Vector3.up, along).normalized).normalized;
            var ramp = new GameObject("Rampa_Escada");
            ramp.transform.SetParent(s_World, false);
            ramp.transform.SetPositionAndRotation((top + bottom) * 0.5f - normal * 0.15f,
                Quaternion.LookRotation(along, normal));
            ramp.AddComponent<BoxCollider>().size = new Vector3(width, 0.3f, along.magnitude);
        }

        // Coluna partida da ruína engolida, com trepadeiras e tambores caídos em volta
        static void BrokenColumn(Vector3 foot, float height) =>
            AutoPiece("Coluna_Partida", foot, () => BrokenColumnBody(foot, height));

        static void BrokenColumnBody(Vector3 foot, float height)
        {
            ArquipelagoRuinKit.Column(s_Ruins, foot, height, R(0.7f, 0.9f), s_Random, true);
            if (s_Random.NextDouble() < 0.6)
                ArquipelagoRuinKit.FallenDrums(s_Ruins, foot + new Vector3(R(-3f, 3f), 0f, R(-3f, 3f)),
                    Quaternion.Euler(0f, R(0f, 360f), 0f), 0.75f, s_Random);
        }

        // Muro da ruína engolida, com o topo quebrado e trepadeiras
        static void RuinWall(Vector3 foot, float yaw, float length, float height) =>
            AutoPiece("Muro", foot, () => ArquipelagoRuinKit.AshlarWall(s_Ruins, foot, Quaternion.Euler(0f, yaw, 0f), length, height, 1f, s_Random));

        // Poleiro do Espinhento: rocha alta de topo plano (5,5 m acima do chão da sala) com pedras no pé
        static void Perch(Arena a, Vector3 foot, float arenaFloor)
        {
            if (s_PieceDepth > 0)
            {
                PerchBody(a, foot, arenaFloor);
                a.PerchPieces.Add((false, null, Vector3.zero));
                return;
            }

            Transform root = Piece("Poleiro", foot, () => PerchBody(a, foot, arenaFloor));
            a.PerchPieces.Add((true, root, root.InverseTransformPoint(a.Perches[a.Perches.Count - 1])));
        }

        static void PerchBody(Arena a, Vector3 foot, float arenaFloor)
        {
            float top = a.Base + arenaFloor + 5.5f;
            float height = top - foot.y + 0.6f;
            float width = R(2.6f, 3.2f);
            // Dois blocos de rocha (as rochas de antes; o rochedo lascado foi recusado)
            Quaternion yaw = Quaternion.Euler(0f, R(0f, 90f), 0f);
            ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), new Vector3(foot.x, top - height * 0.5f, foot.z),
                new Vector2(width, width), height, yaw, width * 0.12f);
            ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), new Vector3(foot.x + R(-0.6f, 0.6f), foot.y + height * 0.2f,
                foot.z + R(-0.6f, 0.6f)), new Vector2(width * 1.35f, width * 1.2f), height * 0.45f,
                yaw * Quaternion.Euler(0f, 20f, 0f), width * 0.15f);
            Vector3 toCenter = Spot(a, 0f, 0f, 0f) - foot;
            toCenter.y = 0f;
            ArquipelagoRuinKit.VinesOnBlock(new Vector3(foot.x, top - height * 0.5f, foot.z), new Vector2(width, width),
                height, yaw, toCenter, s_Random, 0.6f);
            ArquipelagoRuinKit.IrregularRock(s_Rocks, foot + toCenter.normalized * (width * 0.9f) + Vector3.up * 0.3f,
                R(1f, 1.5f), s_Random);
            a.Perches.Add(new Vector3(foot.x, top, foot.z));
            a.Reserved.Add(foot);
        }

        // Árvores soltas na sala (sprites com o tronco sólido), no chão seco longe das portas, das rampas e das peças
        static void ArenaTrees(Arena a, int count)
        {
            Mesh quad = GridSceneKit.SpriteQuad();
            var groves = new GridBiomeBuilder.Groves(s_Forest.Trees, s_Random, k_Width * k_Cell, k_GroveDepth * k_Cell);
            var root = new GameObject($"Arvores_{a.Number}").transform;
            root.SetParent(s_World, false);
            Vector3 entrance = CellCenter(a.Entrance), exit = CellCenter(a.Exit);
            int placed = 0;
            for (int attempt = 0; attempt < 400 && placed < count; attempt++)
            {
                var cell = new Vector2Int(s_Random.Next(a.Bounds.xMin, a.Bounds.xMax),
                    s_Random.Next(a.Bounds.yMin, a.Bounds.yMax));
                if (s_Owner[cell.x, cell.y] != a.Index + 1 || s_Kind[cell.x, cell.y] != Kind.Floor ||
                    s_Ramp[cell.x, cell.y] != 0 || !FlatAround(cell, 1))
                    continue;
                Vector3 p = CellCenter(cell);
                if (Vector3.Distance(p, entrance) < 10f || Vector3.Distance(p, exit) < 10f || NearReserved(a, p, 6f) ||
                    Vector3.Distance(p, Spot(a, 0f, 0f, p.y - a.Base)) < 6f)
                    continue;
                GridTextureKit.TreeSpecies species = groves.SpeciesAt(p, s_Random);
                GridTextureKit.TreeSize size = species.Sizes[s_Random.NextDouble() < 0.6 ? 0 : 1];
                float jitter = R(0.92f, 1.08f);
                GameObject tree = GridSceneKit.Billboard(species.Name, quad,
                    size.NearTints[s_Random.Next(size.NearTints.Length)], size.Size * jitter, p, root,
                    s_Random.NextDouble() < 0.5);
                var trunk = tree.AddComponent<CapsuleCollider>();
                trunk.radius = Mathf.Min(size.TrunkRadius * jitter, 0.9f);
                trunk.height = 6f;
                trunk.center = new Vector3(0f, 3f, 0f);
                a.Reserved.Add(p);
                placed++;
            }
        }

        // Célula com as vizinhas na mesma altura e no chão seco
        static bool FlatAround(Vector2Int cell, int margin)
        {
            float h = s_Height[cell.x, cell.y];
            for (int dx = -margin; dx <= margin; dx++)
            for (int dz = -margin; dz <= margin; dz++)
            {
                int x = cell.x + dx, z = cell.y + dz;
                if (!InMap(x, z) || s_Kind[x, z] != Kind.Floor || s_Ramp[x, z] != 0 ||
                    Mathf.Abs(s_Height[x, z] - h) > 0.01f)
                    return false;
            }

            return true;
        }

        // ---------- floresta ----------

        // Floresta em volta do espaço andável: as 30 primeiras fileiras são sprites que olham para o jogador, na cor
        // normal; as 30 seguintes são cartas fixas que escurecem fileira a fileira até o preto (profundidade), e no fim
        // uma parede preta da altura das árvores fecha o fundo. Devolve quantas árvores há.
        static int PlaceForest()
        {
            Mesh quad = GridSceneKit.SpriteQuad();
            PrepareCanopy();   // planta v3: copas vistas de cima no chão de baixo (BosqueCanopy)
            var groveRandom = new System.Random(1301);
            var groves = new GridBiomeBuilder.Groves(s_Forest.Trees, groveRandom, (k_Width + 2 * k_Margin) * k_Cell,
                (k_GroveDepth + 2 * k_Margin) * k_Cell);
            var cards = new GridSceneKit.Cards();
            var spacing = new GridBiomeBuilder.TreeSpacing();
            foreach ((Vector2 position, float radius) in s_TreeBlocks)
                spacing.Add(position, radius);
            var dark = new Dictionary<(Material, int), Material>();
            var candidates = new List<(int distance, float order, Vector2Int cell)>();
            for (int x = -k_Margin; x < k_Width + k_Margin; x++)
            for (int z = -k_Margin; z < s_Depth + k_Margin; z++)
            {
                int distance = Dist(x, z);
                // Perto da fenda e da beira do paredão a mata não acaba: segue até a margem do mapa (sem parede preta)
                bool open = distance > k_DarkDepth && ZoneWeight((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell) > 0.5f;
                if (distance >= 1 && (distance <= k_DarkDepth || open) && KindAt(x, z) == Kind.Void && !Beyond(z) &&
                    !(InMap(x, z) && s_Clear[x, z]) && !Steep(x, z) && !CanyonAt(x, z) && !NearChasmRim(x, z))
                    candidates.Add((distance, Hash01(x, z, 1300), V(x, z)));
            }

            candidates.Sort((a, b) => a.distance != b.distance ? a.distance.CompareTo(b.distance) : a.order.CompareTo(b.order));
            var forest = new GameObject("Floresta").transform;
            forest.SetParent(s_World, false);
            int count = 0;
            foreach ((int d, float _, Vector2Int cell) in candidates)
            {
                // Sorteio da célula (não da fila): a árvore de uma célula nasce igual no Bosque e na Via, e as chaves
                // dos ajustes manuais (espécie + posição) batem nas duas cenas
                System.Random random = CellRandom(cell.x, cell.y, 1301);
                Vector3 position = Jittered(cell, random, 0.9f);
                GridTextureKit.TreeSpecies species = groves.SpeciesAt(position, random);
                int sizeIndex = d <= 3 ? (random.NextDouble() < 0.3 ? 1 : 0) : d <= 12 ? (random.NextDouble() < 0.3 ? 2 : 1) : 2;
                GridTextureKit.TreeSize size = species.Sizes[sizeIndex];
                float jitter = 0.9f + (float)random.NextDouble() * 0.2f;
                float radius = size.Size.x * jitter * (d <= 4 ? 0.15f : 0.21f);
                var flat = new Vector2(position.x, position.z);
                if (!spacing.IsFree(flat, radius))
                    continue;
                spacing.Add(flat, radius);
                Material material = size.NearTints[random.Next(size.NearTints.Length)];
                GridTextureKit.SpriteWind[material] = 0.012f;
                bool flip = random.NextDouble() < 0.5;
                if (d <= k_ForestDepth)
                    ManualAdjustmentsTool.Register(
                        GridSceneKit.Billboard(species.Name, quad, material, size.Size * jitter, position, forest, flip),
                        "Arvore_" + species.Name);
                else
                {
                    int step = Mathf.Clamp((d - k_ForestDepth - 1) * k_DarkSteps / (k_DarkDepth - k_ForestDepth), 0,
                        k_DarkSteps - 1);
                    // Nas zonas abertas o fundo não escurece até o preto (a névoa apaga)
                    step = Mathf.RoundToInt(step * (1f - 0.75f * ZoneWeight(position.x, position.z)));
                    // Um tom por espécie no fundo (poucos materiais)
                    cards.Add(Darkened(size.NearTints[0], step, dark), position, Facing(cell, position),
                        size.Size * jitter, flip);
                }

                AddCrown(species, size, d <= k_ForestDepth ? material : size.NearTints[0], position, size.Size * jitter, flip,
                    cell.x, cell.y);

                count++;
            }

            FarCanopy(groves);
            BuildBlackWall(forest);
            BuildCanopy(forest);
            PlaceDecor(quad, cards);
            int bushes = PlaceBushes(quad);
            Debug.Log($"[Ícaro] Bosque: {bushes} moitas.");
            cards.Build(s_Prefix, forest);

            foreach (Arena a in s_Arenas)
            {
                Vector3 center = Spot(a, 0f, 0f, 4f);
                var size = new Vector3(a.RadiusX * 2f * k_Cell, 8f, a.RadiusZ * 2f * k_Cell);
                int max = Mathf.RoundToInt(size.x * size.z * 0.013f);
                GridSceneKit.AddSpores($"Esporos_Neon_{a.Number}", s_Forest.Spores, center, size, max, max / 10f,
                    new Vector2(0.08f, 0.2f), s_Theme.SporeColors, s_World);
            }

            // A floresta do alto vai até o paredão da planta v3; o chão de baixo tem os esporos dele, 100 m abaixo
            float cliffZ = 1500f + k_PlanSouth;
            var all = new Vector3(k_Width * k_Cell - 40f, 56f, cliffZ - 20f);
            int forestMax = Mathf.Min(2500, Mathf.RoundToInt(all.x * all.z * 0.0019f));
            GridSceneKit.AddSpores("Esporos_Neon_Floresta", s_Forest.Spores,
                new Vector3(k_Width * k_Cell * 0.5f, 8f, 20f + all.z * 0.5f), all, forestMax, forestMax / 12f,
                new Vector2(0.15f, 0.35f), s_Theme.SporeColors, s_World);
            float lowZ = 1570f + k_PlanSouth;
            var low = new Vector3(k_Width * k_Cell - 40f, 56f, s_Depth * k_Cell - 20f - lowZ);
            int lowMax = Mathf.Min(1200, Mathf.RoundToInt(low.x * low.z * 0.0019f));
            GridSceneKit.AddSpores("Esporos_Neon_Baixo", s_Forest.Spores,
                new Vector3(k_Width * k_Cell * 0.5f, 8f - k_Drop, lowZ + low.z * 0.5f), low, lowMax, lowMax / 12f,
                new Vector2(0.15f, 0.35f), s_Theme.SporeColors, s_World);
            // O platô fica acima dessa caixa: esporos próprios
            var plateau = new Vector3(k_Width * k_Cell - 40f, 30f, 250f);
            int plateauMax = Mathf.RoundToInt(plateau.x * plateau.z * 0.0019f);
            GridSceneKit.AddSpores("Esporos_Neon_Plato", s_Forest.Spores,
                new Vector3(k_Width * k_Cell * 0.5f, k_PlateauHeight + 12f, 125f), plateau, plateauMax,
                plateauMax / 12f, new Vector2(0.15f, 0.35f), s_Theme.SporeColors, s_World);
            return count;
        }

        // Plantas do tema: densas no fundo (cartas fixas) e raras no chão seco das salas e trilhas (sprites)
        static void PlaceDecor(Mesh quad, GridSceneKit.Cards cards)
        {
            var decor = new GameObject("Decoracao").transform;
            decor.SetParent(s_World, false);
            // Vento nas plantas do chão (os cogumelos ficam firmes)
            foreach (GridTextureKit.DecorItem item in s_Forest.Decor)
            foreach (Material material in item.Materials)
                if (material != s_Forest.MushroomCyan && material != s_Forest.MushroomAmber)
                    GridTextureKit.SpriteWind[material] = 0.08f;
            for (int x = 0; x < k_Width; x++)
            for (int z = 0; z < s_Depth; z++)
            {
                Kind kind = s_Kind[x, z];
                bool inside = kind == Kind.Floor;
                if (kind == Kind.Path || kind == Kind.Stone || IsWater(kind) || s_Ramp[x, z] != 0 ||
                    s_Clear[x, z] || Dist(x, z) > 12 || Steep(x, z))
                    continue;
                System.Random random = CellRandom(x, z, 1302);
                float roll = (float)random.NextDouble() / (inside ? 0.25f : 1f);
                GridTextureKit.DecorItem item = null;
                foreach (GridTextureKit.DecorItem candidate in s_Forest.Decor)
                {
                    if (roll < candidate.Chance)
                    {
                        item = candidate;
                        break;
                    }

                    roll -= candidate.Chance;
                }

                if (item == null)
                    continue;
                Vector3 position = Jittered(V(x, z), random, 0.7f);
                Material material = item.Materials[random.Next(item.Materials.Length)];
                Vector2 size = item.Size * Mathf.Lerp(item.Scale.x, item.Scale.y, (float)random.NextDouble());
                bool flip = random.NextDouble() < 0.5;
                if (inside)
                    ManualAdjustmentsTool.Register(
                        GridSceneKit.Billboard("Planta", quad, material, size, position, decor, flip), "Planta");
                else
                    cards.Add(material, position, Facing(V(x, z), position), size, flip);
            }
        }

        // Centro da célula com um desvio sorteado, desde que o ponto caia numa célula do mesmo chão (mesma altura, sem
        // rampa nem água); senão, o centro
        static Vector3 Jittered(Vector2Int cell, System.Random random, float amount)
        {
            Vector3 center = GridSceneKit.CellCenter(cell.x, cell.y) + Vector3.up * GroundAt(cell.x, cell.y);
            Vector3 p = center + new Vector3(((float)random.NextDouble() * 2f - 1f) * amount, 0f,
                ((float)random.NextDouble() * 2f - 1f) * amount);
            int x = Mathf.FloorToInt(p.x / k_Cell), z = Mathf.FloorToInt(p.z / k_Cell);
            // Relevo suave: no chão interpolado, desde que o ponto caia em outra célula suave de chão seco
            if (Smooth(cell.x, cell.y) && !IsWater(KindAt(cell.x, cell.y)))
            {
                if (!Smooth(x, z) || IsWater(KindAt(x, z)) || RampAt(x, z) ||
                    Mathf.Abs(SurfaceAt(p.x, p.z) - SurfaceAt(center.x, center.z)) > 0.6f)
                    return OnSurface(center);
                return OnSurface(p);
            }

            if (RampAt(x, z) || KindAt(x, z) != KindAt(cell.x, cell.y) ||
                Mathf.Abs(GroundAt(x, z) - GroundAt(cell.x, cell.y)) > 0.01f)
                return center;
            return p;
        }

        // Cópia escurecida de um material de árvore: passo 0 quase na cor normal, o último quase preto (cor e brilho)
        static Material Darkened(Material source, int step, Dictionary<(Material, int), Material> cache)
        {
            if (cache.TryGetValue((source, step), out Material material))
                return material;
            float f = Mathf.Lerp(0.85f, 0.04f, step / (k_DarkSteps - 1f));
            material = GridTextureKit.Tinted($"{source.name}_Fundo{step + 1}", source, new Color(f, f, f));
            if (source.HasProperty("_EmissionColor"))
                material.SetColor("_EmissionColor", source.GetColor("_EmissionColor") * f * f);
            EditorUtility.SetDirty(material);
            cache[(source, step)] = material;
            return material;
        }

        // Parede preta no fim da floresta de fundo, da altura das árvores: faces na beira da última fileira, viradas
        // para dentro
        static void BuildBlackWall(Transform parent)
        {
            var wall = new MeshData();
            Vector2Int[] dirs = { V(1, 0), V(-1, 0), V(0, 1), V(0, -1) };
            for (int x = -k_Margin; x < k_Width + k_Margin; x++)
            for (int z = -k_Margin; z < s_Depth + k_Margin; z++)
            {
                if (Dist(x, z) != k_DarkDepth + 1 || Beyond(z) ||
                    ZoneWeight((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell) > 0.5f)
                    continue;
                float h = GroundAt(x, z);
                // No chão de baixo a parede fica abaixo das copas vistas de cima (BosqueCanopy)
                float top = IsLow(new Vector3((x + 0.5f) * k_Cell, 0f, (z + 0.5f) * k_Cell)) ? s_LowWallTop : k_WallHeight;
                foreach (Vector2Int d in dirs)
                {
                    if (Dist(x + d.x, z + d.y) <= k_DarkDepth)
                        wall.AddSideRange(x, z, d, h - 2f, h + top);
                }
            }

            // Norte aberto: a borda norte do mapa também fecha, menos na boca do desfiladeiro (60 m para cada lado da
            // trilha, onde ficam os paredões e o terreno dele)
            if (s_OpenNorth)
            {
                int exitX = Mathf.FloorToInt(OpenEndPoint.x / k_Cell);
                for (int x = -k_Margin; x < k_Width + k_Margin; x++)
                {
                    if (Mathf.Abs(x - exitX) <= 30 || Dist(x, s_Depth - 1) > k_DarkDepth)
                        continue;
                    float h = GroundAt(x, s_Depth - 1);
                    float top = IsLow(new Vector3((x + 0.5f) * k_Cell, 0f, (s_Depth - 0.5f) * k_Cell)) ? s_LowWallTop : k_WallHeight;
                    wall.AddSideRange(x, s_Depth, V(0, -1), h - 2f, h + top);
                }
            }

            Material black = GridTextureKit.Tinted("Bosque_Parede_Fundo", s_Forest.Grass, Color.black);
            if (black.HasProperty("_EmissionColor"))
                black.SetColor("_EmissionColor", Color.black);
            GridSceneKit.CreateObject(s_Prefix + "_Parede_Fundo", "Parede_Fundo", wall, black, parent, false, false);
        }

        static Vector3 Facing(Vector2Int cell, Vector3 position)
        {
            Vector2Int nearest = NearestOf(cell.x, cell.y);
            Vector3 toward = GridSceneKit.CellCenter(nearest.x, nearest.y) - position;
            toward.y = 0f;
            return toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.back;
        }

        // ---------- área inicial ----------

        // Menor distância (metros, no plano) de um ponto até a linha de algum caminho
        static float PathDistance(Vector3 p)
        {
            var flat = new Vector2(p.x / k_Cell, p.z / k_Cell);
            float best = float.MaxValue;
            foreach (PathSpec path in s_Paths)
            {
                if (path.Samples == null)
                    continue;
                for (int i = 0; i < path.Samples.Count; i += 2)
                    best = Mathf.Min(best, (path.Samples[i] - flat).sqrMagnitude);
            }

            return Mathf.Sqrt(best) * k_Cell;
        }

        // Sorteio próprio de uma célula (a mesma célula sorteia igual em qualquer cena e em qualquer ordem)
        static System.Random CellRandom(int x, int z, int salt)
        {
            unchecked
            {
                return new System.Random((x * 73856093) ^ (z * 19349663) ^ (salt * 83492791));
            }
        }

        static float Hash01(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 16;
                h *= 0x7feb352d;
                h ^= h >> 15;
                h *= 0x846ca68b;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777216f;
            }
        }

        static void BlockTrees(Vector3 p, float radius) => s_TreeBlocks.Add((new Vector2(p.x, p.z), radius));

        // Lugar livre para uma peça: longe dos caminhos e fora das células reservadas e das salas
        static bool FreeSpot(Vector3 p, float pathGap)
        {
            int x = Mathf.FloorToInt(p.x / k_Cell), z = Mathf.FloorToInt(p.z / k_Cell);
            return InMap(x, z) && !s_Clear[x, z] && s_Owner[x, z] == 0 && !s_Fixed[x, z] &&
                   !IsWater(s_Kind[x, z]) && PathDistance(p) >= pathGap && !InCamp(p);
        }

        // ---------- salas: combate ----------

        static RoomManager BuildRoom(Arena a, Transform parent, out NavMeshSurface surface)
        {
            var root = new GameObject($"Arena_{a.Number:00}_{a.Name.Replace(' ', '_')}");
            root.transform.SetParent(parent, false);
            Vector3 center = Spot(a, 0f, 0f, 0f);
            root.transform.position = center;

            // Tranca quando o jogador já está ~10 m para dentro da porta mais próxima do centro
            Vector3 entrance = CellCenter(a.Entrance), exit = CellCenter(a.Exit);
            float reach = Mathf.Min(Vector3.Distance(center, entrance), Vector3.Distance(center, exit));
            var trigger = root.AddComponent<CapsuleCollider>();
            trigger.isTrigger = true;
            trigger.direction = 1;
            trigger.radius = Mathf.Clamp(reach - 10f, 8f, 60f);
            trigger.height = 40f;
            trigger.center = new Vector3(0f, 10f, 0f);

            var room = root.AddComponent<RoomManager>();
            room.RoomName = a.Name;
            RoomDoor entry = GridSceneKit.CreateDoor("Porta_Entrada", a.Entrance, s_Forest.Door, root.transform);
            entry.transform.position = entrance;
            RoomDoor leave = GridSceneKit.CreateDoor("Porta_Saida", a.Exit, s_Forest.Door, root.transform);
            leave.transform.position = exit;
            room.Doors = new[] { entry, leave };
            room.Balance = CombatAssetsBuilder.Balance;
            room.BiomeIndex = 0;
            room.ArenaNumber = a.Number;
            room.ArenaInBiome = a.Number - 1;
            room.ArenasInBiome = 8;
            room.IsBoss = a.Boss;
            if (a.Boss)
            {
                // O chefe entra do lado oposto à entrada, virado para ela
                var bossPoint = new GameObject("ChefeSpawn").transform;
                bossPoint.SetParent(root.transform, false);
                bossPoint.position = center + Vector3.forward * (a.RadiusZ * k_Cell * 0.35f);
                bossPoint.rotation = Quaternion.LookRotation(Vector3.back);
                room.BossPoint = bossPoint;
                room.BossEnemy = room.Balance ? room.Balance.BossFor(0) : null;
            }

            var navObject = new GameObject("NavMesh");
            navObject.transform.SetParent(root.transform, false);
            surface = navObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            Vector3 boundsCenter = CellToWorld(a.Bounds.center);
            // Em volta da altura da sala (as salas ficam na altura do relevo: a 6 está a 32 m)
            surface.center = new Vector3(boundsCenter.x - center.x, 8f, boundsCenter.z - center.z);
            surface.size = new Vector3(a.Bounds.width * k_Cell + 4f, 40f, a.Bounds.height * k_Cell + 4f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            return room;
        }

        static HighSpawnPoint[] PlaceHighPoints(Arena a, Transform room, ref int total, ref int valid)
        {
            var group = new GameObject("PontosAltos").transform;
            group.SetParent(room, false);
            Vector3 center = Spot(a, 0f, 0f, 0f);
            Vector3 entrance = CellCenter(a.Entrance) + Vector3.forward * 6f;
            var points = new List<HighSpawnPoint>();
            for (int i = 0; i < a.Perches.Count; i++)
            {
                Vector3 perch = a.Perches[i];
                if (i < a.PerchPieces.Count && a.PerchPieces[i].piece)
                {
                    Transform root = a.PerchPieces[i].root;
                    if (!root || !root.gameObject.activeInHierarchy)
                        continue;   // poleiro apagado ou desligado à mão
                    perch = root.TransformPoint(a.PerchPieces[i].local);
                }

                var point = new GameObject($"PontoAlto_{points.Count + 1:00}").AddComponent<HighSpawnPoint>();
                point.transform.SetParent(group, false);
                point.transform.position = perch;
                point.ArenaFloorHeight = a.Base;
                point.ArenaCenter = center;
                point.ArenaEntrance = entrance;
                total++;
                if (point.Validate())
                    valid++;
                else
                    Debug.LogWarning($"[Ícaro] {a.Name}: {point.name} sem linha de visão.", point);
                points.Add(point);
            }

            return points.ToArray();
        }

        // De 8 a 12 pontos no chão da sala (seco ou raso), longe da entrada, escondidos de quem entra, com ~2 m livres
        static int PlaceSpawns(Arena a, RoomManager room)
        {
            var random = new System.Random(77 + a.Number);
            Vector3 entry = CellCenter(a.Entrance);
            Vector3 eye = entry + Vector3.forward * 4f + Vector3.up * 1.7f;
            float minDistance = a.RadiusZ * k_Cell * 0.7f;
            int target = 8 + random.Next(5);
            Physics.SyncTransforms();
            var points = new List<Vector3>();
            for (int attempt = 0; attempt < 3000 && points.Count < target; attempt++)
            {
                var cell = new Vector2Int(random.Next(a.Bounds.xMin, a.Bounds.xMax), random.Next(a.Bounds.yMin, a.Bounds.yMax));
                if (s_Owner[cell.x, cell.y] != a.Index + 1 || s_Ramp[cell.x, cell.y] != 0 ||
                    s_Kind[cell.x, cell.y] != Kind.Floor && s_Kind[cell.x, cell.y] != Kind.Shallow &&
                    s_Kind[cell.x, cell.y] != Kind.Stone)
                    continue;
                Vector3 candidate = CellCenter(cell);
                if (Vector3.Distance(candidate, entry) < minDistance)
                    continue;
                if (!NavMesh.SamplePosition(candidate + Vector3.up, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - candidate.y) > 0.6f)
                    continue;
                if (points.Exists(p => Vector3.Distance(p, hit.position) < 8f))
                    continue;
                if (Physics.CheckCapsule(hit.position + Vector3.up * 2.2f, hit.position + Vector3.up * 4f, 1.8f, ~0,
                        QueryTriggerInteraction.Ignore))
                    continue;
                if (!Physics.Linecast(eye, hit.position + Vector3.up * 1.2f, ~0, QueryTriggerInteraction.Ignore) &&
                    attempt < 2000)
                    continue;
                points.Add(hit.position);
            }

            var spawns = new GameObject("Spawns").transform;
            spawns.SetParent(room.transform, false);
            var transforms = new List<Transform>();
            foreach (Vector3 position in points)
            {
                var point = new GameObject($"Spawn_{transforms.Count + 1:00}").transform;
                point.SetParent(spawns, false);
                point.position = position;
                Vector3 toEntry = entry - position;
                toEntry.y = 0f;
                point.rotation = Quaternion.LookRotation(toEntry.sqrMagnitude > 0.01f ? toEntry : Vector3.forward);
                transforms.Add(point);
            }

            room.SpawnPoints = transforms.ToArray();
            if (points.Count < 6)
                Debug.LogWarning($"[Ícaro] {a.Name}: só {points.Count} pontos de spawn.");
            return points.Count;
        }

        // ---------- jogador e depuração ----------

        static void PlacePlayer(Scene scene)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IcaroPrefabBuilder.PlayerVariantPath);
            if (!prefab)
            {
                Debug.LogError("[Ícaro] Player_Icaro não encontrado: rode Ícaro > Gerar prefabs.");
                return;
            }

            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            // Acorda dentro da cratera, ao lado da cápsula, olhando para a rampa de terra por onde se sai
            Vector3 start = OnSurface(CellToWorld(k_StartCenter));
            Vector3 look = CellToWorld(k_Crater) + new Vector3(0.5f, 0f, 4f) - start;
            look.y = 0f;
            player.transform.SetPositionAndRotation(start + Vector3.up * 0.2f,
                Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward));

            // Os primeiros 10 s da run com o mundo andando (fogo, fumaça, cachoeira), depois o tempo congela
            var opening = new GameObject("Tempo_Abertura");
            SceneManager.MoveGameObjectToScene(opening, scene);
            opening.transform.position = start;
            opening.AddComponent<OpeningTimeRun>();

            // Pássaros por cima da copa, enquanto o jogador está no Bosque
            var birds = new GameObject("Passaros");
            SceneManager.MoveGameObjectToScene(birds, scene);
            var flocks = birds.AddComponent<AmbientBirds>();
            float width = k_Width * k_Cell, depth = s_Depth * k_Cell;
            flocks.Area = new Bounds(s_World.TransformPoint(new Vector3(width * 0.5f, 0f, depth * 0.5f)),
                new Vector3(width, 400f, depth));
        }

        // F6/F7 levam à trilha logo antes de cada sala; F9 abre o menu
        static void AddDebugTeleport(Transform systems, BiomeZone zone)
        {
            var points = new List<Transform>();
            var zones = new List<BiomeZone>();
            var root = new GameObject("Chegadas").transform;
            root.SetParent(systems, false);
            foreach (Arena a in s_Arenas)
            {
                var arrival = new GameObject($"Chegada_{a.Name}").transform;
                arrival.SetParent(root, false);
                arrival.position = a.Approach + Vector3.up * 0.2f;
                points.Add(arrival);
                zones.Add(zone);
            }

            var teleport = new GameObject("Debug_Teleporte").AddComponent<ViaDebugTeleport>();
            teleport.transform.SetParent(systems, false);
            teleport.Points = points.ToArray();
            teleport.Zones = zones.ToArray();
            teleport.BiomeStarts = new[] { 0 };
        }
    }
}
