using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Icaro
{
    // Jogador roteirizado dos planos de gameplay do trailer (TrailerShot.Play, gravados pelo TrailerRecorder). O roteiro
    // é uma corrotina que usa estes comandos: posições relativas à âncora do plano (At), inimigos de verdade (Spawn,
    // Emerge saindo do chão como nas salas), a luta (Fight), correr (RunTo, Run, com ou sem a corrida), deslizar
    // (Slide), pular (Jump), dash (Dash), mirar (Look, com a velocidade da virada), atirar (Fire, pelo gatilho
    // roteirizado do PlayerInputHandler) e as habilidades (Ability, sem recarga).
    // O movimento é o do jogo: um controle virtual (Input System) aperta o analógico, a corrida, o pulo e o agachar, e
    // o PlayerCharacterController, o PlayerSlide e o PlayerDash fazem o resto (balanço da arma, deslize, impulso). A
    // mira gira o jogador e a inclinação da câmera do controlador, com amortecimento e um leve balanço de mão; o
    // recuo da arma continua por cima. A gravação só começa quando o roteiro chama StartRecording.
    [DefaultExecutionOrder(-500)]
    public class TrailerPlay : MonoBehaviour, IRewindArena
    {
        public bool Recording { get; private set; }
        public float Sway = 0.45f;          // graus de balanço da mão
        public float SpeedBoost = 1.5f;     // o jogador corre 50% mais rápido nos planos de gameplay
        public bool LogPositions;           // posição e velocidade no log a cada 6 quadros (para achar onde travou)

        // Direção do roteiro (graus somados ao giro da âncora): At, Teleport, Run e LookYaw contam a partir dela
        public float Heading;

        static FieldInfo s_PitchField;

        Transform m_Player;
        PlayerCharacterController m_Controller;
        CharacterController m_Body;
        Camera m_Camera;
        Vector3 m_Anchor;
        float m_AnchorYaw;
        readonly List<GameObject> m_Spawned = new List<GameObject>();

        // mira
        float m_YawVelocity, m_PitchVelocity, m_AimSmooth = 0.14f;
        Transform m_LookTarget;
        Vector3 m_LookPoint;
        bool m_HasLook;
        float m_LookYaw, m_LookPitch;

        // movimento (controle virtual)
        Gamepad m_Pad;
        Keyboard m_Keyboard;
        InputSettings.BackgroundBehavior m_OldBackground;
        InputSettings.EditorInputBehaviorInPlayMode m_OldEditorBehavior;
        bool m_SettingsChanged;
        Vector3 m_MoveTarget;
        float m_RunYaw;
        int m_MoveMode;                     // 0 parado, 1 até um ponto, 2 numa direção
        bool m_Sprint;
        float m_CrouchUntil;
        int m_JumpFrames;

        public void Init(Transform player, Camera camera, Vector3 anchor, float anchorYaw)
        {
            m_Player = player;
            m_Camera = camera;
            m_Controller = player.GetComponent<PlayerCharacterController>();
            m_Body = player.GetComponent<CharacterController>();
            m_Anchor = anchor;
            m_AnchorYaw = anchorYaw;
            s_PitchField ??= typeof(PlayerCharacterController).GetField("m_CameraVerticalAngle",
                BindingFlags.Instance | BindingFlags.NonPublic);

            if (m_Body)
                m_Body.enabled = true;
            if (m_Controller)
                m_Controller.enabled = true;
            if (player.TryGetComponent(out PlayerStats stats))
                stats.ScaleBaseSpeed(SpeedBoost);
            PlayerAbilities.NoCooldowns = true;
            PlayerInputHandler.ScriptedInput = true;
            TimeRewind.ExtraArena = this;
            Untouchable(true);

            // Controle virtual: o jogo lê o analógico, a corrida, o pulo e o agachar dele como de um controle real
            InputSettings settings = InputSystem.settings;
            if (settings)
            {
                m_OldBackground = settings.backgroundBehavior;
                m_OldEditorBehavior = settings.editorInputBehaviorInPlayMode;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                m_SettingsChanged = true;
            }

            m_Pad = InputSystem.AddDevice<Gamepad>("TrailerPad");
            // Sem teclado (batch) o Microgame quebra lendo as teclas de número da troca de arma
            if (Keyboard.current == null)
                m_Keyboard = InputSystem.AddDevice<Keyboard>("TrailerKeyboard");
        }

        // Intocável: o jogador vai para a camada Ignore Raycast, que os tiros dos inimigos não enxergam (passam reto,
        // sem tremor nem respingo na câmera); o chão e as paredes continuam segurando o jogador
        public void Untouchable(bool on)
        {
            int layer = on ? 2 : 0;
            foreach (Collider collider in m_Player.GetComponentsInChildren<Collider>(true))
                collider.gameObject.layer = layer;
        }

        void OnDestroy()
        {
            PlayerInputHandler.ScriptedFire = false;
            PlayerInputHandler.ScriptedInput = false;
            PlayerAbilities.NoCooldowns = false;
            if (ReferenceEquals(TimeRewind.ExtraArena, this))
                TimeRewind.ExtraArena = null;
            if (m_Pad != null && m_Pad.added)
                InputSystem.RemoveDevice(m_Pad);
            if (m_Keyboard != null && m_Keyboard.added)
                InputSystem.RemoveDevice(m_Keyboard);
            if (m_SettingsChanged && InputSystem.settings)
            {
                InputSystem.settings.backgroundBehavior = m_OldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = m_OldEditorBehavior;
            }
        }

        // ---------- lugares ----------

        // Ponto no chão a x (direita) e z (frente) metros da âncora, nos eixos dela girados pelo Heading
        public Vector3 At(float x, float z)
        {
            Vector3 p = m_Anchor + Quaternion.Euler(0f, m_AnchorYaw + Heading, 0f) * new Vector3(x, 0f, z);
            return Ground(p);
        }

        public static Vector3 Ground(Vector3 p)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 80f, ~0,
                         QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.GetComponentInParent<PlayerCharacterController>())
                    return hit.point;
            }

            return p;
        }

        // Pés do jogador em 'feet', olhando para o giro 'yaw' (graus, relativo à âncora) com a inclinação 'pitch'
        public void Teleport(Vector3 feet, float yaw, float pitch = 0f)
        {
            if (m_Body)
                m_Body.enabled = false;
            m_Player.position = feet + Vector3.up * 0.05f;
            if (m_Body)
                m_Body.enabled = true;
            if (m_Controller)
                m_Controller.CharacterVelocity = Vector3.zero;
            float worldYaw = m_AnchorYaw + Heading + yaw;
            m_Player.rotation = Quaternion.Euler(0f, worldYaw, 0f);
            SetPitch(pitch);
            m_YawVelocity = m_PitchVelocity = 0f;
            m_MoveMode = 0;
            LookYaw(yaw, pitch);
        }

        // Pés em 'feet' (mundo), olhando para 'lookAt'
        public void TeleportFacing(Vector3 feet, Vector3 lookAt, float pitch = 3f)
        {
            Vector3 to = lookAt - feet;
            to.y = 0f;
            float worldYaw = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to).eulerAngles.y : m_Player.eulerAngles.y;
            Teleport(feet, worldYaw - m_AnchorYaw - Heading, pitch);
        }

        public Vector3 PlayerPosition => m_Player.position;

        // Diagnóstico do visor do capacete no log (planos com o HUD)
        public void LogHud()
        {
            HelmetVisor visor = HelmetVisor.Instance;
            if (!visor)
            {
                Debug.Log("[TrailerDiag] visor: não existe");
                return;
            }

            Canvas canvas = visor.Canvas;
            Camera cam = visor.Camera;
            Debug.Log($"[TrailerDiag] visor: ativo {visor.isActiveAndEnabled}, canvas {(canvas ? canvas.enabled.ToString() : "nenhum")} " +
                      $"camada {(canvas ? canvas.gameObject.layer : -1)}, câmera {(cam ? cam.name : "nenhuma")} ligada {(cam && cam.enabled)} " +
                      $"máscara {(cam ? cam.cullingMask : 0)} aspecto {(cam ? cam.aspect : 0f):0.00} fov {(cam ? cam.fieldOfView : 0f):0.0}, " +
                      $"textos {(canvas ? canvas.GetComponentsInChildren<TMPro.TMP_Text>(true).Length : 0)}, " +
                      $"canvas local {(canvas ? canvas.transform.localPosition : Vector3.zero)} escala {(canvas ? canvas.transform.lossyScale.x : 0f):0.00000} " +
                      $"ativo {(canvas && canvas.gameObject.activeInHierarchy)}, perto {(cam ? cam.nearClipPlane : 0f):0.000}");
            if (canvas)
            {
                foreach (CanvasGroup group in canvas.GetComponentsInChildren<CanvasGroup>(true))
                    Debug.Log($"[TrailerDiag] grupo {group.name} alpha {group.alpha:0.00}");
                foreach (TMPro.TMP_Text text in canvas.GetComponentsInChildren<TMPro.TMP_Text>(false))
                    Debug.Log($"[TrailerDiag] texto {text.name} '{text.text}' fonte {(text.font ? text.font.name : "-")} " +
                              $"atlas {(text.font && text.font.atlasTexture ? text.font.atlasTexture.width : 0)} letras {text.textInfo.characterCount} " +
                              $"vértices {(text.mesh ? text.mesh.vertexCount : -1)} cull {text.canvasRenderer.cull} " +
                              $"alphaCR {text.canvasRenderer.GetAlpha():0.00} mat {(text.fontSharedMaterial ? text.fontSharedMaterial.shader.name : "-")} " +
                              $"camada {text.gameObject.layer} pos {text.transform.position}");
                Debug.Log($"[TrailerDiag] câmera principal {m_Camera.transform.position} máscara {m_Camera.cullingMask} " +
                          $"pilha {(m_Camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() is { } data ? data.cameraStack.Count : -1)} " +
                          $"arma {cam.transform.position} tipo {(cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() is { } d2 ? d2.renderType.ToString() : "-")}");
            }
        }

        // Mapa do lugar no log (para montar o roteiro): de x0 a x1 e z0 a z1 metros (nos eixos da âncora girados pelo
        // Heading), um caractere por 'step' metros: '#' bloqueado (algo entre 0,4 e 1,9 m acima do chão), senão a altura
        // do chão em relação à âncora (0–9 subindo de meio em meio metro, a–z descendo)
        public void LogMap(float x0, float x1, float z0, float z1, float step = 1f)
        {
            var text = new System.Text.StringBuilder();
            text.AppendLine($"[TrailerMapa] x {x0}..{x1}, z {z1} (topo) .. {z0} (baixo), passo {step}");
            int mask = Physics.DefaultRaycastLayers & ~(1 << 2);
            for (float z = z1; z >= z0 - 0.01f; z -= step)
            {
                text.Append($"{z,6:0} ");
                for (float x = x0; x <= x1 + 0.01f; x += step)
                {
                    Vector3 g = At(x, z);
                    bool blocked = Physics.CheckCapsule(g + Vector3.up * 0.7f, g + Vector3.up * 1.7f, 0.3f, mask,
                        QueryTriggerInteraction.Ignore);
                    if (blocked)
                        text.Append('#');
                    else
                    {
                        int h = Mathf.RoundToInt((g.y - m_Anchor.y) / 0.5f);
                        text.Append(h >= 0 ? (char)('0' + Mathf.Min(h, 9)) : (char)('a' + Mathf.Min(-h - 1, 25)));
                    }
                }

                text.AppendLine();
            }

            Debug.Log(text.ToString());
        }

        // Acha perto da âncora (até 'radius' metros) um trecho livre para a luta e passa a contar a partir dele: um
        // corredor de 'halfWidth' para cada lado, de 'back' metros atrás até 'ahead' à frente, no NavMesh, sem nada
        // na altura do corpo e sem degrau grande. O giro preferido ('preferYaw', graus no mundo) desempata. Depois
        // At(x, z) conta do meio do trecho, com z para a frente dele (Heading volta a 0). Para lugares que não dá
        // para ver antes de gravar (o Arquipélago).
        public bool Settle(float radius = 30f, float halfWidth = 6f, float back = 12f, float ahead = 18f,
            float? preferYaw = null)
        {
            int mask = Physics.DefaultRaycastLayers & ~(1 << 2);
            float bestScore = -1f;
            Vector3 bestSpot = m_Anchor;
            float bestYaw = m_AnchorYaw;
            for (float cx = -radius; cx <= radius + 0.01f; cx += 5f)
            for (float cz = -radius; cz <= radius + 0.01f; cz += 5f)
            {
                if (cx * cx + cz * cz > radius * radius)
                    continue;
                // O chão de verdade debaixo do ponto (a âncora pode estar na água ou num vão)
                Vector3 ground = Ground(m_Anchor + new Vector3(cx, 0f, cz));
                if (!NavMesh.SamplePosition(ground, out NavMeshHit center, 2f, NavMesh.AllAreas))
                    continue;
                for (int d = 0; d < 12; d++)
                {
                    float yaw = d * 30f;
                    Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                    int free = 0, total = 0;
                    for (float x = -halfWidth; x <= halfWidth + 0.01f; x += 2f)
                    for (float z = -back; z <= ahead + 0.01f; z += 2f)
                    {
                        total++;
                        Vector3 probe = center.position + turn * new Vector3(x, 0f, z);
                        probe = Ground(probe);
                        if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, 0.8f, NavMesh.AllAreas) ||
                            Mathf.Abs(hit.position.y - center.position.y) > 1.5f)
                            continue;
                        if (Physics.CheckCapsule(hit.position + Vector3.up * 0.7f, hit.position + Vector3.up * 1.7f,
                                0.35f, mask, QueryTriggerInteraction.Ignore))
                            continue;
                        free++;
                    }

                    float score = free / (float)total;
                    if (preferYaw.HasValue)
                        score += 0.08f * Mathf.Cos(Mathf.DeltaAngle(yaw, preferYaw.Value) * Mathf.Deg2Rad);
                    score -= 0.002f * new Vector2(cx, cz).magnitude;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestSpot = center.position;
                        bestYaw = yaw;
                    }
                }
            }

            if (bestScore < 0f)
            {
                Debug.LogWarning("[Ícaro] Trailer: sem NavMesh perto da âncora; o roteiro conta da âncora mesmo.");
                return false;
            }

            m_Anchor = bestSpot;
            m_AnchorYaw = bestYaw;
            Heading = 0f;
            Debug.Log($"[Ícaro] Trailer: trecho livre em {bestSpot}, giro {bestYaw}, nota {bestScore:0.00}");
            return true;
        }

        // Põe a arma na mão (ficha WeaponDefinition pelo nome, como "Arma_IonAkimbos"); com duas, troca a da mão
        public bool Weapon(string definitionName)
        {
#if UNITY_EDITOR
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets($"{definitionName} t:WeaponDefinition"))
            {
                var weapon = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>(
                    UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (!weapon || weapon.name != definitionName)
                    continue;
                PlayerArsenal arsenal = PlayerArsenal.Instance;
                if (arsenal && (arsenal.Owns(weapon) || arsenal.Give(weapon)))
                    return true;
            }
#endif
            Debug.LogError($"[Ícaro] Trailer: arma '{definitionName}' não encontrada.");
            return false;
        }

        // ---------- inimigos e luta ----------

        // Inimigo de verdade no ponto (já de pé); 'health' multiplica a vida (o trailer derruba rápido)
        public GameObject Spawn(string definitionName, Vector3 position, float health = 0.35f)
        {
            EnemyDefinition definition = Definition(definitionName);
            if (!definition || !definition.Prefab)
            {
                Debug.LogError($"[Ícaro] Trailer: inimigo '{definitionName}' não encontrado.");
                return null;
            }

            return Spawn(definition, position, health);
        }

        GameObject Spawn(EnemyDefinition definition, Vector3 position, float health)
        {

            Vector3 toPlayer = m_Player.position - position;
            toPlayer.y = 0f;
            Quaternion rotation = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;
            GameObject enemy = definition.Pooled
                ? PrefabPool.Get(definition.Prefab, position, rotation)
                : Instantiate(definition.Prefab, position, rotation);
            var stats = enemy.GetComponent<EnemyStats>();
            if (!stats)
                stats = enemy.AddComponent<EnemyStats>();
            if (!stats.Definition)
                stats.Definition = definition;
            stats.Configure(health, 1f, false, 1);
            m_Spawned.Add(enemy);
            // Fora de uma sala, as habilidades e a mira assistida só enxergam os alvos extras
            if (enemy.TryGetComponent(out Health life))
            {
                AimAssist.ExtraTargets.Add(life);
                UnityEngine.Events.UnityAction onDie = null;
                onDie = () =>
                {
                    life.OnDie -= onDie;
                    AimAssist.ExtraTargets.Remove(life);
                };
                life.OnDie += onDie;
            }

            return enemy;
        }

        // Saindo do chão como nas salas (RoomManager.SpawnEmerging): rachaduras, a terra estoura e ele se desenterra
        public void Emerge(string definitionName, Vector3 position, float health = 0.35f)
        {
            StartCoroutine(EmergeRoutine(definitionName, position, health));
        }

        IEnumerator EmergeRoutine(string definitionName, Vector3 position, float health)
        {
            EnemyDefinition definition = Definition(definitionName);
            if (!definition)
                yield break;
            bool small = definition.EmergeSmall;
            float baseWarning = definition.EmergeWarningTime > 0f ? definition.EmergeWarningTime : 0.9f;
            float baseEmerge = definition.EmergeTime > 0f ? definition.EmergeTime : 0.8f;
            float warning = CombatTiming.Warning(baseWarning);
            float emerge = CombatTiming.Warning(baseEmerge);
            GroundEmergeFx.Play(position, small ? 1.6f : 2.5f, warning, emerge, small);
            yield return CombatTiming.Wait(warning);
            GameObject enemy = Spawn(definitionName, position, health);
            if (!enemy)
                yield break;
            ArenaArrival.Emerge(enemy, emerge);
            EnemySounds.Play(EnemySounds.GolemEmerge, position, small ? 0.25f : 1f, baseEmerge / emerge, 0.03f, 10f);
        }

        static EnemyDefinition Definition(string name)
        {
#if UNITY_EDITOR
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets($"{name} t:EnemyDefinition"))
            {
                var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDefinition>(
                    UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (definition && definition.name == name)
                    return definition;
            }
#endif
            return null;
        }

        public void Fight()
        {
            TimeManager time = TimeManager.Instance;
            if (time && !time.Running)
                time.BeginCombat();
        }

        // Inimigos chamados que ainda estão vivos
        public List<GameObject> Alive()
        {
            var alive = new List<GameObject>();
            foreach (GameObject enemy in m_Spawned)
            {
                if (enemy && enemy.activeInHierarchy && enemy.TryGetComponent(out Health health) &&
                    health.CurrentHealth > 0f)
                    alive.Add(enemy);
            }

            return alive;
        }

        public GameObject NearestAlive()
        {
            GameObject best = null;
            float bestDistance = float.MaxValue;
            foreach (GameObject enemy in Alive())
            {
                float d = (enemy.transform.position - m_Player.position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = enemy;
                }
            }

            return best;
        }

        // O vivo mais perto num cone em volta de uma direção (graus relativos ao Heading; sem direção, a frente do
        // jogador); nulo se não houver
        public GameObject NearestAhead(float maxAngle = 50f, float? yaw = null)
        {
            Vector3 forward = yaw.HasValue
                ? Quaternion.Euler(0f, m_AnchorYaw + Heading + yaw.Value, 0f) * Vector3.forward
                : m_Player.forward;
            GameObject best = null;
            float bestDistance = float.MaxValue;
            foreach (GameObject enemy in Alive())
            {
                Vector3 to = enemy.transform.position - m_Player.position;
                to.y = 0f;
                if (Vector3.Angle(forward, to) > maxAngle)
                    continue;
                if (to.sqrMagnitude < bestDistance)
                {
                    bestDistance = to.sqrMagnitude;
                    best = enemy;
                }
            }

            return best;
        }

        // Centro dos vivos (no chão); com 'around', só os que estão a até 'near' metros desse ponto
        public Vector3 GroupCenter(Vector3? around = null, float near = 8f)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (GameObject enemy in Alive())
            {
                if (around.HasValue && (enemy.transform.position - around.Value).sqrMagnitude > near * near)
                    continue;
                sum += enemy.transform.position;
                count++;
            }

            return count > 0 ? sum / count : m_Player.position + m_Player.forward * 8f;
        }

        // ---------- Retorno de Kairós fora de uma sala (IRewindArena, pelo TimeRewind.ExtraArena) ----------

        readonly List<GameObject> m_AliveCache = new List<GameObject>();

        public bool Fighting => TimeManager.CurrentlyRunning && m_Spawned.Count > 0;

        public IReadOnlyList<GameObject> AliveEnemies
        {
            get
            {
                m_AliveCache.Clear();
                m_AliveCache.AddRange(Alive());
                return m_AliveCache;
            }
        }

        public GameObject BossObject => null;

        public GameObject RewindRevive(EnemyDefinition definition, EliteModifier elite, Vector3 position,
            Quaternion rotation, float health)
        {
            if (!definition || !definition.Prefab)
                return null;
            GameObject enemy = Spawn(definition, position, 1f);
            if (!enemy)
                return null;
            enemy.transform.rotation = rotation;
            if (enemy.TryGetComponent(out Health life))
                life.CurrentHealth = Mathf.Clamp(health, 1f, life.MaxHealth);
            return enemy;
        }

        public void RewindUnspawn(GameObject enemy)
        {
            if (!enemy)
                return;
            m_Spawned.Remove(enemy);
            if (enemy.TryGetComponent(out Health life))
                AimAssist.ExtraTargets.Remove(life);
            Destroy(enemy);
        }

        // Golpe roteirizado no jogador (o plano do Retorno): dano de verdade pelo CombatEvents, com o aviso vermelho
        public void HurtPlayer(float amount, GameObject from)
        {
            Damageable target = m_Player.GetComponentInChildren<Damageable>();
            Vector3 point = from ? from.transform.position + Vector3.up : m_Player.position + m_Player.forward;
            // O gravador deixa o jogador invencível; só este golpe passa
            Health health = m_Player.GetComponent<Health>();
            bool wasInvincible = health && health.Invincible;
            if (health)
                health.Invincible = false;
            CombatEvents.ApplyDamage(target, amount, from, point, heavy: true);
            if (health)
                health.Invincible = wasInvincible;
        }

        // ---------- comandos ----------

        public IEnumerator StartRecording()
        {
            Recording = true;
            yield return null;
        }

        public WaitForSeconds Wait(float seconds) => new WaitForSeconds(seconds);

        // Mirar num inimigo (segue ele) ou num ponto; 'smooth' é o tempo da virada (0,06 = virada rápida)
        public void Look(GameObject target, float smooth = 0.14f)
        {
            if (!target)
                return;
            m_LookTarget = target.transform;
            m_HasLook = true;
            m_AimSmooth = smooth;
        }

        public void Look(Vector3 point, float smooth = 0.14f)
        {
            m_LookTarget = null;
            m_LookPoint = point;
            m_HasLook = true;
            m_AimSmooth = smooth;
        }

        // Olhar para um giro fixo (graus, relativo à âncora e ao Heading) e inclinação
        public void LookYaw(float yaw, float pitch, float smooth = 0.14f)
        {
            m_LookTarget = null;
            m_HasLook = false;
            m_LookYaw = m_AnchorYaw + Heading + yaw;
            m_LookPitch = pitch;
            m_AimSmooth = smooth;
        }

        // Correr até um ponto (a mira fica livre: o analógico vira para onde for preciso, de frente, de lado ou de
        // costas)
        public void RunTo(Vector3 target, bool sprint = true)
        {
            m_MoveTarget = target;
            m_MoveMode = 1;
            m_Sprint = sprint;
        }

        // Correr sem parar numa direção (graus relativos à âncora e ao Heading)
        public void Run(float yaw, bool sprint = true)
        {
            m_RunYaw = m_AnchorYaw + Heading + yaw;
            m_MoveMode = 2;
            m_Sprint = sprint;
        }

        public void Stop()
        {
            m_MoveMode = 0;
            m_Sprint = false;
        }

        // Deslizar: segura o agachar por 'seconds' (precisa estar correndo; o PlayerSlide decide o resto)
        public void Slide(float seconds = 0.8f) => m_CrouchUntil = Time.time + seconds;

        public void Jump() => m_JumpFrames = 3;

        public bool Dash()
        {
            return m_Player.TryGetComponent(out PlayerDash dash) && dash.TryDash();
        }

        public void Fire(bool on) => PlayerInputHandler.ScriptedFire = on;

        // Soco (e parry) como se a tecla tivesse sido apertada
        public bool Punch() => PlayerMelee.Instance && PlayerMelee.Instance.TryPunch();

        // Algum tiro inimigo a até 'range' metros na frente dos olhos (o momento de dar o parry)
        public bool ShotIncoming(float range = 3f, float angle = 60f)
        {
            Camera view = AbilityCombat.ViewCamera;
            return view && ParryRegistry.Within(view.transform.position, view.transform.forward, range, angle).Count > 0;
        }

        public bool Ability(AbilityType type)
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (!abilities)
                return false;
            if (abilities.SlotAt(0) != type)
                abilities.Equip(type, 0);
            return abilities.TryUse(0);
        }

        // Segura (ou solta) a tecla da habilidade no teclado virtual (o Canhão de Plasma carrega enquanto ela fica
        // apertada); equipa a habilidade na tecla 1 se preciso
        public void AbilityKey(AbilityType type, bool down)
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (abilities && abilities.SlotAt(0) != type)
                abilities.Equip(type, 0);
            Keyboard keyboard = m_Keyboard ?? Keyboard.current;
            if (keyboard == null)
                return;
            InputSystem.QueueStateEvent(keyboard, down ? new KeyboardState(PlayerAbilities.KeyFor(0)) : new KeyboardState());
        }

        // ---------- quadro a quadro ----------

        void Update()
        {
            if (!m_Player)
                return;
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            UpdateAim(dt);
            UpdatePad();
            if (LogPositions && Recording && m_Controller && Time.frameCount % 6 == 0)
                Debug.Log($"[TrailerDiag] f{Time.frameCount} t{Time.time:0.00} pos {m_Player.position} vel {m_Controller.CharacterVelocity} chao {m_Controller.IsGrounded} agach {m_Controller.IsCrouching}");
        }

        void UpdateAim(float dt)
        {
            float targetYaw = m_LookYaw, targetPitch = m_LookPitch;
            if (m_HasLook)
            {
                Vector3 point = m_LookTarget && m_LookTarget.gameObject.activeInHierarchy
                    ? AimPoint(m_LookTarget)
                    : m_LookPoint;
                if (m_LookTarget)
                    m_LookPoint = point;
                Vector3 d = point - m_Camera.transform.position;
                if (d.sqrMagnitude > 0.01f)
                {
                    targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    targetPitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
                }
            }

            float t = Time.time;
            targetYaw += (Mathf.PerlinNoise(t * 0.7f, 0.3f) - 0.5f) * 2f * Sway;
            targetPitch += (Mathf.PerlinNoise(0.7f, t * 0.6f) - 0.5f) * 2f * Sway * 0.6f;

            // Parte do ângulo de agora (com o recuo da arma) e vai até o alvo, como a mão corrigindo
            float yaw = Mathf.SmoothDampAngle(m_Player.eulerAngles.y, targetYaw, ref m_YawVelocity, m_AimSmooth,
                Mathf.Infinity, dt);
            float pitch = Mathf.SmoothDampAngle(GetPitch(), targetPitch, ref m_PitchVelocity, m_AimSmooth,
                Mathf.Infinity, dt);
            m_Player.rotation = Quaternion.Euler(0f, yaw, 0f);
            SetPitch(pitch);
        }

        float GetPitch()
        {
            if (s_PitchField != null && m_Controller)
                return (float)s_PitchField.GetValue(m_Controller);
            return m_Camera.transform.localEulerAngles.x;
        }

        void SetPitch(float pitch)
        {
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, pitch), -89f, 89f);
            if (s_PitchField != null && m_Controller)
                s_PitchField.SetValue(m_Controller, pitch);
            m_Camera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        static Vector3 AimPoint(Transform target)
        {
            var collider = target.GetComponentInChildren<Collider>();
            return collider ? collider.bounds.center : target.position + Vector3.up;
        }

        // O analógico aponta para o destino nos eixos do jogador (a mira pode estar para outro lado); o estado
        // entra na fila e o jogo lê no próximo quadro
        void UpdatePad()
        {
            if (m_Pad == null || !m_Pad.added)
                return;

            Vector2 stick = Vector2.zero;
            Vector3 world = Vector3.zero;
            if (m_MoveMode == 1)
            {
                Vector3 to = m_MoveTarget - m_Player.position;
                to.y = 0f;
                if (to.magnitude < 0.6f)
                    m_MoveMode = 0;
                else
                    world = to.normalized;
            }
            else if (m_MoveMode == 2)
                world = Quaternion.Euler(0f, m_RunYaw, 0f) * Vector3.forward;

            if (world.sqrMagnitude > 0.01f)
            {
                Vector3 local = Quaternion.Inverse(m_Player.rotation) * world;
                stick = new Vector2(local.x, local.z).normalized;
            }

            var state = new GamepadState { leftStick = stick };
            if (m_Sprint && m_MoveMode != 0)
                state = state.WithButton(GamepadButton.LeftStick);
            if (Time.time < m_CrouchUntil)
                state = state.WithButton(GamepadButton.East);
            if (m_JumpFrames > 0)
            {
                state = state.WithButton(GamepadButton.South);
                m_JumpFrames--;
            }

            InputSystem.QueueStateEvent(m_Pad, state);
        }
    }
}
