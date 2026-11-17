using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Icaro
{
    // Um ponto onde o Méton aparece fora das salas (história nova de 2026-11-15): quando o jogador chega a 'Radius'
    // metros, fora de luta e sem outro Méton por perto, ele surge na frente do jogador com a fala do encontro 'Key'
    // (ShopSettings.MerchantVisits). Uma vez por cena carregada. Montados em jogo, sem mexer nas cenas geradas:
    // - Picos_Teste: "picos", na chegada pelo portal (onde o jogador nasce);
    //   "basilica", no gatilho dos braseiros da praça da basílica de Archen Kaedra (a chegada da escadaria ao pódio).
    // - Bosque (postos pelo gerador, BosqueMoments): esperando no caminho depois das salas 3 e 6 (AfterRoom): só depois
    //   que a sala é limpa, e ele surge no próprio ponto (não na frente do jogador) com a fala daquela sala; o
    //   ShopDirector não o faz aparecer ao limpar uma sala que tem ponto assim na cena.
    public class MerchantSpot : MonoBehaviour
    {
        public string Key;
        public float Radius = 10f;

        [Tooltip("Sala (índice global) depois da qual ele espera aqui; 0 = ponto nomeado (Key)")]
        public int AfterRoom;

        bool m_Used;

        static readonly System.Collections.Generic.HashSet<int> s_Cleared = new System.Collections.Generic.HashSet<int>();
        static readonly System.Collections.Generic.List<MerchantSpot> s_Spots = new System.Collections.Generic.List<MerchantSpot>();

        // Há um ponto do Méton na cena para depois desta sala
        public static bool HasSpotFor(int room)
        {
            foreach (MerchantSpot spot in s_Spots)
                if (spot && spot.AfterRoom == room)
                    return true;
            return false;
        }

        void OnEnable() => s_Spots.Add(this);
        void OnDisable() => s_Spots.Remove(this);

        static void OnRoomCleared(RoomManager room)
        {
            if (room)
                s_Cleared.Add(room.ArenaNumber);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            RoomManager.OnAnyRoomCleared -= OnRoomCleared;
            RoomManager.OnAnyRoomCleared += OnRoomCleared;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                s_Cleared.Clear();
            if (mode != LoadSceneMode.Single || scene.name != "Picos_Teste")
                return;

            var player = FindAnyObjectByType<PlayerCharacterController>();
            if (player)
                Create("picos", player.transform.position, 12f);

            var braziers = FindAnyObjectByType<BrazierCascade>();
            if (braziers)
                Create("basilica", braziers.transform.position, 14f);
        }

        static void Create(string key, Vector3 position, float radius)
        {
            var go = new GameObject("Meton_Ponto_" + key);
            go.transform.position = position;
            var spot = go.AddComponent<MerchantSpot>();
            spot.Key = key;
            spot.Radius = radius;
        }

        void Update()
        {
            if (m_Used || !BossTarget.Exists || MerchantNpc.Current || TimeManager.CurrentlyRunning ||
                IntroSequence.Playing || DialogueUI.Talking)
                return;
            if (AfterRoom > 0 && !s_Cleared.Contains(AfterRoom))
                return;
            if (BossTarget.FlatDistance(transform.position) > Radius ||
                Mathf.Abs(BossTarget.Feet.y - transform.position.y) > 8f)
                return;
            m_Used = true;
            if (AfterRoom > 0)
                MerchantNpc.SpawnAt(transform.position, ShopDirector.Settings.VisitFor(AfterRoom, false, 0));
            else
                MerchantNpc.SpawnNearPlayer(ShopDirector.Settings.VisitFor(Key));
        }
    }
}
