using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Icaro
{
    // Monta os checkpoints (Checkpoint) ao carregar cada cena, sem mexer nas cenas geradas (pedido do usuário em
    // 2026-11-14: um no começo de cada bioma e, nos Picos, dois):
    // - Via_Grade: começo do Bosque (onde o jogador nasce, na clareira da queda) e começo do Arquipélago (a faixa
    //   "Bioma_Arquipelago" na praça onde a Via chega; volta-se no meio dela, virado para o mar).
    // - Picos_Teste: começo dos Picos (onde o jogador nasce, na frente do portal da praça) e a caverna do portal das
    //   Vilas do Alto (o ponto "Chegada_VilasDoAlto", aonde o portal quebrado do Bastião leva).
    // O ponto de volta é posto no chão por um raio. Uma cena sem entrada na tabela não tem checkpoint.
    public static class CheckpointDirector
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
                return;
            new GameObject("Aviso_ProgressoSalvo").AddComponent<SaveNotice>();
            switch (scene.name)
            {
                case "Via_Grade":
                    AtPlayerStart("bosque_inicio", "Clareira da Queda", "Bosque", 7f);
                    AtZone("arquipelago_inicio", "Praça da Costa", "Arquipélago", "Bioma_Arquipelago");
                    break;
                case "Picos_Teste":
                    AtPlayerStart("picos_inicio", "Chegada", "Picos acima das Nuvens", 8f);
                    AtPoint("vilas_caverna", "Caverna do Portal", "Vilas do Alto", "Chegada_VilasDoAlto", 8f);
                    break;
            }
        }

        // Onde o jogador da cena nasce
        static void AtPlayerStart(string id, string name, string biome, float radius)
        {
            var player = Object.FindAnyObjectByType<PlayerCharacterController>();
            if (!player)
                return;
            Create(id, name, biome, player.transform.position, player.transform.eulerAngles.y, radius, default);
        }

        // Num ponto nomeado da cena, com a direção dele
        static void AtPoint(string id, string name, string biome, string anchor, float radius)
        {
            GameObject point = GameObject.Find(anchor);
            if (!point)
            {
                Debug.LogWarning($"[Ícaro] Checkpoint {id}: falta o ponto \"{anchor}\" na cena (gere a cena de novo).");
                return;
            }
            Create(id, name, biome, point.transform.position, point.transform.eulerAngles.y, radius, default);
        }

        // Na caixa de uma BiomeZone: grava ao atravessá-la; volta-se no meio dela, virado para a frente dela
        static void AtZone(string id, string name, string biome, string anchor)
        {
            GameObject zone = GameObject.Find(anchor);
            var box = zone ? zone.GetComponent<Collider>() : null;
            if (!box)
            {
                Debug.LogWarning($"[Ícaro] Checkpoint {id}: falta a faixa \"{anchor}\" na cena (gere a cena de novo).");
                return;
            }
            Bounds area = box.bounds;
            area.Expand(new Vector3(0f, 2f, 2f));
            Create(id, name, biome, zone.transform.position, zone.transform.eulerAngles.y, 0f, area);
        }

        static void Create(string id, string name, string biome, Vector3 position, float yaw, float radius, Bounds area)
        {
            var go = new GameObject("Checkpoint_" + id);
            go.transform.position = position;
            var checkpoint = go.AddComponent<Checkpoint>();
            checkpoint.Id = id;
            checkpoint.DisplayName = name;
            checkpoint.Biome = biome;
            checkpoint.Radius = radius;
            checkpoint.Area = area;
            checkpoint.Spawn = Ground(position);
            checkpoint.SpawnYaw = yaw;
        }

        // O chão logo abaixo (ou um pouco acima) do ponto, para o jogador não nascer dentro nem no ar
        static Vector3 Ground(Vector3 position)
        {
            RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * 3f, Vector3.down, 12f, ~0,
                QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 ground = position;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<PlayerCharacterController>())
                    continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    ground = hit.point + Vector3.up * 0.05f;
                }
            }
            return ground;
        }
    }
}
