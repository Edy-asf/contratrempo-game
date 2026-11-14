using System.Collections.Generic;
using System.Threading;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Os sons da cutscene da cápsula e do terminal (CutsceneSoundSynth) virando AudioClip. Prepare() gera as amostras
    // numa thread (cerca de meio segundo) e Clip(nome) cria o clipe na thread principal quando é pedido; se a thread
    // ainda não terminou, o som pedido é gerado na hora. Os clipes ficam guardados para as próximas aberturas.
    public static class CutsceneSounds
    {
        public const string Hum = "Hum", Siren = "Siren", Roar = "Roar", Riser = "Riser", Jolt = "Jolt",
            GlassCrack = "GlassCrack", ConsoleBeep = "ConsoleBeep", Key = "Key", KeyDot = "KeyDot", LineOk = "LineOk",
            Warn = "Warn", TermBoot = "TermBoot", TermHum = "TermHum", OpticBoot = "OpticBoot", Glitch = "Glitch";

        public static string Creak(int variant) => "Creak" + variant;

        static readonly object s_Lock = new object();
        static readonly Dictionary<string, float[]> s_Data = new Dictionary<string, float[]>();
        static readonly Dictionary<string, AudioClip> s_Clips = new Dictionary<string, AudioClip>();
        static Thread s_Thread;
        static float s_SirenPeriod, s_RiserLength;

        // Começa a gerar tudo (a sirene e o crescendo dependem dos ajustes); pode ser chamado mais de uma vez
        public static void Prepare(PodCutsceneSettings settings)
        {
            float period = settings ? settings.SirenPeriod : 0.85f;
            float riser = settings ? settings.Fall : 6f;
            lock (s_Lock)
            {
                if (!Mathf.Approximately(period, s_SirenPeriod) || !Mathf.Approximately(riser, s_RiserLength))
                {
                    s_SirenPeriod = period;
                    s_RiserLength = riser;
                    s_Data.Remove(Siren);
                    s_Data.Remove(Riser);
                    Forget(Siren);
                    Forget(Riser);
                }
            }

            if (s_Thread != null && s_Thread.IsAlive)
                return;
            s_Thread = new Thread(() =>
            {
                foreach (string name in Names())
                {
                    bool missing;
                    lock (s_Lock)
                        missing = !s_Data.ContainsKey(name);
                    if (!missing)
                        continue;
                    float[] samples = Generate(name);
                    lock (s_Lock)
                        s_Data[name] = samples;
                }
            }) { IsBackground = true, Name = "SonsDaCutscene" };
            s_Thread.Start();
        }

        static void Forget(string name)
        {
            if (s_Clips.TryGetValue(name, out AudioClip clip) && clip)
                Object.Destroy(clip);
            s_Clips.Remove(name);
        }

        static IEnumerable<string> Names()
        {
            yield return Hum;
            yield return TermBoot;
            yield return Key;
            yield return KeyDot;
            yield return LineOk;
            yield return Warn;
            yield return TermHum;
            yield return ConsoleBeep;
            yield return Creak(0);
            yield return Siren;
            yield return Roar;
            yield return Jolt;
            yield return Creak(1);
            yield return Creak(2);
            yield return Riser;
            yield return GlassCrack;
            yield return OpticBoot;
            yield return Glitch;
        }

        static float[] Generate(string name)
        {
            switch (name)
            {
                case Hum: return CutsceneSoundSynth.Hum();
                case Siren: return CutsceneSoundSynth.Siren(s_SirenPeriod > 0f ? s_SirenPeriod : 0.85f);
                case Roar: return CutsceneSoundSynth.Roar();
                case Riser: return CutsceneSoundSynth.Riser(s_RiserLength > 0f ? s_RiserLength : 6f);
                case Jolt: return CutsceneSoundSynth.Jolt();
                case GlassCrack: return CutsceneSoundSynth.GlassCrack();
                case ConsoleBeep: return CutsceneSoundSynth.ConsoleBeep();
                case Key: return CutsceneSoundSynth.Key();
                case KeyDot: return CutsceneSoundSynth.KeyDot();
                case LineOk: return CutsceneSoundSynth.LineOk();
                case Warn: return CutsceneSoundSynth.Warn();
                case TermBoot: return CutsceneSoundSynth.TermBoot();
                case TermHum: return CutsceneSoundSynth.TermHum();
                case OpticBoot: return CutsceneSoundSynth.OpticBoot();
                case Glitch: return CutsceneSoundSynth.Glitch();
            }

            if (name.StartsWith("Creak") && int.TryParse(name.Substring(5), out int variant))
                return CutsceneSoundSynth.Creak(variant);
            return new float[64];
        }

        public static AudioClip Clip(string name)
        {
            if (s_Clips.TryGetValue(name, out AudioClip clip) && clip)
                return clip;
            float[] samples;
            lock (s_Lock)
                s_Data.TryGetValue(name, out samples);
            if (samples == null)
            {
                samples = Generate(name);
                lock (s_Lock)
                    s_Data[name] = samples;
            }

            clip = AudioClip.Create("Cutscene_" + name, samples.Length, 1, CutsceneSoundSynth.Rate, false);
            clip.SetData(samples, 0);
            clip.hideFlags = HideFlags.DontSave;
            s_Clips[name] = clip;
            return clip;
        }

        // Fonte 2D que toca com o áudio do jogo pausado, pelo grupo HUDObjective do mixer (o volume geral vale)
        public static AudioSource CreateSource(GameObject owner, bool loop)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = loop;
            source.ignoreListenerPause = true;
            source.ignoreListenerVolume = false;
            if (Object.FindAnyObjectByType<AudioManager>())
                source.outputAudioMixerGroup = AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.HUDObjective);
            return source;
        }
    }
}
