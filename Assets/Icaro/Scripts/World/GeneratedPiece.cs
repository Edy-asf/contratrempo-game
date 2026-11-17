using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Marca de uma peça posta pelo gerador de cenário (kit do Blender, construções, árvores e moitas do lote): a chave
    // estável (modelo + onde o código a pôs) e a pose gerada, para o menu "Ícaro > Ajustes manuais" saber o que o usuário
    // moveu, girou ou desligou à mão. Só dados; nada roda em jogo.
    [DisallowMultipleComponent, SelectionBase]
    public class GeneratedPiece : MonoBehaviour
    {
        public string Key;
        public string Model;    // o modelo (FBX do kit ou "Bloco_<x>x<y>x<z>_<tom>"), para recriar as cópias feitas à mão
        public Vector3 GeneratedPosition;
        public Quaternion GeneratedRotation = Quaternion.identity;
        public Vector3 GeneratedScale = Vector3.one;
        // A pose gerada está no espaço da raiz da região (o objeto com o GeneratedPieceIndex), não no mundo: regiões que
        // são montadas num lugar e depois deslocadas (o Arquipélago na Via)
        public bool RegionSpace;

        public Transform RegionRoot()
        {
            for (Transform t = transform.parent; t; t = t.parent)
                if (t.GetComponent<GeneratedPieceIndex>())
                    return t;
            return null;
        }

        // A pose gerada no mundo
        public void GeneratedWorld(out Vector3 position, out Quaternion rotation)
        {
            Transform root = RegionSpace ? RegionRoot() : null;
            position = root ? root.TransformPoint(GeneratedPosition) : GeneratedPosition;
            rotation = root ? root.rotation * GeneratedRotation : GeneratedRotation;
        }
    }
}
