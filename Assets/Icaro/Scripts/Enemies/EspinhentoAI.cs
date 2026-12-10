using Unity.FPS.AI;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Espinhento: planta fixa num ponto alto que atira em qualquer ponto da arena, desde que veja o jogador.
    // Sem aviso de mira: ao ver o jogador, dispara a rajada e espera o intervalo da ficha, que encurta com o
    // multiplicador mas nunca fica abaixo de MinShotInterval. Valores da ficha (EspinhentoDefinition); os campos
    // abaixo valem sem ficha. Desde 2026-12-08 a rajada é de veneno verde-neon fraco (EnemyBolt, estilo Toxic: corpo
    // 3D com rastro, aparável pelo soco), em leque e mais rápida que o espinho antigo do template (18 m/s); a arma do
    // Microgame só empresta a posição do cano.
    [RequireComponent(typeof(EnemyController))]
    public class EspinhentoAI : MonoBehaviour, ISpriteActionSource
    {
        [Tooltip("Parte que gira para mirar; a arma deve ser filha dela")]
        public Transform Head;

        [Tooltip("Rapidez com que a cabeça acompanha o jogador, a 1,0x")]
        public float AimSharpness = 5f;

        [Tooltip("Velocidade de giro dos espinhos decorativos, em graus/s a 1,0x")]
        public float IdleSpinSpeed = 30f;

        [Tooltip("Espinhos decorativos que giram em volta do corpo (opcional)")]
        public Transform SpikeRing;

        [Header("Cadência (sem ficha)")]
        public float ShotInterval = 2.2f;
        public float MinShotInterval = 1.4f;

        const float k_ChestHeight = 1.1f;
        const float k_DefaultSpeed = 25f;

        // Quanto tempo o sprite mostra a flor aberta depois de cada rajada
        const float k_AttackShow = 0.35f;

        EnemyController m_Controller;
        EnemyStats m_Stats;
        EspinhentoDefinition m_Definition;
        Transform m_Muzzle;
        float m_NextShotTime;
        float m_LastShotTime = -10f;

        // Para o sprite (EnemySpriteView): sem aviso de mira, a flor abre logo depois de cada rajada
        public SpriteAction SpriteAction =>
            CombatTiming.Now - m_LastShotTime < k_AttackShow ? SpriteAction.Attack : SpriteAction.Idle;

        public float SpriteActionProgress => CombatTiming.Now - m_LastShotTime < k_AttackShow
            ? (CombatTiming.Now - m_LastShotTime) / k_AttackShow
            : -1f;

        void Start()
        {
            m_Controller = GetComponent<EnemyController>();

            m_Stats = GetComponent<EnemyStats>();
            if (m_Stats && m_Stats.Definition)
            {
                ShotInterval = m_Stats.AttackCooldown;
                m_Definition = m_Stats.Definition as EspinhentoDefinition;
                if (m_Definition)
                    MinShotInterval = m_Definition.MinShotInterval;
            }

            // Os tiros saem do cano da arma do Microgame (filha da cabeça); a arma em si não dispara mais
            var weapon = GetComponentInChildren<WeaponController>(true);
            m_Muzzle = weapon && weapon.WeaponMuzzle ? weapon.WeaponMuzzle : Head ? Head : transform;

            // O EnemyController invoca estes eventos sem checar null; precisam ter assinante
            m_Controller.onDetectedTarget += () => { };
            m_Controller.onLostTarget += () => { };
        }

        void Update()
        {
            float multiplier = TimeManager.CurrentMultiplier;

            if (SpikeRing)
                SpikeRing.Rotate(Vector3.up, IdleSpinSpeed * multiplier * CombatTiming.DeltaTime, Space.Self);

            GameObject target = HoloDecoy.Redirect(gameObject, m_Controller.KnownDetectedTarget);
            if (!target)
                return;

            Vector3 aimPosition = target.transform.position + Vector3.up * k_ChestHeight;
            TurnHead(aimPosition, multiplier);

            if ((m_Controller.IsSeeingTarget || HoloDecoy.Targets(gameObject)) && CombatTiming.Now >= m_NextShotTime)
            {
                FireBurst(aimPosition);
                m_LastShotTime = CombatTiming.Now;
                ThreatSignals.Report(transform, 1f);
                m_NextShotTime = CombatTiming.Now + Mathf.Max(MinShotInterval, CombatTiming.Scaled(ShotInterval));
            }
        }

        // Rajada de veneno em leque horizontal, o tiro do meio direto no alvo (dano e velocidade da ficha)
        void FireBurst(Vector3 aimPosition)
        {
            Vector3 origin = m_Muzzle.position;
            Vector3 toTarget = aimPosition - origin;
            if (toTarget.sqrMagnitude < 0.01f)
                return;

            int shots = m_Definition ? m_Definition.ShotsPerBurst : 3;
            float spread = m_Definition ? m_Definition.SpreadAngle : 4f;
            float lifetime = m_Definition ? m_Definition.ProjectileLifetime : 5f;
            float damage = m_Stats ? m_Stats.Damage : 8f;
            float speed = m_Stats && m_Stats.Definition && m_Stats.Definition.ProjectileSpeed > 0f
                ? m_Stats.Definition.ProjectileSpeed
                : k_DefaultSpeed;

            Quaternion aim = Quaternion.LookRotation(toTarget);
            for (int i = 0; i < shots; i++)
            {
                float yaw = (i - (shots - 1) * 0.5f) * spread;
                EnemyBolt.Fire(EnemyFxStyle.Toxic, gameObject, origin, aim * Quaternion.Euler(0f, yaw, 0f) * Vector3.forward,
                    speed, damage, lifetime);
            }

            EnemyFxBurst.Play(EnemyFxSprites.Flash(EnemyFxStyle.Toxic), origin, 30f, 1.2f, m_Muzzle);
            FxLights.Flash(origin, new Color(0.55f, 1f, 0.35f), 1.8f, 4f, 0.12f, true);
            // Cuspe: o tiro da Mariposa mais grave
            EnemySounds.Play(EnemySounds.MothShot, origin, 0.7f, 0.7f, 0.08f, 4f);
        }

        void TurnHead(Vector3 aimPosition, float multiplier)
        {
            if (!Head)
                return;

            Vector3 direction = Vector3.ProjectOnPlane(aimPosition - Head.position, Vector3.up);
            if (direction.sqrMagnitude > 0.001f)
                Head.rotation = Quaternion.Slerp(Head.rotation, Quaternion.LookRotation(direction),
                    1f - Mathf.Exp(-AimSharpness * multiplier * CombatTiming.DeltaTime));
        }
    }
}
