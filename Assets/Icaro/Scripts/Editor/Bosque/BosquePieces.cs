using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Construções do Bosque como peças soltas (pedido do usuário em 2026-11-16, como nos Picos): cada uma vira um objeto
    // próprio com a marca dos ajustes manuais (modelo "Construcao_<nome>"), as próprias malhas no filho "Malha" (rocha,
    // ruína, trepadeiras) e o que ela pôs no mapa (colisões, rampas, luzes) junto. Mover, girar, copiar ou apagar a peça
    // leva tudo junto e sobrevive a gerar de novo. Desde 2026-11-17 (pedido do usuário) o Bosque inteiro: a área inicial,
    // os caminhos e, nas salas, cada pilha de rocha, pedra, coluna, muro, laje, escadaria, poleiro, o altar, o arco do
    // Portal, as partes do Templo dos Mineiros e da Clareira de Anéis (cada menir) e as pilhas dos barrancos.
    // Nada aqui gasta sorteios: o que a construção sorteia continua igual; só as malhas deixam de ir para as malhas juntas
    // do mapa (s_Rocks, s_Ruins, trepadeiras).
    public static partial class BosqueBuilder
    {
        static string PiecePrefix => s_Prefix + "_Peca";
        static readonly Dictionary<string, int> s_PieceNames = new Dictionary<string, int>();
        static int s_PieceDepth;   // > 0: montando uma peça (o que vem dentro faz parte dela)

        // Peça solta, menos dentro de outra peça (aí só monta, e a peça de fora leva junto). Usado pelas peças de baixo
        // nível (pilhas de rocha, pedras, colunas, muros, lajes, escadas, poleiros), para cada uma das salas virar uma
        // peça sem mudar as construções que já as chamam por dentro
        static void AutoPiece(string name, Vector3 pivot, System.Action build)
        {
            if (s_PieceDepth > 0)
                build();
            else
                Piece(name, pivot, build);
        }

        // Apaga as malhas das peças da geração anterior (são todas refeitas)
        static void ClearPieceMeshes()
        {
            s_PieceNames.Clear();
            string prefix = "Arquipelago_" + PiecePrefix + "_";
            foreach (string guid in AssetDatabase.FindAssets(prefix, new[] { GridSceneKit.MeshFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(path).StartsWith(prefix))
                    AssetDatabase.DeleteAsset(path);
            }
        }

        // Monta 'build' como uma peça solta com pivô em 'pivot'. Nomes repetidos ganham um número (a chave da peça é o
        // modelo + a posição, então dois iguais em lugares diferentes não se confundem)
        // Ladrilhos da peça em montagem (sem colisão); nulo fora de uma peça
        static RuinMesh s_Tiles;

        static Transform Piece(string name, Vector3 pivot, System.Action build)
        {
            s_PieceNames.TryGetValue(name, out int n);
            s_PieceNames[name] = n + 1;
            string meshName = n == 0 ? name : $"{name}_{n}";

            var root = new GameObject(name).transform;
            root.SetParent(s_World, false);
            root.position = pivot;
            GameObjectUtility.SetStaticEditorFlags(root.gameObject, StaticEditorFlags.BatchingStatic);

            RuinMesh rocks = s_Rocks, ruins = s_Ruins, tiles = s_Tiles;
            GridSceneKit.Cards vines = ArquipelagoRuinKit.Vines;
            int before = s_World.childCount;
            s_Rocks = new RuinMesh(41, 1);
            s_Ruins = new RuinMesh(42);
            s_Tiles = new RuinMesh(43);
            ArquipelagoRuinKit.Vines = new GridSceneKit.Cards();
            s_PieceDepth++;
            try
            {
                build();

                // O que a construção pôs direto no mapa vem para dentro dela
                var created = new List<Transform>();
                for (int i = before; i < s_World.childCount; i++)
                    created.Add(s_World.GetChild(i));
                foreach (Transform child in created)
                    if (child != root)
                        child.SetParent(root, true);

                var mesh = new GameObject("Malha").transform;
                mesh.SetParent(root, false);
                mesh.position = Vector3.zero;   // as malhas estão no mundo
                string prefix = $"{PiecePrefix}_{meshName}";
                ArquipelagoBuilder.CreateRuin(prefix + "_Rochas", s_Rocks, new[] { s_Forest.Rock }, mesh, true, -100f);
                ArquipelagoBuilder.CreateRuin(prefix + "_Ruinas", s_Ruins, s_Stone.StoneTones, mesh, true, -100f,
                    mossMask: RuinMoss, maskSmall: true);
                // Lajes do chão (Pave): sem colisão, o chão de baixo segura o jogador
                ArquipelagoBuilder.CreateRuin(prefix + "_Ladrilhos", s_Tiles, s_Stone.StoneTones, mesh, false, -100f,
                    mossMask: RuinMoss, maskSmall: true);
                ArquipelagoRuinKit.Vines.Build(prefix + "_Trepadeiras", mesh);
                RemoveEmpty(mesh);
            }
            finally
            {
                s_PieceDepth--;
                s_Rocks = rocks;
                s_Ruins = ruins;
                s_Tiles = tiles;
                ArquipelagoRuinKit.Vines = vines;
            }

            GameObjectUtility.SetStaticEditorFlags(root.gameObject, StaticEditorFlags.BatchingStatic);
            ManualAdjustmentsTool.Register(root.gameObject, "Construcao_" + name);
            return root;
        }

        // Objetos de material vazios (a construção não tinha rocha, por exemplo) saem
        static void RemoveEmpty(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                Transform child = t.GetChild(i);
                RemoveEmpty(child);
                if (child.childCount == 0 && !child.GetComponent<Renderer>() && !child.GetComponent<Collider>())
                    Object.DestroyImmediate(child.gameObject);
            }
        }
    }
}
