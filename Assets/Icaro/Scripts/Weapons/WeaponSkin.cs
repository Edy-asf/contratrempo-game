using System;
using UnityEngine;

namespace Icaro
{
    // Skin de uma arma (mostrada no Arsenal do menu principal). Ainda sem arte nem efeito em jogo: a lista
    // WeaponDefinition.Skins fica pronta para o usuário preencher depois. Comprar ou desbloquear e equipar ficam no
    // perfil (PlayerProfile.OwnsSkin / EquippedSkin), pelo Id.
    [Serializable]
    public class WeaponSkin
    {
        public enum UnlockKind
        {
            Purchase,   // comprada (moeda ainda a definir; a sucata, quando existir)
            Challenge,  // desbloqueada por um desafio (UnlockHint diz qual)
            Default,    // já vem com a arma
        }

        [Tooltip("Identificador único da skin (não mudar depois de lançada: o perfil guarda por ele)")]
        public string Id = "";

        public string DisplayName = "Skin";

        [TextArea(1, 3)] public string Description = "";

        public UnlockKind Unlock = UnlockKind.Purchase;

        [Min(0)] public int Price;

        [Tooltip("Como desbloquear (desafio), mostrado no Arsenal")]
        public string UnlockHint = "";

        [Tooltip("Prévia no Arsenal (opcional)")]
        public Sprite Preview;

        public Color Tint = Color.white;
    }
}
