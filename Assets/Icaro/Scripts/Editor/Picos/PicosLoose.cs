using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Montanhas e pilares de rocha do gerador como objetos soltos (pedido do usuário em 2026-11-14: mover, apagar e
    // duplicar com Ctrl+D qualquer montanha). Antes iam todos para uma malha só ("Montanhas", "Montanhas_Perto"). Cada
    // um vira uma raiz no topo dele (marca dos ajustes manuais, modelo "Montanha" ou "Rocha") com a malha (filho "Malha",
    // vértices no mundo) e o gelo dos pingentes. A colisão das rochas entra só no fim da geração, no mesmo momento em
    // que entrava a da malha junta: nenhum raio da geração passa a bater nelas, então nada muda de lugar.
    public static partial class PicosBuilder
    {
        const string k_LoosePrefix = k_Prefix + "_Solta";

        static Transform s_LooseMountains, s_LooseRocks;
        static readonly List<GameObject> s_LooseColliders = new List<GameObject>();
        static int s_LooseCount;

        static void BeginLoose()
        {
            s_LooseMountains = s_LooseRocks = null;
            s_LooseColliders.Clear();
            s_LooseCount = 0;
            string folder = GridSceneKit.MeshFolder;
            if (!AssetDatabase.IsValidFolder(folder))
                return;
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets(k_LoosePrefix, new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(path).StartsWith(k_LoosePrefix))
                    paths.Add(path);
            }
            if (paths.Count > 0)
                AssetDatabase.DeleteAssets(paths.ToArray(), new List<string>());
        }

        // Montanha do gerador (PicosMountainKit.Mountain) como objeto próprio
        static void LooseMountain(PicosMountainKit.Kind kind, Vector3 top, float size, System.Random random, int detail)
        {
            if (!s_LooseMountains)
            {
                s_LooseMountains = new GameObject("Montanhas_Soltas").transform;
                s_LooseMountains.SetParent(s_World, false);
            }
            Loose("Montanha", top, s_LooseMountains, false, mesh => PicosMountainKit.Mountain(mesh, kind, top, size, random, detail));
        }

        // Pilar de rocha: dentro de uma construção vai para a rocha dela (como antes); fora, vira um objeto próprio
        static void RockPillar(PicosMountainKit.PillarSpec spec)
        {
            if (CurrentPiece != null)
            {
                PicosMountainKit.Pillar(s_MountainNear, spec);
                return;
            }
            if (!s_LooseRocks)
            {
                s_LooseRocks = new GameObject("Rochas_Soltas").transform;
                s_LooseRocks.SetParent(s_World, false);
            }
            Loose("Rocha", spec.Top, s_LooseRocks, true, mesh => PicosMountainKit.Pillar(mesh, spec));
        }

        static void Loose(string model, Vector3 pivot, Transform parent, bool collider, System.Action<MeshData> build)
        {
            var mesh = new MeshData();
            var ice = new MeshData();
            MeshData savedIce = PicosMountainKit.Ice;
            PicosMountainKit.Ice = ice;
            try
            {
                build(mesh);
            }
            finally
            {
                PicosMountainKit.Ice = savedIce;
            }
            if (mesh.Count == 0)
                return;

            int index = s_LooseCount++;
            var root = new GameObject(model).transform;
            root.SetParent(parent, false);
            root.position = pivot;
            string asset = $"{k_LoosePrefix}{index:0000}_{model}";
            GameObject body = GridSceneKit.CreateObject(asset, "Malha", RockColors(mesh), s_Materials.Mountain, root, false);
            if (body)
            {
                body.transform.position = Vector3.zero;
                if (collider)
                    s_LooseColliders.Add(body);
            }
            GameObject frozen = GridSceneKit.CreateObject(asset + "_Gelo", "Gelo", ice, s_Materials.Ice, root, false);
            if (frozen)
                frozen.transform.position = Vector3.zero;
            ManualAdjustmentsTool.Register(root.gameObject, model);
        }

        // No fim (onde a malha junta das rochas ganhava colisão): colisão em cada rocha solta
        static void FinishLoose()
        {
            foreach (GameObject body in s_LooseColliders)
            {
                if (!body)
                    continue;
                foreach (MeshFilter filter in body.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh && !filter.GetComponent<Collider>())
                        filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
            s_LooseColliders.Clear();
            Debug.Log($"[Ícaro] Picos: {s_LooseCount} montanhas e rochas soltas (cada uma move, apaga e duplica com Ctrl+D).");
        }
    }
}
