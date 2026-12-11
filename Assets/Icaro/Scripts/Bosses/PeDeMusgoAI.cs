using System.Collections.Generic;
using System.Collections;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Pé-de-Musgo (chefe do Bosque, no lugar do Rei Fungo): caçador de emboscada coberto de líquen. Escolhe o ataque
    // pela distância e pela fase, sem repetir o mesmo duas vezes seguidas (ataques e números no PeDeMusgoDefinition):
    // - Salto esmagador: agacha; a sombra do pouso aparece no chão onde o jogador está; cai, machuca quem está na sombra
    //   e solta uma onda de terra (pular). Da fase 2 em diante, vem em par (o segundo com aviso mais curto).
    // - Agarrão (perto): arma o braço, avança e passa a garra num cone à frente; quem é pego leva o golpe pesado, fica
    //   sem controle e é arremessado para longe (o dash, invulnerável, escapa).
    // - Rajada de torrões (longe, ou quem fica longe demais por muito tempo): arma o braço e emenda 3/5/7 torrões em
    //   arco; o primeiro cai onde o jogador está, os do meio à frente e dos lados dele, o último é maior. Cada queda é
    //   marcada e espalha pedaços pelo chão.
    // - Chuva de pedras (fase 2+): joga um bloco para o alto, que se parte em vários torrões caindo em volta do jogador.
    // - Arremesso andando (fase 3): ronda o jogador jogando um torrão a cada pouco, sem parar.
    // - Rugido de esporos (fase 2+): ergue a cabeça, os olhos piscam e os cogumelos do ombro incham; depois ruge e
    //   cobre o chão de nuvens de esporos (dano contínuo e vista curta). Os cogumelos são o ponto fraco: tiros neles
    //   causam dano extra sempre, e acertá-los durante o aviso do rugido interrompe o ataque e o atordoa.
    // - Caçada (fase 3, alternando com os outros): salta para a borda da arena e some na névoa (só os olhos ficam);
    //   depois de alguns segundos, rosna (a seta de ameaça do visor mostra de onde) e dá o bote até o jogador.
    // A animação de cada ataque é um clipe próprio da folha (ISpriteClipSource).
    public class PeDeMusgoAI : BossAI, ISpriteClipSource
    {
        enum Move { Jump, Grab, Clod, Roar, Hunt, Rain, Stalk }

        PeDeMusgoDefinition m_Def;
        Move m_Last = Move.Hunt;
        bool m_LastWasHunt;
        int m_SinceRoar;

        string m_Clip;
        float m_ClipStart;
        float m_ClipLength;
        bool m_ClipWarning;
        bool m_Hidden;

        // Passos e gritos entre os ataques (pedido do usuário em 2026-11-18)
        const float k_Stride = 3.6f;              // metros entre um passo e outro (~10 m de bicho)
        static readonly Vector2[] k_RoarGap =     // segundos entre os gritos de quando ele ronda, por fase
            { new Vector2(16f, 24f), new Vector2(11f, 17f), new Vector2(7f, 12f) };
        Vector3 m_LastStep;
        float m_Walked;
        bool m_LeftFoot;
        float m_NextRoar = -1f;

        bool m_RoarWindup;
        bool m_Interrupted;

        // Castigo para quem foge: segundos seguidos com o jogador longe (a rajada vem na hora)
        float m_FarTime;
        SpriteRenderer m_RainBlock;
        bool m_ApplyingWeakDamage;
        PlayerDash m_Dash;

        // ---------- sprite ----------

        public string SpriteClip => m_Clip;

        public float SpriteClipProgress => m_ClipLength > 0f
            ? Mathf.Clamp01((CombatTiming.Now - m_ClipStart) / m_ClipLength)
            : -1f;

        public bool SpriteClipWarning => m_ClipWarning;
        public bool SpriteHidden => m_Hidden;

        // clipe preso à duração (length > 0) ou pelo relógio (length 0)
        void Clip(string name, float length = 0f, bool warning = false)
        {
            m_Clip = name;
            m_ClipStart = CombatTiming.Now;
            m_ClipLength = length;
            m_ClipWarning = warning;
        }

        void ClearClip()
        {
            m_Clip = null;
            m_ClipLength = 0f;
            m_ClipWarning = false;
        }

        // Dano da ficha com a escala da sala (EnemyStats)
        float Dmg(float baseDamage) => Stats ? Stats.ScaleDamage(baseDamage) : baseDamage;

        // ---------- ciclo ----------

        protected override void Start()
        {
            base.Start();
            m_Def = Definition as PeDeMusgoDefinition;
            CombatEvents.OnDamage += OnAnyDamage;
            Health.OnDie += () =>
            {
                // O último urro caindo de tom e o corpo desabando, ouvido da arena inteira
                EnemySounds.Play(EnemySounds.MossDeath, transform.position + Vector3.up * 6f, 1f, 1f, 0.02f, 60f);
                ClearClip();
                m_Hidden = false;
                m_AimWeak = false;
                OnTimeRewound();
            };
        }

        protected override void Update()
        {
            base.Update();
            if (Health.CurrentHealth <= 0f || Entering || Away)
                return;
            bool walking = Agent && Agent.enabled && Agent.isOnNavMesh && !Agent.isStopped && Agent.velocity.sqrMagnitude > 0.25f &&
                           !m_Hidden;
            if (m_Def && !m_Hidden && BossTarget.Exists &&
                BossTarget.FlatDistance(transform.position) > m_Def.FarDistance)
                m_FarTime += CombatTiming.DeltaTime;
            else
                m_FarTime = 0f;
            Steps(walking);
            Roars(walking);
        }

        // Um baque a cada passada enquanto anda pelo NavMesh (nos saltos o agente fica desligado)
        void Steps(bool walking)
        {
            Vector3 here = transform.position;
            if (!walking)
            {
                m_LastStep = here;
                m_Walked = k_Stride * 0.6f;   // o primeiro passo sai logo depois de voltar a andar
                return;
            }

            Vector3 move = here - m_LastStep;
            move.y = 0f;
            m_Walked += move.magnitude;
            m_LastStep = here;
            if (m_Walked < k_Stride)
                return;
            m_Walked -= k_Stride;
            m_LeftFoot = !m_LeftFoot;
            Vector3 side = transform.right * (m_LeftFoot ? -1.6f : 1.6f);
            EnemySounds.Play(EnemySounds.MossStep, here + side, 0.9f, m_LeftFoot ? 0.94f : 1.04f, 0.05f, 14f);
            if (BossTarget.Exists && Vector3.Distance(BossTarget.Feet, here) < 22f)
                CameraShake.AddTrauma(0.04f);
        }

        // De vez em quando, rondando entre os ataques, solta o grito da fase (mais vezes quanto mais ferido)
        void Roars(bool walking)
        {
            int phase = Mathf.Clamp(Phase, 1, k_RoarGap.Length);
            if (m_NextRoar < 0f)
                m_NextRoar = CombatTiming.Now + Random.Range(k_RoarGap[phase - 1].x, k_RoarGap[phase - 1].y);
            if (!walking || CombatTiming.Now < m_NextRoar)
                return;
            m_NextRoar = CombatTiming.Now + Random.Range(k_RoarGap[phase - 1].x, k_RoarGap[phase - 1].y);
            AudioClip clip = phase == 1 ? EnemySounds.MossGrowl : phase == 2 ? EnemySounds.MossRoarPhase2
                : EnemySounds.MossRoarPhase3;
            EnemySounds.Play(clip, transform.position + Vector3.up * 8f, phase == 1 ? 1f : 0.75f,
                Random.Range(0.94f, 1.06f), 0.03f, 60f);
        }

        void OnDestroy()
        {
            CombatEvents.OnDamage -= OnAnyDamage;
            if (m_Hidden)
                m_Hidden = false;
        }

        protected override void OnPhaseChanged(int phase)
        {
            // O grito da fase e o tremor ficam na troca de fase (PhaseTransition), que começa quando o ataque de agora
            // acaba; até lá ele já está intocável
            m_NextRoar = CombatTiming.Now + Random.Range(k_RoarGap[phase - 1].x, k_RoarGap[phase - 1].y);
            if (m_Def && m_Def.QuietFight)
                return;   // sem faixas no meio do visor (pedido do usuário em 2026-11-14)
            if (phase == 2)
                VisorBanner.Show("O Pé-de-Musgo ruge", "Os cogumelos do ombro brilham", BannerTone.Danger);
            else
                VisorBanner.Show("A caçada começa", "Ele some na névoa", BannerTone.Danger);
        }

        // ---------- entrada ----------

        // Rugido de longe, fora da vista: alto (ouvido da arena inteira) e com a tela tremendo
        protected override void OnEntranceRoar()
        {
            m_Def ??= Definition as PeDeMusgoDefinition;
            Clip("Rugido_Golpe");
            Squash(-0.4f);
            EnemySounds.Play(EnemySounds.MossRoar, transform.position + Vector3.up * 8f, 1f, 0.92f, 0.02f, 200f);
        }

        protected override void OnEntranceJump()
        {
            Clip("Salto_Ar");
            EnemySounds.Play(EnemySounds.MossGrowl, transform.position + Vector3.up * 4f, 1f, 0.9f, 0.04f, 120f);
        }

        // Cai no meio da arena como o salto esmagador (dano na área e onda de terra) e já arma o próximo ataque
        protected override void OnEntranceLanded(Vector3 point)
        {
            if (!m_Def)
                return;
            GroundTelegraph.Show(Kit, point, m_Def.SlamRadius, 0.1f, m_Def.AttackColor);
            Land(point, m_Def.SlamRadius, Dmg(m_Def.SlamDamage));
            Wave(new Vector3(point.x, GroundTelegraph.GroundPoint(point).y, point.z), m_Def.ShockwaveSpeed,
                Dmg(m_Def.ShockwaveDamage));
            CameraShake.AddTrauma(0.5f);
            Clip("Salto_Queda", 0.4f);
        }

        protected override IEnumerator NextAttack()
        {
            if (!m_Def)
                yield break;

            Move move = Choose();
            m_Last = move;
            m_LastWasHunt = move == Move.Hunt;
            m_SinceRoar = move == Move.Roar ? 0 : m_SinceRoar + 1;

            switch (move)
            {
                case Move.Jump:
                    yield return JumpSlam(1f);
                    if (Phase >= 2 && !m_Interrupted)
                    {
                        yield return Wait(0.35f);
                        yield return JumpSlam(m_Def.SecondJumpWarning);
                    }

                    break;
                case Move.Grab: yield return Grab(); break;
                case Move.Clod: yield return ThrowClods(); break;
                case Move.Rain: yield return RockRain(); break;
                case Move.Stalk: yield return StalkThrow(); break;
                case Move.Roar: yield return Roar(); break;
                default: yield return Hunt(); break;
            }

            ClearClip();
            m_Hidden = false;
            m_Interrupted = false;
            m_RoarWindup = false;
            MoveAimPoint(false);
        }

        // Pela distância e pela fase; nunca o mesmo duas vezes seguidas
        Move Choose()
        {
            float distance = BossTarget.FlatDistance(transform.position);
            // quem fica longe demais por muito tempo leva a rajada de torrões na hora
            if (m_FarTime >= m_Def.FarTime)
            {
                m_FarTime = 0f;
                return Move.Clod;
            }

            // fase 3: a caçada a cada dois ataques
            if (Phase >= 3 && !m_LastWasHunt && Random.value < 0.6f)
                return Move.Hunt;
            // fase 2+: o rugido volta a cada três ou quatro ataques
            if (Phase >= 2 && m_Last != Move.Roar && m_SinceRoar >= 2 && Random.value < 0.55f)
                return Move.Roar;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                Move move;
                float r = Random.value;
                float rocks = Random.value;
                if (Phase >= 2 && rocks < m_Def.RainChance)
                    move = Move.Rain;
                else if (Phase >= 3 && rocks < m_Def.RainChance + m_Def.StalkChance)
                    move = Move.Stalk;
                else if (distance <= m_Def.GrabTriggerDistance)
                    move = r < 0.55f ? Move.Grab : r < 0.85f ? Move.Jump : Move.Clod;
                else if (distance >= m_Def.ClodMinDistance)
                    move = r < 0.5f ? Move.Clod : Move.Jump;
                else
                    move = r < 0.6f ? Move.Jump : r < 0.8f ? Move.Clod : Move.Grab;
                if (move != m_Last)
                    return move;
            }

            return m_Last == Move.Jump ? Move.Clod : Move.Jump;
        }

        // Sem o balanço contínuo do corpo (pedido do usuário em 2026-11-13): o Idle da folha já respira
        protected override float IdleBob => 0f;

        // ---------- salto esmagador ----------

        IEnumerator JumpSlam(float warningFactor)
        {
            HoldPosition = true;
            float warning = WarningTime(m_Def.JumpWarning * warningFactor);
            float air = CombatTiming.Scaled(m_Def.JumpAirTime);
            Threat(warning + air);
            Clip("Salto_Aviso", warning, true);
            Lean(-8f);
            yield return CombatTiming.Wait(warning);

            // a sombra aparece no chão onde o jogador está, ShadowLead antes de cair (ou na saída, se o voo for curto)
            yield return LeapSlam(LandingPoint(BossTarget.Feet), m_Def.JumpAirTime, m_Def.JumpHeight,
                Dmg(m_Def.SlamDamage));
            yield return Wait(0.45f);
        }

        // Salto até 'target' com a sombra do pouso aparecendo ShadowLead antes de cair; no pouso, dano na área e a onda
        // de terra
        IEnumerator LeapSlam(Vector3 target, float airTime, float height, float damage)
        {
            float air = CombatTiming.Scaled(airTime);
            float lead = Mathf.Min(CombatTiming.Scaled(m_Def.ShadowLead), air);
            Clip("Salto_Ar");
            IEnumerator jump = JumpTo(target, airTime, height);
            float start = CombatTiming.Now;
            bool shown = false;
            while (jump.MoveNext())
            {
                if (!shown && CombatTiming.Now - start >= k_JumpCrouch + air - lead)
                {
                    shown = true;
                    target = GroundTelegraph.Show(Kit, target, m_Def.SlamRadius, lead, m_Def.AttackColor);
                }

                yield return jump.Current;
            }

            if (!shown)
                GroundTelegraph.Show(Kit, target, m_Def.SlamRadius, 0.1f, m_Def.AttackColor);
            Land(target, m_Def.SlamRadius, damage);
            Wave(new Vector3(target.x, GroundTelegraph.GroundPoint(target).y, target.z), m_Def.ShockwaveSpeed,
                Dmg(m_Def.ShockwaveDamage));
            Clip("Salto_Queda", 0.4f);
        }

        // O agachar antes de sair do chão no JumpTo
        const float k_JumpCrouch = 0.15f;

        // ---------- troca de fase (pedido do usuário em 2026-11-20) ----------

        // Na fase 2 ele para e ruge até a virada da música e cai no jogador na primeira batida da fase nova; na fase 3
        // foge pulando para fora da arena, some, rosna de longe e volta com o bote bem na batida do clímax
        protected override bool HasPhaseTransition => true;

        // sem música: os tempos da virada, da ponte e da fuga
        protected override float PhaseTransitionLength(int phase) => phase >= 3 ? 10.6f : 4.9f;

        protected override IEnumerator PhaseTransition(int phase)
        {
            HoldPosition = true;
            ClearClip();
            m_Hidden = false;
            m_RoarWindup = false;
            m_Interrupted = false;
            MoveAimPoint(false);
            m_NextRoar = CombatTiming.Now + 6f;
            if (phase >= 3)
                yield return Escape();
            else
                yield return PhaseRoar(phase);
            ClearClip();
        }

        IEnumerator PhaseRoar(int phase)
        {
            float jump = k_JumpCrouch + CombatTiming.Scaled(m_Def.JumpAirTime);
            const float crouch = 0.45f;
            // ergue a cabeça e ruge até a hora de saltar (a virada e a ponte da música)
            Clip("Rugido_Aviso", 0.5f, true);
            Lean(-12f);
            yield return UntilBeat(jump + crouch, 0.5f, false);
            Clip("Rugido_Golpe");
            Squash(-0.4f);
            EnemySounds.Play(phase >= 3 ? EnemySounds.MossRoarPhase3 : EnemySounds.MossRoarPhase2,
                transform.position + Vector3.up * 8f, 1f, 1f, 0.02f, 120f);
            CameraShake.AddTrauma(0.35f);
            yield return UntilBeat(jump + crouch, 12f, true);

            // agacha e salta: o pouso cai no jogador junto com a primeira batida da fase nova
            Clip("Salto_Aviso", crouch, true);
            Threat(crouch + jump);
            Lean(-8f);
            yield return UntilBeat(jump, 2f, false);
            yield return LeapSlam(LandingPoint(BossTarget.Feet), m_Def.JumpAirTime, m_Def.JumpHeight,
                Dmg(m_Def.SlamDamage));
            yield return Wait(0.45f);
        }

        IEnumerator Escape()
        {
            // o urro grave da caçada
            Clip("Rugido_Aviso", 0.5f, true);
            Lean(-12f);
            yield return CombatTiming.Wait(0.5f);
            Clip("Rugido_Golpe");
            Squash(-0.4f);
            EnemySounds.Play(EnemySounds.MossRoarPhase3, transform.position + Vector3.up * 8f, 1f, 1f, 0.02f, 120f);
            CameraShake.AddTrauma(0.45f);
            yield return UntilBeat(0f, 1.2f, true);

            // salta para fora da arena e some no alto do salto
            Clip("Salto_Aviso", 0.4f, true);
            Lean(-8f);
            yield return CombatTiming.Wait(0.4f);
            Vector3 away = EscapePoint();
            if (Agent)
                Agent.enabled = false;
            Away = true;
            Clip("Salto_Ar");
            EnemySounds.Play(EnemySounds.MossGrowl, transform.position + Vector3.up * 4f, 1f, 0.9f, 0.04f, 120f);
            IEnumerator jump = JumpTo(away, k_EscapeAir, k_EscapeHeight);
            float start = CombatTiming.Now;
            float air = k_JumpCrouch + CombatTiming.Scaled(k_EscapeAir);
            while (jump.MoveNext())
            {
                if (!Vanished && CombatTiming.Now - start >= air * 0.5f)
                    Vanish(true);
                yield return jump.Current;
            }

            Vanish(true);
            ClearClip();

            // escondido até a hora de rosnar; o rosnado sai de onde ele vai voltar (a seta de ameaça mostra)
            float back = k_JumpCrouch + CombatTiming.Scaled(m_Def.EntranceAirTime);
            const float growl = 1.2f;
            yield return UntilBeat(back + growl, 15f, false);
            Threat(growl + back);
            EnemySounds.Play(EnemySounds.MossGrowl, away + Vector3.up * 4f, 1f, 0.85f, 0.03f, 150f);
            yield return UntilBeat(back, growl + 1f, false);

            // volta com o bote: o pouso cai no jogador na batida do clímax
            transform.position = away;
            Vanish(false);
            Squash(-0.4f);
            yield return LeapSlam(LandingPoint(BossTarget.Feet), m_Def.EntranceAirTime,
                m_Def.EntranceJumpHeight * 0.7f, Dmg(m_Def.PounceDamage));
            Away = false;
            if (Agent)
            {
                Agent.enabled = true;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 6f, NavMesh.AllAreas))
                    Agent.Warp(hit.position);
            }

            CameraShake.AddTrauma(0.5f);
            yield return Wait(0.5f);
        }

        const float k_EscapeAir = 1.3f;
        const float k_EscapeHeight = 22f;

        // Espera (tempo real, o da música) até faltarem 'before' segundos para a batida da fase nova, no máximo 'max'
        IEnumerator UntilBeat(float before, float max, bool shake)
        {
            for (float t = 0f; t < max && PhaseBeatIn() > before; t += Time.deltaTime)
            {
                if (shake)
                    CameraShake.AddTrauma(0.9f * Time.deltaTime);
                FacePlayer(4f);
                yield return null;
            }
        }

        // Ponto fora do domo, do lado oposto ao jogador, na beira da clareira: chão na altura da arena, logo depois do
        // domo (2026-12-09: antes ia 30 m além dele e caía fora da sala, no alto do paredão ou em outro nível); sem chão
        // assim por perto, a borda de dentro da arena
        Vector3 EscapePoint()
        {
            ArenaDome dome = RoomManager.Active ? RoomManager.Active.Dome : null;
            Vector3 center = dome ? dome.Center : transform.position;
            float level = dome ? center.y : transform.position.y;
            Vector3 away = transform.position - BossTarget.Feet;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = -transform.forward;
            away.Normalize();
            foreach (float extra in new[] { 10f, 6f, 14f })
            {
                float radius = (dome ? dome.Radius : 20f) + extra;
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    Vector3 dir = Quaternion.Euler(0f, attempt == 0 ? 0f : Random.Range(-80f, 80f), 0f) * away;
                    if (RoomManager.ArenaGround(center + dir * radius, level, 6f, out Vector3 ground))
                        return ground;
                }
            }

            return HuntSpot();
        }

        // Pouso: dano na área (quem está no ar acima escapa), terra voando, tremor e o baque
        void Land(Vector3 point, float radius, float damage)
        {
            Vector3 ground = GroundTelegraph.GroundPoint(point);
            if (BossTarget.Exists && BossTarget.FlatDistance(ground) <= radius &&
                BossTarget.Feet.y < ground.y + 1.5f && damage > 0f)
            {
                BossTarget.Damage(damage, gameObject, BossTarget.Chest, heavy: true);
                // o golpe joga para longe (mais forte perto do centro); o ShovePlayerOut já arremessou quem estava
                // embaixo do corpo
                if (!PlayerThrow.Active)
                {
                    float k = 1f - Mathf.Clamp01(BossTarget.FlatDistance(ground) / Mathf.Max(0.1f, radius));
                    KnockPlayer(ground, Mathf.Lerp(8f, 14f, k), Mathf.Lerp(4f, 6f, k), 0.4f);
                }
            }
            FxLibrary.GroundShock(ground, radius, FxPalette.Moss, true);
            FxLibrary.Explosion(ground, radius * 0.3f, FxPalette.Moss, true, true);
            EnemyFxBurst.PlayFlat(EnemyFxSprites.Scorch(EnemyFxStyle.Clod), ground, Vector3.up, 1f, 5f, 2f,
                radius * 0.9f);
            EnemySounds.Play(EnemySounds.MossLand, ground, 1f, 1f, 0.05f, 12f);
            float near = BossTarget.Exists ? BossTarget.FlatDistance(ground) : 99f;
            CameraShake.AddTrauma(Mathf.Lerp(0.55f, 0.12f, Mathf.Clamp01(near / 30f)));
        }

        // Ponto do NavMesh mais perto do alvo, dentro do domo da arena
        Vector3 LandingPoint(Vector3 wanted)
        {
            ArenaDome dome = RoomManager.Active ? RoomManager.Active.Dome : null;
            if (dome)
            {
                Vector3 c = dome.Center;
                Vector3 d = wanted - c;
                d.y = 0f;
                float max = Mathf.Max(1f, dome.Radius - BodyRadius - 2f);
                if (d.magnitude > max)
                    wanted = c + d.normalized * max + Vector3.up * (wanted.y - c.y);
            }

            return NavMesh.SamplePosition(wanted, out NavMeshHit hit, 6f, NavMesh.AllAreas) ? hit.position : wanted;
        }

        // ---------- agarrão ----------

        IEnumerator Grab()
        {
            HoldPosition = true;
            float warning = WarningTime(m_Def.GrabWarning);
            Threat(warning + m_Def.GrabLungeTime);
            Clip("Agarrao_Aviso", warning, true);
            Lean(-10f);
            // mira enquanto arma: gira até o jogador
            for (float t = 0f; t < warning; t += CombatTiming.DeltaTime)
            {
                FacePlayer(5f);
                yield return null;
            }

            // trava a direção e avança
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Clip("Agarrao_Golpe", 0f);
            Lean(12f);
            EnemySounds.Play(EnemySounds.MossSwipe, transform.position + Vector3.up * 4f, 1f, 1f, 0.06f, 8f);
            bool agent = Agent && Agent.enabled;
            Vector3 start = transform.position;
            Vector3 end = LandingPoint(start + forward * m_Def.GrabLunge);
            float lunge = CombatTiming.Scaled(m_Def.GrabLungeTime);
            bool hit = false;
            for (float t = 0f; t < lunge; t += CombatTiming.DeltaTime)
            {
                Vector3 p = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / lunge));
                if (agent && Agent.isOnNavMesh)
                    Agent.Warp(p);
                else
                    transform.position = p;
                if (!hit && t >= lunge * 0.4f)
                    hit = TryGrab(forward);
                yield return null;
            }

            if (!hit)
                TryGrab(forward);
            Lean(0f);
            yield return Wait(0.5f);
        }

        bool TryGrab(Vector3 forward)
        {
            if (!BossTarget.Exists)
                return false;
            Vector3 to = BossTarget.Feet - transform.position;
            float height = to.y;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance > m_Def.GrabRange + BodyRadius || height > 6f || height < -3f)
                return false;
            if (distance > 0.5f && Vector3.Angle(forward, to) > m_Def.GrabHalfAngle)
                return false;
            if (!m_Dash && BossTarget.Player)
                m_Dash = BossTarget.Player.GetComponent<PlayerDash>();
            if (m_Dash && m_Dash.IsDashing)
                return false;

            BossTarget.Damage(Dmg(m_Def.GrabDamage), gameObject, BossTarget.Chest, heavy: true);
            Vector3 away = distance > 0.5f ? to / distance : forward;
            away = Vector3.Slerp(away, forward, 0.5f).normalized;
            PlayerThrow.Throw(away * m_Def.GrabThrow.x + Vector3.up * m_Def.GrabThrow.y, m_Def.GrabStun);
            EnemySounds.Play(EnemySounds.MossLand, BossTarget.Chest, 0.6f, 1.4f, 0.05f, 6f);
            return true;
        }

        // ---------- arremesso de torrão (rajada, chuva e arremesso andando; pedido do usuário em 2026-11-20) ----------

        // Rajada: arma o braço só no primeiro e emenda os outros sem parar; o primeiro cai onde o jogador está, os do meio
        // à frente do movimento dele e dos lados (encurralando) e o último é um torrão maior
        IEnumerator ThrowClods()
        {
            HoldPosition = true;
            int count = Mathf.Max(1, Phase >= 3 ? m_Def.ClodCount.z : Phase >= 2 ? m_Def.ClodCount.y : m_Def.ClodCount.x);
            float warning = WarningTime(m_Def.ClodWarning);
            Threat(warning + 0.3f);
            Clip("Torrao_Aviso", warning, true);
            Lean(-6f);
            EnemySounds.Play(EnemySounds.MossDig, transform.position, 0.9f, 1f, 0.08f, 8f);
            yield return CombatTiming.Wait(warning);

            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    // o braço volta e já pega outro torrão
                    Clip("Torrao_Aviso", CombatTiming.Scaled(m_Def.ClodChainInterval) * 0.5f, true);
                    Lean(-3f);
                    yield return Wait(m_Def.ClodChainInterval * 0.5f);
                    if (PhaseChangePending)
                        break;
                }

                bool last = count >= 3 && i == count - 1;
                Clip("Torrao_Golpe", 0f);
                Lean(8f);
                float flight = ClodFlight(m_Def.ClodFlightTime);
                Vector3 target = BarrageTarget(i, count, flight);
                float radius = m_Def.ClodRadius * (last ? m_Def.ClodFinalRadius : 1f);
                float damage = m_Def.ClodDamage * (last ? m_Def.ClodFinalDamage : 1f);
                Threat(flight);
                EnemyMortar.Launch(gameObject, Hand(), target, flight, radius, Dmg(damage), EnemyFxStyle.Clod,
                    Shards);
                EnemySounds.Play(EnemySounds.MossDig, transform.position, 0.6f, 1.15f, 0.08f, 8f);
                yield return Wait(m_Def.ClodChainInterval * 0.5f);
            }

            Lean(0f);
            yield return Wait(0.3f);
        }

        // Onde cai o torrão 'i' de 'count' (de novo a cada um, pela posição e pelo movimento de agora)
        Vector3 BarrageTarget(int i, int count, float flight)
        {
            Vector3 feet = BossTarget.Feet;
            Vector3 velocity = BossTarget.Velocity;
            velocity.y = 0f;
            Vector3 lead = feet + velocity * (flight * 0.5f);
            if (i == 0 || (count >= 3 && i == count - 1))
                return InsideDome(lead);

            // direção do movimento (parado: de lado em relação a ele, sorteado)
            Vector3 ahead = velocity.sqrMagnitude > 1f ? velocity.normalized : Vector3.zero;
            if (ahead == Vector3.zero)
            {
                Vector3 away = feet - transform.position;
                away.y = 0f;
                ahead = Vector3.Cross(Vector3.up, away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward) *
                        (Random.value < 0.5f ? -1f : 1f);
            }

            Vector3 side = Vector3.Cross(Vector3.up, ahead);
            Vector2 jitter = Random.insideUnitCircle;
            Vector3 point;
            switch ((i - 1) % 3)
            {
                case 0: point = lead + ahead * m_Def.ClodBoxIn; break;
                case 1: point = lead + side * m_Def.ClodBoxIn; break;
                default: point = lead - side * m_Def.ClodBoxIn; break;
            }

            return InsideDome(point + new Vector3(jitter.x, 0f, jitter.y));
        }

        // Chuva de pedras (fase 2 em diante): arranca um bloco grande e joga para o alto, por cima do jogador; lá em cima
        // ele se parte em vários torrões que caem espalhados em volta dele, com brechas entre as marcas
        IEnumerator RockRain()
        {
            HoldPosition = true;
            float warning = WarningTime(m_Def.RainWarning);
            float rise = CombatTiming.Scaled(m_Def.RainRise);
            Threat(warning + rise + 0.5f);
            Clip("Torrao_Aviso", warning, true);
            Lean(-10f);
            EnemySounds.Play(EnemySounds.MossDig, transform.position, 1f, 0.75f, 0.05f, 12f);
            CameraShake.AddTrauma(0.15f);
            yield return CombatTiming.Wait(warning);

            Clip("Torrao_Golpe", 0f);
            Lean(10f);
            EnemySounds.Play(EnemySounds.MossDig, transform.position, 1f, 0.6f, 0.05f, 12f);
            Vector3 from = Hand();
            Vector3 above = BossTarget.Feet;
            Vector3 peak = Vector3.Lerp(transform.position, above, 0.75f) + Vector3.up * m_Def.RainHeight;
            yield return LiftBlock(from, peak, rise);

            // o bloco se parte lá no alto
            FxLibrary.Explosion(peak, 2.2f, FxPalette.Moss, false, true);
            EnemySounds.Play(EnemySounds.ClodHit, peak, 1f, 0.7f, 0.04f, 30f);
            CameraShake.AddTrauma(0.2f);

            int count = Phase >= 3 ? m_Def.RainCount.y : m_Def.RainCount.x;
            List<Vector3> points = RainPoints(count);
            for (int i = 0; i < points.Count; i++)
            {
                float t = points.Count > 1 ? (float)i / (points.Count - 1) : 0f;
                float flight = ClodFlight(Mathf.Lerp(m_Def.RainFlight.x, m_Def.RainFlight.y, t));
                Vector3 start = peak + Random.insideUnitSphere * 1.5f;
                EnemyMortar.Launch(gameObject, start, points[i], flight, m_Def.RainRadius, Dmg(m_Def.RainDamage),
                    EnemyFxStyle.Clod);
            }

            Threat(ClodFlight(m_Def.RainFlight.y));
            yield return Wait(0.5f);
            Lean(0f);
            yield return Wait(0.3f);
        }

        // O bloco grande subindo (sprite do torrão ampliado, de frente para a câmera)
        IEnumerator LiftBlock(Vector3 from, Vector3 to, float duration)
        {
            if (m_RainBlock)
                Destroy(m_RainBlock.gameObject);
            m_RainBlock = EnemyFxSprites.CreateRenderer(null, "Bloco_Chuva");
            Sprite[] frames = EnemyFxSprites.Bolt(EnemyFxStyle.Clod);
            m_RainBlock.transform.localScale = Vector3.one * m_Def.RainBlockScale;
            for (float t = 0f; t < duration && m_RainBlock; t += CombatTiming.DeltaTime)
            {
                float u = t / duration;
                float eased = 1f - (1f - u) * (1f - u);
                Vector3 p = Vector3.Lerp(from, to, eased);
                m_RainBlock.transform.position = p;
                m_RainBlock.sprite = frames[Mathf.FloorToInt(t * 12f) % frames.Length];
                Camera camera = Camera.main;
                if (camera)
                    m_RainBlock.transform.rotation =
                        Quaternion.LookRotation(p - camera.transform.position, camera.transform.up);
                yield return null;
            }

            if (m_RainBlock)
                Destroy(m_RainBlock.gameObject);
            m_RainBlock = null;
        }

        // Pontos da chuva: um onde o jogador vai estar e os outros espalhados em volta, sem se encostar (as brechas)
        List<Vector3> RainPoints(int count)
        {
            var points = new List<Vector3>();
            Vector3 velocity = BossTarget.Velocity;
            velocity.y = 0f;
            Vector3 center = BossTarget.Feet + velocity * 0.6f;
            points.Add(InsideDome(center));
            float gap = m_Def.RainRadius * m_Def.RainSpacing;
            for (int attempt = 0; attempt < 300 && points.Count < count; attempt++)
            {
                Vector2 r = Random.insideUnitCircle * m_Def.RainArea;
                Vector3 p = InsideDome(center + new Vector3(r.x, 0f, r.y));
                bool free = true;
                foreach (Vector3 other in points)
                {
                    Vector3 d = other - p;
                    d.y = 0f;
                    if (d.sqrMagnitude < gap * gap)
                    {
                        free = false;
                        break;
                    }
                }

                if (free)
                    points.Add(p);
            }

            return points;
        }

        // Arremesso andando (fase 3): continua rondando o jogador e joga um torrão a cada pouco, sem parar
        IEnumerator StalkThrow()
        {
            HoldPosition = false;
            float end = CombatTiming.Now + CombatTiming.Scaled(m_Def.StalkTime);
            while (CombatTiming.Now < end && !PhaseChangePending)
            {
                yield return Wait(m_Def.StalkInterval * 0.6f);
                if (PhaseChangePending || Health.CurrentHealth <= 0f)
                    break;
                Clip("Torrao_Aviso", CombatTiming.Scaled(m_Def.StalkInterval) * 0.4f, true);
                EnemySounds.Play(EnemySounds.MossDig, transform.position, 0.7f, 1.1f, 0.08f, 8f);
                yield return Wait(m_Def.StalkInterval * 0.4f);

                Clip("Torrao_Golpe", 0f);
                float flight = ClodFlight(m_Def.ClodFlightTime);
                Vector3 velocity = BossTarget.Velocity;
                velocity.y = 0f;
                Vector3 target = InsideDome(BossTarget.Feet + velocity * (flight * 0.6f));
                Threat(flight);
                EnemyMortar.Launch(gameObject, Hand(), target, flight, m_Def.ClodRadius, Dmg(m_Def.ClodDamage),
                    EnemyFxStyle.Clod, Shards);
            }

            ClearClip();
        }

        // Tempo de voo de um torrão: segue o multiplicador, nunca abaixo de 60%
        static float ClodFlight(float seconds) => Mathf.Max(CombatTiming.Scaled(seconds), seconds * 0.6f);

        // A mão que arremessa (o torrão sai do alto, à esquerda dele)
        Vector3 Hand() => transform.position + Vector3.up * 9f - transform.right * 2f;

        // Puxa o ponto para dentro do domo (as pedras não caem fora da arena)
        static Vector3 InsideDome(Vector3 point)
        {
            ArenaDome dome = RoomManager.Active ? RoomManager.Active.Dome : null;
            if (!dome || dome.Contains(point, 2f))
                return point;
            Vector3 center = dome.Center;
            Vector3 flat = point - center;
            flat.y = 0f;
            Vector3 inside = center + flat.normalized * Mathf.Max(0f, dome.Radius - 3f);
            inside.y = point.y;
            return inside;
        }

        // A volta no tempo apaga o bloco que sobe (os torrões no ar o EnemyMortar apaga)
        void OnTimeRewound()
        {
            if (m_RainBlock)
                Destroy(m_RainBlock.gameObject);
            m_RainBlock = null;
        }

        // Pedaços espalhando a partir da queda, rentes ao chão
        void Shards(Vector3 point)
        {
            if (m_Def.ClodShards <= 0 || !Kit)
                return;
            Vector3 from = point + Vector3.up * 0.9f;
            float offset = Random.Range(0f, 360f);
            for (int i = 0; i < m_Def.ClodShards; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, offset + i * 360f / m_Def.ClodShards, 0f) * Vector3.forward;
                BossProjectile.Fire(Kit, from, dir, m_Def.ShardSpeed, Dmg(m_Def.ShardDamage), gameObject,
                    new Color(0.55f, 0.4f, 0.22f, 1f), 0.35f, 0f, 1.4f, 0f);
            }
        }

        // ---------- rugido de esporos ----------

        IEnumerator Roar()
        {
            HoldPosition = true;
            float warning = WarningTime(m_Def.RoarWarning);
            Threat(warning + m_Def.RoarTime);
            Clip("Rugido_Aviso", warning, true);
            Lean(-12f);
            m_RoarWindup = true;
            MoveAimPoint(true);
            for (float t = 0f; t < warning && !m_Interrupted; t += CombatTiming.DeltaTime)
                yield return null;
            m_RoarWindup = false;
            MoveAimPoint(false);

            if (m_Interrupted)
            {
                yield return Stunned();
                yield break;
            }

            Clip("Rugido_Golpe");
            Squash(-0.3f);
            EnemySounds.Play(EnemySounds.MossRoar, transform.position + Vector3.up * 8f, 1f, 1f, 0.04f, 20f);
            CameraShake.AddTrauma(0.35f);
            // uma nuvem no jogador e as outras em volta dele e do chefe
            int clouds = Mathf.Max(1, m_Def.SporeClouds + (Phase >= 3 ? 1 : 0));
            float dps = Dmg(m_Def.CloudDps);
            for (int i = 0; i < clouds; i++)
            {
                Vector3 at = i == 0 ? BossTarget.Feet
                    : i % 2 == 1 ? PointAroundPlayer(m_Def.CloudRadius * 2.2f)
                    : Vector3.Lerp(transform.position, BossTarget.Feet, Random.Range(0.3f, 0.6f));
                SporeCloud.Spawn(gameObject, at, m_Def.CloudRadius, m_Def.CloudDuration, dps);
                yield return Wait(m_Def.RoarTime / clouds);
            }

            Lean(0f);
        }

        IEnumerator Stunned()
        {
            Clip("Atordoado");
            Lean(10f);
            Squash(0.4f);
            EnemySounds.Play(EnemySounds.MossStun, transform.position + Vector3.up * 8f, 1f, 1f, 0.05f, 14f);
            if (!m_Def.QuietFight)
                VisorBanner.Show("Atordoado", "Os cogumelos estouraram", BannerTone.Success);
            yield return CombatTiming.Wait(m_Def.StunTime);
            Lean(0f);
        }

        // Os colchetes da mira assistida puxam para os cogumelos durante o aviso do rugido
        void MoveAimPoint(bool weak)
        {
            var actor = GetComponent<Actor>();
            if (!actor || !actor.AimPoint)
                return;
            if (m_AimHome == null)
                m_AimHome = actor.AimPoint.localPosition;
            if (!weak)
                actor.AimPoint.localPosition = m_AimHome.Value;
            m_AimWeak = weak;
        }

        Vector3? m_AimHome;
        bool m_AimWeak;

        void LateUpdate()
        {
            // o ponto de mira segue os cogumelos na tela (o sprite olha sempre para a câmera)
            if (!m_AimWeak)
                return;
            var actor = GetComponent<Actor>();
            Camera camera = Camera.main;
            if (!actor || !actor.AimPoint || !camera)
                return;
            actor.AimPoint.position = WeakPoint(camera.transform.position);
        }

        // Centro dos cogumelos no mundo visto de 'eye': o sprite fica de frente para quem olha, então o lado direito
        // do chefe é o lado esquerdo da tela
        Vector3 WeakPoint(Vector3 eye)
        {
            Vector3 toEye = eye - transform.position;
            toEye.y = 0f;
            if (toEye.sqrMagnitude < 0.01f)
                toEye = transform.forward;
            toEye.Normalize();
            Vector3 screenLeft = Vector3.Cross(Vector3.up, toEye);
            return transform.position + Vector3.up * m_Def.WeakPointOffset.y + screenLeft * m_Def.WeakPointOffset.x +
                   toEye * 0.5f;
        }

        // Tiros nos cogumelos: dano extra sempre; no aviso do rugido, interrompe e atordoa
        void OnAnyDamage(DamageInfo info)
        {
            if (m_ApplyingWeakDamage || !m_Def || !info.AttackerIsPlayer || info.VictimHealth != Health ||
                info.IsItem || info.Amount <= 0f || Health.CurrentHealth <= 0f)
                return;
            Camera camera = Camera.main;
            if (!camera)
                return;
            // compara no plano do sprite: a linha do tiro (da câmera ao ponto) contra o círculo dos cogumelos
            Vector3 eye = camera.transform.position;
            Vector3 weak = WeakPoint(eye);
            Vector3 ray = info.Point - eye;
            if (ray.sqrMagnitude < 0.01f)
                return;
            Vector3 dir = ray.normalized;
            Vector3 toWeak = weak - eye;
            float along = Vector3.Dot(toWeak, dir);
            float miss = (toWeak - dir * along).magnitude;
            if (along <= 0f || miss > m_Def.WeakPointRadius)
                return;

            float extra = info.Amount * Mathf.Max(0f, m_Def.WeakPointMultiplier - 1f);
            var damageable = GetComponent<Damageable>();
            if (extra > 0f && damageable)
            {
                m_ApplyingWeakDamage = true;
                CombatEvents.ApplyDamage(damageable, extra, info.Attacker, weak, critical: true, item: true);
                m_ApplyingWeakDamage = false;
            }

            if (m_RoarWindup && !m_Interrupted)
                m_Interrupted = true;
        }

        // ---------- caçada ----------

        IEnumerator Hunt()
        {
            HoldPosition = true;
            Vector3 edge = HuntSpot();
            // salta para a borda
            Clip("Salto_Aviso", WarningTime(0.5f), true);
            Threat(WarningTime(0.5f));
            yield return CombatTiming.Wait(WarningTime(0.5f));
            Clip("Salto_Ar");
            yield return JumpTo(edge, m_Def.HuntJumpAirTime, m_Def.JumpHeight * 0.8f);
            Land(edge, 2.5f, 0f);

            // some na névoa
            Clip("Cacada");
            m_Hidden = true;
            float hide = Random.Range(m_Def.HuntHide.x, m_Def.HuntHide.y);
            for (float t = 0f; t < CombatTiming.Scaled(hide); t += CombatTiming.DeltaTime)
            {
                FacePlayer(3f);
                yield return null;
            }

            // rosna e arma o bote (a seta de ameaça mostra de onde)
            float warning = WarningTime(m_Def.PounceWarning);
            Threat(warning + m_Def.PounceAirTime);
            Clip("Bote_Aviso", warning, true);
            EnemySounds.Play(EnemySounds.MossGrowl, transform.position + Vector3.up * 3f, 1f, 1f, 0.05f, 25f);
            for (float t = 0f; t < warning; t += CombatTiming.DeltaTime)
            {
                if (t > warning * 0.35f)
                    m_Hidden = false;
                FacePlayer(6f);
                yield return null;
            }

            m_Hidden = false;
            Vector3 target = LandingPoint(BossTarget.Feet);
            GroundTelegraph.Show(Kit, target, m_Def.PounceRadius, CombatTiming.Scaled(m_Def.PounceAirTime),
                m_Def.AttackColor);
            Clip("Salto_Ar");
            yield return JumpTo(target, m_Def.PounceAirTime, m_Def.JumpHeight * 0.45f);
            Land(target, m_Def.PounceRadius, Dmg(m_Def.PounceDamage));
            Clip("Salto_Queda", 0.4f);
            yield return Wait(0.6f);
        }

        // Ponto na borda da arena, do lado oposto ao jogador (mais ou menos), no NavMesh
        Vector3 HuntSpot()
        {
            ArenaDome dome = RoomManager.Active ? RoomManager.Active.Dome : null;
            Vector3 center = dome ? dome.Center : transform.position;
            float radius = dome ? dome.Radius * m_Def.HuntEdge : 20f;
            Vector3 away = center - BossTarget.Feet;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = -transform.forward;
            away.Normalize();
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * away;
                Vector3 candidate = center + dir * radius;
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 6f, NavMesh.AllAreas) &&
                    (!dome || dome.Contains(hit.position, BodyRadius + 1f)))
                    return hit.position;
            }

            return LandingPoint(center + away * radius);
        }
    }
}
