using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Distância máxima de renderização da câmera do jogador nesta cena (o prefab usa 150 m, que basta para o Bosque).
    // Biomas abertos com estruturas ao fundo (Arquipélago) pedem mais.
    // O corte da câmera é um plano, não uma esfera: um objeto logo além dele some olhando de frente e aparece olhando
    // de lado (a profundidade cai com o ângulo). Por isso a distância fica bem acima da maior vista do bioma.
    // Na Via (2026-11-27, pedido do usuário): antes do desfiladeiro (Bosque, até a sala do chefe) a vista é curta
    // (BeforeDistance), para do alto da sala 7 não se ver o Arquipélago; do começo do desfiladeiro em diante, Distance.
    // A divisa é o começo do AtmosphereCorridor da cena (só a Via tem um); sem ele vale sempre Distance.
    public class CameraFarClip : MonoBehaviour
    {
        [Tooltip("Distância máxima de renderização da câmera do jogador, em metros")]
        public float Distance = 1200f;

        [Tooltip("Na Via: distância antes do desfiladeiro (Bosque e sala do chefe), em metros")]
        public float BeforeDistance = 500f;

        [Tooltip("Na Via: o Arquipélago (e o portal ao fundo, a ~2,9 km do começo dele) vai até aqui, em metros")]
        public float ViaDistance = 6000f;

        Camera m_Camera;
        bool m_Split;
        float m_SwitchZ;

        void Start()
        {
            var corridor = FindAnyObjectByType<AtmosphereCorridor>();
            if (corridor)
            {
                m_Split = true;
                m_SwitchZ = corridor.From.z;
            }
        }

        void LateUpdate()
        {
            if (!m_Camera)
            {
                var player = FindAnyObjectByType<PlayerCharacterController>();
                if (!player || !player.PlayerCamera)
                    return;
                m_Camera = player.PlayerCamera;
            }

            float distance = !m_Split ? Distance
                : m_Camera.transform.position.z < m_SwitchZ ? BeforeDistance : Mathf.Max(Distance, ViaDistance);
            if (!Mathf.Approximately(m_Camera.farClipPlane, distance))
                m_Camera.farClipPlane = distance;
        }
    }
}
