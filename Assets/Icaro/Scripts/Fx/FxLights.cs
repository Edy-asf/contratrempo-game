using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Luzes dos efeitos: no máximo k_Max luzes pontuais sem sombra ao mesmo tempo, reaproveitadas (a mais fraca cede a
    // vez). Flash: clarão que apaga em Life segundos (explosões, impactos grandes, disparo); Attach: luz presa a um
    // objeto (o núcleo do disco, a esfera de plasma, a Singularidade) até Release. Relógio do jogador ou do mundo
    // (CombatTiming, para os efeitos dos inimigos).
    public class FxLights : MonoBehaviour
    {
        const int k_Max = 6;

        class Slot
        {
            public Light Light;
            public float Age, Life, Peak;
            public bool World, Busy, Attached;
            public Transform Follow;
            public Vector3 Offset;
        }

        static FxLights s_Instance;
        readonly List<Slot> m_Slots = new List<Slot>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        static FxLights Instance
        {
            get
            {
                if (!s_Instance)
                    s_Instance = new GameObject("Fx_Luzes").AddComponent<FxLights>();
                return s_Instance;
            }
        }

        public static void Flash(Vector3 position, Color color, float intensity, float range, float life,
            bool world = false)
        {
            if (GameSettings.ScreenEffects <= 0.01f && intensity < 4f)
                return;
            Slot slot = Instance.Take(intensity);
            if (slot == null)
                return;
            slot.Attached = false;
            slot.Follow = null;
            slot.Life = Mathf.Max(0.02f, life);
            Setup(slot, position, color, intensity, range, world);
        }

        // Luz que acompanha um objeto; devolve o número para Release (-1 sem vaga)
        public static int Attach(Transform follow, Vector3 offset, Color color, float intensity, float range,
            bool world = false)
        {
            Slot slot = Instance.Take(intensity);
            if (slot == null)
                return -1;
            slot.Attached = true;
            slot.Follow = follow;
            slot.Offset = offset;
            slot.Life = float.PositiveInfinity;
            Setup(slot, follow.position + offset, color, intensity, range, world);
            return Instance.m_Slots.IndexOf(slot);
        }

        public static void SetAttached(int id, Color color, float intensity, float range)
        {
            if (!s_Instance || id < 0 || id >= s_Instance.m_Slots.Count)
                return;
            Slot slot = s_Instance.m_Slots[id];
            if (!slot.Busy || !slot.Attached)
                return;
            slot.Light.color = color;
            slot.Light.intensity = intensity;
            slot.Light.range = range;
            slot.Peak = intensity;
        }

        // Solta a luz presa: ela apaga em 'fade' segundos
        public static void Release(int id, float fade = 0.1f)
        {
            if (!s_Instance || id < 0 || id >= s_Instance.m_Slots.Count)
                return;
            Slot slot = s_Instance.m_Slots[id];
            if (!slot.Attached)
                return;
            slot.Attached = false;
            slot.Follow = null;
            slot.Age = 0f;
            slot.Life = Mathf.Max(0.02f, fade);
            slot.Peak = slot.Light.intensity;
        }

        static void Setup(Slot slot, Vector3 position, Color color, float intensity, float range, bool world)
        {
            slot.Busy = true;
            slot.World = world;
            slot.Age = 0f;
            slot.Peak = intensity;
            slot.Light.transform.position = position;
            slot.Light.color = color;
            slot.Light.intensity = intensity;
            slot.Light.range = range;
            slot.Light.enabled = true;
        }

        Slot Take(float intensity)
        {
            foreach (Slot s in m_Slots)
                if (!s.Busy)
                    return s;
            if (m_Slots.Count < k_Max)
            {
                var go = new GameObject("Luz");
                go.transform.SetParent(transform, false);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                var slot = new Slot { Light = light };
                m_Slots.Add(slot);
                return slot;
            }

            // Sem vaga: a luz solta mais fraca cede, se for mais fraca que a nova
            Slot weakest = null;
            foreach (Slot s in m_Slots)
                if (!s.Attached && (weakest == null || s.Light.intensity < weakest.Light.intensity))
                    weakest = s;
            return weakest != null && weakest.Light.intensity < intensity ? weakest : null;
        }

        void LateUpdate() => Step(Time.deltaTime, CombatTiming.DeltaTime);

        // Prévias no Editor (sem o laço do jogo): avança as luzes soltas
        public static void Advance(float dt)
        {
            if (s_Instance)
                s_Instance.Step(dt, dt);
        }

        void Step(float dt, float worldDt)
        {
            foreach (Slot s in m_Slots)
            {
                if (!s.Busy)
                    continue;
                if (s.Attached)
                {
                    if (!s.Follow)
                        Release(m_Slots.IndexOf(s));
                    else
                        s.Light.transform.position = s.Follow.position + s.Offset;
                    continue;
                }

                s.Age += s.World ? worldDt : dt;
                float t = s.Age / s.Life;
                if (t >= 1f)
                {
                    s.Busy = false;
                    s.Light.enabled = false;
                    continue;
                }

                // Apaga rápido no começo (clarão) e some devagar
                s.Light.intensity = s.Peak * (1f - t) * (1f - t);
            }
        }
    }
}
