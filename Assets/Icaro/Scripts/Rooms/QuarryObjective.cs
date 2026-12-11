using UnityEngine;

namespace Icaro
{
    // Sala 5 do Bosque, a Pedreira de Cristal. Desde 2026-12-10 (pedido do usuário) é uma sala comum, com a cota de
    // inimigos das outras (não é mais um RoomObjective: nada de tempo nem de inimigos sem fim). Os veios de cristal são
    // decoração: ficam acesos desde o começo, não explodem nem ferem ninguém, não brotam de novo e, quebrados a tiros
    // durante a luta, deixam o mundo em câmera lenta como a habilidade Fôlego de Kairós (PlayerAbilities.TriggerSlow).
    // O nome ficou o mesmo porque o gerador do Bosque põe este componente no objeto da sala.
    public class QuarryObjective : MonoBehaviour
    {
        public CrystalVein[] Veins;

        [Tooltip("Sem uso desde 2026-12-10 (o Carrapato entrou nas tabelas do Bosque; a sala usa a tabela dela)")]
        public CombatBalance.SpawnWeight[] Extra;

        [Tooltip("Sem uso desde 2026-12-10")]
        [Min(0)] public int StartLit = 4;

        [Tooltip("Sem uso desde 2026-12-10")]
        [Min(1)] public int MaxLit = 6;

        [Tooltip("Sem uso desde 2026-12-10")]
        public float SproutInterval = 6f;

        [Tooltip("Sem uso desde 2026-12-10")]
        public float FallbackLength = 150f;

        void Start()
        {
            if (Veins == null)
                return;
            foreach (CrystalVein vein in Veins)
            {
                if (!vein)
                    continue;
                vein.Decorative = true;
                vein.LightUp();
            }
        }
    }
}
