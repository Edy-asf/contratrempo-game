using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Sons dos efeitos gravados fora do Unity (ArteFonte/Sons/gerar_sons.py: bases CC0 da Kenney misturadas em
    // camadas e tratadas, mais síntese) em Resources/Sons/<pasta>/<nome>.wav. Variações: "<nome>_0", "<nome>_1"...
    // (sorteadas, sem repetir a última). Play3D toca no mundo pelas fontes do EnemySounds; Play2D, na cabeça do
    // jogador (UiSounds); Loop cria uma fonte presa a um objeto (zumbido do disco, puxão da Singularidade).
    public static class FxAudio
    {
        static readonly Dictionary<string, AudioClip[]> s_Clips = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, int> s_Last = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Clips.Clear();
            s_Last.Clear();
        }

        // Todas as variações de "pasta/nome" (vazio se não existe)
        public static AudioClip[] Clips(string path)
        {
            if (s_Clips.TryGetValue(path, out AudioClip[] cached))
                return cached;
            var list = new List<AudioClip>();
            AudioClip single = Resources.Load<AudioClip>("Sons/" + path);
            if (single)
                list.Add(single);
            for (int i = 0; i < 16; i++)
            {
                AudioClip variant = Resources.Load<AudioClip>($"Sons/{path}_{i}");
                if (!variant)
                    break;
                list.Add(variant);
            }

            cached = list.ToArray();
            s_Clips[path] = cached;
            return cached;
        }

        public static AudioClip Clip(string path)
        {
            AudioClip[] clips = Clips(path);
            if (clips.Length == 0)
                return null;
            if (clips.Length == 1)
                return clips[0];
            s_Last.TryGetValue(path, out int last);
            int pick = Random.Range(0, clips.Length - 1);
            if (pick >= last)
                pick++;
            s_Last[path] = pick;
            return clips[pick];
        }

        public static void Play3D(string path, Vector3 position, float volume = 1f, float pitch = 1f,
            float minDistance = 4f, float pitchVariation = 0.04f) =>
            EnemySounds.Play(Clip(path), position, volume, pitch, pitchVariation, minDistance);

        public static void Play2D(string path, float volume = 1f, float pitch = 1f, float pitchVariation = 0.03f) =>
            UiSounds.Play(Clip(path), volume, pitch * (1f + Random.Range(-pitchVariation, pitchVariation)));

        // Som contínuo preso a 'parent' (3D, com Doppler: o disco passando zune mais agudo e depois mais grave)
        public static AudioSource Loop(string path, Transform parent, float volume, float minDistance = 4f,
            float doppler = 1f)
        {
            AudioClip clip = Clip(path);
            if (!clip)
                return null;
            AudioSource source = EnemySounds.CreateSource(parent, minDistance);
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.dopplerLevel = doppler;
            source.time = Random.Range(0f, clip.length * 0.9f);
            source.Play();
            return source;
        }
    }
}
