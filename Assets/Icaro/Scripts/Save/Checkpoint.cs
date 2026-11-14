using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Icaro
{
    // Checkpoint invisível: quando o jogador entra na área (esfera de Radius em volta do objeto, ou a caixa Area se
    // tiver tamanho), a run é gravada no espaço da run (SaveSystem) com o ponto de volta (Spawn e SpawnYaw) e aparece
    // "Progresso salvo" no visor (SaveNotice). Grava uma vez por cena carregada; não grava durante a abertura, uma
    // viagem, uma luta, com uma tela aberta ou com o jogador morto (espera e grava assim que puder, se ele continuar
    // dentro). Não grava ao nascer nele vindo de um save (seria o mesmo save). Montado em jogo pelo CheckpointDirector.
    public class Checkpoint : MonoBehaviour
    {
        public string Id = "";
        public string DisplayName = "";
        public string Biome = "";

        [Tooltip("Raio da área em volta do objeto (sem Area)")]
        public float Radius = 7f;

        [Tooltip("Caixa da área no mundo (tamanho zero = usa o raio)")]
        public Bounds Area;

        public Vector3 Spawn;
        public float SpawnYaw;

        bool m_Done;
        PlayerCharacterController m_Player;
        Health m_Health;

        void Start()
        {
            // Nascendo neste checkpoint por um save: o save já é este
            if (SaveSystem.LoadedCheckpoint == Id && !string.IsNullOrEmpty(Id))
            {
                m_Done = true;
                SaveSystem.LoadedCheckpoint = "";
            }
        }

        void Update()
        {
            if (m_Done)
                return;
            if (!m_Player)
            {
                m_Player = FindAnyObjectByType<PlayerCharacterController>();
                m_Health = m_Player ? m_Player.GetComponent<Health>() : null;
                if (!m_Player)
                    return;
            }

            if (!Inside(m_Player.transform.position) || !CanSave())
                return;

            m_Done = true;
            SaveSystem.SaveCheckpoint(Id, DisplayName, Biome, Spawn, SpawnYaw);
        }

        bool Inside(Vector3 position)
        {
            if (Area.size.sqrMagnitude > 0.01f)
                return Area.Contains(position);
            return (position - transform.position).sqrMagnitude <= Radius * Radius;
        }

        bool CanSave()
        {
            if (SaveSystem.CurrentSlot < 0 || RunCarry.Traveling || RunCarry.Arriving || IntroSequence.Playing)
                return false;
            if (m_Health && (m_Health.CurrentHealth <= 0f || m_Player.IsDead))
                return false;
            if (TimeManager.Instance && TimeManager.Instance.Running)
                return false;
            if (GameMenus.Instance && GameMenus.Instance.IsOpen)
                return false;
            if (ItemDraft.Instance && ItemDraft.Instance.IsOpen || ShopUI.Instance && ShopUI.Instance.IsOpen)
                return false;
            return Time.timeScale > 0f;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.6f);
            if (Area.size.sqrMagnitude > 0.01f)
                Gizmos.DrawWireCube(Area.center, Area.size);
            else
                Gizmos.DrawWireSphere(transform.position, Radius);
            Gizmos.DrawLine(Spawn, Spawn + Quaternion.Euler(0f, SpawnYaw, 0f) * Vector3.forward * 2f);
        }

        // O primeiro checkpoint da cena de nome dado (para testes)
        public static Checkpoint Find(string id)
        {
            foreach (Checkpoint checkpoint in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
            {
                if (checkpoint.Id == id && checkpoint.gameObject.scene == SceneManager.GetActiveScene())
                    return checkpoint;
            }
            return null;
        }
    }
}
