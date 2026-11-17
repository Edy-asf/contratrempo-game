using UnityEngine;

namespace Icaro
{
    // O vulto do Pé-de-Musgo dos acontecimentos dos caminhos (MossStalkerEvent): parado num quadro do andar, sem o
    // contorno vermelho de destaque dos inimigos (não é um alvo)
    public class MossStalkerVision : MonoBehaviour, ISpriteClipSource
    {
        public string SpriteClip => "Move";
        public float SpriteClipProgress => 0.35f;
        public bool SpriteClipWarning => false;
        public bool SpriteHidden => true;
    }
}
