using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // O tempo voltando num ponto do mundo, com o símbolo de Kairós (KairosSigil; refeito em 2026-12-09, pedido do
    // usuário, no lugar do relógio simples). Sempre virado para a câmera, em tempo de jogo, reaproveitando as instâncias.
    // - Abate (Kill): o símbolo surge rachado com um tranco, as lascas de cristal saltam da rachadura, a coroa e os
    //   ponteiros giram para trás (mais voltas quanto mais o abate tirou), a rachadura se fecha com um pulso e o símbolo
    //   implode num ponto de luz, com a onda abrindo em volta. Na sequência de abates o halo em segmentos aparece em
    //   volta (um anel a mais por abate, até 3). Cor pelo abate: ciano, âmbar com o bônus do multiplicador alto.
    // - Voltar à vida (Revive, Retorno de Kairós): as lascas vêm de fora e se juntam no ponto antes de o símbolo surgir.
    // - Sumir (Vanish): o símbolo surge inteiro e se desfaz em lascas.
    // O TimeTransitionFx chama Spawn em cada redução do multiplicador.
    public class TimeRewindBurst : MonoBehaviour
    {
        public enum Mode { Kill, Revive, Vanish }

        const int k_MaxShards = 16;

        static readonly Stack<TimeRewindBurst> s_Pool = new Stack<TimeRewindBurst>();

        SpriteRenderer m_Face, m_Minute, m_Hour, m_Ring;
        readonly SpriteRenderer[] m_Halo = new SpriteRenderer[3];
        readonly SpriteRenderer[] m_Shards = new SpriteRenderer[k_MaxShards];
        readonly Vector2[] m_ShardDir = new Vector2[k_MaxShards];
        readonly float[] m_ShardSpin = new float[k_MaxShards];
        int m_ShardCount;

        float m_Age, m_Duration, m_Size, m_Turns;
        int m_Streak;
        Mode m_Mode;
        Color m_Color;
        bool m_Healed, m_Flashed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Pool.Clear();

        // amount: quanto o multiplicador caiu (o tamanho, as voltas e as lascas crescem com ele)
        public static void Spawn(Vector3 position, float amount) =>
            Spawn(position, amount, KairosSigil.Cyan, 0, Mode.Kill);

        public static void Spawn(Vector3 position, float amount, Color color, int streak, Mode mode)
        {
            TimeRewindBurst burst = null;
            while (s_Pool.Count > 0 && !burst)
                burst = s_Pool.Pop();
            if (!burst)
                burst = Create();
            float k = Mathf.Clamp01(amount / 0.4f);
            burst.transform.position = position;
            burst.m_Size = Mathf.Lerp(1f, 2.5f, k) * (1f + Mathf.Min(streak, 3) * 0.08f);
            burst.m_Turns = Mathf.Lerp(0.6f, 2.2f, k);
            burst.m_Duration = mode == Mode.Revive ? 1.05f : 0.85f;
            burst.m_Color = color;
            burst.m_Streak = Mathf.Clamp(streak, 0, 3);
            burst.m_Mode = mode;
            burst.m_Age = 0f;
            burst.m_Healed = mode != Mode.Kill;
            burst.m_Flashed = false;
            burst.m_HealAt = -1f;
            burst.m_ShardCount = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(6f, k_MaxShards, k)), 4, k_MaxShards);
            burst.m_Face.sprite = mode == Mode.Kill ? KairosSigil.Cracked : KairosSigil.Face;
            for (int i = 0; i < k_MaxShards; i++)
            {
                // Abate: saem da rachadura (embaixo à direita) num leque; senão, em volta toda
                float a = mode == Mode.Kill ? Random.Range(-75f, 15f) : Random.Range(0f, 360f);
                burst.m_ShardDir[i] = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) *
                                      Random.Range(0.6f, 1.25f);
                burst.m_ShardSpin[i] = Random.Range(-720f, 720f);
                burst.m_Shards[i].gameObject.SetActive(i < burst.m_ShardCount);
            }

            burst.gameObject.SetActive(true);
            burst.Animate();
        }

        static TimeRewindBurst Create()
        {
            var go = new GameObject("Tempo_Voltando");
            var burst = go.AddComponent<TimeRewindBurst>();
            burst.m_Ring = Part(go.transform, "Onda", KairosSigil.Ring, 0);
            for (int i = 0; i < 3; i++)
                burst.m_Halo[i] = Part(go.transform, "Halo" + i, KairosSigil.Halo, 1);
            burst.m_Face = Part(go.transform, "Rosto", KairosSigil.Face, 2);
            burst.m_Hour = Part(go.transform, "Horas", KairosSigil.Hour, 3);
            burst.m_Minute = Part(go.transform, "Minutos", KairosSigil.Minute, 4);
            for (int i = 0; i < k_MaxShards; i++)
                burst.m_Shards[i] = Part(go.transform, "Lasca", KairosSigil.Shard, 5);
            return burst;
        }

        static SpriteRenderer Part(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        void LateUpdate()
        {
            m_Age += Time.deltaTime;
            if (m_Age >= m_Duration)
            {
                gameObject.SetActive(false);
                s_Pool.Push(this);
                return;
            }

            Animate();
        }

        void Animate()
        {
            Camera camera = Camera.main;
            if (camera)
            {
                Vector3 away = transform.position - camera.transform.position;
                if (away.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(away, camera.transform.up);
            }

            // Voltar à vida: as lascas se juntam primeiro (0,3 s) e o símbolo vem depois
            float lead = m_Mode == Mode.Revive ? 0.3f : 0f;
            float t = m_Age - lead;
            float body = m_Duration - lead;
            float u = Mathf.Clamp01(t / body);

            if (t >= 0f && !m_Flashed)
            {
                m_Flashed = true;
                FxLights.Flash(transform.position, m_Color, m_Mode == Mode.Kill ? 3.5f : 2.5f, 3f + m_Size * 2f, 0.3f);
            }

            // Tamanho: surge com tranco, pulso ao fechar a rachadura e implode no fim
            float size;
            if (t < 0f)
                size = 0f;
            else if (u < 0.14f)
                size = Mathf.Lerp(1.3f, 1f, VisorUI.EaseOutBack(u / 0.14f)) * Mathf.Clamp01(u / 0.05f);
            else if (u < 0.72f)
                size = 1f + (m_Healed ? 0.1f * Mathf.Max(0f, 1f - (u - m_HealAt) / 0.12f) : 0f);
            else
                size = Mathf.Pow(1f - (u - 0.72f) / 0.28f, 1.6f);
            size *= m_Size;

            // A rachadura fecha aos 38%
            if (!m_Healed && u >= 0.38f)
            {
                m_Healed = true;
                m_HealAt = u;
                m_Face.sprite = KairosSigil.Face;
            }

            // Giro para trás (anti-horário): a coroa um pouco, os ponteiros muitas voltas, assentando
            float sweep = 1f - Mathf.Pow(1f - Mathf.Clamp01((u - 0.08f) / 0.6f), 3f);
            m_Face.transform.localRotation = Quaternion.Euler(0f, 0f, sweep * 90f * m_Turns);
            m_Minute.transform.localRotation = Quaternion.Euler(0f, 0f, sweep * m_Turns * 360f);
            m_Hour.transform.localRotation = Quaternion.Euler(0f, 0f, 60f + sweep * m_Turns * 30f);

            Vector3 scale = Vector3.one * size;
            m_Face.transform.localScale = scale;
            m_Minute.transform.localScale = scale;
            m_Hour.transform.localScale = scale;

            // Brilha mais no fim (implodindo num ponto)
            Color c = m_Color;
            Color bright = Color.Lerp(c, Color.white, u > 0.72f ? (u - 0.72f) / 0.28f : (u < 0.1f ? 0.6f : 0f));
            bright.a = t < 0f ? 0f : 1f;
            m_Face.color = m_Minute.color = m_Hour.color = bright;

            // Halo da sequência: um anel a mais por abate, girando para o lado contrário
            for (int i = 0; i < 3; i++)
            {
                bool on = i < m_Streak && t >= 0f;
                m_Halo[i].enabled = on;
                if (!on)
                    continue;
                float grow = Mathf.Clamp01((u - i * 0.06f) / 0.2f);
                m_Halo[i].transform.localScale = Vector3.one * (size * (1.18f + i * 0.2f) * VisorUI.EaseOutBack(grow));
                m_Halo[i].transform.localRotation = Quaternion.Euler(0f, 0f, -u * (120f + i * 60f) * (i % 2 == 0 ? 1f : -1f));
                Color h = c;
                h.a = 0.85f - i * 0.2f;
                m_Halo[i].color = h;
            }

            // Onda: abre dos 25% ao fim
            float ring = Mathf.Clamp01((u - 0.25f) / 0.75f);
            m_Ring.enabled = t >= 0f && ring > 0f;
            m_Ring.transform.localScale = Vector3.one * (m_Size * (0.9f + ring * 2.2f));
            Color r = c;
            r.a = (1f - ring) * 0.8f;
            m_Ring.color = r;

            UpdateShards(t, body);
        }

        float m_HealAt;

        void UpdateShards(float t, float body)
        {
            for (int i = 0; i < m_ShardCount; i++)
            {
                SpriteRenderer shard = m_Shards[i];
                Vector2 dir = m_ShardDir[i];
                float p;
                Vector2 pos;
                float alpha;
                if (m_Mode == Mode.Revive)
                {
                    // de fora para o meio em 0,3 s (cada uma com um atraso), somem ao chegar
                    float arrive = Mathf.Clamp01((m_Age + i * 0.012f) / 0.3f);
                    p = 1f - arrive * arrive;
                    pos = dir * (p * 1.6f * m_Size);
                    alpha = arrive < 1f ? Mathf.Clamp01(arrive * 3f) : 0f;
                }
                else
                {
                    // saem com velocidade e freiam, caindo um pouco (Kill: da rachadura; Vanish: em volta)
                    float start = m_Mode == Mode.Kill ? 0f : body * 0.55f;
                    float s = Mathf.Max(0f, t - start);
                    p = 1f - Mathf.Exp(-s * 5f);
                    Vector2 origin = m_Mode == Mode.Kill ? new Vector2(0.3f, -0.25f) * m_Size : Vector2.zero;
                    pos = origin + dir * (p * 1.4f * m_Size) + Vector2.down * (s * s * 1.2f);
                    alpha = t < start ? 0f : Mathf.Clamp01(1f - s / 0.55f);
                }

                shard.transform.localPosition = new Vector3(pos.x, pos.y, -0.01f);
                shard.transform.localRotation = Quaternion.Euler(0f, 0f, m_ShardSpin[i] * m_Age);
                shard.transform.localScale = Vector3.one * (0.16f * Mathf.Sqrt(m_Size));
                Color c = Color.Lerp(m_Color, Color.white, 0.35f);
                c.a = alpha;
                shard.color = c;
            }
        }
    }
}
