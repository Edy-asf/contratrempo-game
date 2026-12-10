using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Construções soltas da primeira parte dos Picos (da Chegada ao Bastião e o caminho até o Bairro Voador; pedido do
    // usuário em 2026-11-14): cada torre, ponte, ressalto, trilha, escada, terraço, muro, coluna, pedra, barril etc.
    // vira um objeto próprio (com o piso, a neve, o gelo, o ferro, a madeira, a rocha e as colisões dela) e ganha a
    // marca dos ajustes manuais (GeneratedPiece): mover, girar, escalar, desligar ou apagar na Scene e rodar "Ícaro >
    // Ajustes manuais > Salvar ajustes da cena" vale na próxima geração.
    // Como funciona: Piece(nome, pivô, montar) troca os acumuladores globais (s_Ruins, s_Snow, s_Paving...) pelos da
    // construção enquanto 'montar' roda e devolve os globais no fim; os objetos novos que 'montar' pendura no s_World
    // (rampas, colisões, luzes, anéis que giram) passam para a construção. As malhas são criadas no fim
    // (FinalizePieces, antes dos ajustes manuais), quando todas as plataformas da máscara de neve já existem. Nada
    // aqui gasta sorteio do s_Random, então o resto do mapa nasce igual. Uma construção dentro de outra vira filha
    // dela; com 'composite', as peças de dentro (a coluna de uma torrezinha, a trilha da trilha do paredão) entram na
    // própria construção em vez de virar filhas.
    public static partial class PicosBuilder
    {
        sealed class BuiltPiece
        {
            public string Name;
            public int Index;
            public Transform Root;
            public RuinMesh Ruins, Paving, PathStones, Cobble;
            public MeshData Snow, SoftSnow, Ice, IceFall, IceSheet, Iron, Wood, Alloy, Mountain;
        }

        const string k_PiecePrefix = k_Prefix + "_Peca";

        static readonly List<BuiltPiece> s_BuiltPieces = new List<BuiltPiece>();
        static readonly Stack<BuiltPiece> s_PieceStack = new Stack<BuiltPiece>();
        static bool s_PiecesOn;
        static int s_PieceInline;
        static Transform s_PieceContainer;

        // Neve fofa (sem colisão): os montes em cima das cristas das trilhas, para não virar degrau no caminho
        static MeshData s_SoftSnow;

        // Construção em que algo está sendo montado agora (null fora delas): os pontos das bandeirolas a seguem
        static BuiltPiece CurrentPiece => s_PieceStack.Count > 0 ? s_PieceStack.Peek() : null;

        static void BeginPieces()
        {
            s_BuiltPieces.Clear();
            s_PieceStack.Clear();
            s_PieceInline = 0;
            s_PieceFollowers.Clear();
            s_CairnFollow.Clear();
            s_ChainRailFollow.Clear();
            s_StairJobs.Clear();
            s_SoftSnow = new MeshData();
            s_PieceContainer = new GameObject("Construcoes").transform;
            s_PieceContainer.SetParent(s_World, false);
            DeleteOldPieceMeshes();
            s_PiecesOn = true;
        }

        // As malhas das construções da geração anterior (os índices mudam quando o código muda)
        static void DeleteOldPieceMeshes()
        {
            string folder = GridSceneKit.MeshFolder;
            if (!AssetDatabase.IsValidFolder(folder))
                return;
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets(k_PiecePrefix, new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(path).StartsWith(k_PiecePrefix))
                    paths.Add(path);
            }
            if (paths.Count > 0)
                AssetDatabase.DeleteAssets(paths.ToArray(), new List<string>());
        }

        // Monta uma construção. 'pivot' é por onde ela gira e escala na Scene (o meio da torre, da ponte...)
        static void Piece(string name, Vector3 pivot, System.Action build, bool composite = false)
        {
            if (!s_PiecesOn || s_PieceInline > 0)
            {
                build();
                return;
            }

            BuiltPiece piece = NewPiece(name, pivot);
            Enter(piece, out Saved saved, out HashSet<Transform> before);
            if (composite)
                s_PieceInline++;
            try
            {
                build();
            }
            finally
            {
                if (composite)
                    s_PieceInline--;
                Leave(piece, saved, before);
            }
            s_LastPiece = piece;
        }

        // A última construção terminada (a de fora, quando uma estava dentro da outra)
        static BuiltPiece s_LastPiece;

        // Monta mais coisas dentro de uma construção já feita (a neve da praça na torre da chegada, que vem depois das
        // colunas para os sorteios continuarem na mesma ordem); sem construção, vai para as malhas globais
        static void Into(BuiltPiece piece, System.Action build)
        {
            if (!s_PiecesOn || s_PieceInline > 0 || piece == null || !piece.Root)
            {
                build();
                return;
            }
            Enter(piece, out Saved saved, out HashSet<Transform> before);
            s_PieceInline++;
            try
            {
                build();
            }
            finally
            {
                s_PieceInline--;
                Leave(piece, saved, before);
            }
        }

        // Mesma coisa devolvendo um valor (TowerTop, SmallTower devolvem o raio de dentro)
        static T Piece<T>(string name, Vector3 pivot, System.Func<T> build, bool composite = false)
        {
            T result = default;
            // Corpo em bloco: "() => result = build()" também é um Func<T> e chamava esta mesma função para sempre
            Piece(name, pivot, () => { result = build(); }, composite);
            return result;
        }

        // Pausa as construções (o que for montado agora vai para as malhas globais, como antes): para o portal quebrado,
        // cujas peças voltam a posições guardadas no mundo e não podem mudar de lugar
        static void WithoutPieces(System.Action build)
        {
            bool on = s_PiecesOn;
            s_PiecesOn = false;
            try
            {
                build();
            }
            finally
            {
                s_PiecesOn = on;
            }
        }

        static BuiltPiece NewPiece(string name, Vector3 pivot)
        {
            int index = s_BuiltPieces.Count;
            var root = new GameObject(name).transform;
            BuiltPiece parent = CurrentPiece;
            root.SetParent(parent != null ? parent.Root : s_PieceContainer, false);
            root.position = pivot;
            var piece = new BuiltPiece
            {
                Name = name, Index = index, Root = root,
                Ruins = new RuinMesh(20000 + index * 7), Paving = new RuinMesh(20001 + index * 7, 1),
                PathStones = new RuinMesh(20002 + index * 7), Cobble = new RuinMesh(20003 + index * 7, 1),
                Snow = new MeshData(), SoftSnow = new MeshData(), Ice = new MeshData(), IceFall = new MeshData(),
                IceSheet = new MeshData(), Iron = new MeshData(), Wood = new MeshData(), Alloy = new MeshData(),
                Mountain = new MeshData(),
            };
            s_BuiltPieces.Add(piece);
            ManualAdjustmentsTool.Register(root.gameObject, "Construcao_" + name);
            return piece;
        }

        struct Saved
        {
            public RuinMesh Ruins, Paving, PathStones, Cobble;
            public MeshData Snow, SoftSnow, Ice, IceFall, IceSheet, Iron, Wood, Alloy, Mountain, KitIce;
        }

        static void Enter(BuiltPiece piece, out Saved saved, out HashSet<Transform> before)
        {
            saved = new Saved
            {
                Ruins = s_Ruins, Paving = s_Paving, PathStones = s_PathStones, Cobble = s_Cobble, Snow = s_Snow,
                SoftSnow = s_SoftSnow, Ice = s_Ice, IceFall = s_IceFall, IceSheet = s_IceSheet, Iron = s_Iron, Wood = s_Wood,
                Alloy = s_Alloy, Mountain = s_MountainNear, KitIce = PicosMountainKit.Ice,
            };
            s_Ruins = piece.Ruins;
            s_Paving = piece.Paving;
            s_PathStones = piece.PathStones;
            s_Cobble = piece.Cobble;
            s_Snow = piece.Snow;
            s_SoftSnow = piece.SoftSnow;
            s_Ice = piece.Ice;
            PicosMountainKit.Ice = piece.Ice;
            s_IceFall = piece.IceFall;
            s_IceSheet = piece.IceSheet;
            s_Iron = piece.Iron;
            s_Wood = piece.Wood;
            s_Alloy = piece.Alloy;
            s_MountainNear = piece.Mountain;
            s_PieceStack.Push(piece);

            before = new HashSet<Transform>();
            foreach (Transform t in s_World)
                before.Add(t);
            foreach (Transform t in s_PathColliders)
                before.Add(t);
        }

        static void Leave(BuiltPiece piece, Saved saved, HashSet<Transform> before)
        {
            s_PieceStack.Pop();
            s_Ruins = saved.Ruins;
            s_Paving = saved.Paving;
            s_PathStones = saved.PathStones;
            s_Cobble = saved.Cobble;
            s_Snow = saved.Snow;
            s_SoftSnow = saved.SoftSnow;
            s_Ice = saved.Ice;
            PicosMountainKit.Ice = saved.KitIce;
            s_IceFall = saved.IceFall;
            s_IceSheet = saved.IceSheet;
            s_Iron = saved.Iron;
            s_Wood = saved.Wood;
            s_Alloy = saved.Alloy;
            s_MountainNear = saved.Mountain;

            // Objetos que a montagem pendurou no mundo (rampas, colisões, luzes, anéis que giram) vão junto
            var moved = new List<Transform>();
            foreach (Transform t in s_World)
                if (!before.Contains(t) && t != s_PieceContainer)
                    moved.Add(t);
            foreach (Transform t in s_PathColliders)
                if (!before.Contains(t))
                    moved.Add(t);
            foreach (Transform t in moved)
                t.SetParent(piece.Root, true);
        }

        // Cria as malhas de cada construção (filho "Malha" na origem do mundo: os vértices já estão no mundo e a raiz
        // da construção, no pivô, ainda não girou nem mudou de lugar)
        static void FinalizePieces()
        {
            s_PiecesOn = false;
            foreach (BuiltPiece piece in s_BuiltPieces)
            {
                if (!piece.Root)
                    continue;
                var mesh = new GameObject("Malha").transform;
                mesh.SetParent(piece.Root, false);
                mesh.position = Vector3.zero;
                string asset = $"{k_PiecePrefix}{piece.Index:000}_{piece.Name}";

                PieceRuin(asset + "_Ruina", piece.Ruins, mesh, true, true, s_Materials.Stones);
                PieceMasked(asset + "_Piso", piece.Paving, mesh, s_Materials.Pavings, s_Materials.PavingSnow);
                PieceMasked(asset + "_Rua", piece.Cobble, mesh, s_Materials.Cobble, s_Materials.CobbleSnow);
                PieceRuin(asset + "_Calcada", piece.PathStones, mesh, false, false, s_Materials.Stones);
                GridSceneKit.CreateObject(asset + "_Rocha", "Rocha", RockColors(piece.Mountain), s_Materials.Mountain, mesh, true);
                GridSceneKit.CreateObject(asset + "_Neve", "Neve", piece.Snow, s_Materials.Snow, mesh, true);
                GridSceneKit.CreateObject(asset + "_NeveFofa", "Neve_Fofa", piece.SoftSnow, s_Materials.Snow, mesh, false);
                GridSceneKit.CreateObject(asset + "_Gelo", "Gelo", piece.Ice, s_Materials.Ice, mesh, false);
                WorldIceUvs(piece.IceFall, 8f);
                WorldIceUvs(piece.IceSheet, 4f);
                GridSceneKit.CreateObject(asset + "_GeloCascata", "Gelo_Cascata", piece.IceFall, s_Materials.IceFall, mesh, false);
                GridSceneKit.CreateObject(asset + "_GeloLago", "Gelo_Lago", piece.IceSheet, s_Materials.IceSheet, mesh, false);
                GridSceneKit.CreateObject(asset + "_Ferro", "Ferro", piece.Iron, s_Materials.Iron, mesh, false);
                GridSceneKit.CreateObject(asset + "_Madeira", "Madeira", piece.Wood, s_Materials.Wood, mesh, false);
                GridSceneKit.CreateObject(asset + "_Liga", "Liga", piece.Alloy, s_Materials.Alloy, mesh, false);
                if (mesh.childCount == 0)
                    Object.DestroyImmediate(mesh.gameObject);
            }
            Debug.Log($"[Ícaro] Picos: {s_BuiltPieces.Count} construções soltas na primeira parte (ajuste à mão e " +
                      "\"Ícaro > Ajustes manuais > Salvar ajustes da cena\").");
        }

        static void PieceRuin(string asset, RuinMesh ruin, Transform parent, bool collider, bool snow, Material[] materials)
        {
            RuinMesh.Layers layers = ruin.Split(-10000f, snow ? 0.55f : 2f);
            for (int i = 0; i < layers.Tones.Length; i++)
                GridSceneKit.CreateObject($"{asset}_Tom{i + 1}", $"Pedra_{i + 1}", layers.Tones[i], materials[i % materials.Length],
                    parent, collider);
            GridSceneKit.CreateObject($"{asset}_Neve", "Neve_Topo", layers.Moss, s_Materials.Snow, parent, collider);
            GridSceneKit.CreateObject($"{asset}_Vaos", "Vaos", layers.Dark, s_Materials.Dark, parent, collider);
        }

        static void PieceMasked(string asset, RuinMesh floor, Transform parent, Material[] pavings, Material[] blends)
        {
            if (floor.Tones[0].Count == 0)
                return;
            RuinMesh.Layers layers = floor.SplitMasked(-10000f, 0.7f, SnowMask, pavings.Length, blends.Length + 1, 4f, 6f, 8f, 8f);
            GridSceneKit.CreateObject($"{asset}_Lados", "Piso_Lados", layers.Tones[0], s_Materials.Stones[0], parent, true);
            GridSceneKit.CreateObject($"{asset}_Pequenos", "Piso_Pequenos", layers.Moss, pavings[0], parent, true);
            for (int i = 0; i < layers.Masked.Length; i++)
            {
                Material material = i < pavings.Length ? pavings[i]
                    : i < pavings.Length + blends.Length ? blends[i - pavings.Length] : s_Materials.FloorSnow;
                GridSceneKit.CreateObject($"{asset}_Laje{i + 1}", $"Piso_{i + 1}", layers.Masked[i], material, parent, true);
            }
        }

        // ---------- pontos que seguem a construção (bandeirolas dos marcos e das correntes) ----------

        // Cada ponto guarda a construção em que nasceu e a pose gerada dela; depois dos ajustes manuais o ponto vai para
        // onde a construção foi (ou some, se ela foi apagada ou desligada)
        static readonly List<(BuiltPiece Piece, Matrix4x4 Generated)> s_PieceFollowers = new List<(BuiltPiece, Matrix4x4)>();
        static readonly List<int> s_CairnFollow = new List<int>();
        static readonly List<int> s_ChainRailFollow = new List<int>();

        static int FollowToken()
        {
            BuiltPiece piece = CurrentPiece;
            if (piece == null)
                return -1;
            s_PieceFollowers.Add((piece, piece.Root.worldToLocalMatrix));
            return s_PieceFollowers.Count - 1;
        }

        // Matriz que leva da pose gerada para a pose ajustada (null = a construção não existe mais)
        static Matrix4x4? FollowMatrix(int token)
        {
            if (token < 0)
                return Matrix4x4.identity;
            var (piece, generated) = s_PieceFollowers[token];
            if (!piece.Root || !piece.Root.gameObject.activeInHierarchy)
                return null;
            return piece.Root.localToWorldMatrix * generated;
        }

        // Depois dos ajustes manuais: os marcos de pedra e as correntes das pontes levam as bandeirolas junto
        static void FollowAdjustedPieces()
        {
            for (int i = s_Cairns.Count - 1; i >= 0; i--)
            {
                Matrix4x4? m = FollowMatrix(i < s_CairnFollow.Count ? s_CairnFollow[i] : -1);
                if (m == null)
                    s_Cairns.RemoveAt(i);
                else
                    s_Cairns[i] = (m.Value.MultiplyPoint3x4(s_Cairns[i].top), m.Value.MultiplyVector(s_Cairns[i].along));
            }

            for (int i = s_ChainRails.Count - 1; i >= 0; i--)
            {
                Matrix4x4? m = FollowMatrix(i < s_ChainRailFollow.Count ? s_ChainRailFollow[i] : -1);
                if (m == null)
                {
                    s_ChainRails.RemoveAt(i);
                    continue;
                }
                Vector3[] rail = s_ChainRails[i];
                for (int k = 0; k < rail.Length; k++)
                    rail[k] = m.Value.MultiplyPoint3x4(rail[k]);
            }
            s_CairnFollow.Clear();
            s_ChainRailFollow.Clear();
        }

        // Rampa invisível da ponte de pedra (pedido do usuário em 2026-11-14): o tabuleiro é de blocos retos, então a
        // ponte inclinada vira uma escada de degraus de 'altura / blocos'. A linha das quinas de subida é a reta da
        // ponte deslocada meio bloco para a ponta baixa (começa no chão da ponta baixa e chega na altura da ponta alta
        // meio bloco antes dela); dali um trecho plano cobre o meio degrau que o último bloco fica abaixo da ponta alta.
        // Largura entre os meios-fios.
        static void BridgeRamp(Vector3 from, Vector3 to, float width, int blocks)
        {
            if (Mathf.Abs(to.y - from.y) < 0.05f || blocks < 1)
                return;
            Vector3 low = from.y < to.y ? from : to, high = from.y < to.y ? to : from;
            Vector3 flat = high - low;
            flat.y = 0f;
            Vector3 dir = flat.normalized;
            Vector3 half = dir * (flat.magnitude / blocks * 0.5f);
            Vector3 a = low - half, b = high - half;
            float inner = Mathf.Max(1f, width - 1f);

            var ramp = new GameObject("Rampa_Ponte");
            ramp.transform.SetParent(s_World, false);
            Quaternion rotation = Quaternion.LookRotation(b - a);
            ramp.transform.SetPositionAndRotation((a + b) * 0.5f + rotation * Vector3.down * 0.12f, rotation);
            ramp.AddComponent<BoxCollider>().size = new Vector3(inner, 0.2f, (b - a).magnitude);

            var cap = new GameObject("Rampa_Ponte_Fim");
            cap.transform.SetParent(ramp.transform, true);
            Quaternion flatRotation = Quaternion.LookRotation(dir);
            float capLength = half.magnitude + 0.6f;
            cap.transform.SetPositionAndRotation(b + dir * (capLength * 0.5f - 0.1f) + Vector3.down * 0.12f, flatRotation);
            cap.AddComponent<BoxCollider>().size = new Vector3(inner, 0.2f, capLength);
        }

        // Pilar de rocha inclinado ao longo de 'flatAlong' (horizontal, normalizado): y sobe 'slope' por metro a partir
        // de 'pivot' (cisalhamento vertical; as normais seguem a inversa transposta)
        static void ShearedPillar(MeshData target, Vector3 pivot, Vector3 flatAlong, float slope, PicosMountainKit.PillarSpec spec)
        {
            var temp = new MeshData();
            PicosMountainKit.Pillar(temp, spec);
            for (int i = 0; i < temp.Vertices.Count; i++)
            {
                Vector3 v = temp.Vertices[i];
                v.y += Vector3.Dot(v - pivot, flatAlong) * slope;
                temp.Vertices[i] = v;
                if (i < temp.Normals.Count)
                {
                    Vector3 n = temp.Normals[i];
                    n -= flatAlong * (n.y * slope);
                    temp.Normals[i] = n.normalized;
                }
            }

            int start = target.Vertices.Count;
            if (temp.Colors.Count > 0)
            {
                target.PadColors();
                temp.PadColors();
            }
            target.Vertices.AddRange(temp.Vertices);
            target.Normals.AddRange(temp.Normals);
            target.Uvs.AddRange(temp.Uvs);
            target.Colors.AddRange(temp.Colors);
            foreach (int index in temp.Triangles)
                target.Triangles.Add(start + index);
        }

        // ---------- atalhos das peças pequenas (cada uma uma construção) ----------

        // Construções montadas no PicosBuilder (o corpo de cada uma é o XxxBody de lá)

        static float TowerTop(Vector3 top, float radius, int seed, int[] open, int doorSide, float ground = float.NaN) =>
            Piece("Torre", top, () => TowerTopBody(top, radius, seed, open, doorSide, ground), true);

        static float SmallTower(Vector3 center, float radius, int seed, Vector3 from, Vector3 to) =>
            Piece("Torrezinha", center, () => SmallTowerBody(center, radius, seed, from, to), true);

        static void RockLedge(Vector3 center, float radius, int seed) =>
            Piece("Ressalto", center, () => RockLedgeBody(center, radius, seed), true);

        static void Trail(Vector3[] trail, int extras) =>
            Piece("Trilha", trail.Length > 0 ? Vector3.Lerp(trail[0], trail[trail.Length - 1], 0.5f) : Vector3.zero,
                () => TrailBody(trail, extras), true);

        static void Bridge(Vector3 from, Vector3 to, float width, bool pillars = true) =>
            Piece("Ponte", Vector3.Lerp(from, to, 0.5f), () => BridgeBody(from, to, width, pillars), true);

        static void ChainBridge(Vector3 from, Vector3 to, float width, float sag) =>
            Piece("Ponte_Corrente", Vector3.Lerp(from, to, 0.5f), () => ChainBridgeBody(from, to, width, sag), true);

        static void CliffPath(Vector3 a, Vector3 b, Vector3 cliffSide, int seed) =>
            Piece("Trilha_Paredao", Vector3.Lerp(a, b, 0.5f), () => CliffPathBody(a, b, cliffSide, seed), true);

        static void NaturalArch(Vector3 a, Vector3 b, float width) =>
            Piece("Arco_Natural", Vector3.Lerp(a, b, 0.5f), () => NaturalArchBody(a, b, width), true);

        static void Fissure(Vector3 a, Vector3 b, int seed) =>
            Piece("Fenda", Vector3.Lerp(a, b, 0.5f), () => FissureBody(a, b, seed), true);

        static void Stairs(Vector3 bottom, Vector3 top, float width) =>
            Piece("Escada", Vector3.Lerp(bottom, top, 0.5f), () => StairsBody(bottom, top, width), true);

        static void CurtainSegment(float x, float z, float height, bool merlons) =>
            Piece("Muralha", B(x, 0f, z), () => CurtainSegmentBody(x, z, height, merlons), true);

        static void BarrelAt(Vector3 c) => Piece("Barril", c, () => BarrelAtBody(c));

        static void LyingBarrel(float x, float y, float z, float yaw) =>
            Piece("Barril", B(x, y, z), () => LyingBarrelBody(x, y, z, yaw));

        static void CrateAt(Vector3 bottom, float size, Quaternion rotation) =>
            Piece("Caixote", bottom, () => CrateAtBody(bottom, size, rotation));

        static void BuildPortal() => Piece("Portal_Chegada", k_PortalCenter, BuildPortalBody, true);
        static void BuildAqueduct() => Piece("Aqueduto", new Vector3(28f, 0f, 4f), BuildAqueductBody, true);
        static void BuildBastionShelf() => Piece("Bastiao_Plataforma", B(0f, 0f, 0f), BuildBastionShelfBody, true);
        static void BuildBastionTerraces() => Piece("Bastiao_Terracos", B(0f, 0f, 0f), BuildBastionTerracesBody, true);
        static void BuildCloister() => Piece("Claustro", B((CloisterSupport(0) + CloisterSupport(k_CloisterBays)) * 0.5f, 0f, k_CloisterFront), BuildCloisterBody, true);
        static void BuildForge() => Piece("Forja", B(47f, 0f, -30f), BuildForgeBody, true);
        static void BuildScaffold() => Piece("Andaime", B(-8f, 0f, -15f), BuildScaffoldBody, true);
        static void BuildWalkway() => Piece("Passarela", B(-46f, 3f, -26.5f), BuildWalkwayBody, true);

        // O portal quebrado guarda no mundo onde cada pedaço volta: fica fora das construções
        static void BuildRingMachine() => WithoutPieces(BuildRingMachineBody);

        // Mesma assinatura das peças do ArquipelagoRuinKit (a malha passada é o s_Ruins de fora; dentro da construção
        // vale o dela): na geração as chamadas com s_Ruins viraram estas

        static void PieceColumn(RuinMesh _, Vector3 at, float height, float radius, System.Random random, bool broken) =>
            Piece("Coluna", at, () => ArquipelagoRuinKit.Column(s_Ruins, at, height, radius, random, broken));

        static void PieceAshlarWall(RuinMesh _, Vector3 at, Quaternion rotation, float length, float height, float thick,
            System.Random random) =>
            Piece("Muro", at, () => ArquipelagoRuinKit.AshlarWall(s_Ruins, at, rotation, length, height, thick, random));

        static void PieceIrregularRock(RuinMesh _, Vector3 at, float size, System.Random random) =>
            Piece("Pedra", at, () => ArquipelagoRuinKit.IrregularRock(s_Ruins, at, size, random));

        static void PieceArch(RuinMesh _, Vector3 at, float yaw, float scale, System.Random random) =>
            Piece("Arco", at, () => ArquipelagoRuinKit.Arch(s_Ruins, at, yaw, scale, random));
    }
}
