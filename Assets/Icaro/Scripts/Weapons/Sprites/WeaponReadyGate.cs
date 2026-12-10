using System.Reflection;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Arma pronta antes do tiro (pedido do usuário em 2026-11-14): correndo ou deslizando, segurar o tiro primeiro
    // levanta a arma para a pose parada (WeaponSpriteHUD) e só então ela dispara. Enquanto a pose de correr ou de
    // deslizar ainda não saiu (WeaponSpriteHUD.PoseAway), a arma do Microgame acha que o tiro ainda não recarregou
    // (m_LastTimeShot, por reflexão, como a guarda baixa do NpcGuard), sem editar o Microgame. Roda antes do
    // PlayerWeaponsManager. Adicionado pelo PlayerStats.
    [DefaultExecutionOrder(-50)]
    public class WeaponReadyGate : MonoBehaviour
    {
        static readonly FieldInfo s_LastShot = typeof(WeaponController).GetField("m_LastTimeShot",
            BindingFlags.Instance | BindingFlags.NonPublic);

        // Abaixo disso a pose já conta como a parada
        const float k_Ready = 0.04f;

        PlayerInputHandler m_Input;
        PlayerWeaponsManager m_Weapons;

        void Awake()
        {
            m_Input = GetComponent<PlayerInputHandler>();
            m_Weapons = GetComponent<PlayerWeaponsManager>();
        }

        void OnDisable() => WeaponSpriteHUD.FireHeld = false;

        void Update()
        {
            bool held = m_Input && m_Input.GetFireInputHeld();
            WeaponSpriteHUD.FireHeld = held;
            WeaponSpriteHUD hud = WeaponSpriteHUD.Instance;
            // A mão das habilidades no meio de um gesto (a arma abaixada) também segura o tiro
            bool handBusy = AbilityHand.Instance && AbilityHand.Instance.Blocking;
            if (!held || !hud || (!hud.Showing && !handBusy) || (WeaponSpriteHUD.PoseAway <= k_Ready && !handBusy))
                return;

            WeaponController weapon = m_Weapons ? m_Weapons.GetActiveWeapon() : null;
            if (!weapon || s_LastShot == null)
                return;
            // "Quase pronta": barra só este frame, sem somar um intervalo de tiro inteiro quando a arma chega em cima
            float almost = Time.time - weapon.DelayBetweenShots + 0.0005f;
            float last = (float)s_LastShot.GetValue(weapon);
            if (last < almost)
                s_LastShot.SetValue(weapon, almost);
        }
    }
}
