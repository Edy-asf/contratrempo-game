using UnityEngine;

namespace Icaro
{
    // Receitas dos efeitos 3D gerais (estilo B, pedido do usuário em 2026-11-27: volume, movimento e luz, com as
    // texturas em pixel de borda dura). Cada receita é montada uma vez por chave e reaproveitada pelo FxEffect; o
    // tamanho vem da escala de cada uso (as explosões são feitas para 1 m de raio). world = relógio dos inimigos.
    // - Explosion: clarão, bola de fogo em manchas, casca de energia, anel de choque, faíscas que quicam, brasas,
    //   pedras (no chão) e coluna de fumaça;
    // - Impact: faíscas em cone pela normal, clarinho, poeira e lascas do material (pedra, cristal, planta, metal);
    // - Death: o inimigo estoura em cacos acesos na cor dele, faíscas, anel e fumaça (maior nos grandes);
    // - GroundShock: anel no chão, poeira correndo para fora, pedras em arco e uma nuvem baixa (Pisão Sísmico);
    // - Sparks: só faíscas (ricochete do disco, golpes).
    public static class FxLibrary
    {
        public enum Surface { Stone, Crystal, Plant, Metal, Energy }

        // ---------- explosão ----------

        public static FxEffect Explosion(Vector3 position, float radius, FxPalette palette, bool ground,
            bool world = false, Vector3 normal = default)
        {
            string key = $"Explosao_{palette.Name}_{ground}";
            Vector3 forward = normal.sqrMagnitude > 0.01f ? normal : Vector3.up;
            return FxEffect.Play(key, root => BuildExplosion(root, palette, ground), position, forward,
                Mathf.Max(0.2f, radius), world);
        }

        static FxEffect BuildExplosion(Transform root, FxPalette p, bool ground)
        {
            Material glow = FxMaterials.Additive(FxTextures.Glow, 5);
            Material dot = FxMaterials.Additive(FxTextures.Dot, 3);
            Material fire = FxMaterials.Additive(FxTextures.Smoke, 3, 1.8f);
            Material smoke = FxMaterials.Alpha(FxTextures.Smoke, 3);
            Material ring = FxMaterials.AdditiveMesh(FxTextures.Ring, 4);

            // Clarão: um brilho grande e curto
            FxSystem.Create(root, "Clarao", glow).Burst(1).Point().Life(0.12f, 0.14f).Size(3.2f, 3.4f)
                .Color(p.Hot * 0.6f).Grow(1f, 0.4f).Fade(0.3f, 2, p.Hot, p.Core);

            // Bola de fogo: manchas que incham e esfriam em degraus
            FxSystem ball = FxSystem.Create(root, "Bola", fire).Burst(20).Sphere(0.45f).Speed(1.8f, 4.5f)
                .Life(0.4f, 0.7f).Size(1.1f, 1.9f).Grow(0.5f, 1.5f).Sheet(4).Spin(-60f, 60f).Drag(3f)
                .Color(UnityEngine.Color.white).Fade(0.3f, 3, Mix(p.Hot, p.Core), p.Core, p.Rim, p.Rim * 0.45f);
            if (ground)
                ball.System.transform.localPosition = Vector3.forward * 0.55f;

            // Casca de energia que abre
            FxShell shell = FxShell.Create(root, "Casca", FxMeshes.Sphere,
                FxMaterials.Fresnel("Explosao_" + p.Name, p.Core, new Color(0, 0, 0, 0), 2f, 4));
            shell.Life = 0.28f;
            shell.ScaleFrom = Vector3.one * 0.4f;
            shell.ScaleTo = Vector3.one * 2.3f;
            shell.Ease = 2.5f;
            shell.ColorFrom = p.Core * 0.8f;
            shell.ColorTo = new Color(p.Rim.r, p.Rim.g, p.Rim.b, 0f) * 0.4f;

            // Anel de choque deitado no plano do efeito (no chão: o chão)
            FxShell wave = FxShell.Create(root, "Anel", FxMeshes.Quad, ring);
            wave.transform.localPosition = Vector3.forward * 0.15f;
            wave.Life = 0.38f;
            wave.ScaleFrom = Vector3.one * 0.5f;
            wave.ScaleTo = Vector3.one * 2.8f;
            wave.Ease = 3f;
            wave.ColorFrom = p.Core * 0.6f;
            wave.ColorTo = new Color(p.Rim.r, p.Rim.g, p.Rim.b, 0f);

            // Faíscas que saem rápido e quicam no cenário
            FxSystem.Create(root, "Faiscas", dot).Burst(42).Sphere(0.25f).Speed(7f, 19f).Life(0.35f, 0.9f)
                .Size(0.06f, 0.13f).Gravity(1.1f).Drag(1.2f).Stretch(0.05f, 1.2f).Collide(0.35f, 0.2f)
                .Color(p.Hot, p.Core).Fade(0.5f, 3, p.Hot, p.Core, p.Rim);

            // Brasas que sobem devagar
            FxSystem.Create(root, "Brasas", dot).Burst(22).Sphere(0.6f).Speed(0.6f, 3f).Life(0.9f, 1.8f)
                .Size(0.05f, 0.1f).Gravity(-0.08f).Drag(1.5f).Noise(0.8f, 0.8f).Color(p.Core, p.Rim)
                .Fade(0.4f, 3, p.Core, p.Rim).Detail();

            if (ground)
            {
                // Pedras arrancadas do chão, em arco, que caem e quicam (nada fica parado no ar)
                Material rock = FxMaterials.Solid("Explosao_Pedra", FxTextures.Rock, new Color(0.5f, 0.48f, 0.45f));
                FxSystem.Create(root, "Pedras", rock).Burst(12).Cone(38f, 0.4f).Speed(5f, 11f).Life(1.4f, 2.2f)
                    .Size(0.12f, 0.32f).Gravity(2.2f).Tumble(540f).Collide(0.25f, 0.1f, 0.5f).Meshes(FxMeshes.Rocks)
                    .Color(UnityEngine.Color.white, new Color(0.7f, 0.7f, 0.7f)).Detail();
            }

            // Fumaça: sobe depois do fogo, escura e em manchas
            FxSystem.Create(root, "Fumaca", smoke).Burst(10).Delay(0.08f).Sphere(0.5f).Speed(0.4f, 1.6f)
                .Life(1.4f, 2.6f).Size(1.2f, 2f).Grow(0.6f, 1.8f).Sheet(4).Spin(-25f, 25f).Velocity(Vector3.up * 1.4f)
                .Drag(1f).Noise(0.5f, 0.4f).Color(p.Smoke).Fade(0.3f, 3).Detail();

            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.LightColor = p.Core;
            effect.LightIntensity = 9f;
            effect.LightRange = 9f;
            effect.LightLife = 0.4f;
            effect.LightOffset = Vector3.forward * 0.8f;
            effect.ComputeDuration();
            return effect;
        }

        static Color Mix(Color a, Color b) => FxSystem.Ldr(Color.Lerp(FxSystem.Ldr(a), FxSystem.Ldr(b), 0.5f));

        // ---------- impacto de tiro ----------

        public static FxEffect Impact(Vector3 point, Vector3 normal, Surface surface, FxPalette palette,
            float scale = 1f, bool world = false)
        {
            string key = $"Impacto_{surface}_{palette.Name}";
            return FxEffect.Play(key, root => BuildImpact(root, surface, palette), point + normal * 0.02f, normal, scale,
                world);
        }

        static FxEffect BuildImpact(Transform root, Surface surface, FxPalette p)
        {
            Material glow = FxMaterials.Additive(FxTextures.Glow, 5);
            Material dot = FxMaterials.Additive(FxTextures.Dot, 3);
            Material smoke = FxMaterials.Alpha(FxTextures.Smoke, 3);

            FxSystem.Create(root, "Clarao", glow).Burst(1).Point().Life(0.06f, 0.07f).Size(0.7f, 0.8f)
                .Color(p.Hot).Fade(0.5f, 2, p.Hot, p.Core);
            FxSystem.Create(root, "Faiscas", dot).Burst(surface == Surface.Plant ? 3 : 9).Cone(42f, 0.02f)
                .Speed(4f, 11f).Life(0.12f, 0.35f).Size(0.035f, 0.07f).Gravity(1.4f).Stretch(0.025f, 1f)
                .Color(p.Hot, p.Core).Fade(0.4f, 2, p.Hot, p.Core, p.Rim);

            switch (surface)
            {
                case Surface.Stone:
                {
                    FxSystem.Create(root, "Poeira", smoke).Burst(3).Cone(25f, 0.05f).Speed(0.6f, 1.6f).Life(0.4f, 0.8f)
                        .Size(0.25f, 0.45f).Grow(0.6f, 1.6f).Sheet(4).Drag(3f).Color(new Color(0.5f, 0.48f, 0.43f, 0.55f))
                        .Fade(0.3f, 3);
                    Material rock = FxMaterials.Solid("Impacto_Lasca", FxTextures.Rock, new Color(0.42f, 0.4f, 0.37f));
                    FxSystem.Create(root, "Lascas", rock).Burst(4).Cone(35f, 0.03f).Speed(2.5f, 5.5f).Life(0.5f, 0.9f)
                        .Size(0.04f, 0.08f).Gravity(2f).Tumble(720f).Collide(0.3f, 0.3f).Meshes(FxMeshes.Rocks).Detail();
                    break;
                }
                case Surface.Crystal:
                {
                    Material shard = FxMaterials.Solid("Impacto_Cristal", FxTextures.Crystal, new Color(0.75f, 0.55f, 1f),
                        new Color(0.8f, 0.4f, 1.6f), null, 0.35f);
                    FxSystem.Create(root, "Cacos", shard).Burst(6).Cone(40f, 0.03f).Speed(3f, 7f).Life(0.45f, 0.9f)
                        .Size(0.06f, 0.13f).Gravity(1.8f).Tumble(900f).Collide(0.4f, 0.3f).Meshes(FxMeshes.Shards).Detail();
                    break;
                }
                case Surface.Plant:
                {
                    Material sap = FxMaterials.Additive(FxTextures.Dot, 2);
                    FxSystem.Create(root, "Seiva", sap).Burst(8).Cone(50f, 0.03f).Speed(2f, 5f).Life(0.35f, 0.7f)
                        .Size(0.06f, 0.11f).Gravity(1.6f).Stretch(0.012f, 1f)
                        .Color(new Color(0.5f, 1.4f, 0.3f), new Color(0.9f, 1.6f, 0.2f))
                        .Fade(0.5f, 2, new Color(0.6f, 1.5f, 0.3f), new Color(0.25f, 0.6f, 0.1f));
                    break;
                }
                case Surface.Metal:
                    FxSystem.Create(root, "Faiscas_Longas", dot).Burst(7).Cone(30f, 0.02f).Speed(8f, 15f).Life(0.2f, 0.5f)
                        .Size(0.03f, 0.05f).Gravity(1.6f).Stretch(0.06f, 1.4f).Collide(0.5f, 0.2f)
                        .Color(new Color(4f, 3.2f, 1.6f)).Fade(0.5f, 2, new Color(4f, 3.2f, 1.6f), new Color(2f, 0.9f, 0.2f));
                    break;
            }

            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.LightColor = p.Core;
            effect.LightIntensity = 2.2f;
            effect.LightRange = 3f;
            effect.LightLife = 0.08f;
            effect.LightOffset = Vector3.forward * 0.2f;
            effect.ComputeDuration();
            return effect;
        }

        // ---------- morte de inimigo ----------

        public static FxEffect Death(Vector3 center, Color color, float size, bool crystal)
        {
            FxPalette p = FxPalette.From("Morte", color);
            string key = $"Morte_{ColorKey(color)}_{crystal}";
            return FxEffect.Play(key, root => BuildDeath(root, p, crystal), center, Vector3.up, Mathf.Max(0.5f, size),
                true);
        }

        static string ColorKey(Color c) =>
            $"{Mathf.RoundToInt(c.r * 8)}{Mathf.RoundToInt(c.g * 8)}{Mathf.RoundToInt(c.b * 8)}";

        static FxEffect BuildDeath(Transform root, FxPalette p, bool crystal)
        {
            Material glow = FxMaterials.Additive(FxTextures.Glow, 5);
            Material dot = FxMaterials.Additive(FxTextures.Dot, 3);
            Material fire = FxMaterials.Additive(FxTextures.Smoke, 3, 1.8f);
            Material smoke = FxMaterials.Alpha(FxTextures.Smoke, 3);

            FxSystem.Create(root, "Clarao", glow).Burst(1).Point().Life(0.1f, 0.12f).Size(2.6f, 2.8f)
                .Color(p.Hot).Grow(1f, 0.5f).Fade(0.3f, 2, p.Hot, p.Core);
            FxSystem.Create(root, "Estouro", fire).Burst(9).Sphere(0.3f).Speed(1f, 3f).Life(0.25f, 0.45f)
                .Size(0.6f, 1.1f).Grow(0.6f, 1.4f).Sheet(4).Drag(3f).Color(UnityEngine.Color.white)
                .Fade(0.3f, 3, p.Hot, p.Core, p.Rim);

            // Cacos acesos na cor do inimigo (cristal) ou pedaços escuros com brilho (os outros)
            Color body = crystal ? Color.Lerp(p.Core / 3f, Color.white, 0.2f) : new Color(0.18f, 0.2f, 0.2f);
            Material chunk = FxMaterials.Solid("Morte_" + ColorKey(p.Core) + crystal, crystal ? FxTextures.Crystal : FxTextures.Rock,
                body, p.Core * (crystal ? 0.6f : 0.35f), crystal ? null : FxTextures.Crystal, 0.4f);
            FxSystem.Create(root, "Cacos", chunk).Burst(crystal ? 14 : 10).Sphere(0.4f).Speed(4f, 10f).Life(1f, 1.8f)
                .Size(0.12f, 0.3f).Gravity(1.8f).Tumble(720f).Collide(0.35f, 0.15f, 0.4f)
                .Meshes(crystal ? FxMeshes.Shards : FxMeshes.Rocks);

            FxSystem.Create(root, "Faiscas", dot).Burst(36).Sphere(0.3f).Speed(6f, 16f).Life(0.3f, 0.8f)
                .Size(0.05f, 0.1f).Gravity(1f).Drag(1.4f).Stretch(0.05f, 1.2f).Collide(0.3f, 0.3f)
                .Color(p.Hot, p.Core).Fade(0.5f, 3, p.Hot, p.Core, p.Rim);

            FxSystem.Create(root, "Fumaca", smoke).Burst(6).Delay(0.05f).Sphere(0.4f).Speed(0.3f, 1.2f).Life(0.9f, 1.6f)
                .Size(0.9f, 1.4f).Grow(0.6f, 1.6f).Sheet(4).Velocity(Vector3.up * 1f).Drag(1.2f).Noise(0.4f)
                .Color(p.Smoke).Fade(0.3f, 3).Detail();

            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.LightColor = p.Core;
            effect.LightIntensity = 6f;
            effect.LightRange = 7f;
            effect.LightLife = 0.3f;
            effect.ComputeDuration();
            return effect;
        }

        // ---------- onda de choque no chão ----------

        public static FxEffect GroundShock(Vector3 feet, float radius, FxPalette palette, bool world = false)
        {
            string key = "Choque_" + palette.Name;
            return FxEffect.Play(key, root => BuildGroundShock(root, palette), feet + Vector3.up * 0.05f, Vector3.up,
                Mathf.Max(0.5f, radius), world);
        }

        // Feito para 1 m de raio (o anel chega a 1, as pedras saem da beira de dentro)
        static FxEffect BuildGroundShock(Transform root, FxPalette p)
        {
            Material ring = FxMaterials.AdditiveMesh(FxTextures.Ring, 4);
            Material smoke = FxMaterials.Alpha(FxTextures.Smoke, 3);
            Material dot = FxMaterials.Additive(FxTextures.Dot, 3);
            Material glow = FxMaterials.Additive(FxTextures.Glow, 5);

            FxSystem.Create(root, "Clarao", glow).Burst(1).Point().Life(0.1f, 0.12f).Size(1.2f, 1.3f)
                .Color(p.Hot).Fade(0.3f, 2, p.Hot, p.Core);

            // Dois anéis: um rápido e claro, outro mais lento
            FxShell fast = FxShell.Create(root, "Anel", FxMeshes.Quad, ring);
            fast.Life = 0.32f;
            fast.ScaleFrom = Vector3.one * 0.2f;
            fast.ScaleTo = Vector3.one * 2.15f;
            fast.Ease = 2.2f;
            fast.ColorFrom = p.Core * 0.8f;
            fast.ColorTo = new Color(p.Core.r, p.Core.g, p.Core.b, 0f);
            FxShell slow = FxShell.Create(root, "Anel_2", FxMeshes.Quad, ring);
            slow.transform.localPosition = Vector3.forward * 0.03f;
            slow.Delay = 0.05f;
            slow.Life = 0.55f;
            slow.ScaleFrom = Vector3.one * 0.3f;
            slow.ScaleTo = Vector3.one * 1.9f;
            slow.Ease = 3f;
            slow.ColorFrom = p.Core * 0.35f;
            slow.ColorTo = new Color(p.Rim.r, p.Rim.g, p.Rim.b, 0f);

            // Poeira correndo para fora rente ao chão (o efeito está virado para cima: o anel é o plano XY local)
            FxSystem.Create(root, "Poeira", smoke).Burst(26).Ring(0.15f).Speed(5f, 9f).Life(0.6f, 1.1f)
                .Size(0.5f, 0.9f).Grow(0.6f, 1.8f).Sheet(4).Drag(2.5f).Color(new Color(0.42f, 0.4f, 0.36f, 0.65f))
                .Fade(0.3f, 3);
            // Pedras que pulam em arco da beira e caem
            Material rock = FxMaterials.Solid("Choque_Pedra", FxTextures.Rock, new Color(0.5f, 0.48f, 0.45f));
            FxSystem.Create(root, "Pedras", rock).Burst(14).Ring(0.45f, 1f).Speed(1.5f, 3.5f).Velocity(Vector3.up * 4f)
               .Life(1f, 1.5f).Size(0.1f, 0.26f).Gravity(1.9f).Tumble(540f).Collide(0.25f, 0.15f, 0.5f)
                .Meshes(FxMeshes.Rocks).Detail();
            // Faíscas de energia no anel
            FxSystem.Create(root, "Faiscas", dot).Burst(30).Ring(0.2f).Speed(9f, 15f)
                .Velocity(Vector3.up * 1.5f).Life(0.25f, 0.5f).Size(0.05f, 0.09f).Drag(2f).Stretch(0.04f, 1f)
                .Color(p.Hot, p.Core).Fade(0.4f, 2, p.Hot, p.Core, p.Rim);

            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.LightColor = p.Core;
            effect.LightIntensity = 6f;
            effect.LightRange = 8f;
            effect.LightLife = 0.3f;
            effect.LightOffset = Vector3.forward * 0.6f;
            effect.ComputeDuration();
            return effect;
        }

        // ---------- faíscas ----------

        public static FxEffect Sparks(Vector3 point, Vector3 direction, FxPalette palette, int count = 14,
            float scale = 1f, bool world = false)
        {
            string key = $"Faiscas_{palette.Name}_{count}";
            return FxEffect.Play(key, root => BuildSparks(root, palette, count), point, direction, scale, world);
        }

        static FxEffect BuildSparks(Transform root, FxPalette p, int count)
        {
            Material dot = FxMaterials.Additive(FxTextures.Dot, 3);
            Material glow = FxMaterials.Additive(FxTextures.Glow, 5);
            FxSystem.Create(root, "Clarao", glow).Burst(1).Point().Life(0.07f, 0.08f).Size(1.1f, 1.2f)
                .Color(p.Hot).Fade(0.5f, 2, p.Hot, p.Core);
            FxSystem.Create(root, "Faiscas", dot).Burst(count).Cone(55f, 0.05f).Speed(6f, 15f).Life(0.2f, 0.55f)
                .Size(0.04f, 0.08f).Gravity(1.3f).Drag(1f).Stretch(0.06f, 1.2f).Collide(0.4f, 0.25f)
                .Color(p.Hot, p.Core).Fade(0.45f, 3, p.Hot, p.Core, p.Rim);
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.LightColor = p.Core;
            effect.LightIntensity = 3f;
            effect.LightRange = 4f;
            effect.LightLife = 0.1f;
            effect.ComputeDuration();
            return effect;
        }
    }
}
