using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Construções do Arquipélago como peças soltas (pedido do usuário em 2026-11-17, como nos Picos e no Bosque): cada
    // uma vira um objeto próprio com a marca dos ajustes manuais (modelo "Construcao_<nome>"), as próprias malhas no
    // filho "Malha" (pelos materiais da malha junta de onde ela sairia: pedra, rocha, musgo pela máscara, colisão ou não)
    // e o que ela pôs no mapa (rampas das escadas, anéis que giram, luzes, chamas) junto. Mover, girar, copiar ou apagar
    // a peça leva tudo junto e sobrevive a gerar de novo (região "Arquipelago", pela raiz do bioma: vale sozinho e na Via).
    // Como: cada malha junta do bioma é registrada (RegisterPieceMesh) com os parâmetros do CreateRuin dela; durante uma
    // peça, todas mandam a geometria para malhas novas da peça (RuinMesh.RedirectTo). Nada aqui gasta sorteios do
    // gerador: só os tons de pedra de cada bloco mudam (cada malha tem o próprio sorteio de tom).
    public static partial class ArquipelagoBuilder
    {
        sealed class PieceMeshInfo
        {
            public RuinMesh Mesh;
            public string Name;
            public Material[] Tones;
            public bool Collider;
            public float WaterLine;
            public float MossSlope;
            public System.Func<Vector3, float> Mask;
            public bool MaskSmall;
        }

        const string k_PiecePrefix = "Peca";
        static readonly List<PieceMeshInfo> s_PieceMeshes = new List<PieceMeshInfo>();
        static readonly Dictionary<string, int> s_PieceNames = new Dictionary<string, int>();
        static Transform s_PieceWorld;       // raiz do bioma (as peças ficam nela)
        static Transform s_CurrentPiece;     // peça em montagem (rampas e barreiras vão para ela)
        static MeshData s_PieceBronze;       // bronze da peça em montagem (torres e casas do Blender)
        static int s_PieceDepth;

        static void BeginPieces(Transform world)
        {
            s_PieceMeshes.Clear();
            s_PieceNames.Clear();
            s_PieceWorld = world;
            s_CurrentPiece = null;
            s_PieceBronze = null;
            s_PieceDepth = 0;
        }

        // Registra uma malha junta do bioma com os mesmos parâmetros do CreateRuin dela no fim
        static RuinMesh RegisterPieceMesh(RuinMesh mesh, string name, Material[] tones, bool collider,
            float waterLine = k_WaterLine, float mossSlope = 0.7f, System.Func<Vector3, float> mask = null,
            bool maskSmall = false)
        {
            if (mesh != null)
                s_PieceMeshes.Add(new PieceMeshInfo
                {
                    Mesh = mesh, Name = name, Tones = tones, Collider = collider, WaterLine = waterLine,
                    MossSlope = mossSlope, Mask = mask, MaskSmall = maskSmall,
                });
            return mesh;
        }

        // Peça solta, menos dentro de outra peça (aí só monta, e a de fora leva junto)
        static void AutoPiece(string name, Vector3 pivot, System.Action build)
        {
            if (s_PieceDepth > 0 || !s_PieceWorld)
                build();
            else
                Piece(name, pivot, build);
        }

        // Bronze para quem monta um modelo do Blender: o da peça em montagem, se houver
        static MeshData PieceBronze(MeshData shared) => s_PieceBronze ?? shared;

        // Pai das rampas invisíveis e barreiras: a peça em montagem, se houver
        static Transform PieceParent(Transform shared) => s_CurrentPiece ? s_CurrentPiece : shared;

        static Transform Piece(string name, Vector3 pivot, System.Action build)
        {
            s_PieceNames.TryGetValue(name, out int n);
            s_PieceNames[name] = n + 1;
            string meshName = n == 0 ? name : $"{name}_{n}";

            var root = new GameObject(name).transform;
            root.SetParent(s_PieceWorld, false);
            root.position = pivot;

            var fresh = new RuinMesh[s_PieceMeshes.Count];
            var redirects = new RuinMesh[s_PieceMeshes.Count];
            for (int i = 0; i < fresh.Length; i++)
            {
                fresh[i] = s_PieceMeshes[i].Mesh.Fresh(4000 + n * 31 + i);
                redirects[i] = s_PieceMeshes[i].Mesh.RedirectTo(fresh[i]);
            }

            GridSceneKit.Cards vines = ArquipelagoRuinKit.Vines;
            ArquipelagoRuinKit.Vines = new GridSceneKit.Cards();
            var bronze = new MeshData();
            Transform outerPiece = s_CurrentPiece;
            MeshData outerBronze = s_PieceBronze;
            s_CurrentPiece = root;
            s_PieceBronze = bronze;
            int before = s_PieceWorld.childCount;
            GridSceneKit.Cards pieceVines = ArquipelagoRuinKit.Vines;
            s_PieceDepth++;
            try
            {
                build();
            }
            finally
            {
                s_PieceDepth--;
                for (int i = 0; i < fresh.Length; i++)
                    s_PieceMeshes[i].Mesh.RedirectTo(redirects[i]);
                ArquipelagoRuinKit.Vines = vines;
                s_CurrentPiece = outerPiece;
                s_PieceBronze = outerBronze;
            }

            // O que a construção pôs direto no bioma vem para dentro dela
            var created = new List<Transform>();
            for (int i = before; i < s_PieceWorld.childCount; i++)
                created.Add(s_PieceWorld.GetChild(i));
            foreach (Transform child in created)
                if (child != root)
                    child.SetParent(root, true);

            var mesh = new GameObject("Malha").transform;
            mesh.SetParent(root, false);
            mesh.position = s_PieceWorld.position;   // as malhas estão nas coordenadas do bioma
            mesh.rotation = s_PieceWorld.rotation;
            string prefix = $"{k_PiecePrefix}_{meshName}";
            for (int i = 0; i < fresh.Length; i++)
            {
                if (fresh[i].IsEmpty)
                    continue;
                PieceMeshInfo info = s_PieceMeshes[i];
                CreateRuin($"{prefix}_{info.Name}", fresh[i], info.Tones, mesh, info.Collider, info.WaterLine,
                    info.MossSlope, info.Mask, maskSmall: info.MaskSmall);
            }

            if (bronze.Count > 0)
                GridSceneKit.CreateObject($"{k_Prefix}_{prefix}_Bronze", "Bronze", bronze, BronzeMaterial(), mesh, false);
            pieceVines.Build($"{k_Prefix}_{prefix}_Trepadeiras", mesh);
            RemoveEmptyObjects(mesh);

            ManualAdjustmentsTool.Register(root.gameObject, "Construcao_" + name);
            return root;
        }

        // Objetos de material vazios (a peça não tinha musgo, por exemplo) saem
        static void RemoveEmptyObjects(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                Transform child = t.GetChild(i);
                RemoveEmptyObjects(child);
                if (child.childCount == 0 && !child.GetComponent<Renderer>() && !child.GetComponent<Collider>())
                    Object.DestroyImmediate(child.gameObject);
            }
        }

        // No fim da geração: as malhas de peças que ninguém mais usa saem (as usadas são reaproveitadas pelo nome, então a
        // cena própria e a Via, que montam as mesmas peças, não perdem as delas)
        static void ClearUnusedPieceMeshes(Transform world)
        {
            string prefix = $"{k_Prefix}_{k_PiecePrefix}_";
            var used = new HashSet<string>();
            foreach (MeshFilter filter in world.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh)
                    used.Add(AssetDatabase.GetAssetPath(filter.sharedMesh));
            foreach (MeshCollider collider in world.GetComponentsInChildren<MeshCollider>(true))
                if (collider.sharedMesh)
                    used.Add(AssetDatabase.GetAssetPath(collider.sharedMesh));
            int removed = 0;
            foreach (string guid in AssetDatabase.FindAssets(prefix, new[] { GridSceneKit.MeshFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(path).StartsWith(prefix) && !used.Contains(path))
                {
                    AssetDatabase.DeleteAsset(path);
                    removed++;
                }
            }

            if (removed > 0)
                Debug.Log($"[Ícaro] Arquipélago: {removed} malhas de peças sem uso apagadas.");
        }
    }
}
