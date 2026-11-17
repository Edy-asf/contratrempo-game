using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Icaro.EditorTools
{
    // Ajuste fino à mão do cenário gerado. Vale para QUALQUER objeto da cena (pedido do usuário em 2026-11-14, depois
    // que uma hora de ajustes em filhos, malhas juntas, montanhas e cópias se perdeu ao gerar de novo):
    // - Peças marcadas (GeneratedPiece: kit do Blender, construções, montanhas e rochas soltas, blocos, árvores e moitas):
    //   chave estável (modelo + posição gerada em passos de 5 cm, + "#n" quando repete), pose no mundo (ou na raiz da
    //   região, nas regiões que andam).
    // - Todo o resto (filhos das peças, malhas juntas, luzes, salas, o jogador...): referência estável pelo caminho
    //   ("~/Picos/Ruinas/Ruinas_3_4", "@<chave da peça>/Malha"; nomes repetidos ganham "#n"; o que nasce depois dos
    //   ajustes, "~1.n" / "~2.n"). Depois de cada geração fica um retrato (UserSettings/Icaro) com a identidade de cada
    //   objeto no arquivo da cena (GlobalObjectId) e a pose; o salvamento compara a cena com ele.
    // - Cópias (Ctrl+D, Ctrl+C/V) de qualquer coisa e prefabs arrastados do Project: recriados a cada geração
    //   (clone do objeto de origem já gerado, ou o prefab).
    // Regiões (2026-11-16): cada gerador é uma região (GeneratedPieceIndex com o Scope) e uma cena pode ter várias (a
    // Via: Bosque, desfiladeiro e Arquipélago). A região que cobre a cena (Picos, Bosque) dá referências a partir da
    // cena; as outras (RootRelative: Arquipélago, desfiladeiro), a partir da própria raiz, para valer em cenas
    // diferentes. Os ajustes do Bosque valem no Bosque.unity e na Via (as duas montam o Bosque igual, no mesmo lugar).
    // A geração salva os ajustes sozinha antes de apagar a cena (AutoSave) e guarda cópias do asset (Backups).
    // Nada disto gasta sorteios do gerador: as outras peças nascem iguais.
    public static class ManualAdjustmentsTool
    {
        sealed class Session
        {
            public string Scope;
            public bool RootRelative;
            public readonly List<(GameObject Go, string Model)> Pending = new List<(GameObject, string)>();
            public readonly Dictionary<Transform, string> RefOf = new Dictionary<Transform, string>();
            public readonly Dictionary<string, Transform> ByRef = new Dictionary<string, Transform>();
            public readonly List<ManualAdjustments.Entry> Waiting = new List<ManualAdjustments.Entry>();   // objeto ainda não nasceu
            public Transform Root;
            public Scene Scene;
            public GeneratedPieceIndex Index;
            public System.Func<string, string, Transform, GameObject> Place;
            public int Generic, GenericDeleted, Clones, Missing;
            public string Generation;
        }

        static readonly List<Session> s_Sessions = new List<Session>();
        static Session s_Current;
        static bool s_Adding;

        const string k_CloneTag = "@clone:", k_AssetTag = "@asset:";

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        static string SnapshotFolder => Path.Combine(ProjectRoot, "UserSettings", "Icaro");
        static string BackupFolder => Path.Combine(ProjectRoot, "UserSettings", "Icaro", "Backups");

        // Um retrato por região e cena (o Bosque tem um no Bosque.unity e outro na Via); o nome antigo, só da região, é
        // lido quando o novo ainda não existe
        static string SnapshotPath(string scope, string scenePath) =>
            Path.Combine(SnapshotFolder, $"AjustesGerados_{scope}@{Path.GetFileNameWithoutExtension(scenePath)}.json");

        static string LegacySnapshotPath(string scope) => Path.Combine(SnapshotFolder, $"AjustesGerados_{scope}.json");

        // Começa uma região na geração em curso (pode haver várias: a última começada recebe as peças registradas)
        public static void Begin(string scope, bool rootRelative = false)
        {
            s_Current = new Session
            {
                Scope = scope,
                RootRelative = rootRelative,
                Generation = System.Guid.NewGuid().ToString("N"),
            };
            s_Sessions.Add(s_Current);
        }

        public static void End()
        {
            s_Sessions.Clear();
            s_Current = null;
        }

        // Só as peças do kit (AR_ e PR_) destas pastas são recriadas pelo 'place' (com os materiais do bioma)
        static readonly string[] k_KitFolders =
        {
            IcaroAssetUtility.Root + "/Models/Picos/BairroVoador/",
            IcaroAssetUtility.Root + "/Models/Picos/VilasDoAlto/",
            IcaroAssetUtility.Root + "/Models/Picos/PonteDoReino/",
        };

        public static void Register(GameObject go, string model)
        {
            if (s_Current != null && go && !s_Adding)
                s_Current.Pending.Add((go, model));
        }

        static int Step(float v) => Mathf.RoundToInt(v * 20f);
        static bool IsGeneric(string key) => key.StartsWith("~") || key.StartsWith("@");

        // Nome do objeto na referência: na Via as malhas do Bosque levam o prefixo "Via_Bosque"; sem ele, as
        // referências do Bosque são as mesmas nas duas cenas
        static string RefName(string scope, string name) =>
            scope == "Bosque" && name.StartsWith("Via_Bosque") ? name.Substring(4) : name;

        // ---------- regiões ----------

        // Raiz de região mais próxima acima (ou o próprio objeto)
        static GeneratedPieceIndex NearestIndex(Transform t)
        {
            for (; t; t = t.parent)
            {
                var index = t.GetComponent<GeneratedPieceIndex>();
                if (index)
                    return index;
            }
            return null;
        }

        // A região do objeto: a raiz mais próxima acima dele; fora de todas, a região que cobre a cena (se houver)
        static GeneratedPieceIndex RegionOf(Transform t, IList<GeneratedPieceIndex> sceneIndices)
        {
            GeneratedPieceIndex index = NearestIndex(t);
            if (index)
                return index;
            return sceneIndices.FirstOrDefault(i => !i.RootRelative && i.gameObject.scene == t.gameObject.scene);
        }

        // Outra região começa aqui: a descida para (o objeto e os filhos são dela)
        static bool OtherRegion(Transform t, string scope)
        {
            var index = t.GetComponent<GeneratedPieceIndex>();
            return index && index.Scope != scope;
        }

        static Vector3 ToRegion(Transform root, bool rel, Vector3 world) => rel && root ? root.InverseTransformPoint(world) : world;
        static Quaternion ToRegion(Transform root, bool rel, Quaternion world) =>
            rel && root ? Quaternion.Inverse(root.rotation) * world : world;
        static Vector3 FromRegion(Transform root, bool rel, Vector3 p) => rel && root ? root.TransformPoint(p) : p;
        static Quaternion FromRegion(Transform root, bool rel, Quaternion r) => rel && root ? root.rotation * r : r;

        // ---------- referências estáveis ----------

        // Dá referência a todo objeto da região ainda sem uma, de cima para baixo, na ordem dos irmãos. 'tier' 0 = o que
        // a geração pôs antes dos ajustes ("nome", "nome#1"...); 1 e 2 = o que nasce depois ("nome~1.0"...), para nunca
        // colidir com as de antes
        static void AssignRefs(Scene scene, string scope, Transform root, bool rel, int tier,
            Dictionary<Transform, string> refOf, Dictionary<string, Transform> byRef)
        {
            var counts = new Dictionary<string, int>();
            if (rel)
            {
                if (!root)
                    return;
                refOf[root] = "~";
                byRef["~"] = root;
                foreach (Transform child in root)
                    AssignNode(child, "~", scope, tier, counts, refOf, byRef);
                return;
            }
            foreach (GameObject go in scene.GetRootGameObjects())
                AssignNode(go.transform, "~", scope, tier, counts, refOf, byRef);
        }

        static void AssignUnder(Transform t, string tRef, string scope, int tier, Dictionary<Transform, string> refOf,
            Dictionary<string, Transform> byRef)
        {
            var counts = new Dictionary<string, int>();
            foreach (Transform child in t)
                AssignNode(child, tRef, scope, tier, counts, refOf, byRef);
        }

        static void AssignNode(Transform t, string parentRef, string scope, int tier, Dictionary<string, int> siblingCounts,
            Dictionary<Transform, string> refOf, Dictionary<string, Transform> byRef)
        {
            if (t.hideFlags != HideFlags.None || OtherRegion(t, scope))
                return;
            if (!refOf.TryGetValue(t, out string myRef))
            {
                var piece = t.GetComponent<GeneratedPiece>();
                if (piece && !string.IsNullOrEmpty(piece.Key))
                    myRef = "@" + piece.Key;
                else
                {
                    string name = RefName(scope, t.name);
                    siblingCounts.TryGetValue(name, out int n);
                    siblingCounts[name] = n + 1;
                    string seg = tier == 0 ? (n == 0 ? name : $"{name}#{n}") : $"{name}~{tier}.{n}";
                    myRef = $"{parentRef}/{seg}";
                }
                if (byRef.ContainsKey(myRef))
                    return;   // chave repetida (não acontece numa geração): fica sem referência
                refOf[t] = myRef;
                byRef[myRef] = t;
            }
            AssignUnder(t, myRef, scope, tier, refOf, byRef);
        }

        static Transform Resolve(Session s, string reference, out bool sceneRoot)
        {
            sceneRoot = reference == "/";
            if (sceneRoot || string.IsNullOrEmpty(reference))
                return null;
            return s.ByRef.TryGetValue(reference, out Transform t) && t ? t : null;
        }

        // ---------- na geração ----------

        // Aplica os ajustes da região começada por último. 'root' é a raiz dela (recebe o índice); 'place' põe uma peça
        // do kit (modelo, pasta, pai) com os materiais do bioma; a pose vem depois
        public static void Apply(Transform root, System.Func<string, string, Transform, GameObject> place)
        {
            Session s = s_Current;
            if (s == null)
                return;
            s.Root = root;
            s.Scene = root.gameObject.scene;
            s.Place = place;
            bool rel = s.RootRelative;

            var counts = new Dictionary<string, int>();
            var pieces = new List<GeneratedPiece>();
            foreach (var (go, model) in s.Pending)
            {
                if (!go)
                    continue;
                Transform t = go.transform;
                Vector3 p = ToRegion(root, rel, t.position);
                string baseKey = $"{model}@{Step(p.x)},{Step(p.y)},{Step(p.z)}";
                counts.TryGetValue(baseKey, out int n);
                counts[baseKey] = n + 1;
                var piece = go.AddComponent<GeneratedPiece>();
                piece.Key = n == 0 ? baseKey : $"{baseKey}#{n}";
                piece.Model = model;
                piece.RegionSpace = rel;
                piece.GeneratedPosition = p;
                piece.GeneratedRotation = ToRegion(root, rel, t.rotation);
                piece.GeneratedScale = t.localScale;
                pieces.Add(piece);
            }
            s.Pending.Clear();

            var index = root.gameObject.GetComponent<GeneratedPieceIndex>();
            if (!index)
                index = root.gameObject.AddComponent<GeneratedPieceIndex>();
            index.Scope = s.Scope;
            index.Keys = pieces.Select(x => x.Key).ToList();
            index.Generation = s.Generation;
            index.RootRelative = rel;
            s.Index = index;

            // Referência de cada objeto da região como a geração o pôs (antes de qualquer ajuste)
            AssignRefs(s.Scene, s.Scope, root, rel, 0, s.RefOf, s.ByRef);

            int moved = 0, hidden = 0, deleted = 0, added = 0;
            ManualAdjustments data = ManualAdjustments.Load(false);
            if (data)
            {
                Dictionary<string, ManualAdjustments.Entry> map = data.ForScope(s.Scope);
                var used = new HashSet<string>();
                var toDelete = new List<GameObject>();
                // Pais antes dos filhos: o filho sem ajuste acompanha o pai, o com ajuste fica onde foi salvo
                foreach (GeneratedPiece piece in pieces.OrderBy(Depth))
                {
                    if (!map.TryGetValue(piece.Key, out ManualAdjustments.Entry e))
                        continue;
                    used.Add(piece.Key);
                    if (e.Deleted)
                    {
                        toDelete.Add(piece.gameObject);
                        continue;
                    }
                    piece.transform.SetPositionAndRotation(FromRegion(root, rel, e.Position), FromRegion(root, rel, e.Rotation));
                    piece.transform.localScale = e.Scale;
                    moved++;
                    if (e.Hidden)
                    {
                        piece.gameObject.SetActive(false);
                        hidden++;
                    }
                }

                foreach (GameObject go in toDelete)
                    if (go)
                    {
                        // A chave fica no índice: o salvamento vê que ela falta e a mantém apagada
                        Object.DestroyImmediate(go);
                        deleted++;
                    }

                // Peças do kit e blocos adicionados à mão: recriados com os materiais do bioma e a colisão
                s_Adding = true;
                try
                {
                    foreach (ManualAdjustments.Entry e in map.Values)
                    {
                        if (!e.Added || IsCopyModel(e.Model))
                            continue;
                        used.Add(e.Key);
                        Transform parent = AddedParent(s, e);
                        GameObject go = place?.Invoke(e.Model, e.Folder, parent);
                        if (!go)
                        {
                            s.Missing++;
                            Debug.LogWarning($"[Ícaro] Ajuste manual: não consegui recriar {e.Model} ({e.Key}).");
                            continue;
                        }
                        PoseAdded(s, go, e);
                        added++;
                    }
                }
                finally
                {
                    s_Adding = false;
                }

                // Os outros: ajustes de qualquer objeto e as cópias
                foreach (ManualAdjustments.Entry e in map.Values)
                    if (IsGeneric(e.Key) || (e.Added && IsCopyModel(e.Model)))
                    {
                        used.Add(e.Key);
                        s.Waiting.Add(e);
                    }
                RunWaiting(s);

                foreach (var pair in map)
                    if (!used.Contains(pair.Key))
                    {
                        s.Missing++;
                        Debug.LogWarning($"[Ícaro] Ajuste manual sem peça ({s.Scope}): {pair.Key}. O código mudou e ela nasce em " +
                            "outro lugar ou não nasce mais (ou só existe na outra cena da região); ajuste de novo e salve " +
                            "(o ajuste antigo fica guardado até lá).");
                    }
            }

            Physics.SyncTransforms();
            Debug.Log($"[Ícaro] Ajustes manuais ({s.Scope}): {pieces.Count} peças marcadas, {s.RefOf.Count} objetos rastreados; " +
                $"{moved} peças ajustadas, {hidden} desligadas, {deleted} apagadas, {added} do kit adicionadas, " +
                $"{s.Generic} objetos ajustados, {s.GenericDeleted} apagados, {s.Clones} cópias recriadas.");
        }

        // Depois do resto da geração (salas, sprites), antes do detalhe de longe: os ajustes de objetos que nasceram
        // depois do Apply, em todas as regiões da geração
        public static void ApplyLate()
        {
            foreach (Session s in s_Sessions)
            {
                if (!s.Root)
                    continue;
                AssignRefs(s.Scene, s.Scope, s.Root, s.RootRelative, 1, s.RefOf, s.ByRef);
                RunWaiting(s);
                foreach (ManualAdjustments.Entry e in s.Waiting)
                {
                    s.Missing++;
                    Debug.LogWarning($"[Ícaro] Ajuste manual sem objeto ({s.Scope}): {e.Key}{(e.Added ? $" (cópia de {e.Model})" : "")}. " +
                        "O código mudou e o objeto não nasce mais com esse nome (ou só existe na outra cena da região); o " +
                        "ajuste fica guardado.");
                }
                s.Waiting.Clear();
                Debug.Log($"[Ícaro] Ajustes manuais ({s.Scope}), no fim: {s.Generic} objetos ajustados, {s.GenericDeleted} apagados, " +
                    $"{s.Clones} cópias recriadas, {s.Missing} ajustes sem objeto.");
            }
            Physics.SyncTransforms();
        }

        // Aplica os ajustes que já acham o objeto; repete enquanto cópias novas abrirem caminho para outros
        static void RunWaiting(Session s)
        {
            bool progress = true;
            while (progress && s.Waiting.Count > 0)
            {
                progress = false;
                for (int i = 0; i < s.Waiting.Count; i++)
                {
                    ManualAdjustments.Entry e = s.Waiting[i];
                    bool done = e.Added ? TryClone(s, e) : TryGeneric(s, e);
                    if (!done)
                        continue;
                    s.Waiting.RemoveAt(i--);
                    progress = true;
                }
            }
        }

        static bool TryGeneric(Session s, ManualAdjustments.Entry e)
        {
            if (!s.ByRef.TryGetValue(e.Key, out Transform t) || !t || t == s.Root)
                return false;
            if (e.Deleted)
            {
                Object.DestroyImmediate(t.gameObject);
                s.GenericDeleted++;
                return true;
            }
            if (!string.IsNullOrEmpty(e.ParentRef))
            {
                Transform parent = Resolve(s, e.ParentRef, out bool sceneRoot);
                if (!parent && !sceneRoot)
                    return false;   // o pai ainda não nasceu
                t.SetParent(parent, false);
            }
            t.localPosition = e.Position;
            t.localRotation = e.Rotation;
            t.localScale = e.Scale;
            if (t.gameObject.activeSelf == e.Hidden)
                t.gameObject.SetActive(!e.Hidden);
            s.Generic++;
            return true;
        }

        static bool IsCopyModel(string model) =>
            !string.IsNullOrEmpty(model) && (model.StartsWith(k_CloneTag) || model.StartsWith(k_AssetTag));

        static bool TryClone(Session s, ManualAdjustments.Entry e)
        {
            Transform parent = Resolve(s, e.ParentRef, out bool sceneRoot);
            if (!parent && !sceneRoot && !string.IsNullOrEmpty(e.ParentRef))
                return false;
            if (!parent && !sceneRoot)
                parent = s.Root;

            GameObject go;
            if (e.Model.StartsWith(k_AssetTag))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(e.Model.Substring(k_AssetTag.Length));
                if (!asset)
                    return false;
                go = (GameObject)PrefabUtility.InstantiatePrefab(asset, s.Scene);
                go.transform.SetParent(parent, false);
            }
            else
            {
                string source = e.Model.Substring(k_CloneTag.Length);
                if (!s.ByRef.TryGetValue(source, out Transform original) || !original)
                    return false;
                go = Object.Instantiate(original.gameObject, parent, false);
                foreach (GeneratedPiece marker in go.GetComponentsInChildren<GeneratedPiece>(true))
                    Object.DestroyImmediate(marker);
                foreach (GeneratedPieceIndex marker in go.GetComponentsInChildren<GeneratedPieceIndex>(true))
                    Object.DestroyImmediate(marker);
            }
            if (!string.IsNullOrEmpty(e.Name))
                go.name = e.Name;
            PoseAdded(s, go, e);
            s.Clones++;
            return true;
        }

        static Transform AddedParent(Session s, ManualAdjustments.Entry e)
        {
            if (e.Local)
            {
                Transform p = Resolve(s, e.ParentRef, out bool sceneRoot);
                return p || sceneRoot ? p : s.Root;
            }
            return string.IsNullOrEmpty(e.ParentPath) ? s.Root : s.Root.Find(e.ParentPath) ?? s.Root;
        }

        static void PoseAdded(Session s, GameObject go, ManualAdjustments.Entry e)
        {
            Transform t = go.transform;
            if (e.Local)
            {
                t.localPosition = e.Position;
                t.localRotation = e.Rotation;
                t.localScale = e.Scale;
            }
            else
            {
                t.SetPositionAndRotation(FromRegion(s.Root, s.RootRelative, e.Position), FromRegion(s.Root, s.RootRelative, e.Rotation));
                t.localScale = e.Scale;
            }
            var piece = go.GetComponent<GeneratedPiece>();
            if (!piece)
                piece = go.AddComponent<GeneratedPiece>();
            piece.Key = e.Key;
            piece.Model = e.Model;
            piece.RegionSpace = false;
            piece.GeneratedPosition = t.position;
            piece.GeneratedRotation = t.rotation;
            piece.GeneratedScale = t.localScale;
            if (e.Hidden)
                go.SetActive(false);
            // Os filhos da cópia ganham referência própria ("@+chave/..."), para ajustes neles também valerem
            string reference = "@" + e.Key;
            s.RefOf[t] = reference;
            s.ByRef[reference] = t;
            AssignUnder(t, reference, s.Scope, 0, s.RefOf, s.ByRef);
        }

        static int Depth(GeneratedPiece p)
        {
            int d = 0;
            for (Transform t = p.transform; t; t = t.parent)
                d++;
            return d;
        }

        // ---------- retrato da cena gerada ----------

        [System.Serializable]
        class Record
        {
            public string Id, Ref, ParentRef;
            public Vector3 P;
            public Quaternion R;
            public Vector3 S;
            public bool Active;
        }

        [System.Serializable]
        class Snapshot
        {
            public string Scene, Scope, Generation;
            public List<Record> Records = new List<Record>();
            // Chaves das peças marcadas presentes no retrato (as cópias recriadas inclusive): uma cópia só sai do asset
            // quando foi apagada nesta cena (pode faltar na outra cena da região por outro motivo)
            public List<string> Pieces = new List<string>();
        }

        // Depois de salvar a cena gerada: a identidade e a pose de cada objeto rastreado, em cada região dela
        public static void TakeSnapshot(Scene scene)
        {
            foreach (Session s in s_Sessions)
            {
                if (!s.Root || s.Scene != scene)
                    continue;
                AssignRefs(scene, s.Scope, s.Root, s.RootRelative, 2, s.RefOf, s.ByRef);
                WriteSnapshot(scene, s.Scope, s.Generation, s.RefOf, PieceKeys(scene, s.Index));
            }
        }

        static List<string> PieceKeys(Scene scene, GeneratedPieceIndex index)
        {
            GeneratedPieceIndex[] all = SceneIndices(scene);
            return Object.FindObjectsByType<GeneratedPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(p => p.gameObject.scene == scene && !string.IsNullOrEmpty(p.Key) && RegionOf(p.transform, all) == index)
                .Select(p => p.Key).Distinct().ToList();
        }

        static GeneratedPieceIndex[] SceneIndices(Scene scene) =>
            Object.FindObjectsByType<GeneratedPieceIndex>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(i => i.gameObject.scene == scene).ToArray();

        static void WriteSnapshot(Scene scene, string scope, string generation, Dictionary<Transform, string> refOf,
            List<string> pieces)
        {
            var list = refOf.Where(p => p.Key && p.Key.gameObject.scene == scene && p.Value != "~" && !IsPieceRoot(p.Key))
                .OrderBy(p => p.Value, System.StringComparer.Ordinal).ToList();
            var objects = list.Select(p => (Object)p.Key.gameObject).ToArray();
            var ids = new GlobalObjectId[objects.Length];
            GlobalObjectId.GetGlobalObjectIdsSlow(objects, ids);
            var snapshot = new Snapshot { Scene = scene.path, Scope = scope, Generation = generation, Pieces = pieces };
            for (int i = 0; i < list.Count; i++)
            {
                Transform t = list[i].Key;
                snapshot.Records.Add(new Record
                {
                    Id = ids[i].ToString(),
                    Ref = list[i].Value,
                    ParentRef = ParentRefOf(t, refOf),
                    P = t.localPosition,
                    R = t.localRotation,
                    S = t.localScale,
                    Active = t.gameObject.activeSelf,
                });
            }
            string path = SnapshotPath(scope, scene.path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(snapshot));
        }

        static bool IsPieceRoot(Transform t)
        {
            var piece = t.GetComponent<GeneratedPiece>();
            return piece && !string.IsNullOrEmpty(piece.Key);
        }

        static string ParentRefOf(Transform t, Dictionary<Transform, string> refOf)
        {
            Transform p = t.parent;
            if (!p)
                return "/";
            var piece = p.GetComponent<GeneratedPiece>();
            if (piece && !string.IsNullOrEmpty(piece.Key))
                return "@" + piece.Key;
            return refOf.TryGetValue(p, out string r) ? r : null;
        }

        static Snapshot LoadSnapshot(string scope, string scenePath)
        {
            string path = SnapshotPath(scope, scenePath);
            if (!File.Exists(path))
                path = LegacySnapshotPath(scope);
            if (!File.Exists(path))
                return null;
            try
            {
                return JsonUtility.FromJson<Snapshot>(File.ReadAllText(path));
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Ícaro] Ajustes manuais: retrato da cena ilegível ({ex.Message}).");
                return null;
            }
        }

        // ---------- salvar ----------

        // Antes de gerar de novo: guarda o que o usuário mexeu na cena aberta, sem perguntar nada
        public static void AutoSave(string scenePath)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != scenePath)
                return;
            if (SceneIndices(scene).Length == 0)
                return;
            Debug.Log("[Ícaro] Ajustes manuais: salvando o que foi mexido na cena antes de gerar de novo.");
            Save(true);
        }

        [MenuItem("Ícaro/Ajustes manuais/Salvar ajustes da cena", priority = 200)]
        static void SaveMenu() => Save(false);

        static readonly Regex k_CopySuffix = new Regex(@"\s\(\d+\)$");

        sealed class Counts
        {
            public int Moved, Hidden, Deleted, Restored, GenericChanged, GenericDeleted, Added, RemovedAdds, SkippedNew;
            public bool NoSnapshot;
        }

        // Estado de uma região durante o salvamento
        sealed class RegionSave
        {
            public GeneratedPieceIndex Index;
            public string Scope;
            public Transform Root;
            public bool Rel;
            public Snapshot Snapshot;
            public Dictionary<Transform, Record> Tracked = new Dictionary<Transform, Record>();
            public GameObject[] Resolved;
            public Dictionary<Transform, string> RefOfNow = new Dictionary<Transform, string>();
        }

        static void Save(bool auto)
        {
            Scene scene = SceneManager.GetActiveScene();
            GeneratedPieceIndex[] indices = SceneIndices(scene);
            if (indices.Length == 0)
            {
                if (!auto)
                    EditorUtility.DisplayDialog("Ajustes manuais", "Esta cena não tem peças marcadas. Gere a cena de novo (a marca " +
                        "entrou agora) e depois ajuste as peças.", "OK");
                return;
            }
            // Nada estragado (NaN, escala zerada) vira ajuste: volta para a pose gerada antes de comparar
            SceneSanityTool.FixTransforms(scene, false);

            ManualAdjustments data = ManualAdjustments.Load(true);
            Backup();
            Undo.RecordObject(data, "Salvar ajustes manuais");

            var total = new Counts();
            var regions = new List<RegionSave>();
            foreach (GeneratedPieceIndex index in indices)
                regions.Add(SaveRegion(scene, index, indices, data, total, auto));

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            // Retrato novo: o estado salvo agora (com as cópias e os filhos delas), para o próximo salvamento comparar
            if (!auto && !string.IsNullOrEmpty(scene.path) && regions.Any(r => r.Snapshot != null))
            {
                EditorSceneManager.SaveScene(scene);
                GeneratedPiece[] allPieces = Object.FindObjectsByType<GeneratedPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (RegionSave r in regions)
                {
                    if (r.Snapshot == null)
                        continue;
                    foreach (GeneratedPiece piece in allPieces)
                        if (piece.gameObject.scene == scene && !string.IsNullOrEmpty(piece.Key) &&
                            RegionOf(piece.transform, indices) == r.Index)
                        {
                            string reference = "@" + piece.Key;
                            r.RefOfNow[piece.transform] = reference;
                            bool original = piece.transform.Cast<Transform>().Any(r.Tracked.ContainsKey);
                            if (!original)
                                AssignUnder(piece.transform, reference, r.Scope, 0, r.RefOfNow, new Dictionary<string, Transform>());
                        }
                    WriteSnapshot(scene, r.Scope, r.Index.Generation, r.RefOfNow, PieceKeys(scene, r.Index));
                }
            }

            string scopes = string.Join(", ", indices.Select(i => i.Scope));
            string message = $"Regiões: {scopes}. {total.Moved} peças movidas, {total.Hidden} desligadas, {total.Deleted} apagadas; " +
                $"{total.GenericChanged} outros objetos mexidos, {total.GenericDeleted} apagados; {total.Added} adicionadas ou " +
                $"copiadas ({total.RemovedAdds} apagadas depois); {total.Restored} voltaram ao lugar gerado" +
                (total.SkippedNew > 0 ? $"; {total.SkippedNew} objetos novos sem origem ficaram de fora (veja os avisos)" : "") + ".";
            Debug.Log($"[Ícaro] Ajustes manuais salvos em {ManualAdjustments.AssetPath}: {message} Valem na próxima geração.", data);
            if (!auto)
            {
                string warn = total.NoSnapshot
                    ? "\n\nATENÇÃO: uma região está sem o retrato desta geração; só as peças marcadas entraram. Gere a cena de " +
                      "novo antes de ajustar filhos, malhas juntas e cópias."
                    : "";
                string lost = total.SkippedNew > 0
                    ? $"\n\nATENÇÃO: {total.SkippedNew} objeto(s) novo(s) não são cópia de nada gerado nem prefab e NÃO foram " +
                      "salvos (veja o Console)."
                    : "";
                EditorUtility.DisplayDialog("Ajustes manuais", "Ajustes salvos.\n\n" + message + warn + lost +
                    "\n\nUma cópia do arquivo anterior fica em UserSettings/Icaro/Backups.", "OK");
            }
        }

        static RegionSave SaveRegion(Scene scene, GeneratedPieceIndex index, GeneratedPieceIndex[] indices,
            ManualAdjustments data, Counts total, bool auto)
        {
            var r = new RegionSave
            {
                Index = index,
                Scope = index.Scope,
                Root = index.transform,
                Rel = index.RootRelative,
            };
            string scope = r.Scope;

            // Retrato da geração: só vale se for desta cena e desta geração
            Snapshot snapshot = LoadSnapshot(scope, scene.path);
            if (snapshot != null && (snapshot.Scene != scene.path || string.IsNullOrEmpty(index.Generation) ||
                snapshot.Generation != index.Generation))
            {
                Debug.LogWarning($"[Ícaro] Ajustes manuais ({scope}): o retrato guardado é de outra geração da cena; só as " +
                    "peças marcadas entram neste salvamento. Gere a cena de novo para rastrear todos os objetos.");
                snapshot = null;
            }
            if (snapshot == null)
            {
                total.NoSnapshot = true;
                if (!auto)
                    Debug.LogWarning($"[Ícaro] Ajustes manuais ({scope}): sem o retrato da geração, filhos, malhas juntas e " +
                        "cópias de objetos sem marca não entram. Gere a cena de novo uma vez com esta versão.");
            }
            r.Snapshot = snapshot;

            // Objetos do retrato, como estão agora (null = apagado)
            if (snapshot != null)
            {
                var ids = new GlobalObjectId[snapshot.Records.Count];
                for (int i = 0; i < ids.Length; i++)
                    GlobalObjectId.TryParse(snapshot.Records[i].Id, out ids[i]);
                var objects = new Object[ids.Length];
                GlobalObjectId.GlobalObjectIdentifiersToObjectsSlow(ids, objects);
                r.Resolved = objects.Select(o => o as GameObject).ToArray();
                for (int i = 0; i < r.Resolved.Length; i++)
                    if (r.Resolved[i] && r.Resolved[i].scene == scene)
                        r.Tracked[r.Resolved[i].transform] = snapshot.Records[i];
            }

            // Cópias de peças marcadas levam a marca da original: a mais perto da pose gerada continua a original, as
            // outras viram adicionadas com chave própria
            var present = new Dictionary<string, GeneratedPiece>();
            var addedPieces = new List<GeneratedPiece>();
            foreach (var group in Object.FindObjectsByType<GeneratedPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(p => !string.IsNullOrEmpty(p.Key) && p.gameObject.scene == scene && RegionOf(p.transform, indices) == index)
                .GroupBy(p => p.Key))
            {
                var list = group.OrderBy(p =>
                {
                    p.GeneratedWorld(out Vector3 gp, out Quaternion _);
                    return (p.transform.position - gp).sqrMagnitude;
                }).ToList();
                if (group.Key.StartsWith("+"))
                    addedPieces.Add(list[0]);
                else
                    present[group.Key] = list[0];
                list.RemoveAt(0);
                foreach (GeneratedPiece copy in list)
                {
                    Undo.RecordObject(copy, "Salvar ajustes manuais");
                    if (KitSource(copy.gameObject) == null && !IsBlock(copy.Model))
                        copy.Model = k_CloneTag + "@" + group.Key;   // construção, montanha, árvore, cópia de cópia: clone da original
                    copy.Key = NewKey();
                    copy.RegionSpace = false;
                    addedPieces.Add(copy);
                }
            }

            // Objetos novos (sem marca e fora do retrato): peças do kit arrastadas, cópias de qualquer coisa, prefabs
            foreach (var pair in r.Tracked)
                r.RefOfNow[pair.Key] = pair.Value.Ref;
            if (r.Rel)
                r.RefOfNow[r.Root] = "~";
            int skippedNew = 0;
            if (snapshot != null)
            {
                Dictionary<string, List<Transform>> byName = KnownByName(r.Tracked.Keys, index, indices);
                IEnumerable<Transform> tops = r.Rel ? r.Root.Cast<Transform>() : scene.GetRootGameObjects().Select(g => g.transform);
                foreach (Transform top in tops.ToList())
                    FindNew(top, scope, r.Tracked, byName, r.RefOfNow, addedPieces, ref skippedNew);
            }
            else
            {
                foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    GameObject go = t.gameObject;
                    if (go.scene != scene || go.GetComponent<GeneratedPiece>() || !PrefabUtility.IsOutermostPrefabInstanceRoot(go) ||
                        KitSource(go) == null || RegionOf(t, indices) != index)
                        continue;
                    addedPieces.Add(MarkNew(go, null));
                }
            }
            total.SkippedNew += skippedNew;

            // Peças marcadas do índice
            Dictionary<string, ManualAdjustments.Entry> map = data.ForScope(scope);
            foreach (string key in index.Keys)
            {
                map.TryGetValue(key, out ManualAdjustments.Entry entry);
                if (!present.TryGetValue(key, out GeneratedPiece piece))
                {
                    entry ??= Add(data, map, scope, key);
                    entry.Deleted = true;
                    total.Deleted++;
                    continue;
                }

                Transform t = piece.transform;
                piece.GeneratedWorld(out Vector3 genPos, out Quaternion genRot);
                bool off = !piece.gameObject.activeSelf;
                bool changed = (t.position - genPos).sqrMagnitude > 1e-6f ||
                    Quaternion.Angle(t.rotation, genRot) > 0.05f ||
                    (t.localScale - piece.GeneratedScale).sqrMagnitude > 1e-6f;
                if (!off && !changed)
                {
                    if (entry != null)
                    {
                        data.Entries.Remove(entry);
                        map.Remove(key);
                        total.Restored++;
                    }
                    continue;
                }

                entry ??= Add(data, map, scope, key);
                entry.Deleted = false;
                entry.Hidden = off;
                entry.Position = ToRegion(r.Root, r.Rel, t.position);
                entry.Rotation = ToRegion(r.Root, r.Rel, t.rotation);
                entry.Scale = t.localScale;
                if (off)
                    total.Hidden++;
                else
                    total.Moved++;
            }

            // Qualquer outro objeto do retrato: apagado, movido, desligado ou com outro pai
            if (snapshot != null)
            {
                var gone = new HashSet<string>();
                for (int i = 0; i < snapshot.Records.Count; i++)
                {
                    Record rec = snapshot.Records[i];
                    GameObject go = r.Resolved[i];
                    if (!go || go.scene != scene)
                    {
                        gone.Add(rec.Ref);
                        // Apagado junto com o pai (ou com a peça): basta o do pai
                        if (rec.ParentRef != null && (gone.Contains(rec.ParentRef) || PieceGone(rec.ParentRef, present, index)))
                            continue;
                        map.TryGetValue(rec.Ref, out ManualAdjustments.Entry dead);
                        dead ??= Add(data, map, scope, rec.Ref);
                        dead.Deleted = true;
                        total.GenericDeleted++;
                        continue;
                    }

                    Transform t = go.transform;
                    string parentNow = ParentRefOf(t, r.RefOfNow);
                    bool reparented = parentNow != rec.ParentRef;
                    bool changed = reparented || go.activeSelf != rec.Active ||
                        (t.localPosition - rec.P).sqrMagnitude > 1e-6f || Quaternion.Angle(t.localRotation, rec.R) > 0.05f ||
                        (t.localScale - rec.S).sqrMagnitude > 1e-6f;
                    if (!changed)
                        continue;   // como no retrato: o ajuste já salvo (se houver) continua valendo
                    map.TryGetValue(rec.Ref, out ManualAdjustments.Entry entry);
                    entry ??= Add(data, map, scope, rec.Ref);
                    entry.Local = true;
                    entry.Deleted = false;
                    entry.Hidden = !go.activeSelf;
                    entry.Position = t.localPosition;
                    entry.Rotation = t.localRotation;
                    entry.Scale = t.localScale;
                    if (reparented)
                        entry.ParentRef = parentNow ?? "";
                    total.GenericChanged++;
                }
            }

            // Adicionadas: grava cada uma; as que foram apagadas nesta cena saem do asset
            var addedKeys = new HashSet<string>();
            foreach (GeneratedPiece piece in addedPieces)
            {
                string source = KitSource(piece.gameObject);
                bool block = source == null && IsBlock(piece.Model);
                bool copy = source == null && !block && IsCopyModel(piece.Model);
                if (source == null && !block && !copy)
                {
                    total.SkippedNew++;
                    Debug.LogWarning($"[Ícaro] Ajustes manuais: não sei recriar {piece.name} (não é peça do kit, bloco nem cópia " +
                        "de algo gerado); fica de fora.", piece);
                    continue;
                }
                addedKeys.Add(piece.Key);
                ManualAdjustments.Entry entry = map.TryGetValue(piece.Key, out var found) ? found : Add(data, map, scope, piece.Key);
                Transform t = piece.transform;
                entry.Added = true;
                entry.Deleted = false;
                entry.Hidden = !piece.gameObject.activeSelf;
                entry.Model = block || copy ? piece.Model : Path.GetFileNameWithoutExtension(source);
                entry.Folder = block ? PicosBuilder.BlockFolderTag : copy ? "" : Path.GetDirectoryName(source).Replace('\\', '/');
                entry.Name = piece.name;
                entry.Local = true;
                entry.ParentRef = ParentRefOf(t, r.RefOfNow) ?? "";
                entry.ParentPath = t.parent && t.parent.IsChildOf(r.Root) ? PathFrom(r.Root, t.parent) : "";
                entry.Position = t.localPosition;
                entry.Rotation = t.localRotation;
                entry.Scale = t.localScale;
                piece.RegionSpace = false;
                piece.GeneratedPosition = t.position;
                piece.GeneratedRotation = t.rotation;
                piece.GeneratedScale = t.localScale;
            }
            total.Added += addedKeys.Count;

            // Uma adicionada que falta só sai se estava nesta cena (no retrato); sem retrato, nada sai (nunca perder)
            System.Func<string, bool> wasHere;
            if (snapshot == null)
                wasHere = _ => false;
            else if (snapshot.Pieces == null || snapshot.Pieces.Count == 0)
                wasHere = _ => true;   // retrato antigo (Picos): como antes
            else
            {
                var here = new HashSet<string>(snapshot.Pieces);
                wasHere = here.Contains;
            }
            total.RemovedAdds += data.Entries.RemoveAll(e => e.Added && e.Scope == scope && !addedKeys.Contains(e.Key) && wasHere(e.Key));
            return r;
        }

        static bool PieceGone(string parentRef, Dictionary<string, GeneratedPiece> present, GeneratedPieceIndex index)
        {
            if (!parentRef.StartsWith("@"))
                return false;
            string key = parentRef.Substring(1);
            return !present.ContainsKey(key) && !key.StartsWith("+") && index.Keys.Contains(key);
        }

        // Desce pela região achando o objeto mais alto de cada coisa nova
        static void FindNew(Transform t, string scope, Dictionary<Transform, Record> tracked, Dictionary<string, List<Transform>> byName,
            Dictionary<Transform, string> refOfNow, List<GeneratedPiece> addedPieces, ref int skipped)
        {
            if (t.hideFlags != HideFlags.None || OtherRegion(t, scope))
                return;
            if (tracked.ContainsKey(t) || t.GetComponent<GeneratedPieceIndex>())
            {
                foreach (Transform child in t)
                    FindNew(child, scope, tracked, byName, refOfNow, addedPieces, ref skipped);
                return;
            }
            var piece = t.GetComponent<GeneratedPiece>();
            if (piece && !string.IsNullOrEmpty(piece.Key))
            {
                // Peça original: os filhos estão no retrato; cópia: tudo nela vem junto
                if (t.Cast<Transform>().Any(tracked.ContainsKey))
                    foreach (Transform child in t)
                        FindNew(child, scope, tracked, byName, refOfNow, addedPieces, ref skipped);
                return;
            }

            GameObject go = t.gameObject;
            if (KitSource(go) != null && PrefabUtility.IsOutermostPrefabInstanceRoot(go))
            {
                addedPieces.Add(MarkNew(go, null));
                return;
            }
            Transform original = FindOriginal(t, byName, refOfNow);
            if (original)
            {
                addedPieces.Add(MarkNew(go, k_CloneTag + refOfNow[original]));
                return;
            }
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(go))
            {
                string asset = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (!string.IsNullOrEmpty(asset))
                {
                    addedPieces.Add(MarkNew(go, k_AssetTag + asset));
                    return;
                }
            }
            skipped++;
            Debug.LogWarning($"[Ícaro] Ajustes manuais: {go.name} é um objeto novo que não é cópia de nada gerado nem prefab; " +
                "não dá para recriar e fica de fora. Copie um objeto existente (Ctrl+D) ou arraste um prefab do Project.", go);
        }

        static GeneratedPiece MarkNew(GameObject go, string model)
        {
            var piece = go.GetComponent<GeneratedPiece>();
            if (!piece)
                piece = Undo.AddComponent<GeneratedPiece>(go);
            Undo.RecordObject(piece, "Salvar ajustes manuais");
            piece.Key = NewKey();
            if (model != null)
                piece.Model = model;
            piece.RegionSpace = false;
            piece.GeneratedPosition = go.transform.position;
            piece.GeneratedRotation = go.transform.rotation;
            piece.GeneratedScale = go.transform.localScale;
            return piece;
        }

        static string BaseName(string name) => k_CopySuffix.Replace(name, "");

        static Dictionary<string, List<Transform>> KnownByName(IEnumerable<Transform> tracked, GeneratedPieceIndex index,
            GeneratedPieceIndex[] indices)
        {
            var map = new Dictionary<string, List<Transform>>();
            void Put(Transform t)
            {
                if (!map.TryGetValue(t.name, out List<Transform> list))
                    map[t.name] = list = new List<Transform>();
                list.Add(t);
            }
            foreach (Transform t in tracked)
                Put(t);
            foreach (GeneratedPiece piece in Object.FindObjectsByType<GeneratedPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (piece.gameObject.scene == index.gameObject.scene && RegionOf(piece.transform, indices) == index)
                    Put(piece.transform);
            return map;
        }

        // A origem de uma cópia: objeto rastreado com o mesmo nome (sem o " (1)") e as mesmas malhas e filhos; o do mesmo
        // pai primeiro, depois o mais perto
        static Transform FindOriginal(Transform copy, Dictionary<string, List<Transform>> byName, Dictionary<Transform, string> refOfNow)
        {
            string name = BaseName(copy.name);
            if (!byName.TryGetValue(name, out List<Transform> candidates))
                return null;
            string signature = Signature(copy);
            Transform best = null;
            float bestScore = float.MaxValue;
            foreach (Transform c in candidates)
            {
                if (!c || c == copy || !refOfNow.ContainsKey(c) && !IsPieceRoot(c))
                    continue;
                if (Signature(c) != signature)
                    continue;
                float score = (c.position - copy.position).sqrMagnitude + (c.parent == copy.parent ? 0f : 1e9f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            if (best && !refOfNow.ContainsKey(best))
                refOfNow[best] = "@" + best.GetComponent<GeneratedPiece>().Key;
            return best;
        }

        static string Signature(Transform t)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(t.childCount).Append('|');
            foreach (MeshFilter filter in t.GetComponentsInChildren<MeshFilter>(true))
                sb.Append(filter.sharedMesh ? filter.sharedMesh.name + ":" + filter.sharedMesh.vertexCount : "-").Append(',');
            sb.Append('|');
            foreach (Component c in t.GetComponents<Component>())
                if (c && !(c is GeneratedPiece))
                    sb.Append(c.GetType().Name).Append(',');
            return sb.ToString();
        }

        static bool IsBlock(string model) => !string.IsNullOrEmpty(model) && model.StartsWith("Bloco_");

        static void Backup()
        {
            string source = Path.Combine(ProjectRoot, ManualAdjustments.AssetPath);
            if (!File.Exists(source))
                return;
            Directory.CreateDirectory(BackupFolder);
            File.Copy(source, Path.Combine(BackupFolder, $"AjustesManuais_{System.DateTime.Now:yyyyMMdd_HHmmss}.asset"), true);
            foreach (string old in Directory.GetFiles(BackupFolder, "AjustesManuais_*.asset").OrderByDescending(f => f).Skip(40))
                File.Delete(old);
        }

        static string NewKey() => "+" + System.Guid.NewGuid().ToString("N");

        // Caminho do FBX de origem, se for uma peça do kit (AR_ ou PR_ das pastas dos kits)
        static string KitSource(GameObject go)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(go))
                return null;
            string path = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromOriginalSource(go));
            if (string.IsNullOrEmpty(path) || !k_KitFolders.Any(path.StartsWith))
                return null;
            string file = Path.GetFileName(path);
            return file.StartsWith("AR_") || file.StartsWith("PR_") ? path : null;
        }

        static string PathFrom(Transform root, Transform t)
        {
            var names = new List<string>();
            for (; t && t != root; t = t.parent)
                names.Insert(0, t.name);
            return string.Join("/", names);
        }

        static ManualAdjustments.Entry Add(ManualAdjustments data, Dictionary<string, ManualAdjustments.Entry> map, string scope, string key)
        {
            var e = new ManualAdjustments.Entry { Scope = scope, Key = key };
            data.Entries.Add(e);
            map[key] = e;
            return e;
        }

        [MenuItem("Ícaro/Ajustes manuais/Voltar a seleção ao lugar gerado", priority = 201)]
        static void Revert()
        {
            var pieces = Selection.gameObjects.Select(g => g.GetComponentInParent<GeneratedPiece>(true)).Where(p => p).Distinct().ToList();
            if (pieces.Count == 0)
            {
                EditorUtility.DisplayDialog("Ajustes manuais", "Selecione uma ou mais peças geradas.", "OK");
                return;
            }

            ManualAdjustments data = ManualAdjustments.Load(false);
            if (data)
                Undo.RecordObject(data, "Voltar peças ao lugar gerado");
            foreach (GeneratedPiece p in pieces)
            {
                Undo.RecordObject(p.transform, "Voltar peças ao lugar gerado");
                p.GeneratedWorld(out Vector3 position, out Quaternion rotation);
                p.transform.SetPositionAndRotation(position, rotation);
                p.transform.localScale = p.GeneratedScale;
                if (data && !p.Key.StartsWith("+"))
                    data.Entries.RemoveAll(e => e.Key == p.Key);
            }

            if (data)
            {
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"[Ícaro] {pieces.Count} peça(s) de volta ao lugar gerado, ajuste esquecido.");
        }

        [MenuItem("Ícaro/Ajustes manuais/Selecionar peças ajustadas", priority = 202)]
        static void SelectAdjusted()
        {
            ManualAdjustments data = ManualAdjustments.Load(false);
            var keys = data ? new HashSet<string>(data.Entries.Select(e => e.Key)) : new HashSet<string>();
            var found = Object.FindObjectsByType<GeneratedPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(p => keys.Contains(p.Key)).Select(p => p.gameObject).ToList();
            Scene scene = SceneManager.GetActiveScene();
            foreach (GeneratedPieceIndex index in SceneIndices(scene))
            {
                Snapshot snapshot = LoadSnapshot(index.Scope, scene.path);
                if (snapshot == null || snapshot.Generation != index.Generation)
                    continue;
                var records = snapshot.Records.Where(r => keys.Contains(r.Ref)).ToList();
                var ids = new GlobalObjectId[records.Count];
                for (int i = 0; i < ids.Length; i++)
                    GlobalObjectId.TryParse(records[i].Id, out ids[i]);
                var objects = new Object[ids.Length];
                GlobalObjectId.GlobalObjectIdentifiersToObjectsSlow(ids, objects);
                found.AddRange(objects.OfType<GameObject>());
            }
            Selection.objects = found.ToArray();
            Debug.Log($"[Ícaro] {found.Count} objeto(s) com ajuste salvo nesta cena.");
        }

        [MenuItem("Ícaro/Ajustes manuais/Abrir pasta dos backups", priority = 210)]
        static void OpenBackups()
        {
            Directory.CreateDirectory(BackupFolder);
            EditorUtility.RevealInFinder(BackupFolder);
        }

        [MenuItem("Ícaro/Ajustes manuais/Esquecer todos os ajustes", priority = 220)]
        static void ClearAll()
        {
            ManualAdjustments data = ManualAdjustments.Load(false);
            if (!data || data.Entries.Count == 0)
                return;
            if (!EditorUtility.DisplayDialog("Ajustes manuais", $"Esquecer os {data.Entries.Count} ajustes salvos (de todas as " +
                "regiões: Picos, Bosque, Arquipélago)? A próxima geração põe tudo no lugar do código. (Uma cópia fica nos " +
                "backups.)", "Esquecer", "Cancelar"))
                return;
            Backup();
            Undo.RecordObject(data, "Esquecer ajustes manuais");
            data.Entries.Clear();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }
    }
}
