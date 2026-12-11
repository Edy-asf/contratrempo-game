using System;
using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Icaro
{
    // Habilidades ativas do Ícaro: dois espaços (teclas GameSettings.Ability1Key e Ability2Key, Z e X por padrão), cada
    // um com a sua recarga (tempo do jogador, nunca o multiplicador). Comprar com os dois espaços ocupados guarda a nova
    // no inventário (trocar entre os espaços e o inventário fica para a transição de biomas). As habilidades só
    // funcionam durante a luta:
    // - Voltar no tempo (TimeRewind): os últimos segundos da sala correm de trás para frente;
    // - Câmera lenta (TimeSlow): o mundo dos inimigos fica lento (CombatTiming.WorldSpeed) e o jogador não;
    // - de combate (pedido do usuário em 2026-11-26; escolha livre nos dois espaços): Singularidade (EnergyGrenade),
    //   Disco de Caça (HunterDisc), Sobrecarga (OverdriveActive: mira em toda a tela, dano x2, munição infinita),
    //   Canhão de Plasma (segurar a tecla carrega, soltar dispara o PlasmaShot), Pisão Sísmico (no ar, para e desce de
    //   uma vez antes do pisão), Égide (imortal, PlayerDefenses.GrantImmortality) e Eco Holográfico (HoloDecoy).
    // Ajustes no AbilitySettings. O PlayerStats adiciona este componente.
    [DefaultExecutionOrder(25)]
    public class PlayerAbilities : MonoBehaviour
    {
        public const int SlotCount = 2;

        public static PlayerAbilities Instance { get; private set; }

        // A câmera lenta da habilidade está ligada
        public static bool SlowActive { get; private set; }

        // Sobrecarga: mira em toda a tela, dano dobrado e munição infinita (AimAssistSettings, PlayerStats, IcaroWeapon)
        public static bool OverdriveActive => Time.time < s_OverdriveEnd;

        static float s_OverdriveEnd = float.NegativeInfinity;
        static float s_AegisEnd = float.NegativeInfinity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_OverdriveEnd = float.NegativeInfinity;
            s_AegisEnd = float.NegativeInfinity;
            SlowActive = false;
        }

        // Canhão de Plasma carregando (espaço da tecla segurada; -1 sem carga) e a fração da carga
        public int ChargingSlot { get; private set; } = -1;
        public float ChargeFraction => ChargingSlot < 0 ? 0f : Mathf.Clamp01((Time.time - m_ChargeStart) /
                                                                              Settings.PlasmaChargeTime);

        // Espaços (None = vazio) e o inventário
        readonly AbilityType[] m_Slots = new AbilityType[SlotCount];
        readonly List<AbilityType> m_Stored = new List<AbilityType>();
        readonly Dictionary<AbilityType, float> m_ReadyAt = new Dictionary<AbilityType, float>();

        public IReadOnlyList<AbilityType> Stored => m_Stored;

        // Mudou o que o jogador tem (HUD, loja)
        public event Action OnChanged;

        // Uma habilidade foi usada (espaço) ou recusada (espaço, motivo)
        public event Action<int> OnUsed;
        public event Action<int, string> OnDenied;

        PlayerCharacterController m_Controller;
        PlayerInputHandler m_Input;
        TimeRewind m_Rewind;
        PlayerDefenses m_Defenses;
        Coroutine m_Slow;
        Coroutine m_Stomp;
        float m_ChargeStart;
        PlasmaChargeVisual m_ChargeVisual;
        AudioSource m_BuffHum;
        AbilityType m_BuffType;
        float m_BuffEnd;

        static AbilitySettings Settings => AbilitySettings.Current;

        public AbilityType SlotAt(int slot) => slot >= 0 && slot < SlotCount ? m_Slots[slot] : AbilityType.None;

        public bool Owns(AbilityType type) =>
            type != AbilityType.None && (Array.IndexOf(m_Slots, type) >= 0 || m_Stored.Contains(type));

        public static Key KeyFor(int slot) => slot == 0 ? GameSettings.Ability1Key : GameSettings.Ability2Key;

        void Awake()
        {
            Instance = this;
            m_Controller = GetComponent<PlayerCharacterController>();
            m_Input = GetComponent<PlayerInputHandler>();
            m_Rewind = GetComponent<TimeRewind>();
            if (!m_Rewind)
                m_Rewind = gameObject.AddComponent<TimeRewind>();
            m_Defenses = GetComponent<PlayerDefenses>();
            if (!GetComponent<RewindHint>())
                gameObject.AddComponent<RewindHint>();
            if (!GetComponent<AbilityHand>())
                gameObject.AddComponent<AbilityHand>();
        }

        void Start()
        {
            if (Settings.StartWithAll)
            {
                Give(AbilityType.TimeRewind);
                Give(AbilityType.TimeSlow);
            }

            if (!FindAnyObjectByType<AbilityHUD>())
                new GameObject("HabilidadesHUD").AddComponent<AbilityHUD>();
            if (!FindAnyObjectByType<AbilityFx>())
                new GameObject("EfeitosHabilidades").AddComponent<AbilityFx>();
        }

        void OnDisable()
        {
            // Nunca deixar o mundo lento para trás (morte, troca de cena)
            if (SlowActive)
                EndSlow();
            ChargingSlot = -1;
            EndChargeVisual();
            m_Stomp = null;
            s_OverdriveEnd = float.NegativeInfinity;
            if (m_BuffHum)
                Destroy(m_BuffHum.gameObject);
            m_BuffHum = null;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // Dá uma habilidade: no primeiro espaço livre ou, com os dois ocupados, no inventário. Falso se já tem.
        public bool Give(AbilityType type) => Give(type, out _);

        public bool Give(AbilityType type, out bool stored)
        {
            stored = false;
            if (type == AbilityType.None || Owns(type))
                return false;
            int free = Array.IndexOf(m_Slots, AbilityType.None);
            if (free >= 0)
                m_Slots[free] = type;
            else
            {
                m_Stored.Add(type);
                stored = true;
            }

            OnChanged?.Invoke();
            return true;
        }

        // Teste: põe 'type' no espaço 'slot' (sai de onde estava; a que ocupava o espaço vai para o outro espaço ou, com
        // ele ocupado, para o inventário)
        public void Equip(AbilityType type, int slot)
        {
            if (type == AbilityType.None || slot < 0 || slot >= SlotCount)
                return;
            m_Stored.Remove(type);
            for (int i = 0; i < SlotCount; i++)
                if (m_Slots[i] == type)
                    m_Slots[i] = AbilityType.None;
            AbilityType previous = m_Slots[slot];
            m_Slots[slot] = type;
            if (previous != AbilityType.None && previous != type)
            {
                int other = Array.IndexOf(m_Slots, AbilityType.None);
                if (other >= 0)
                    m_Slots[other] = previous;
                else
                    m_Stored.Add(previous);
            }

            m_ReadyAt.Remove(type);
            OnChanged?.Invoke();
        }

        // Compra com os dois espaços cheios (loja do Méton): 'type' entra no espaço 'slot' e a que estava sai de vez
        // (volta para as lojas). Devolve a que saiu.
        public AbilityType Replace(int slot, AbilityType type)
        {
            if (slot < 0 || slot >= SlotCount || type == AbilityType.None || Owns(type))
                return AbilityType.None;
            AbilityType previous = m_Slots[slot];
            m_Slots[slot] = type;
            m_ReadyAt.Remove(type);
            OnChanged?.Invoke();
            return previous;
        }

        // Troca o espaço 'slot' por uma habilidade do inventário (a que sai vai para o inventário)
        public bool Swap(int slot, AbilityType fromInventory)
        {
            if (slot < 0 || slot >= SlotCount || !m_Stored.Remove(fromInventory))
                return false;
            if (m_Slots[slot] != AbilityType.None)
                m_Stored.Add(m_Slots[slot]);
            m_Slots[slot] = fromInventory;
            OnChanged?.Invoke();
            return true;
        }

        // Tira tudo (recomeçar a run) e devolve o que veio de outra cena (RunCarry)
        public void Restore(IList<AbilityType> slots, IList<AbilityType> stored)
        {
            for (int i = 0; i < SlotCount; i++)
                m_Slots[i] = slots != null && i < slots.Count ? slots[i] : AbilityType.None;
            m_Stored.Clear();
            if (stored != null)
                m_Stored.AddRange(stored);
            OnChanged?.Invoke();
        }

        // Sala de testes (TestRoom): sem recarga nenhuma
        public static bool NoCooldowns;

        // Segundos até poder usar de novo (0 = pronta) e a fração da recarga que falta (1 = acabou de usar)
        public float Remaining(int slot)
        {
            AbilityType type = SlotAt(slot);
            return !NoCooldowns && type != AbilityType.None && m_ReadyAt.TryGetValue(type, out float at)
                ? Mathf.Max(0f, at - Time.time)
                : 0f;
        }

        public float CooldownFraction(int slot)
        {
            AbilityType type = SlotAt(slot);
            return type == AbilityType.None ? 0f : Mathf.Clamp01(Remaining(slot) / Settings.CooldownOf(type));
        }

        // A habilidade do espaço está agindo agora (para o HUD)
        public bool InUse(int slot) => SlotAt(slot) switch
        {
            AbilityType.TimeRewind => TimeRewind.Rewinding,
            AbilityType.TimeSlow => SlowActive,
            AbilityType.Overdrive => OverdriveActive,
            AbilityType.Aegis => Time.time < s_AegisEnd,
            AbilityType.PlasmaCannon => ChargingSlot == slot,
            AbilityType.Stomp => m_Stomp != null,
            AbilityType.Decoy => HoloDecoy.Active,
            _ => false,
        };

        void Update()
        {
            BuffSoundUpdate();
            Keyboard keyboard = Keyboard.current;
            if (m_Controller && m_Controller.IsDead)
            {
                ChargingSlot = -1;
                EndChargeVisual();
                return;
            }

            if (keyboard == null)
                return;
            if (ChargingSlot >= 0)
                UpdateCharge(keyboard);
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (keyboard[KeyFor(slot)].wasPressedThisFrame && (!m_Input || m_Input.CanProcessInput()))
                    TryUse(slot);
            }
        }

        public bool TryUse(int slot)
        {
            AbilityType type = SlotAt(slot);
            if (type == AbilityType.None)
                return false;

            string reason = null;
            if (Remaining(slot) > 0f)
                reason = "Recarregando";
            else if (TimeRewind.Rewinding || (SlowActive && IsTimeAbility(type)))
                reason = "O tempo já está alterado";
            else if (ChargingSlot >= 0)
                reason = "Carregando o plasma";
            else if (AbilityHand.Instance && AbilityHand.Instance.Blocking)
                reason = "Mão ocupada";
            else if (type == AbilityType.Stomp && m_Stomp != null)
                reason = "Já está descendo";
            else if (!TimeManager.CurrentlyRunning)
                reason = "Só durante a luta";
            else if (type == AbilityType.TimeRewind && !m_Rewind.CanRewind)
                reason = "Nada para voltar ainda";

            if (reason != null)
            {
                UiSounds.Play(UiSounds.Deny, 0.6f);
                OnDenied?.Invoke(slot, reason);
                return false;
            }

            // A habilidade toma a mão: um soco em curso some na hora
            PlayerMelee.Interrupt();

            switch (type)
            {
                case AbilityType.TimeRewind:
                    if (!m_Rewind.Rewind(Settings.RewindSeconds, Settings.RewindPlayback))
                        return false;
                    break;
                case AbilityType.TimeSlow:
                    m_Slow = StartCoroutine(RunSlow());
                    break;
                case AbilityType.Singularity:
                {
                    // A mão entra, a esfera carrega na palma e a Singularidade sai dela (AbilityHand); sem a mão, na hora
                    AbilityHand hand = AbilityHand.Instance;
                    if (hand && hand.Cast(AbilityHandSettings.Current.SingularityCharge,
                            point => EnergyGrenade.Throw(point, AbilityCombat.AimDirection(point))))
                        break;
                    Vector3 from = AbilityCombat.LaunchPoint();
                    EnergyGrenade.Throw(from, AbilityCombat.AimDirection(from));
                    break;
                }
                case AbilityType.Glaive:
                    // A mão arremessa o disco (AbilityHand); sem os desenhos, sai na hora como antes
                    if (!AbilityHand.Instance || !AbilityHand.Instance.Throw(HunterDisc.Launch))
                        HunterDisc.Launch(AbilityCombat.LaunchPoint());
                    break;
                case AbilityType.Overdrive:
                    s_OverdriveEnd = Time.time + Settings.OverdriveDuration;
                    AbilityFx.BuffBegin(AbilitySettings.ColorOf(type), Settings.OverdriveDuration);
                    OverdriveVisual.Begin(Settings.OverdriveDuration);
                    StartBuffSound(type, "Habilidades/Sobrecarga_Ligar", "Habilidades/Sobrecarga_Zumbido",
                        Settings.OverdriveDuration);
                    break;
                case AbilityType.PlasmaCannon:
                    // Só começa a carregar: a recarga conta a partir do disparo (UpdateCharge)
                    ChargingSlot = slot;
                    m_ChargeStart = Time.time;
                    // A carga fica na palma da mão das habilidades; sem ela, na frente da arma como antes
                    m_ChargeVisual = AbilityHand.Instance ? AbilityHand.Instance.BeginHold() : null;
                    if (!m_ChargeVisual)
                        m_ChargeVisual = PlasmaChargeVisual.Begin();
                    OnUsed?.Invoke(slot);
                    return true;
                case AbilityType.Stomp:
                    m_Stomp = StartCoroutine(RunStomp());
                    break;
                case AbilityType.Aegis:
                    s_AegisEnd = Time.time + Settings.AegisDuration;
                    if (m_Defenses)
                        m_Defenses.GrantImmortality(Settings.AegisDuration);
                    AbilityFx.BuffBegin(AbilitySettings.ColorOf(type), Settings.AegisDuration);
                    AegisVisual.Begin(Settings.AegisDuration);
                    // 'Vuum' grave do escudo subindo (no lugar do plim agudo) e o zumbido enquanto dura
                    StartBuffSound(type, "Habilidades/Egide_Ligar", "Habilidades/Egide_Zumbido", Settings.AegisDuration);
                    break;
                case AbilityType.Decoy:
                    if (!HoloDecoy.Spawn(transform))
                        return false;
                    StartCoroutine(RunDodge());
                    break;
            }

            m_ReadyAt[type] = Time.time + Settings.CooldownOf(type);
            OnUsed?.Invoke(slot);
            return true;
        }

        static bool IsTimeAbility(AbilityType type) => type == AbilityType.TimeRewind || type == AbilityType.TimeSlow;

        // ---------- Canhão de Plasma ----------

        // Um toque carrega sozinho até o fim e dispara (pedido do usuário em 2026-12-10; antes segurava a tecla e soltar
        // disparava com a carga atual); a volta no tempo ou o fim da luta cancelam sem gastar a recarga
        void UpdateCharge(Keyboard keyboard)
        {
            int slot = ChargingSlot;
            if (SlotAt(slot) != AbilityType.PlasmaCannon || TimeRewind.Rewinding)
            {
                ChargingSlot = -1;
                EndChargeVisual();
                return;
            }

            AbilityHand hand = AbilityHand.Instance;
            if (ChargeFraction < 1f)
            {
                if (m_ChargeVisual)
                    m_ChargeVisual.SetCharge(ChargeFraction);
                if (hand)
                    hand.SetHoldCharge(ChargeFraction);
                return;
            }

            EndChargeVisual(false);

            float charge = Mathf.Lerp(Settings.PlasmaMinCharge, 1f, ChargeFraction);
            ChargingSlot = -1;
            if (hand && hand.Busy)
            {
                // O tiro sai da palma, com o coice da mão
                hand.ReleaseHold(point => PlasmaShot.Fire(point, AbilityCombat.AimDirection(point), charge));
            }
            else
            {
                Vector3 from = AbilityCombat.LaunchPoint();
                PlasmaShot.Fire(from, AbilityCombat.AimDirection(from), charge);
            }
            m_ReadyAt[AbilityType.PlasmaCannon] = Time.time + Settings.CooldownOf(AbilityType.PlasmaCannon);
        }

        // cancelHand: a mão das habilidades sai sem soltar nada (morte, volta no tempo, troca da habilidade)
        void EndChargeVisual(bool cancelHand = true)
        {
            if (cancelHand && AbilityHand.Instance)
                AbilityHand.Instance.Cancel();
            if (m_ChargeVisual)
                m_ChargeVisual.End();
            m_ChargeVisual = null;
        }

        // ---------- Sobrecarga e Égide: sons ----------

        // Som de ligar, zumbido em laço enquanto dura e o de desligar no fim (BuffSoundUpdate)
        void StartBuffSound(AbilityType type, string on, string loop, float duration)
        {
            FxAudio.Play2D(on, 0.85f, 1f, 0f);
            if (m_BuffHum)
                Destroy(m_BuffHum.gameObject);
            m_BuffHum = FxAudio.Loop(loop, transform, 0.45f, 2f, 0f);
            if (m_BuffHum)
                m_BuffHum.spatialBlend = 0f;
            m_BuffType = type;
            m_BuffEnd = Time.time + duration;
        }

        void BuffSoundUpdate()
        {
            if (!m_BuffHum || Time.time < m_BuffEnd)
                return;
            Destroy(m_BuffHum.gameObject);
            m_BuffHum = null;
            FxAudio.Play2D(m_BuffType == AbilityType.Aegis ? "Habilidades/Egide_Desligar" : "Habilidades/Sobrecarga_Desligar",
                0.75f, 1f, 0f);
        }

        // ---------- Eco Holográfico ----------

        // Esquiva automática ao soltar o holograma: na direção das teclas de movimento (parado, para trás), intocável,
        // sem gastar a carga do dash e sem atravessar paredes (CharacterController.Move)
        IEnumerator RunDodge()
        {
            AbilitySettings s = Settings;
            var character = GetComponent<CharacterController>();
            if (!m_Controller || !character)
                yield break;
            Vector3 input = m_Input ? m_Input.GetMoveInput() : Vector3.zero;
            Vector3 direction = transform.TransformDirection(new Vector3(input.x, 0f, input.z));
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : -transform.forward;
            float duration = Mathf.Max(0.05f, s.DecoyDodgeTime);
            float speed = s.DecoyDodgeDistance / duration;
            if (m_Defenses)
                m_Defenses.GrantInvulnerability(duration + 0.1f);
            FxAudio.Play2D("Habilidades/Esquiva", 0.8f);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                m_Controller.CharacterVelocity = Vector3.zero;
                if (character.enabled)
                    character.Move(direction * (speed * Mathf.Min(Time.deltaTime, duration - t)));
                yield return null;
            }

            m_Controller.CharacterVelocity = direction * m_Controller.MaxSpeedOnGround;
        }

        // ---------- Pisão Sísmico ----------

        // No chão, pisa na hora; no ar, para o movimento e desce de uma vez (intocável na descida) e pisa ao tocar o chão
        IEnumerator RunStomp()
        {
            AbilitySettings s = Settings;
            if (m_Controller && !m_Controller.IsGrounded)
            {
                if (m_Defenses)
                    m_Defenses.GrantInvulnerability(s.StompDiveMaxTime + 0.25f);
                FxAudio.Play2D("Habilidades/Pisao_Mergulho", 0.9f);
                FxEffect dive = FxEffect.Play("Pisao_Mergulho", BuildDiveTrail, transform.position + Vector3.up, Vector3.up);
                if (dive)
                {
                    dive.Duration = float.PositiveInfinity;
                    dive.Follow(transform);
                }

                for (float t = 0f; t < s.StompDiveMaxTime && !m_Controller.IsGrounded; t += Time.deltaTime)
                {
                    m_Controller.CharacterVelocity = Vector3.down * s.StompDiveSpeed;
                    yield return null;
                }

                m_Controller.CharacterVelocity = Vector3.zero;
                if (dive)
                    dive.StopEmitting();
                if (m_Defenses)
                    m_Defenses.GrantInvulnerability(0.25f);
            }

            Stomp(transform.position, s);
            m_Stomp = null;
        }

        static void Stomp(Vector3 feet, AbilitySettings s)
        {
            foreach (Health enemy in AbilityCombat.Enemies().ToArray())
            {
                Vector3 center = AbilityCombat.CenterOf(enemy);
                Vector3 offset = center - feet;
                if (offset.magnitude > s.StompRadius)
                    continue;
                AbilityCombat.Damage(enemy, s.StompDamage, center, explosion: true);
                Vector3 away = new Vector3(offset.x, 0f, offset.z);
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                // Mais forte perto do pé
                float strength = Mathf.Lerp(1f, 0.5f, offset.magnitude / s.StompRadius);
                EnemyKnockback.Push(enemy, away * (s.StompPush * strength), s.StompPushTime);
            }

            AbilityCombat.ClearHostilesWithin(feet + Vector3.up, s.StompRadius);
            // Onda no chão (anel, poeira correndo, pedras em arco), rachadura em pixel art e o baque grave
            Vector3 ground = feet;
            if (Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                ground = floor.point;
            FxLibrary.GroundShock(ground, s.StompRadius, StompPalette);
            EnemyFxBurst.PlayFlat(EnemyFxSprites.CrackGround(2.5f), ground, Vector3.up, 12f, 1.5f, 1f);
            FxAudio.Play2D("Habilidades/Pisao_Impacto", 1f);
            CameraShake.AddTrauma(0.45f);
        }

        static readonly FxPalette StompPalette = FxPalette.From("Pisao", new Color(1f, 0.72f, 0.35f));

        // Rastro do mergulho: listras de ar e faíscas âmbar subindo atrás do jogador
        static FxEffect BuildDiveTrail(Transform root)
        {
            FxSystem.Create(root, "Ar", FxMaterials.Additive(FxTextures.Dot, 3, 1.6f)).PerMeter(10f).Sphere(0.7f)
                .Speed(0f, 0.5f).Life(0.15f, 0.3f).Size(0.05f, 0.08f).Velocity(Vector3.up * 14f).Stretch(0.03f, 1f).Max(80)
                .Color(new Color(1f, 0.85f, 0.6f), new Color(1f, 0.6f, 0.25f))
                .Fade(0.4f, 2, new Color(1f, 0.9f, 0.7f), new Color(1f, 0.55f, 0.2f));
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.Duration = float.PositiveInfinity;
            return effect;
        }

        // ---------- câmera lenta ----------

        float m_SlowHold;

        // Câmera lenta sem gastar a habilidade (o veio de cristal decorativo da Pedreira quebrado); já lenta, o tempo
        // lento recomeça
        public void TriggerSlow()
        {
            if (TimeRewind.Rewinding)
                return;
            if (SlowActive && m_Slow != null)
            {
                m_SlowHold = 0f;
                return;
            }
            m_Slow = StartCoroutine(RunSlow());
        }

        IEnumerator RunSlow()
        {
            AbilitySettings s = Settings;
            SlowActive = true;
            AbilityFx.SlowBegin();

            // Rampa de entrada, mundo lento e rampa de saída, no tempo do jogador (a pausa congela tudo junto)
            for (float t = 0f; t < s.SlowRampIn; t += Time.deltaTime)
            {
                CombatTiming.WorldSpeed = Mathf.Lerp(1f, s.SlowSpeed, Ease(t / s.SlowRampIn));
                yield return null;
            }

            CombatTiming.WorldSpeed = s.SlowSpeed;
            for (m_SlowHold = 0f; m_SlowHold < s.SlowDuration; m_SlowHold += Time.deltaTime)
            {
                AbilityFx.SlowProgress = m_SlowHold / s.SlowDuration;
                yield return null;
            }

            AbilityFx.SlowEnding();
            for (float t = 0f; t < s.SlowRampOut; t += Time.deltaTime)
            {
                CombatTiming.WorldSpeed = Mathf.Lerp(s.SlowSpeed, 1f, Ease(t / s.SlowRampOut));
                yield return null;
            }

            EndSlow();
        }

        void EndSlow()
        {
            if (m_Slow != null)
                StopCoroutine(m_Slow);
            m_Slow = null;
            SlowActive = false;
            CombatTiming.WorldSpeed = 1f;
            AbilityFx.SlowEnd();
        }

        static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
