using UnityEngine;

namespace Icaro
{
    // Sprite do cenário que é desenhado pelo lote na placa de vídeo (árvores, moitas, plantas; GridSceneKit.BillboardBatch).
    // O objeto fica só com a posição e esta marca: o lote lê daqui o material, o tamanho e o espelho e monta a malha do
    // bloco pela posição e escala do objeto. Mover, escalar, copiar (Ctrl+D), desligar ou apagar o objeto no Editor
    // refaz o lote na hora (BatchedSpriteTool) e entra nos ajustes manuais. Só dados; nada roda em jogo.
    [DisallowMultipleComponent]
    public class BatchedSprite : MonoBehaviour
    {
        public Material Material;
        public Vector2 Size = Vector2.one;
        public bool Flip;
        public Transform Batch;   // raiz do lote que desenha este sprite (o Bosque e o Arquipélago têm lotes próprios)
    }
}
