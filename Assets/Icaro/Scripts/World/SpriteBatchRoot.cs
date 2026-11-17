using UnityEngine;

namespace Icaro
{
    // Raiz de um lote de sprites (GridSceneKit.BillboardBatch): o prefixo das malhas, para o Editor refazer o lote quando
    // um sprite é mexido à mão. Só dados.
    [DisallowMultipleComponent]
    public class SpriteBatchRoot : MonoBehaviour
    {
        public string Prefix;
    }
}
