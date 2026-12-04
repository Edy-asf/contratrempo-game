using UnityEngine;

namespace Icaro
{
    // Sprite em laço de frente para a câmera (esfera da Singularidade, disco, plasma), no relógio do jogador
    public class AbilitySpriteLoop : MonoBehaviour
    {
        SpriteRenderer m_Renderer;
        Sprite[] m_Frames;
        float m_Fps;
        float m_Age;

        public SpriteRenderer Renderer => m_Renderer;

        public static AbilitySpriteLoop Create(Transform parent, Sprite[] frames, float fps, float scale = 1f)
        {
            SpriteRenderer renderer = EnemyFxSprites.CreateRenderer(parent, "Sprite");
            renderer.transform.localScale = Vector3.one * scale;
            var loop = renderer.gameObject.AddComponent<AbilitySpriteLoop>();
            loop.m_Renderer = renderer;
            loop.m_Frames = frames;
            loop.m_Fps = fps;
            renderer.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
            return loop;
        }

        void LateUpdate()
        {
            if (m_Frames == null || m_Frames.Length == 0)
                return;
            m_Age += Time.deltaTime;
            m_Renderer.sprite = m_Frames[(int)(m_Age * m_Fps) % m_Frames.Length];
            Camera camera = AbilityCombat.ViewCamera;
            if (camera)
                transform.rotation = camera.transform.rotation;
        }
    }
}
