using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Icaro
{
    // Menus dos diálogos: ajustes, criação das conversas da história (Design/Historia_Ate_Agora.txt) e atalhos de teste
    // em Play (um NPC na frente do jogador, dar ou tirar o tradutor).
    public static class DialogueMenu
    {
        const string Folder = "Assets/Icaro/Balance/Dialogos";

        [MenuItem("Ícaro/Ajustes dos diálogos", priority = 63)]
        static void Select()
        {
            DialogueSettings settings = DialogueSettings.CreateAsset();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        // Versão da história dos rascunhos: subir este número reescreve, uma vez, os diálogos de k_Rewrite com o texto
        // daqui (história nova de 2026-11-15). Os outros diálogos que já existem nunca são sobrescritos.
        const int k_StoryVersion = 2;
        const string k_StoryVersionPref = "Icaro.Dialogos.VersaoHistoria";

        static readonly HashSet<string> k_Rewrite = new HashSet<string>
        {
            "Dialogo_Peregrino", "Dialogo_Meton", "Dialogo_Oren",
        };

        [InitializeOnLoadMethod]
        static void AutoSync()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                string key = k_StoryVersionPref + "." + Application.dataPath.GetHashCode();
                if (EditorPrefs.GetInt(key, 0) >= k_StoryVersion)
                    return;
                Sync(true);
                EditorPrefs.SetInt(key, k_StoryVersion);
            };
        }

        // Cria só as que faltam: um asset que já existe (talvez editado à mão) nunca é sobrescrito
        [MenuItem("Ícaro/Diálogos/Criar diálogos de rascunho", priority = 64)]
        static void CreateDrafts() => Sync(false);

        // Reescreve os diálogos da história atual com o texto daqui (perde edições feitas à mão neles)
        [MenuItem("Ícaro/Diálogos/Reescrever diálogos com a história atual", priority = 65)]
        static void RewriteDrafts()
        {
            if (EditorUtility.DisplayDialog("Reescrever diálogos",
                    "Trocar o texto do Peregrino, do Méton e do Oren pelo da história atual? Edições feitas à mão neles " +
                    "se perdem.", "Reescrever", "Cancelar"))
                Sync(true);
        }

        static void Sync(bool rewrite)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                Directory.CreateDirectory(Folder);
                AssetDatabase.Refresh();
            }

            int created = 0, rewritten = 0;
            foreach (KeyValuePair<string, DialogueDefinition> draft in Drafts())
            {
                string path = $"{Folder}/{draft.Key}.asset";
                draft.Value.name = draft.Key;
                var existing = AssetDatabase.LoadAssetAtPath<DialogueDefinition>(path);
                if (existing)
                {
                    if (rewrite && k_Rewrite.Contains(draft.Key))
                    {
                        // Mesmo asset (as referências continuam valendo), texto novo
                        EditorUtility.CopySerialized(draft.Value, existing);
                        existing.name = draft.Key;
                        EditorUtility.SetDirty(existing);
                        rewritten++;
                    }
                    Object.DestroyImmediate(draft.Value);
                    continue;
                }
                AssetDatabase.CreateAsset(draft.Value, path);
                created++;
            }

            // As falas do Méton repetem com a conversa curta dele
            foreach (var visit in k_MetonVisits)
                Link(visit.Key, "Dialogo_Meton_Repete");

            // A apresentação e as falas por encontro vão para as fichas de loja
            var meton = AssetDatabase.LoadAssetAtPath<DialogueDefinition>($"{Folder}/Dialogo_Meton.asset");
            foreach (string guid in AssetDatabase.FindAssets("t:ShopSettings"))
            {
                var shop = AssetDatabase.LoadAssetAtPath<ShopSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (!shop)
                    continue;
                if (meton && !shop.MerchantDialogue)
                    shop.MerchantDialogue = meton;
                foreach (var visit in k_MetonVisits)
                {
                    var dialogue = AssetDatabase.LoadAssetAtPath<DialogueDefinition>($"{Folder}/{visit.Key}.asset");
                    if (!dialogue || shop.MerchantVisits.Exists(v => v != null && v.Dialogue == dialogue))
                        continue;
                    shop.MerchantVisits.Add(new ShopSettings.MerchantVisit
                    {
                        Room = visit.Room, BossBiome = visit.BossBiome, Key = visit.Spot, Dialogue = dialogue,
                    });
                }
                EditorUtility.SetDirty(shop);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Ícaro: diálogos em {Folder}: {created} criado(s), {rewritten} reescrito(s) com a história atual.");
        }

        static void Link(string main, string repeat)
        {
            var a = AssetDatabase.LoadAssetAtPath<DialogueDefinition>($"{Folder}/{main}.asset");
            var b = AssetDatabase.LoadAssetAtPath<DialogueDefinition>($"{Folder}/{repeat}.asset");
            if (a && b && !a.Repeat)
            {
                a.Repeat = b;
                EditorUtility.SetDirty(a);
            }
        }

        // Em Play: um NPC a 4 m na frente do jogador, com a conversa do Peregrino (o asset, ou o rascunho em memória)
        [MenuItem("Ícaro/Teste: NPC na frente", priority = 66)]
        static void SpawnNpc() => SpawnTestNpc("Peregrino", "Dialogo_Peregrino");

        // Em Play: o Condutor (anão cego da Casa de Máquinas) na frente do jogador, com a conversa dele
        [MenuItem("Ícaro/Teste: Condutor na frente", priority = 66)]
        static void SpawnConductor() => SpawnTestNpc("Condutor", "Dialogo_Condutor");

        static void SpawnTestNpc(string art, string dialogueName)
        {
            if (!BossTarget.Exists)
            {
                Debug.LogWarning("Ícaro: entre em Play com o jogador na cena.");
                return;
            }

            Transform player = BossTarget.Player.transform;
            Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
            Vector3 point = player.position + forward * 4f;
            if (Physics.Raycast(point + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
                point = hit.point;

            DialogueDefinition dialogue = AssetDatabase.LoadAssetAtPath<DialogueDefinition>($"{Folder}/{dialogueName}.asset");
            if (!dialogue)
                dialogue = Drafts()[dialogueName];

            var go = new GameObject("NPC_Teste_" + art);
            go.transform.position = point;
            go.transform.rotation = Quaternion.LookRotation(-forward, Vector3.up);
            var npc = go.AddComponent<DialogueNpc>();
            npc.Dialogue = dialogue;
            npc.Art = art;
            Selection.activeGameObject = go;
            Debug.Log($"Ícaro: NPC de teste criado (G para conversar). Tradutor: {(PlayerTranslator.Owned ? "sim" : "não")}.");
        }

        // Em Play: o Méton aparece na frente do jogador, como depois de uma sala
        [MenuItem("Ícaro/Teste: Méton na frente", priority = 67)]
        static void SpawnMerchant()
        {
            if (!BossTarget.Exists)
            {
                Debug.LogWarning("Ícaro: entre em Play com o jogador na cena.");
                return;
            }
            MerchantNpc merchant = MerchantNpc.SpawnNearPlayer();
            if (merchant)
                Selection.activeGameObject = merchant.gameObject;
        }

        [MenuItem("Ícaro/Teste: dar ou tirar o tradutor", priority = 68)]
        static void ToggleTranslator()
        {
            PlayerTranslator translator = PlayerTranslator.Instance;
            if (!translator)
            {
                Debug.LogWarning("Ícaro: entre em Play com o jogador na cena.");
                return;
            }
            translator.Set(!PlayerTranslator.Owned);
            Debug.Log($"Ícaro: tradutor {(PlayerTranslator.Owned ? "dado" : "tirado")}.");
        }

        [MenuItem("Ícaro/Teste: NPC na frente", true)]
        [MenuItem("Ícaro/Teste: Méton na frente", true)]
        [MenuItem("Ícaro/Teste: dar ou tirar o tradutor", true)]
        static bool InPlay() => Application.isPlaying;

        // ---------- Conversas (história nova de 2026-11-15, Design/Historia_Ate_Agora.txt) ----------

        // Falas do Méton por encontro (a apresentação, Dialogo_Meton, toca primeiro, na primeira conversa entendida)
        static readonly (string Key, int Room, int BossBiome, string Spot)[] k_MetonVisits =
        {
            ("Dialogo_Meton", 3, -1, null),
            ("Dialogo_Meton_Fauna", 6, -1, null),
            ("Dialogo_Meton_PeDeMusgo", 0, 0, null),
            ("Dialogo_Meton_Comercio", 11, -1, null),
            ("Dialogo_Meton_Universo", 14, -1, null),
            ("Dialogo_Meton_Chefe2", 0, 1, null),
            ("Dialogo_Meton_Picos", 0, -1, "picos"),
            ("Dialogo_Meton_Basilica", 0, -1, "basilica"),
        };

        static Dictionary<string, DialogueDefinition> Drafts()
        {
            var lilac = new Color(0.72f, 0.55f, 1f);
            var amber = new Color(1f, 0.74f, 0.35f);
            var cyan = new Color(0.5f, 0.92f, 1f);
            var steel = new Color(0.75f, 0.82f, 0.9f);
            var ember = new Color(1f, 0.55f, 0.32f);

            return new Dictionary<string, DialogueDefinition>
            {
                // Antigo trabalhador das docas, na beira do mar que engoliu a capital (Arquipélago)
                ["Dialogo_Peregrino"] = Make("O Peregrino", lilac, true,
                    N("", "Passos sem fôlego. Placas de ferro, engrenagens, e esse maldito cristal. O que é você, robô estranho? Como consegue se mover com o tempo congelado?"),
                    N("", "Com certeza não precisou respirar a poeira das minas da floresta todos os dias. O pó do cristal nos prometeu o futuro... mas só grudou nas nossas veias."),
                    N("", "Quando a onda de choque varreu tudo, a mutação tentou nos devorar, mas o cristal no nosso sangue não deixou. Achamos que era uma bênção."),
                    N("", "Nós não fomos salvos, fomos esquecidos. Uma âncora de carne que a morte se recusa a afundar... presos na beira desse túmulo de água para sempre."),
                    N("", "(Ele levanta a mão devagar e aponta, apático, para a neblina espessa no horizonte, muito além das águas.)",
                        next: "", evt: "apontar_portoes"),
                    N("", "A maré levou tudo. As docas, as casas, a nossa dignidade. Tudo desabou... exceto uma coisa."),
                    N("", "Lá longe, no fim desse caminho despedaçado... os Grandes Portões continuam de pé. Intocados. A única estrutura desta maldita cidade que sobreviveu à catástrofe."),
                    N("", "A passagem direta para o epicentro da anomalia, ainda escancarada. Irônico, não? A única coisa que se recusou a afundar... foi a porta para o nosso inferno.", next: "fim")),

                // Um dos cientistas do Artefato, olhando Archen Kaedra de longe (Vilas do Alto)
                ["Dialogo_Arquiteto"] = Make("O Arquiteto", steel, true,
                    N("", "O que é isso? Esse zumbido constante... O núcleo perfeitamente estabilizado. O som que passamos a vida inteira tentando alcançar nas fornalhas, e nunca conseguimos."),
                    N("", "Uma carcaça forjada para não sentir. Essas linhas nas suas juntas... a matriz de dispersão de calor... São os diagramas da minha juventude."),
                    N("", "Mas tão refinados... tão distantes do nosso metal rústico."),
                    N("", "Então... se for o que estou pensando, os que fugiram realmente não nos esqueceram no vazio."),
                    N("", "Olhe para lá. Archen Kaedra. O cume da nossa arrogância. Nós achamos que poderíamos prender a eternidade dentro de um artefato de cristal para curar o sol."),
                    N("", "Nós rasgamos a malha do tempo... e aquilo que rastejou pela fenda agora ocupa o nosso altar."),
                    N("", "O caminho para o topo ainda existe, máquina. A ponte para o nosso maior pecado está aberta. Suba... e entregue a misericórdia que nós não fomos dignos de forjar.", next: "fim")),

                // Operário cego da Casa de Máquinas (Vilas do Alto)
                ["Dialogo_Condutor"] = Make("O Condutor", ember, true,
                    N("", "Quem está aí...? O que é esse som? E esse zumbido..."),
                    N("", "Não... não há fome no seu caminhar. Você não é uma daquelas aberrações famintas."),
                    N("", "Não sei que coisa você é, ou como consegue andar enquanto o resto do mundo engasga no próprio tempo. Mas o som do seu motor é limpo. Calmo. Diferente do gemido agonizante das minhas fornalhas."),
                    N("", "Antes de o céu rachar, a fumaça do cristal puro já havia derretido os meus olhos. Eu achei que minha vida tinha acabado naquela escuridão."),
                    N("", "Que ingênuo... Foi aquela mesma fuligem incrustada na minha carne que me impediu de virar pó ou fera quando a onda atingiu."),
                    N("", "Essas máquinas que suportam a cidade continuam ligadas e funcionando porque são burras demais para perceber que todos morreram."),
                    N("", "E eu continuo aqui, ouvindo o mesmo ranger há eras. Sem ver o sol, sem sentir o frio, sem poder fechar os olhos para dormir."),
                    N("", "Não me importo com o que você veio fazer aqui em cima, estranho de metal. Se houver qualquer chance de o relógio voltar a correr... de essa prisão finalmente se desfazer..."),
                    N("", "Eu só quero que o silêncio chegue. Eu só quero poder apodrecer em paz.", next: "fim")),

                // O sineiro do Bairro Voador: a fala acaba nele virando o boss secreto (evento "chefe_secreto")
                ["Dialogo_Oren"] = Make("Oren, o sineiro", cyan, true,
                    N("", "Ei... aí na névoa. Não dê mais nenhum passo... por favor."),
                    N("", "(Ele respira com dificuldade, o som dos pulmões lembrando vidro moído. Ergue o rosto pálido para a silhueta metálica, mas a visão já está turva demais para entender o que você é.)"),
                    N("", "Uma sombra de ferro... Você não veio das profundezas, veio? Não tem a fome deles nos olhos."),
                    N("", "Escute... eu sou Oren. Eu tocava o sino da torre antes de o céu partir. Eu juro... eu tentei me manter inteiro."),
                    N("", "(Oren solta um gemido abafado e cai de joelhos, agarrando o peito com a mão humana que lhe resta. Veias escuras e cristalinas pulsam violentamente no pescoço.)"),
                    N("", "O pó lá de baixo não chegou forte o bastante no campanário. Foi o suficiente para me manter acordado por eras... mas não para parar a podridão."),
                    N("", "Ela foi subindo... devagar... devorando meus ossos por dentro enquanto eu só podia assistir."),
                    N("", "(Ele ergue os olhos lacrimejantes para você, a voz falhando entre a súplica e o terror.)"),
                    N("", "Eu segurei a porta. Eu tranquei o sino para não chamar as coisas lá de baixo. Mas o som... o badalar não sai da minha cabeça. Está rachando o meu crânio..."),
                    N("", "(Um estalo seco de ossos ecoa no pátio. O manto rasga quando o braço de Oren cresce, deformado, fundindo-se aos destroços de metal e pedra em volta.)"),
                    N("", "Saia... corra enquanto ainda resta algo de mim... antes que eu... ARGH!", next: "fim", evt: "chefe_secreto")),

                // Méton: a apresentação (primeiro encontro, sala 3, depois de comprar a Matriz de Idioma Morto)
                ["Dialogo_Meton"] = Meton(amber,
                    "Ah, excelente! Consegue processar o que eu digo agora? Eu imaginei que precisaria disso.",
                    "Faz milênios que os seus criadores fugiram daqui. É natural que tenham esquecido a própria língua com o passar das eras, trocando poesia por códigos frios.",
                    "Mas onde estão os meus modos? Méton, mercador de instantes. Eu não acredito em coincidências. Eu as vendo.",
                    "Bem-vindo de volta ao lar dos seus ancestrais, máquina. Só não se preocupe com a saudade. Preocupe-se com os preços... eles sobem com a pressa do mundo, então compre cedo."),

                ["Dialogo_Meton_Repete"] = Wordless(Make("Méton", amber, true,
                    N("", "De volta! Eu sabia. Bem, eu sempre sei.",
                        C("Mostre o que tem.", "fim", "abrir_loja"),
                        C("Depois.", "fim")))),

                ["Dialogo_Meton_Fauna"] = Meton(amber,
                    "A fauna local anda com um apetite insaciável ultimamente, não acha? É o que acontece quando o seu relógio biológico está acelerado... a fome vem junto.",
                    "Você deve estar feliz por não ter estômago orgânico e nem se importar com milênios passando. Eu te venderia um repelente, mas balas parecem fazer mais o seu estilo."),

                ["Dialogo_Meton_PeDeMusgo"] = Meton(amber,
                    "Uma poda bem agressiva, eu diria. Sabe, a última vez que alguém neste planeta tentou usar tanta energia para resolver um problema, a conta saiu caríssima e o mundo quebrou.",
                    "Ainda bem que a sua violência é tão... pragmática. E extremamente lucrativa para mim. Vai uma melhoria aí?"),

                ["Dialogo_Meton_Comercio"] = Meton(amber,
                    "Cuidado com a ferrugem, amigo robô. Há milhares de anos, este lugar era o melhor ponto de comércio de cristal do planeta. Depois, a maré... perdeu a noção dos limites.",
                    "Belas pedras, aliás, essas do seu núcleo. Eu conheço pedras boas quando as vejo. Pena que os antigos donos daqui não souberam a hora de parar de usá-las."),

                ["Dialogo_Meton_Universo"] = Meton(amber,
                    "Dizem que a bolha de tempo daqui finalmente alcançou o resto do universo e os dias da sua galáxia estão contados. Uma pena.",
                    "Finais de mundo são péssimos para a cadeia de suprimentos, mas excelentes para queimar estoques! O desespero de uma raça que demorou milênios para perceber o erro é, sem dúvida, o meu melhor cliente."),

                ["Dialogo_Meton_Chefe2"] = Meton(amber,
                    "Você continua atirando e o cenário continua quebrando. Uma sinfonia adorável!",
                    "Dizem que a sabedoria vem com as eras, mas ver você trabalhando me convence de que a força bruta rende muito mais Cronitas. Vamos gastar um pouco delas?"),

                ["Dialogo_Meton_Picos"] = Meton(amber,
                    "Ah, o ar rarefeito! Foi bem aqui em cima que os antigos donos da casa se trancaram para brincar de relojoeiros.",
                    "Sabe qual é o problema de tentar segurar os ponteiros na marra? Quando o relógio quebra, as peças cortam para todo lado.",
                    "E aí eles fogem, deixam a poeira baixar por milênios e mandam você para limpar a bagunça."),

                ["Dialogo_Meton_Basilica"] = Meton(amber,
                    "O anfitrião que mora ali na frente não tem um bom histórico de receber visitas. Eu recomendo fortemente que gaste tudo o que tem agora.",
                    "Se você virar sucata lá dentro, o dinheiro acaba. Se você resolver o problema, eu não preciso te dar troco. É o que chamamos de negócio sem riscos!"),
            };
        }

        // Uma fala do Méton: as linhas em sequência e, na última, abrir a loja ou deixar para depois; sem o tradutor,
        // apontar para a mochila
        static DialogueDefinition Meton(Color color, params string[] lines)
        {
            var nodes = new List<DialogueNode>();
            for (int i = 0; i < lines.Length - 1; i++)
                nodes.Add(N("", lines[i]));
            nodes.Add(N("", lines[lines.Length - 1], C("Mostre o que tem.", "fim", "abrir_loja"), C("Depois.", "fim")));
            return Wordless(Make("Méton", color, true, nodes.ToArray()));
        }

        // Mercante: sem o tradutor, apontar para a mochila abre a loja
        static DialogueDefinition Wordless(DialogueDefinition d)
        {
            d.WithoutTranslator = new List<DialogueChoice> { C("(Apontar para a mochila)", "fim", "abrir_loja") };
            return d;
        }

        static DialogueDefinition Make(string speaker, Color color, bool needsTranslator, params DialogueNode[] nodes)
        {
            var d = ScriptableObject.CreateInstance<DialogueDefinition>();
            d.Speaker = speaker;
            d.SpeakerColor = color;
            d.IgnoreWithoutTranslator = needsTranslator;
            d.Nodes = new List<DialogueNode>(nodes);
            return d;
        }

        static DialogueNode N(string id, string text, params DialogueChoice[] choices) =>
            new DialogueNode { Id = id, Text = text, Choices = new List<DialogueChoice>(choices) };

        static DialogueNode N(string id, string text, string next, string evt = null) =>
            new DialogueNode { Id = id, Text = text, Next = next, Event = evt };

        static DialogueChoice C(string label, string next, string evt = null) =>
            new DialogueChoice { Label = label, Next = next, Event = evt };
    }
}
