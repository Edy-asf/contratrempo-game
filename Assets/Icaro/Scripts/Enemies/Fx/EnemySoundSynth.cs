namespace Icaro
{
    // Síntese dos sons dos ataques dos inimigos (sem UnityEngine: o EnemySounds converte em AudioClip e a prévia fora
    // do Unity grava os mesmos sons em WAV). Os tiros e chilros têm sabor de 8 e 16 bits (onda quadrada, bits
    // reduzidos, amostra segurada a 22 kHz); os baques e explosões (morteiro, pancada do Orbe, pouso e torrão do
    // Pé-de-Musgo) são limpos, sem bits reduzidos (pedido do usuário em 2026-11-13: ficavam granulados), com o grave em
    // ruído filtrado duas vezes. Cada som devolve as amostras mono a 44,1 kHz, normalizadas.
    public static class EnemySoundSynth
    {
        public const int Rate = 44100;
        const int k_Rate = Rate;

        // Todos os sons, pelo nome do clipe (para a prévia)
        public static readonly string[] Names =
        {
            "PlasmaCarga", "PlasmaTiro", "PlasmaImpacto", "MariposaCarga", "MariposaTiro", "MariposaImpacto",
            "MorteiroTiro", "MorteiroVoo", "MorteiroExplosao", "OrbeImpacto", "MusgoRugido", "MusgoRosnado", "MusgoPouso",
            "MusgoGarra", "MusgoArranca", "MusgoTorrao", "MusgoNuvem", "MusgoAtordoado", "MusgoRugidoFase2",
            "MusgoRugidoFase3", "MusgoMorte", "MusgoPasso", "GolemTremor", "GolemEmerge", "PlantaRacha", "PlantaBrota",
        };

        public static float[] ByName(string name)
        {
            switch (name)
            {
                case "PlasmaCarga": return PlasmaCharge();
                case "PlasmaTiro": return PlasmaShot();
                case "PlasmaImpacto": return PlasmaHit();
                case "MariposaCarga": return MothCharge();
                case "MariposaTiro": return MothShot();
                case "MariposaImpacto": return MothHit();
                case "MorteiroTiro": return MortarLaunch();
                case "MorteiroVoo": return MortarWhistle();
                case "MorteiroExplosao": return MortarBlast();
                case "OrbeImpacto": return OrbSlam();
                case "MusgoRugido": return MossRoar();
                case "MusgoRosnado": return MossGrowl();
                case "MusgoPouso": return MossLand();
                case "MusgoGarra": return MossSwipe();
                case "MusgoArranca": return MossDig();
                case "MusgoTorrao": return ClodHit();
                case "MusgoNuvem": return SporeCloud();
                case "MusgoAtordoado": return MossStun();
                case "MusgoRugidoFase2": return MossRoarPhase2();
                case "MusgoRugidoFase3": return MossRoarPhase3();
                case "MusgoMorte": return MossDeath();
                case "MusgoPasso": return MossStep();
                case "GolemTremor": return GolemRumble();
                case "GolemEmerge": return GolemEmerge();
                case "PlantaRacha": return PlantCrack();
                case "PlantaBrota": return PlantSprout();
                default: return new float[0];
            }
        }

        // Plasma do Explorador: zumbido subindo com o cano carregando (0,3 s; o tom acompanha a duração do aviso)
        public static float[] PlasmaCharge() => Render("PlasmaCarga", 0.3f, (t, d, s) =>
        {
            float u = t / d;
            float f = 150f + 760f * u * u;
            float saw = Saw(s.Phase(0, f)) + Saw(s.Phase(1, f * 1.012f));
            float lp = s.Low(0, saw * 0.5f, 0.05f + 0.4f * u);
            float tremolo = 0.7f + 0.3f * SynthMath.Sin(2f * SynthMath.PI * (10f + 50f * u) * t);
            float suck = s.Band(0, s.Noise(), 600f + 2400f * u, 0.9f) * u * u * 0.8f;
            float sub = SynthMath.Sin(s.Phase(2, f * 0.5f) * 2f * SynthMath.PI) * 0.35f;
            return (lp * tremolo + sub) * SynthMath.Pow(u, 1.3f) * 0.6f + suck;
        });

        // Disparo do plasma: estalo, zap descendo em onda quadrada de bits reduzidos e um corpo grave
        public static float[] PlasmaShot() => Render("PlasmaTiro", 0.36f, (t, d, s) =>
        {
            float f = 110f + 920f * SynthMath.Exp(-t * 26f);
            float zap = Crush(Square(s.Phase(0, f), 0.3f), 10f) * SynthMath.Exp(-t * 13f) * 0.38f;
            float pew = SynthMath.Sin(s.Phase(1, f * 2.02f) * 2f * SynthMath.PI) * SynthMath.Exp(-t * 32f) * 0.22f;
            float body = SynthMath.Sin(s.Phase(2, 52f + 90f * SynthMath.Exp(-t * 28f)) * 2f * SynthMath.PI) * SynthMath.Exp(-t * 9f) * 0.7f;
            float crack = s.Low(0, s.Noise(), SynthMath.Lerp(0.65f, 0.04f, SynthMath.Clamp01(t / 0.12f))) * SynthMath.Exp(-t * 24f) * 0.65f;
            float click = t < 0.003f ? s.Noise() * 0.6f : 0f;
            return Drive(zap + pew + body + crack + click, 1.5f);
        });

        // Impacto do plasma: chiado crepitando e uma pancada grave curta
        public static float[] PlasmaHit() => Render("PlasmaImpacto", 0.3f, (t, d, s) =>
        {
            float density = SynthMath.Exp(-t * 10f);
            float crackle = s.Random() < density * 0.25f ? s.Noise() * 0.9f : 0f;
            crackle = s.Low(0, crackle, 0.5f) * 1.6f;
            float thump = SynthMath.Sin(s.Phase(0, 60f + 110f * SynthMath.Exp(-t * 30f)) * 2f * SynthMath.PI) * SynthMath.Exp(-t * 22f) * 0.7f;
            float blip = t < 0.03f ? Crush(Square(s.Phase(1, 620f), 0.5f), 6f) * (1f - t / 0.03f) * 0.25f : 0f;
            float hiss = s.Band(0, s.Noise(), 3200f, 0.7f) * SynthMath.Exp(-t * 14f) * 0.35f;
            return Drive(crackle + thump + blip + hiss, 1.3f);
        });

        // Mariposa-lanterna: chilro subindo com o zumbido das asas (0,22 s)
        public static float[] MothCharge() => Render("MariposaCarga", 0.22f, (t, d, s) =>
        {
            float u = t / d;
            float flutter = SynthMath.Sin(2f * SynthMath.PI * 46f * t);
            float chirp = SynthMath.Sin(s.Phase(0, 700f + 1300f * u + 120f * flutter) * 2f * SynthMath.PI);
            float hum = Crush(Square(s.Phase(1, 96f), 0.5f), 4f) * (0.6f + 0.4f * flutter);
            return (chirp * 0.35f + hum * 0.18f) * u;
        });

        // Disparo da mariposa: "tsip" de triângulo descendo, com um tique e um grave leve
        public static float[] MothShot() => Render("MariposaTiro", 0.17f, (t, d, s) =>
        {
            float f = 340f + 1500f * SynthMath.Exp(-t * 20f);
            float tri = Crush(Tri(s.Phase(0, f)), 8f) * SynthMath.Exp(-t * 19f) * 0.42f;
            float tick = t < 0.004f ? s.Noise() * 0.5f : 0f;
            float sub = SynthMath.Sin(s.Phase(1, 170f) * 2f * SynthMath.PI) * SynthMath.Exp(-t * 30f) * 0.35f;
            float air = s.Band(0, s.Noise(), 4500f, 0.6f) * SynthMath.Exp(-t * 40f) * 0.25f;
            return Drive(tri + tick + sub + air, 1.2f);
        });

        // Impacto da mariposa: estalinho com chiado
        public static float[] MothHit() => Render("MariposaImpacto", 0.15f, (t, d, s) =>
        {
            float pop = SynthMath.Sin(s.Phase(0, 150f + 380f * SynthMath.Exp(-t * 45f)) * 2f * SynthMath.PI) * SynthMath.Exp(-t * 38f) * 0.55f;
            float fizz = s.Low(0, s.Noise(), 0.35f) * SynthMath.Exp(-t * 28f) * 0.4f;
            return Drive(Crush(pop + fizz, 16f), 1.2f);
        });

        // Morteiro de esporos: baque oco de tubo e um "blop" molhado
        public static float[] MortarLaunch() => Render("MorteiroTiro", 0.5f, (t, d, s) =>
        {
            float thunk = SynthMath.Sin(s.Phase(0, 44f + 60f * SynthMath.Exp(-t * 14f)) * 2f * SynthMath.PI) * SynthMath.Exp(-t * 9f) * 0.85f;
            float tube = s.Band(0, s.Noise(), 330f - 140f * SynthMath.Clamp01(t / 0.3f), 0.985f) * SynthMath.Exp(-t * 10f) * 0.9f;
            float blop = t < 0.06f ? Crush(Square(s.Phase(1, 230f - 900f * t), 0.5f), 6f) * (1f - t / 0.06f) * 0.3f : 0f;
            float puff = s.Low(0, s.Noise(), 0.12f) * SynthMath.Exp(-t * 16f) * 0.5f;
            return Drive(thunk + tube + blop + puff, 1.4f);
        });

        // Voo da bola (1,2 s; o tom acompanha o tempo de voo): ronco grave de ar deslocado, de uma coisa pesada girando,
        // que cresce e sobe um pouco de tom chegando perto (como o Doppler de algo vindo na direção de quem ouve)
        public static float[] MortarWhistle() => Render("MorteiroVoo", 1.2f, (t, d, s) =>
        {
            float u = t / d;
            float env = (0.12f + 0.88f * SynthMath.Pow(u, 2.2f)) * SynthMath.Clamp01(t / 0.08f);
            float cut = 0.012f + 0.03f * u * u;
            float air = s.Low(1, s.Low(0, s.Noise(), cut), cut) * 9f;
            float hum = s.Band(0, s.Noise(), 150f + 230f * SynthMath.Pow(u, 1.6f), 0.985f) * 3.2f;
            float rush = s.Band(1, s.Noise(), 520f + 700f * u * u, 0.9f) * SynthMath.Pow(u, 3f) * 0.9f;
            float sub = SynthMath.Sin(s.Phase(0, 36f + 26f * u) * 2f * SynthMath.PI) * 0.35f;
            float tumble = 0.72f + 0.2f * SynthMath.Sin(2f * SynthMath.PI * (4.5f + 2.5f * u) * t) +
                           0.08f * SynthMath.Sin(2f * SynthMath.PI * 11f * t);
            return Drive((air + hum + rush + sub) * tumble * env * 0.35f, 1f);
        }, false);

        // Explosão de esporos (1,4 s): golpe surdo, estrondo grave liso que desce, sopro dos esporos abrindo e a terra
        // chovendo de volta (chiado suave, sem estalos)
        public static float[] MortarBlast() => Render("MorteiroExplosao", 1.4f, (t, d, s) =>
        {
            float attack = SynthMath.Clamp01(t / 0.003f);
            float sub = SynthMath.Sin(s.Phase(0, 26f + 62f * SynthMath.Exp(-t * 9f)) * 2f * SynthMath.PI) *
                        SynthMath.Exp(-t * 3.2f) * 1.1f;
            float punch = SynthMath.Sin(s.Phase(1, 85f + 150f * SynthMath.Exp(-t * 42f)) * 2f * SynthMath.PI) *
                          SynthMath.Exp(-t * 22f) * 0.8f;
            float cut = SynthMath.Lerp(0.22f, 0.012f, t / 0.7f);
            float rumble = s.Low(1, s.Low(0, s.Noise(), cut), cut) * SynthMath.Exp(-t * 3.6f) * 4.5f;
            float knock = s.Low(2, s.Noise(), 0.45f) * SynthMath.Exp(-t * 70f) * 0.7f;
            float puff = s.Band(0, s.Noise(), 420f - 180f * SynthMath.Clamp01(t / 0.6f), 0.9f) *
                         SynthMath.Exp(-t * 5f) * 1.6f;
            float rain = s.Low(3, s.Band(1, s.Noise(), 1400f, 0.55f), 0.35f) * SynthMath.Clamp01((t - 0.12f) * 6f) *
                         SynthMath.Exp(-SynthMath.Clamp01(t - 0.12f) * 3.2f) * 0.6f;
            return Drive((sub + punch + rumble + knock + puff + rain) * attack, 1.3f);
        }, false);

        // Pancada do Orbe no chão (1 s): baque pesado e limpo de terra, um golpe surdo e o vidro do orbe ressoando por
        // baixo, com a terra assentando
        public static float[] OrbSlam() => Render("OrbeImpacto", 1.0f, (t, d, s) =>
        {
            float attack = SynthMath.Clamp01(t / 0.002f);
            float sub = SynthMath.Sin(s.Phase(0, 30f + 75f * SynthMath.Exp(-t * 13f)) * 2f * SynthMath.PI) *
                        SynthMath.Exp(-t * 4.6f) * 1.15f;
            float punch = SynthMath.Sin(s.Phase(1, 120f + 200f * SynthMath.Exp(-t * 55f)) * 2f * SynthMath.PI) *
                          SynthMath.Exp(-t * 28f) * 0.75f;
            float cut = SynthMath.Lerp(0.3f, 0.015f, t / 0.4f);
            float earth = s.Low(1, s.Low(0, s.Noise(), cut), cut) * SynthMath.Exp(-t * 6.5f) * 4f;
            float glass = (SynthMath.Sin(s.Phase(2, 690f) * 2f * SynthMath.PI) +
                           0.6f * SynthMath.Sin(s.Phase(3, 1043f) * 2f * SynthMath.PI)) *
                          SynthMath.Clamp01(t / 0.01f) * SynthMath.Exp(-t * 6f) * 0.07f;
            float settle = s.Low(3, s.Band(0, s.Noise(), 1100f, 0.5f), 0.3f) * SynthMath.Clamp01((t - 0.06f) * 8f) *
                           SynthMath.Exp(-SynthMath.Clamp01(t - 0.06f) * 5f) * 0.4f;
            return Drive((sub + punch + earth + glass + settle) * attack, 1.35f);
        }, false);

        // ---------- Golem saindo do chão ----------

        // Tremor antes do Golem sair (1,2 s): ronco grave do chão subindo, pedra rangendo e a terra começando a rachar
        public static float[] GolemRumble() => Render("GolemTremor", 1.2f, (t, d, s) =>
        {
            float u = t / d;
            float env = SynthMath.Clamp01(t / 0.25f) * (0.35f + 0.65f * u);
            float cut = 0.008f + 0.02f * u;
            float rumble = s.Low(1, s.Low(0, s.Noise(), cut), cut) * 12f;
            float shake = 0.7f + 0.3f * SynthMath.Sin(2f * SynthMath.PI * (7f + 6f * u) * t);
            float sub = SynthMath.Sin(s.Phase(0, 30f + 8f * u) * 2f * SynthMath.PI) * 0.45f;
            float grind = s.Band(0, s.Noise(), 210f + 90f * u, 0.97f) * (0.5f + 0.5f * SynthMath.Sin(2f * SynthMath.PI * 3.3f * t)) * 1.8f;
            // estalos da terra rachando, cada vez mais juntos, filtrados (sem chiado)
            float cracks = s.Random() < 0.0004f + 0.0022f * u * u ? s.Noise() * 1.4f : 0f;
            cracks = s.Low(2, cracks, 0.3f) * 2f;
            return Drive((rumble * shake + sub + grind) * env + cracks * u, 1.2f);
        }, false);

        // O Golem se desenterrando (2,4 s): a terra estourando com um baque, pedra raspando enquanto ele sobe, terra
        // escorrendo dos ombros e um passo pesado no fim
        public static float[] GolemEmerge() => Render("GolemEmerge", 2.4f, (t, d, s) =>
        {
            float attack = SynthMath.Clamp01(t / 0.003f);
            float burst = SynthMath.Sin(s.Phase(0, 28f + 70f * SynthMath.Exp(-t * 10f)) * 2f * SynthMath.PI) *
                          SynthMath.Exp(-t * 4.5f) * 1.1f;
            float cut = SynthMath.Lerp(0.25f, 0.012f, t / 0.5f);
            float earth = s.Low(1, s.Low(0, s.Noise(), cut), cut) * SynthMath.Exp(-t * 3.5f) * 4.5f;
            // subindo (0,3 a 1,9 s): pedra raspando, em ondas
            float rise = SynthMath.Clamp01((t - 0.3f) * 3f) * SynthMath.Clamp01((1.9f - t) * 3f);
            float scrape = s.Band(0, s.Noise(), 160f + 60f * SynthMath.Sin(2f * SynthMath.PI * 1.7f * t), 0.96f) *
                           (0.55f + 0.45f * SynthMath.Sin(2f * SynthMath.PI * 2.6f * t)) * rise * 2.4f;
            float groan = s.Low(2, Saw(s.Phase(1, 38f + 10f * SynthMath.Sin(2f * SynthMath.PI * 0.8f * t))), 0.04f) * rise * 0.7f;
            // terra escorrendo
            float spill = s.Low(3, s.Band(1, s.Noise(), 1000f, 0.5f), 0.3f) * SynthMath.Clamp01((t - 0.1f) * 4f) *
                          SynthMath.Exp(-SynthMath.Clamp01(t - 0.1f) * 1.4f) * 0.55f;
            // passo pesado no fim (2,0 s)
            float k = t - 2.0f;
            float step = k >= 0f
                ? SynthMath.Sin(s.Phase(2, 32f + 60f * SynthMath.Exp(-k * 14f)) * 2f * SynthMath.PI) * SynthMath.Exp(-k * 9f) * 1.1f +
                  s.Low(4, s.Noise(), 0.12f) * SynthMath.Exp(-k * 18f) * 1.2f
                : 0f;
            return Drive((burst + earth) * attack + scrape + groan + spill + step, 1.3f);
        }, false);

        // ---------- Flor-canhão brotando da pedra ----------

        // Pedra rachando antes da flor sair (0,8 s): estalos secos de rocha, cada vez mais juntos, e um rangido de
        // raiz forçando por dentro
        public static float[] PlantCrack() => Render("PlantaRacha", 0.8f, (t, d, s) =>
        {
            float u = t / d;
            float env = SynthMath.Clamp01(t / 0.08f);
            float cracks = s.Random() < 0.0006f + 0.004f * u * u ? s.Noise() * 1.6f : 0f;
            cracks = s.Band(0, cracks, 1800f, 0.6f) * 2.2f + s.Low(0, cracks, 0.2f) * 1.2f;
            float creak = s.Band(1, Saw(s.Phase(0, 90f + 70f * u + 12f * SynthMath.Sin(2f * SynthMath.PI * 5f * t))), 700f, 0.9f) *
                          (0.4f + 0.6f * u) * 0.8f;
            float grind = s.Low(1, s.Low(2, s.Noise(), 0.03f), 0.03f) * 3f * u;
            return Drive((cracks + creak + grind) * env, 1.3f);
        }, false);

        // A flor estourando a pedra e subindo (1,4 s): estalo de pedra partindo, cascalho caindo, o caule subindo
        // num farfalhar de folhas e as pétalas abrindo num sopro
        public static float[] PlantSprout() => Render("PlantaBrota", 1.4f, (t, d, s) =>
        {
            float snap = s.Low(0, s.Noise(), 0.5f) * SynthMath.Exp(-t * 45f) * 1.6f +
                         SynthMath.Sin(s.Phase(0, 70f + 140f * SynthMath.Exp(-t * 20f)) * 2f * SynthMath.PI) *
                         SynthMath.Exp(-t * 12f) * 0.7f;
            float gravel = (s.Random() < 0.004f * SynthMath.Exp(-t * 2.5f) ? s.Noise() * 1.4f : 0f);
            gravel = s.Band(0, gravel, 2600f, 0.5f) * 1.6f;
            float rise = SynthMath.Clamp01((t - 0.1f) * 4f) * SynthMath.Clamp01((0.95f - t) * 4f);
            float rustle = s.Band(1, s.Noise(), 3000f + 1200f * SynthMath.Sin(2f * SynthMath.PI * 6f * t), 0.7f) *
                           (0.5f + 0.5f * SynthMath.Sin(2f * SynthMath.PI * 9f * t)) * rise * 0.6f;
            float stalk = s.Low(1, Saw(s.Phase(1, 110f + 160f * SynthMath.Clamp01(t / 0.9f))), 0.05f) * rise * 0.45f;
            float k = t - 0.95f;
            float bloom = k >= 0f ? s.Band(2, s.Noise(), 900f + 1400f * k, 0.6f) * SynthMath.Exp(-k * 6f) * SynthMath.Clamp01(k * 20f) * 0.9f : 0f;
            return Drive(snap + gravel + rustle + stalk + bloom, 1.3f);
        }, false);

        // ---------- Pé-de-Musgo (chefe do Bosque) ----------

        // Rugido de esporos (1,6 s): garganta grave com vibrato, chiado de folhas subindo e um sopro de esporos no fim
        public static float[] MossRoar() => Render("MusgoRugido", 1.6f, (t, d, s) =>
        {
            float u = t / d;
            float env = SynthMath.Clamp01(t / 0.12f) * SynthMath.Clamp01((d - t) / 0.5f);
            float f = 62f + 26f * SynthMath.Sin(SynthMath.PI * SynthMath.Clamp01(u * 1.3f)) +
                      4f * SynthMath.Sin(2f * SynthMath.PI * 7f * t);
            float throat = Saw(s.Phase(0, f)) * 0.6f + Saw(s.Phase(1, f * 1.5f)) * 0.25f +
                           Square(s.Phase(2, f * 0.5f), 0.4f) * 0.3f;
            float body = s.Low(0, throat, 0.08f + 0.05f * SynthMath.Sin(2f * SynthMath.PI * 11f * t));
            float rasp = s.Band(0, s.Noise(), 420f + 300f * u, 0.93f) *
                         (0.6f + 0.4f * SynthMath.Sin(2f * SynthMath.PI * 23f * t));
            float leaves = s.Band(1, s.Noise(), 3200f, 0.7f) * SynthMath.Clamp01((u - 0.5f) * 3f) * 0.35f;
            return Drive((body * 1.5f + rasp * 1.2f + leaves) * env, 1.8f);
        });

        // Rosnado baixo da caçada (1 s): aviso do bote, de onde ele está escondido
        public static float[] MossGrowl() => Render("MusgoRosnado", 1.0f, (t, d, s) =>
        {
            float u = t / d;
            float env = SynthMath.Clamp01(t / 0.25f) * (0.6f + 0.4f * u) * SynthMath.Clamp01((d - t) / 0.08f);
            float pulse = 0.55f + 0.45f * SynthMath.Sin(2f * SynthMath.PI * (13f + 9f * u) * t);
            float f = 48f + 14f * u;
            float throat = s.Low(0, Saw(s.Phase(0, f)) + Saw(s.Phase(1, f * 1.01f)), 0.05f);
            float rasp = s.Band(0, s.Noise(), 260f, 0.95f) * 1.4f;
            return Drive((throat * 1.2f + rasp) * pulse * env, 2f);
        });

        // Pouso do salto (1 s): baque enorme de terra, estalo de galhos e terra caindo
        public static float[] MossLand() => Render("MusgoPouso", 1.0f, (t, d, s) =>
        {
            float sub = SynthMath.Sin(s.Phase(0, 28f + 70f * SynthMath.Exp(-t * 9f)) * 2f * SynthMath.PI) *
                        SynthMath.Exp(-t * 4f) * 1.2f;
            float cut = SynthMath.Lerp(0.3f, 0.015f, SynthMath.Clamp01(t / 0.35f));
            float thud = s.Low(1, s.Low(0, s.Noise(), cut), cut) * SynthMath.Exp(-t * 5.5f) * 4.5f;
            float knock = s.Low(2, s.Noise(), 0.4f) * SynthMath.Exp(-t * 60f) * 0.8f;
            float dirt = s.Low(3, s.Band(0, s.Noise(), 1200f, 0.5f), 0.3f) * SynthMath.Clamp01((t - 0.08f) * 6f) *
                         SynthMath.Exp(-SynthMath.Clamp01(t - 0.08f) * 3.5f) * 0.5f;
            return Drive(sub + thud + knock + dirt, 1.5f);
        }, false);

        // Garra passando (0,4 s): rasgo de ar descendo e um raspar de osso
        public static float[] MossSwipe() => Render("MusgoGarra", 0.4f, (t, d, s) =>
        {
            float u = t / d;
            float env = SynthMath.Sin(SynthMath.PI * SynthMath.Clamp01(u * 1.2f));
            float whoosh = s.Band(0, s.Noise(), 1800f - 1300f * u, 0.88f) * 1.6f;
            float bone = Crush(Square(s.Phase(0, 340f - 200f * u), 0.3f), 5f) * SynthMath.Clamp01((u - 0.35f) * 6f) *
                         SynthMath.Exp(-(t - 0.14f) * 18f) * 0.25f;
            return (whoosh + bone) * env;
        });

        // Mão arrancando o torrão do chão (0,6 s): terra rasgando e raízes partindo
        public static float[] MossDig() => Render("MusgoArranca", 0.6f, (t, d, s) =>
        {
            float u = t / d;
            float tear = s.Low(0, s.Noise(), 0.25f) * (0.4f + 0.6f * SynthMath.Sin(SynthMath.PI * u)) * 1.2f;
            float roots = s.Random() < 0.025f ? s.Noise() * 0.9f : 0f;
            float body = SynthMath.Sin(s.Phase(0, 70f - 30f * u) * 2f * SynthMath.PI) * 0.4f * SynthMath.Sin(SynthMath.PI * u);
            return Drive(tear + roots + body, 1.4f);
        });

        // Torrão caindo (0,8 s): baque de terra molhada e pedaços espalhando
        public static float[] ClodHit() => Render("MusgoTorrao", 0.8f, (t, d, s) =>
        {
            float sub = SynthMath.Sin(s.Phase(0, 40f + 60f * SynthMath.Exp(-t * 12f)) * 2f * SynthMath.PI) *
                        SynthMath.Exp(-t * 6f);
            float splat = s.Low(1, s.Low(0, s.Noise(), 0.12f), 0.12f) * SynthMath.Exp(-t * 9f) * 3f;
            float bits = s.Low(2, s.Band(0, s.Noise(), 1500f, 0.5f), 0.35f) * SynthMath.Clamp01((t - 0.05f) * 8f) *
                         SynthMath.Exp(-SynthMath.Clamp01(t - 0.05f) * 6f) * 0.45f;
            return Drive(sub + splat + bits, 1.4f);
        }, false);

        // Nuvem de esporos se abrindo (1,2 s): sopro chiado e estalinhos
        public static float[] SporeCloud() => Render("MusgoNuvem", 1.2f, (t, d, s) =>
        {
            float u = t / d;
            float env = SynthMath.Clamp01(t / 0.05f) * SynthMath.Exp(-t * 2.4f);
            float hiss = s.Band(0, s.Noise(), 2400f - 1200f * u, 0.8f) * 1.3f + s.Low(0, s.Noise(), 0.1f) * 0.6f;
            float pops = s.Random() < 0.012f ? s.Noise() * 0.6f : 0f;
            return (hiss + pops) * env;
        });

        // Cogumelos do ombro estourando (atordoado, 0,7 s): estalos ocos e um gemido grave caindo
        public static float[] MossStun() => Render("MusgoAtordoado", 0.7f, (t, d, s) =>
        {
            float pop = 0f;
            for (int i = 0; i < 3; i++)
            {
                float k = t - i * 0.075f;
                if (k >= 0f && k < 0.05f)
                    pop += SynthMath.Sin(s.Phase(i, 520f - 3000f * k) * 2f * SynthMath.PI) * (1f - k / 0.05f) * 0.6f;
            }

            float moan = Saw(s.Phase(3, 90f - 40f * t / d)) * SynthMath.Clamp01((t - 0.1f) * 5f) * SynthMath.Exp(-t * 2f);
            return Drive(pop + s.Low(0, moan, 0.06f) * 1.2f, 1.4f);
        });

        // Rugido de fúria da fase 2 (1,9 s): três latidos curtos subindo e o urro aberto, mais agudo que o da entrada,
        // com o chiado dos cogumelos do ombro no fim
        public static float[] MossRoarPhase2() => Render("MusgoRugidoFase2", 1.9f, (t, d, s) =>
        {
            float u = t / d;
            float barks = 0f;
            for (int i = 0; i < 3; i++)
            {
                float k = t - i * 0.16f;
                if (k >= 0f && k < 0.13f)
                    barks += SynthMath.Sin(SynthMath.PI * k / 0.13f) * (0.7f + 0.15f * i);
            }

            float open = SynthMath.Clamp01((t - 0.5f) / 0.1f) * SynthMath.Clamp01((d - t) / 0.45f);
            float env = System.Math.Max(barks, open);
            float rise = SynthMath.Clamp01((t - 0.5f) / 0.5f);
            float f = (t < 0.5f ? 95f + 40f * t : 90f + 45f * rise - 25f * SynthMath.Clamp01((u - 0.7f) * 3f)) +
                      6f * SynthMath.Sin(2f * SynthMath.PI * 9f * t);
            float throat = Saw(s.Phase(0, f)) * 0.55f + Saw(s.Phase(1, f * 2.01f)) * 0.25f +
                           Square(s.Phase(2, f * 0.5f), 0.35f) * 0.3f;
            float body = s.Low(0, throat, 0.11f + 0.05f * SynthMath.Sin(2f * SynthMath.PI * 14f * t));
            float rasp = s.Band(0, s.Noise(), 650f + 400f * rise, 0.92f) *
                         (0.55f + 0.45f * SynthMath.Sin(2f * SynthMath.PI * 31f * t));
            float spores = s.Band(1, s.Noise(), 4200f, 0.65f) * SynthMath.Clamp01((u - 0.6f) * 4f) * 0.4f;
            return Drive((body * 1.5f + rasp * 1.4f + spores) * env, 2.1f);
        });

        // Rugido da caçada, fase 3 (2,4 s): puxa o ar num rosnado que cresce e solta o urro mais grave e sujo da luta,
        // com uma sub-oitava rachada e a voz falhando
        public static float[] MossRoarPhase3() => Render("MusgoRugidoFase3", 2.4f, (t, d, s) =>
        {
            const float inhale = 0.6f;
            float u = SynthMath.Clamp01((t - inhale) / (d - inhale));
            float breath = t < inhale ? s.Band(0, s.Noise(), 300f + 500f * t / inhale, 0.9f) * (t / inhale) * 0.7f : 0f;
            float growl = t < inhale
                ? s.Low(1, Saw(s.Phase(4, 40f + 12f * t)), 0.05f) * (t / inhale) *
                  (0.5f + 0.5f * SynthMath.Sin(2f * SynthMath.PI * 15f * t))
                : 0f;
            float env = SynthMath.Clamp01((t - inhale) / 0.06f) * SynthMath.Clamp01((d - t) / 0.6f);
            float f = 48f + 58f * SynthMath.Sin(SynthMath.PI * SynthMath.Clamp01(u * 1.4f)) +
                      5f * SynthMath.Sin(2f * SynthMath.PI * 6f * t);
            float crack = 0.75f + 0.25f * Square(s.Phase(3, 17f + 10f * u), 0.5f);
            float throat = Saw(s.Phase(0, f)) * 0.6f + Saw(s.Phase(1, f * 1.49f)) * 0.3f +
                           Square(s.Phase(2, f * 0.5f), 0.45f) * 0.45f;
            float body = s.Low(0, throat * crack, 0.07f + 0.04f * SynthMath.Sin(2f * SynthMath.PI * 8f * t));
            float rasp = s.Band(1, s.Noise(), 380f + 260f * u, 0.94f) * (0.6f + 0.4f * crack);
            return Drive(breath + growl * 1.4f + (body * 1.7f + rasp * 1.3f) * env, 2.3f);
        });

        // Morte (3,6 s): o último urro, alto e rasgado, caindo de tom com o vibrato perdendo a força, o ar saindo num
        // gorgolejo e o corpo enorme desabando no chão no fim (sem bits reduzidos, por causa do baque)
        public static float[] MossDeath() => Render("MusgoMorte", 3.6f, (t, d, s) =>
        {
            const float fall = 2.55f;
            float u = SynthMath.Clamp01(t / fall);
            float env = SynthMath.Clamp01(t / 0.08f) * SynthMath.Clamp01((fall - t) / 0.9f);
            float wobble = (7f - 4f * u) * SynthMath.Sin(2f * SynthMath.PI * (8f - 5f * u) * t) * (1f - u * 0.5f);
            float f = 125f - 85f * u * u + wobble;
            float throat = Saw(s.Phase(0, f)) * 0.55f + Saw(s.Phase(1, f * 1.5f)) * 0.25f +
                           Square(s.Phase(2, f * 0.5f), 0.4f) * 0.35f;
            float body = s.Low(0, throat, 0.1f - 0.05f * u);
            float rasp = s.Band(0, s.Noise(), 700f - 400f * u, 0.93f) * (1.1f - 0.5f * u);
            float gurgle = s.Low(1, s.Noise(), 0.06f) * (0.5f + 0.5f * SynthMath.Sin(2f * SynthMath.PI * 21f * t)) *
                           SynthMath.Clamp01((t - 1.4f) * 2f) * SynthMath.Clamp01((fall + 0.3f - t) * 3f) * 0.8f;
            float voice = Drive((body * 1.6f + rasp * 1.2f) * env + gurgle, 2f) * 0.8f;

            float k = t - fall;
            float drop = 0f;
            if (k >= 0f)
            {
                float sub = SynthMath.Sin(s.Phase(3, 24f + 55f * SynthMath.Exp(-k * 7f)) * 2f * SynthMath.PI) *
                            SynthMath.Exp(-k * 3.2f) * 1.1f;
                float cut = SynthMath.Lerp(0.25f, 0.012f, k / 0.4f);
                float thud = s.Low(3, s.Low(2, s.Noise(), cut), cut) * SynthMath.Exp(-k * 4.5f) * 4.5f;
                float branches = s.Random() < 0.02f * SynthMath.Exp(-k * 5f) ? s.Noise() * 0.6f : 0f;
                float moss = s.Low(4, s.Band(2, s.Noise(), 1100f, 0.5f), 0.3f) * SynthMath.Clamp01(k * 8f) *
                             SynthMath.Exp(-k * 3f) * 0.45f;
                drop = Drive(sub + thud + branches + moss, 1.4f);
            }

            return voice + drop;
        }, false);

        // Passo (0,55 s): pé enorme afundando no musgo, grave e abafado, com o capim esmagado e um galho de vez em quando
        public static float[] MossStep() => Render("MusgoPasso", 0.55f, (t, d, s) =>
        {
            float sub = SynthMath.Sin(s.Phase(0, 30f + 45f * SynthMath.Exp(-t * 14f)) * 2f * SynthMath.PI) *
                        SynthMath.Exp(-t * 7f);
            float cut = SynthMath.Lerp(0.18f, 0.02f, t / 0.2f);
            float thud = s.Low(1, s.Low(0, s.Noise(), cut), cut) * SynthMath.Exp(-t * 9f) * 3f;
            float crush = s.Band(0, s.Noise(), 1700f, 0.55f) * SynthMath.Clamp01(t * 60f) * SynthMath.Exp(-t * 16f) * 0.3f;
            float twig = t > 0.03f && t < 0.06f && s.Random() < 0.08f ? s.Noise() * 0.35f : 0f;
            return Drive(sub * 1.1f + thud + crush + twig, 1.3f);
        }, false);

        delegate float Voice(float t, float duration, Synth s);

        // lofi: amostra segurada a 22 kHz (aspereza de 16 bits); desligado nos baques e explosões
        static float[] Render(string name, float duration, Voice voice, bool lofi = true)
        {
            int count = (int)System.Math.Ceiling(duration * k_Rate);
            var samples = new float[count];
            var synth = new Synth(Seed(name));
            float peak = 0.0001f;
            float held = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)k_Rate;
                float value = voice(t, duration, synth);
                // Amostra segurada a 22 kHz (aspereza de 16 bits)
                if (!lofi || (i & 1) == 0)
                    held = value;
                samples[i] = held;
                peak = System.Math.Max(peak, System.Math.Abs(held));
            }

            // Normaliza e tira o clique do fim
            float gain = 0.9f / peak;
            int fade = System.Math.Min(count / 4, k_Rate / 200);
            for (int i = 0; i < count; i++)
            {
                float edge = System.Math.Min(1f, (count - 1 - i) / (float)System.Math.Max(1, fade));
                samples[i] *= gain * edge;
            }

            return samples;
        }

        // Semente estável pelo nome (o GetHashCode de string muda entre execuções)
        static int Seed(string name)
        {
            int h = 17;
            foreach (char c in name)
                h = h * 31 + c;
            return h;
        }

        static float Saw(float phase) => 2f * (phase - SynthMath.Floor(phase)) - 1f;

        static float Tri(float phase)
        {
            float p = phase - SynthMath.Floor(phase);
            return p < 0.5f ? 4f * p - 1f : 3f - 4f * p;
        }

        static float Square(float phase, float duty) => phase - SynthMath.Floor(phase) < duty ? 1f : -1f;

        static float Crush(float value, float levels) => SynthMath.Round(value * levels) / levels;

        static float Drive(float value, float amount) => (float)System.Math.Tanh(value * amount);

        // Estado da síntese: fases dos osciladores, filtros e ruído, um por voz
        sealed class Synth
        {
            readonly float[] m_Phase = new float[6];
            readonly float[] m_Low = new float[6];
            readonly float[] m_B1 = new float[6];
            readonly float[] m_B2 = new float[6];
            readonly System.Random m_Random;

            public Synth(int seed) => m_Random = new System.Random(seed);

            // Fase acumulada (em voltas) do oscilador i na frequência f
            public float Phase(int i, float frequency)
            {
                m_Phase[i] += frequency / k_Rate;
                if (m_Phase[i] > 1000f)
                    m_Phase[i] -= 1000f;
                return m_Phase[i];
            }

            public float Noise() => (float)(m_Random.NextDouble() * 2.0 - 1.0);

            public float Random() => (float)m_Random.NextDouble();

            // Passa-baixa de um polo (amount 0..1 por amostra)
            public float Low(int i, float input, float amount)
            {
                m_Low[i] += (input - m_Low[i]) * SynthMath.Clamp01(amount);
                return m_Low[i];
            }

            // Ressonador de dois polos em "frequency" (r perto de 1 = mais estreito)
            public float Band(int i, float input, float frequency, float r)
            {
                float w = 2f * SynthMath.PI * frequency / k_Rate;
                float y = 2f * r * SynthMath.Cos(w) * m_B1[i] - r * r * m_B2[i] + input * (1f - r);
                m_B2[i] = m_B1[i];
                m_B1[i] = y;
                return y;
            }
        }
    }

    // Matemática em float sem UnityEngine
    static class SynthMath
    {
        public const float PI = (float)System.Math.PI;
        public static float Sin(float x) => (float)System.Math.Sin(x);
        public static float Cos(float x) => (float)System.Math.Cos(x);
        public static float Exp(float x) => (float)System.Math.Exp(x);
        public static float Pow(float x, float y) => (float)System.Math.Pow(x, y);
        public static float Floor(float x) => (float)System.Math.Floor(x);
        public static float Round(float x) => (float)System.Math.Round(x);
        public static float Abs(float x) => System.Math.Abs(x);
        public static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
    }
}
