using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Altura abaixo da qual o jogador morre na queda, por cena. O PlayerCharacterController do Microgame mata abaixo de
    // -50 m, e o chão de baixo do Bosque (planta v3, pedido do usuário em 2026-11-21: tudo até a sala 7 no alto de um
    // paredão de 100 m) fica a -100 m; na Via, o Arquipélago vem logo depois e ainda mais baixo. Posto pelo gerador do
    // Bosque; só abaixa o limite (nunca sobe o de outra cena).
    public class WorldKillHeight : MonoBehaviour
    {
        [Tooltip("Altura (m) abaixo da qual o jogador morre")]
        public float Height = -260f;

        PlayerCharacterController m_Player;
        float m_NextLook;

        void Update()
        {
            if (!m_Player)
            {
                if (Time.unscaledTime < m_NextLook)
                    return;
                m_NextLook = Time.unscaledTime + 0.5f;
                m_Player = FindAnyObjectByType<PlayerCharacterController>();
                if (!m_Player)
                    return;
            }

            if (m_Player.KillHeight > Height)
                m_Player.KillHeight = Height;
        }
    }
}
