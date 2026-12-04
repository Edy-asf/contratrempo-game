using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Monta o Resources/Codex (CodexCatalog) do Bestiário e do Arsenal: as criaturas das tabelas de spawn do
    // CombatBalance (na ordem em que aparecem), os chefes do CombatBalance.Bosses e as armas do catálogo, com a arma
    // inicial (Arma_Agulha). Roda sozinho depois de cada recompilação (só grava se algo mudou) e pelo menu. Descrições
    // e biomas já preenchidos no asset ficam como estão; os vazios recebem o texto padrão daqui.
    [InitializeOnLoad]
    public static class CodexBuilder
    {
        const string k_Path = "Assets/Icaro/Resources/Codex.asset";
        const string k_Starter = "Arma_Agulha";

        static readonly string[] k_BossBiomes = { "Bosque", "Arquipélago", "Picos acima das Nuvens", "Cratera" };

        static readonly Dictionary<string, string> k_Texts = new Dictionary<string, string>
        {
            ["Inimigo_Cascudo"] = "Esfera de vidro azul sobre quatro patas em foice, com energia girando dentro. " +
                "Persegue aos pulinhos e, de perto, agacha, brilha e salta em arco sobre onde você estava. " +
                "Continue se movendo ou fique acima do impacto.",
            ["Inimigo_Espinhento"] = "Planta carnívora que brota no alto das pedras. As pétalas se abrem e mostram o " +
                "miolo ciano antes de cada rajada de espinhos, que cruzam a arena inteira. Não sai do lugar: use a " +
                "cobertura ou derrube-a primeiro.",
            ["Inimigo_Predador"] = "Cervo magro de chifres de galho acesos. Abaixa a galhada, as listras do flanco " +
                "acendem e ele dispara em linha reta até onde você estava. Saia da linha antes da investida.",
            ["Inimigo_Vagante"] = "Robô explorador de uma missão anterior, tomado pela mata. Atira rajadas com o " +
                "braço-canhão e recua quando você se aproxima; quem se esconde dele recebe um morteiro de esporos por " +
                "cima da cobertura.",
            ["Inimigo_Zangao"] = "Mariposa de asas claras e abdômen âmbar aceso, sempre em bando. Circula de longe em " +
                "zigue-zague e dispara do ferrão. Frágil: um ou dois tiros bastam.",
            ["Inimigo_Golem"] = "Colosso de pedras angulosas que anda apoiado nos punhos. Mira um laser pelo núcleo " +
                "ciano do peito, trava a mira e dispara; de perto, esmurra o chão. Mude de lugar depois que a mira travar.",
            ["Inimigo_Broto"] = "Broto da mata de Kairós.",
            ["Inimigo_Carrapato"] = "Bicho pequeno de casca escura com lascas de cristal lilás nas costas, que vive nas " +
                "pedreiras. Vem em bando e corre para os veios quebrados para reacendê-los; sem veio, morde num bote " +
                "curto. Mate os que estão grudados num veio antes que ele volte a brilhar.",
            ["Inimigo_Roedor"] = "Toupeira gorda de mãos de cavar, com cristais lilás nas costas, que vive nas " +
                "pedreiras dos mineiros. Sai do chão perto de você, persegue sem parar e ergue as garras antes da " +
                "patada: saia da frente quando elas subirem.",
            ["Inimigo_GolemAnciao"] = "O mais velho dos golens da mina: pedra escura rachada pela luz lilás do núcleo " +
                "e cristal rompendo as costas. Desperta do chão quando o elevador de cristal está na metade da subida. " +
                "Além do laser e da pancada, bate o punho e faz brotar uma fileira de agulhas de cristal até você: " +
                "quando a trilha acender no chão, saia de lado. O elevador não basta; ele precisa cair.",
            ["Chefe_PeDeMusgo"] = "Gigante de musgo, caçador de emboscada do Bosque. Salta sobre a presa, agarra, " +
                "arremessa torrões e solta nuvens de esporos; na última fase some na névoa para dar o bote. Os " +
                "cogumelos do ombro são o ponto fraco.",
            ["Chefe_Sapo"] = "Sapo colossal de papo inflado e ácido na boca. Só se move aos saltos: chuva ácida, " +
                "bolhas teleguiadas, barrigadas com ondas e cuspidas em leque.",
            ["Chefe_Tribal"] = "Figura flutuante de pedra e luz, com máscara de fenda ciano e quatro braços segurando " +
                "anéis de runa. Varre a arena com feixes (pule os baixos, agache nos altos), solta espirais de " +
                "projéteis e se teleporta.",
            ["Chefe_Dragao"] = "Senhor da Cratera. Sopro de fogo em arco, chuva de meteoros, pisões com ondas e, " +
                "ferido, acelera ainda mais o tempo de Kairós.",
            ["Chefe_ReiFungo"] = "Colosso-cogumelo de chapéu magenta e pernas de micélio.",
        };

        static CodexBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                    Build(false);
            };
        }

        [MenuItem("Ícaro/Atualizar bestiário e arsenal", priority = 160)]
        static void BuildMenu()
        {
            Build(true);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<CodexCatalog>(k_Path);
        }

        public static void Build(bool log)
        {
            CombatBalance balance = CombatAssetsBuilder.Balance;
            WeaponCatalog weapons = WeaponAssetsBuilder.Catalog;
            if (!balance)
                return;

            var codex = AssetDatabase.LoadAssetAtPath<CodexCatalog>(k_Path);
            bool created = false;
            if (!codex)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Icaro/Resources"))
                    AssetDatabase.CreateFolder("Assets/Icaro", "Resources");
                codex = ScriptableObject.CreateInstance<CodexCatalog>();
                AssetDatabase.CreateAsset(codex, k_Path);
                created = true;
            }

            var old = new Dictionary<EnemyDefinition, CodexCatalog.Creature>();
            foreach (CodexCatalog.Creature creature in codex.Creatures)
            {
                if (creature.Definition && !old.ContainsKey(creature.Definition))
                    old[creature.Definition] = creature;
            }

            var list = new List<CodexCatalog.Creature>();
            var added = new HashSet<EnemyDefinition>();
            if (balance.SpawnTables != null)
            {
                foreach (CombatBalance.SpawnTable table in balance.SpawnTables)
                {
                    if (table == null || table.Weights == null)
                        continue;
                    string biome = BiomeOf(table);
                    foreach (CombatBalance.SpawnWeight weight in table.Weights)
                    {
                        if (weight == null || !weight.Enemy || weight.Weight <= 0f || !added.Add(weight.Enemy))
                            continue;
                        list.Add(Entry(old, weight.Enemy, false, biome));
                    }
                }
            }

            // Os que só surgem por um objetivo de sala (fora das tabelas)
            CarrapatoDefinition tick = CombatAssetsBuilder.Carrapato;
            if (tick && added.Add(tick))
                list.Add(Entry(old, tick, false, "Bosque"));
            RoedorDefinition mole = CombatAssetsBuilder.Roedor;
            if (mole && added.Add(mole))
                list.Add(Entry(old, mole, false, "Bosque"));
            GolemDefinition elder = CombatAssetsBuilder.GolemAnciao;
            if (elder && added.Add(elder))
                list.Add(Entry(old, elder, true, "Bosque"));

            if (balance.Bosses != null)
            {
                for (int i = 0; i < balance.Bosses.Length; i++)
                {
                    EnemyDefinition boss = balance.Bosses[i];
                    if (!boss || !added.Add(boss))
                        continue;
                    list.Add(Entry(old, boss, true, i < k_BossBiomes.Length ? k_BossBiomes[i] : ""));
                }
            }

            var weaponList = new List<WeaponDefinition>();
            WeaponDefinition starter = null;
            if (weapons)
            {
                foreach (WeaponDefinition weapon in weapons.Weapons)
                {
                    if (!weapon || weaponList.Contains(weapon))
                        continue;
                    weaponList.Add(weapon);
                    if (weapon.name == k_Starter)
                        starter = weapon;
                }
            }

            bool changed = created || !Same(codex, list, weaponList, starter);
            if (!changed)
            {
                if (log)
                    Debug.Log($"[Ícaro] Bestiário e arsenal já atualizados ({list.Count} criaturas, {weaponList.Count} armas).");
                return;
            }

            codex.Creatures = list;
            codex.Weapons = weaponList;
            codex.StarterWeapon = starter;
            EditorUtility.SetDirty(codex);
            AssetDatabase.SaveAssetIfDirty(codex);
            Debug.Log($"[Ícaro] Bestiário e arsenal atualizados: {list.Count} criaturas e {weaponList.Count} armas " +
                      $"({k_Path}).");
        }

        static CodexCatalog.Creature Entry(Dictionary<EnemyDefinition, CodexCatalog.Creature> old,
            EnemyDefinition definition, bool boss, string biome)
        {
            old.TryGetValue(definition, out CodexCatalog.Creature previous);
            var entry = new CodexCatalog.Creature
            {
                Definition = definition,
                Boss = boss,
                Biome = previous != null && !string.IsNullOrEmpty(previous.Biome) ? previous.Biome : biome,
                Description = previous != null && !string.IsNullOrEmpty(previous.Description)
                    ? previous.Description
                    : k_Texts.TryGetValue(definition.name, out string text) ? text : "",
            };
            EnemySpriteView view = definition.Prefab ? definition.Prefab.GetComponentInChildren<EnemySpriteView>(true) : null;
            entry.Sprite = view ? view.Set : previous?.Sprite;
            return entry;
        }

        // "Bosque 1-3" → "Bosque"; nome desconhecido, pela faixa de salas
        static string BiomeOf(CombatBalance.SpawnTable table)
        {
            string name = table.Name ?? "";
            int space = name.IndexOf(' ');
            string first = space > 0 ? name.Substring(0, space) : name;
            // As tabelas ainda têm os nomes do mapa antigo (o Charco virou o Arquipélago e as Ruínas, os Picos)
            switch (first)
            {
                case "Bosque": return "Bosque";
                case "Charco": return "Arquipélago";
                case "Ruínas": return "Picos acima das Nuvens";
                case "Cratera": return "Cratera";
            }
            return table.FromRoom <= 8 ? "Bosque" : table.FromRoom <= 16 ? "Arquipélago" : "Picos acima das Nuvens";
        }

        static bool Same(CodexCatalog codex, List<CodexCatalog.Creature> list, List<WeaponDefinition> weapons,
            WeaponDefinition starter)
        {
            if (codex.StarterWeapon != starter || codex.Creatures.Count != list.Count ||
                codex.Weapons.Count != weapons.Count)
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                CodexCatalog.Creature a = codex.Creatures[i], b = list[i];
                if (a.Definition != b.Definition || a.Boss != b.Boss || a.Biome != b.Biome ||
                    a.Description != b.Description || a.Sprite != b.Sprite)
                    return false;
            }
            for (int i = 0; i < weapons.Count; i++)
            {
                if (codex.Weapons[i] != weapons[i])
                    return false;
            }
            return true;
        }

        [MenuItem("Ícaro/Teste: perfil com tudo descoberto", priority = 161)]
        static void UnlockAll() => PlayerProfile.UnlockAll(AssetDatabase.LoadAssetAtPath<CodexCatalog>(k_Path));

        [MenuItem("Ícaro/Teste: apagar o perfil", priority = 162)]
        static void ResetProfile()
        {
            if (EditorUtility.DisplayDialog("Apagar o perfil",
                    "Esquecer todos os inimigos vistos, os abates e as armas compradas?", "Apagar", "Cancelar"))
                PlayerProfile.ResetAll();
        }
    }
}
