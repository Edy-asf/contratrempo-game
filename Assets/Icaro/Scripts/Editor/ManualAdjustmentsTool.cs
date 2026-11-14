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
    // - Peças marcadas (GeneratedPiece: kit do Blender, construções, montanhas e rochas soltas, blocos): chave estável
    //   (modelo + posição gerada em passos de 5 cm, + "#n" quando repete), pose no mundo, como antes.
    // - Todo o resto (filhos das peças, malhas juntas, luzes, salas, o jogador...): referência estável pelo caminho na
    //   cena ("~/Picos/Ruinas/Ruinas_3_4", "@<chave da peça>/Malha"; nomes repetidos ganham "#n"; o que nasce depois
    //   dos ajustes, "~1.n" / "~2.n"). Depois de cada geração fica um retrato (UserSettings/Icaro) com a identidade
    //   de cada objeto no arquivo da cena (GlobalObjectId) e a pose; o salvamento compara a cena com ele.
    // - Cópias (Ctrl+D, Ctrl+C/V) de qualquer coisa e prefabs arrastados do Project: recriados a cada geração
    //   (clone do objeto de origem já gerado, ou o prefab).
    // A geração salva os ajustes sozinha antes de apagar a cena (AutoSave) e guarda cópias do asset (Backups).
    // Nada disto gasta sorteios do gerador: as outras peças nascem iguais.
    public static class ManualAdjustmentsTool
    {
        static string s_Scope;
        static List<(GameObject Go, string Model)> s_Pending;
        static bool s_Adding;

        // Referências estáveis dos objetos desta geração
        static Dictionary<Transform, string> s_RefOf;
        static Dictionary<string, Transform> s_ByRef;
        static List<ManualAdjustments.Entry> s_Waiting;   // ajustes cujo objeto ainda não nasceu
        static Transform s_Root;
        static Scene s_Scene;
        static System.Func<string, string, Transform, GameObject> s_Place;
        static int s_Generic, s_GenericDeleted, s_Clones, s_Missing;
        static string s_Generation;

        const string k_CloneTag = "@clone:", k_AssetTag = "@asset:";

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        static string SnapshotPath(string scope) => Path.Combine(ProjectRoot, "UserSettings", "Icaro", $"AjustesGerados_{scope}.json");
        static string BackupFolder => Path.Combine(ProjectRoot, "UserSettings", "Icaro", "Backups");

        public static void Begin(string scope)
        {
            s_Scope = scope;
            s_Pending = new List<(GameObject, string)>();
            s_RefOf = new Dictionary<Transform, string>();
            s_ByRef = new Dictionary<string, Transform>();
            s_Waiting = new List<ManualAdjustments.Entry>();
            s_Generic = s_GenericDeleted = s_Clones = s_Missing = 0;
            s_Generation = System.Guid.NewGuid().ToString("N");
        }

        public static void End()
        {
            s_Scope = null;
            s_Pending = null;
            s_RefOf = null;
            s_ByRef = null;
            s_Waiting = null;
            s_Root = null;
            s_Place = null;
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
            if (s_Scope != null && go && !s_Adding)
                s_Pending.Add((go, model));
        }

        static int Step(float v) => Mathf.RoundToInt(v * 20f);
        static bool IsGeneric(string key) => key.StartsWith("~") || key.StartsWith("@");

        // ---------- referências estáveis ----------

        // Dá referência a todo objeto ainda sem uma, de cima para baixo, na ordem dos irmãos. 'tier' 0 = o que a
        // geração pôs antes dos ajustes ("nome", "nome#1"...); 1 e 2 = o que nasce depois ("nome~1.0"...), para nunca
        // colidir com as de antes
        static void AssignRefs(Scene scene, int tier, Dictionary<Transform, string> refOf, Dictionary<string, Transform> byRef)
        {
            var counts = new Dictionary<string, int>();
            foreach (GameObject go in scene.GetRootGameObjects())
                AssignNode(go.transform, "~", tier, counts, refOf, byRef);
        }

        static void AssignUnder(Transform t, string tRef, int tier, Dictionary<Transform, string> refOf, Dictionary<string, Transform> byRef)
        {
            var counts = new Dictionary<string, int>();
            foreach (Transform child in t)
                AssignNode(child, tRef, tier, counts, refOf, byRef);
        }

        static void AssignNode(Transform t, string parentRef, int tier, Dictionary<string, int> siblingCounts,
            Dictionary<Transform, string> refOf, Dictionary<string, Transform> byRef)
        {
            if (t.hideFlags != HideFlags.None)
                return;
            if (!refOf.TryGetValue(t, out string myRef))
            {
                var piece = t.GetComponent<GeneratedPiece>();
                if (piece && !string.IsNullOrEmpty(piece.Key))
                    myRef = "@" + piece.Key;
                else
                {
                    siblingCounts.TryGetValue(t.name, out int n);
                    siblingCounts[t.name] = n + 1;
                    string seg = tier == 0 ? (n == 0 ? t.name : $"{t.name}#{n}") : $"{t.name}~{tier}.{n}";
                    myRef = $"{parentRef}/{seg}";
                }
                if (byRef.ContainsKey(myRef))
                    return;   // chave repetida (não acontece numa geração): fica sem referência
                refOf[t] = myRef;
                byRef[myRef] = t;
            }
            AssignUnder(t, myRef, tier, refOf, byRef);
        }

        static Transform Resolve(string reference, out bool sceneRoot)
        {
            sceneRoot = reference == "/";
            if (sceneRoot || string.IsNullOrEmpty(reference))
                return null;
            return s_ByRef.TryGetValue(reference, out Transform t) && t ? t : null;
        }

        // ---------- na geração ----------

        // 'place' põe uma peça do kit (modelo, pasta, pai) com os materiais do bioma; a pose vem depois
        public static void Apply(Transform root, System.Func<string, string, Transform, GameObject> place)
        {
            if (s_Scope == null)
                return;
            s_Root = root;
            s_Scene = root.gameObject.scene;
            s_Place = place;

            var counts = new Dictionary<string, int>();
            var pieces = new List<GeneratedPiece>();
            foreach (var (go, model) in s_Pending)
            {
                if (!go)
                    continue;
                Transform t = go.transform;
                Vector3 p = t.position;
                string baseKey = $"{model}@{Step(p.x)},{Step(p.y)},{Step(p.z)}";
                counts.TryGetValue(baseKey, out int n);
                counts[baseKey] = n + 1;
                var piece = go.AddComponent<GeneratedPiece>();
                piece.Key = n == 0 ? baseKey : $"{baseKey}#{n}";
                piece.Model = model;
                piece.GeneratedPosition = p;
                piece.GeneratedRotation = t.rotation;
                piece.GeneratedScale = t.localScale;
                pieces.Add(piece);
            }

            var index = root.gameObject.AddComponent<GeneratedPieceIndex>();
            index.Scope = s_Scope;
            index.Keys = pieces.Select(x => x.Key).ToList();
            index.Generation = s_Generation;

            // Referência de cada objeto da cena como a geração o pôs (antes de qualquer ajuste)
            AssignRefs(s_Scene, 0, s_RefOf, s_ByRef);

            int moved = 0, hidden = 0, deleted = 0, added = 0;
            ManualAdjustments data = ManualAdjustments.Load(false);
            if (data)
            {
                Dictionary<string, ManualAdjustments.Entry> map = data.ForScope(s_Scope);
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
                    piece.transform.SetPositionAndRotation(e.Position, e.Rotation);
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
                        Transform parent = AddedParent(e);
                        GameObject go = place(e.Model, e.Folder, parent);
                        if (!go)
                        {
                            s_Missing++;
                            Debug.LogWarning($"[Ícaro] Ajuste manual: não consegui recriar {e.Model} ({e.Key}).");
                            continue;
                        }
                        PoseAdded(go, e);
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
                        s_Waiting.Add(e);
                    }
                RunWaiting();

                foreach (var pair in map)
                    if (!used.Contains(pair.Key))
                    {
                        s_Missing++;
                        Debug.LogWarning($"[Ícaro] Ajuste manual sem peça ({s_Scope}): {pair.Key}. O código mudou e ela nasce em " +
                            "outro lugar ou não nasce mais; ajuste de novo e salve (o ajuste antigo fica guardado até lá).");
                    }
            }

            Physics.SyncTransforms();
            Debug.Log($"[Ícaro] Ajustes manuais ({s_Scope}): {pieces.Count} peças marcadas, {s_RefOf.Count} objetos rastreados; " +
                $"{moved} peças ajustadas, {hidden} desligadas, {deleted} apagadas, {added} do kit adicionadas, " +
                $"{s_Generic} objetos ajustados, {s_GenericDeleted} apagados, {s_Clones} cópias recriadas.");
        }

        // Depois do resto da geração (salas, sprites), antes do detalhe de longe: os ajustes de objetos que nasceram
        // depois do Apply
        public static void ApplyLate()
        {
            if (s_Scope == null || s_RefOf == null || !s_Root)
                return;
            AssignRefs(s_Scene, 1, s_RefOf, s_ByRef);
            RunWaiting();
            foreach (ManualAdjustments.Entry e in s_Waiting)
            {
                s_Missing++;
                Debug.LogWarning($"[Ícaro] Ajuste manual sem objeto ({s_Scope}): {e.Key}{(e.Added ? $" (cópia de {e.Model})" : "")}. " +
                    "O código mudou e o objeto não nasce mais com esse nome; o ajuste fica guardado.");
            }
            s_Waiting.Clear();
            Physics.SyncTransforms();
            Debug.Log($"[Ícaro] Ajustes manuais ({s_Scope}), no fim: {s_Generic} objetos ajustados, {s_GenericDeleted} apagados, " +
                $"{s_Clones} cópias recriadas, {s_Missing} ajustes sem objeto.");
        }

        // Aplica os ajustes que já acham o objeto; repete enquanto cópias novas abrirem caminho para outros
        static void RunWaiting()
        {
            bool progress = true;
            while (progress && s_Waiting.Count > 0)
            {
                progress = false;
                for (int i = 0; i < s_Waiting.Count; i++)
                {
                    ManualAdjustments.Entry e = s_Waiting[i];
                    bool done = e.Added ? TryClone(e) : TryGeneric(e);
                    if (!done)
                        continue;
                    s_Waiting.RemoveAt(i--);
                    progress = true;
                }
            }
        }

        static bool TryGeneric(ManualAdjustments.Entry e)
        {
            if (!s_ByRef.TryGetValue(e.Key, out Transform t) || !t)
                return false;
            if (e.Deleted)
            {
                Object.DestroyImmediate(t.gameObject);
                s_GenericDeleted++;
                return true;
            }
            if (!string.IsNullOrEmpty(e.ParentRef))
            {
                Transform parent = Resolve(e.ParentRef, out bool sceneRoot);
                if (!parent && !sceneRoot)
                    return false;   // o pai ainda não nasceu
                t.SetParent(parent, false);
            }
            t.localPosition = e.Position;
            t.localRotation = e.Rotation;
            t.localScale = e.Scale;
            if (t.gameObject.activeSelf == e.Hidden)
                t.gameObject.SetActive(!e.Hidden);
            s_Generic++;
            return true;
        }

        static bool IsCopyModel(string model) =>
            !string.IsNullOrEmpty(model) && (model.StartsWith(k_CloneTag) || model.StartsWith(k_AssetTag));

        static bool TryClone(ManualAdjustments.Entry e)
        {
            Transform parent = Resolve(e.ParentRef, out bool sceneRoot);
            if (!parent && !sceneRoot && !string.IsNullOrEmpty(e.ParentRef))
                return false;
            if (!parent && !sceneRoot)
                parent = s_Root;

            GameObject go;
            if (e.Model.StartsWith(k_AssetTag))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(e.Model.Substring(k_AssetTag.Length));
                if (!asset)
                    return false;
                go = (GameObject)PrefabUtility.InstantiatePrefab(asset, s_Scene);
                go.transform.SetParent(parent, false);
            }
            else
            {
                string source = e.Model.Substring(k_CloneTag.Length);
                if (!s_ByRef.TryGetValue(source, out Transform original) || !original)
                    return false;
                go = Object.Instantiate(original.gameObject, parent, false);
                foreach (GeneratedPiece marker in go.GetComponentsInChildren<GeneratedPiece>(true))
                    Object.DestroyImmediate(marker);
                foreach (GeneratedPieceIndex marker in go.GetComponentsInChildren<GeneratedPieceIndex>(true))
                    Object.DestroyImmediate(marker);
            }
            if (!string.IsNullOrEmpty(e.Name))
                go.name = e.Name;
            PoseAdded(go, e);
            s_Clones++;
            return true;
        }

        static Transform AddedParent(ManualAdjustments.Entry e)
        {
            if (e.Local)
            {
                Transform p = Resolve(e.ParentRef, out bool sceneRoot);
                return p || sceneRoot ? p : s_Root;
            }
            return string.IsNullOrEmpty(e.ParentPath) ? s_Root : s_Root.Find(e.ParentPath) ?? s_Root;
        }

        static void PoseAdded(GameObject go, ManualAdjustments.Entry e)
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
                t.SetPositionAndRotation(e.Position, e.Rotation);
                t.localScale = e.Scale;
            }
            var piece = go.GetComponent<GeneratedPiece>();
            if (!piece)
                piece = go.AddComponent<GeneratedPiece>();
            piece.Key = e.Key;
            piece.Model = e.Model;
            piece.GeneratedPosition = t.position;
            piece.GeneratedRotation = t.rotation;
            piece.GeneratedScale = t.localScale;
            if (e.Hidden)
                go.SetActive(false);
            // Os filhos da cópia ganham referência própria ("@+chave/..."), para ajustes neles também valerem
            string reference = "@" + e.Key;
            s_RefOf[t] = reference;
            s_ByRef[reference] = t;
            AssignUnder(t, reference, 0, s_RefOf, s_ByRef);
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
        }

        // Depois de salvar a cena gerada: a identidade e a pose de cada objeto rastreado
        public static void TakeSnapshot(Scene scene)
        {
            if (s_Scope == null || s_RefOf == null)
                return;
            AssignRefs(scene, 2, s_RefOf, s_ByRef);
            WriteSnapshot(scene, s_Scope, s_Generation, s_RefOf);
        }

        static void WriteSnapshot(Scene scene, string scope, string generation, Dictionary<Transform, string> refOf)
        {
            var list = refOf.Where(p => p.Key && p.Key.gameObject.scene == scene && !IsPieceRoot(p.Key))
                .OrderBy(p => p.Value, System.StringComparer.Ordinal).ToList();
            var objects = list.Select(p => (Object)p.Key.gameObject).ToArray();
            var ids = new GlobalObjectId[objects.Length];
            GlobalObjectId.GetGlobalObjectIdsSlow(objects, ids);
            var snapshot = new Snapshot { Scene = scene.path, Scope = scope, Generation = generation };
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
            string path = SnapshotPath(scope);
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

        static Snapshot LoadSnapshot(string scope)
        {
            string path = SnapshotPath(scope);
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
            if (Object.FindObjectsByType<GeneratedPieceIndex>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0)
                return;
            Debug.Log("[Ícaro] Ajustes manuais: salvando o que foi mexido na cena antes de gerar de novo.");
            Save(true);
        }

        [MenuItem("Ícaro/Ajustes manuais/Salvar ajustes da cena", priority = 200)]
        static void SaveMenu() => Save(false);

        static readonly Regex k_CopySuffix = new Regex(@"\s\(\d+\)$");

        static void Save(bool auto)
        {
            GeneratedPieceIndex[] indices = Object.FindObjectsByType<GeneratedPieceIndex>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (indices.Length == 0)
            {
                if (!auto)
                    EditorUtility.DisplayDialog("Ajustes manuais", "Esta cena não tem peças marcadas. Gere a cena de novo (a marca " +
                        "entrou agora) e depois ajuste as peças.", "OK");
                return;
            }
            GeneratedPieceIndex mainIndex = indices[0];
            string scope = mainIndex.Scope;
            Transform root = mainIndex.transform;
            Scene scene = root.gameObject.scene;

            ManualAdjustments data = ManualAdjustments.Load(true);
            Backup();
            Undo.RecordObject(data, "Salvar ajustes manuais");

            // Retrato da geração: só vale se for desta cena e desta geração
            Snapshot snapshot = LoadSnapshot(scope);
            if (snapshot != null && (snapshot.Scene != scene.path || string.IsNullOrEmpty(mainIndex.Generation) ||
                snapshot.Generation != mainIndex.Generation))
            {
                Debug.LogWarning("[Ícaro] Ajustes manuais: o retrato guardado é de outra geração da cena; só as peças marcadas " +
                    "entram neste salvamento. Gere a cena de novo para rastrear todos os objetos.");
                snapshot = null;
            }
            if (snapshot == null && !auto)
                Debug.LogWarning("[Ícaro] Ajustes manuais: sem o retrato da geração, filhos, malhas juntas e cópias de objetos sem " +
                    "marca não entram. Gere a cena de novo uma vez com esta versão.");

            // Objetos do retrato, como estão agora (null = apagado)
            var tracked = new Dictionary<Transform, Record>();
            GameObject[] resolved = null;
            if (snapshot != null)
            {
                var ids = new GlobalObjectId[snapshot.Records.Count];
                for (int i = 0; i < ids.Length; i++)
                    GlobalObjectId.TryParse(snapshot.Records[i].Id, out ids[i]);
                var objects = new Object[ids.Length];
                GlobalObjectId.GlobalObjectIdentifiersToObjectsSlow(ids, objects);
                resolved = objects.Select(o => o as GameObject).ToArray();
                for (int i = 0; i < resolved.Length; i++)
                    if (resolved[i] && resolved[i].scene == scene)
                        tracked[resolved[i].transform] = snapshot.Records[i];
            }

            // Cópias de peças marcadas levam a marca da original: a mais perto da pose gerada continua a original, as
            // outras viram adicionadas com chave própria
            var present = new Dictionary<string, GeneratedPiece>();
            var addedPieces = new List<GeneratedPiece>();
            foreach (var group in Object.FindObjectsByType<GeneratedPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(p => !string.IsNullOrEmpty(p.Key) && p.gameObject.scene == scene).GroupBy(p => p.Key))
            {
                var list = group.OrderBy(p => (p.transform.position - p.GeneratedPosition).sqrMagnitude).ToList();
                if (group.Key.StartsWith("+"))
                    addedPieces.Add(list[0]);
                else
                    present[group.Key] = list[0];
                list.RemoveAt(0);
                foreach (GeneratedPiece copy in list)
                {
                    Undo.RecordObject(copy, "Salvar ajustes manuais");
                    if (KitSource(copy.gameObject) == null && !IsBlock(copy.Model))
                        copy.Model = k_CloneTag + "@" + group.Key;   // construção, montanha, cópia de cópia: clone da original
                    copy.Key = NewKey();
                    addedPieces.Add(copy);
                }
            }

            // Objetos novos (sem marca e fora do retrato): peças do kit arrastadas, cópias de qualquer coisa, prefabs
            var refOfNow = new Dictionary<Transform, string>();
            foreach (var pair in tracked)
                refOfNow[pair.Key] = pair.Value.Ref;
            int skippedNew = 0;
            if (snapshot != null)
            {
                Dictionary<string, List<Transform>> byName = KnownByName(tracked.Keys);
                foreach (GameObject top in scene.GetRootGameObjects())
                    FindNew(top.transform, tracked, byName, refOfNow, addedPieces, ref skippedNew);
            }
            else
            {
                foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    GameObject go = t.gameObject;
                    if (go.scene != scene || go.GetComponent<GeneratedPiece>() || !PrefabUtility.IsOutermostPrefabInstanceRoot(go) ||
                        KitSource(go) == null)
                        continue;
                    addedPieces.Add(MarkNew(go, null));
                }
            }

            // Peças marcadas do índice
            int moved = 0, hidden = 0, deleted = 0, restored = 0;
            foreach (GeneratedPieceIndex index in indices)
            {
                Dictionary<string, ManualAdjustments.Entry> map = data.ForScope(index.Scope);
                foreach (string key in index.Keys)
                {
                    map.TryGetValue(key, out ManualAdjustments.Entry entry);
                    if (!present.TryGetValue(key, out GeneratedPiece piece))
                    {
                        entry ??= Add(data, index.Scope, key);
                        entry.Deleted = true;
                        deleted++;
                        continue;
                    }

                    Transform t = piece.transform;
                    bool off = !piece.gameObject.activeSelf;
                    bool changed = (t.position - piece.GeneratedPosition).sqrMagnitude > 1e-6f ||
                        Quaternion.Angle(t.rotation, piece.GeneratedRotation) > 0.05f ||
                        (t.localScale - piece.GeneratedScale).sqrMagnitude > 1e-6f;
                    if (!off && !changed)
                    {
                        if (entry != null)
                        {
                            data.Entries.Remove(entry);
                            restored++;
                        }
                        continue;
                    }

                    entry ??= Add(data, index.Scope, key);
                    entry.Deleted = false;
                    entry.Hidden = off;
                    entry.Position = t.position;
                    entry.Rotation = t.rotation;
                    entry.Scale = t.localScale;
                    if (off)
                        hidden++;
                    else
                        moved++;
                }
            }

            // Qualquer outro objeto do retrato: apagado, movido, desligado ou com outro pai
            int genericChanged = 0, genericDeleted = 0;
            if (snapshot != null)
            {
                Dictionary<string, ManualAdjustments.Entry> map = data.ForScope(scope);
                var gone = new HashSet<string>();
                for (int i = 0; i < snapshot.Records.Count; i++)
                {
                    Record r = snapshot.Records[i];
                    GameObject go = resolved[i];
                    if (!go || go.scene != scene)
                    {
                        gone.Add(r.Ref);
                        // Apagado junto com o pai (ou com a peça): basta o do pai
                        if (r.ParentRef != null && (gone.Contains(r.ParentRef) || PieceGone(r.ParentRef, present, indices)))
                            continue;
                        map.TryGetValue(r.Ref, out ManualAdjustments.Entry dead);
                        dead ??= Add(data, scope, r.Ref);
                        dead.Deleted = true;
                        genericDeleted++;
                        continue;
                    }

                    Transform t = go.transform;
                    string parentNow = ParentRefOf(t, refOfNow);
                    bool reparented = parentNow != r.ParentRef;
                    bool changed = reparented || go.activeSelf != r.Active ||
                        (t.localPosition - r.P).sqrMagnitude > 1e-6f || Quaternion.Angle(t.localRotation, r.R) > 0.05f ||
                        (t.localScale - r.S).sqrMagnitude > 1e-6f;
                    if (!changed)
                        continue;   // como no retrato: o ajuste já salvo (se houver) continua valendo
                    map.TryGetValue(r.Ref, out ManualAdjustments.Entry entry);
                    entry ??= Add(data, scope, r.Ref);
                    entry.Local = true;
                    entry.Deleted = false;
                    entry.Hidden = !go.activeSelf;
                    entry.Position = t.localPosition;
                    entry.Rotation = t.localRotation;
                    entry.Scale = t.localScale;
                    if (reparented)
                        entry.ParentRef = parentNow ?? "";
                    genericChanged++;
                }
            }

            // Adicionadas: grava cada uma; as que sumiram da cena (apagadas) saem do asset
            var addedKeys = new HashSet<string>();
            foreach (GeneratedPiece piece in addedPieces)
            {
                string source = KitSource(piece.gameObject);
                bool block = source == null && IsBlock(piece.Model);
                bool copy = source == null && !block && IsCopyModel(piece.Model);
                if (source == null && !block && !copy)
                {
                    Debug.LogWarning($"[Ícaro] Ajustes manuais: não sei recriar {piece.name} (não é peça do kit, bloco nem cópia " +
                        "de algo gerado); fica de fora.", piece);
                    continue;
                }
                addedKeys.Add(piece.Key);
                ManualAdjustments.Entry entry = data.ForScope(scope).TryGetValue(piece.Key, out var found) ? found : Add(data, scope, piece.Key);
                Transform t = piece.transform;
                entry.Added = true;
                entry.Deleted = false;
                entry.Hidden = !piece.gameObject.activeSelf;
                entry.Model = block || copy ? piece.Model : Path.GetFileNameWithoutExtension(source);
                entry.Folder = block ? PicosBuilder.BlockFolderTag : copy ? "" : Path.GetDirectoryName(source).Replace('\\', '/');
                entry.Name = piece.name;
                entry.Local = true;
                entry.ParentRef = ParentRefOf(t, refOfNow) ?? "";
                entry.ParentPath = t.parent && t.parent.IsChildOf(root) ? PathFrom(root, t.parent) : "";
                entry.Position = t.localPosition;
                entry.Rotation = t.localRotation;
                entry.Scale = t.localScale;
                piece.GeneratedPosition = t.position;
                piece.GeneratedRotation = t.rotation;
                piece.GeneratedScale = t.localScale;
            }
            int removedAdds = data.Entries.RemoveAll(e => e.Added && e.Scope == scope && !addedKeys.Contains(e.Key));

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            // Retrato novo: o estado salvo agora (com as cópias e os filhos delas), para o próximo salvamento comparar
            if (snapshot != null && !auto && !string.IsNullOrEmpty(scene.path))
            {
                EditorSceneManager.SaveScene(scene);
                foreach (GeneratedPiece piece in Object.FindObjectsByType<GeneratedPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (piece.gameObject.scene == scene && !string.IsNullOrEmpty(piece.Key))
                    {
                        string reference = "@" + piece.Key;
                        refOfNow[piece.transform] = reference;
                        bool original = piece.transform.Cast<Transform>().Any(tracked.ContainsKey);
                        if (!original)
                            AssignUnder(piece.transform, reference, 0, refOfNow, new Dictionary<string, Transform>());
                    }
                WriteSnapshot(scene, scope, mainIndex.Generation, refOfNow);
            }

            string message = $"{moved} peças movidas, {hidden} desligadas, {deleted} apagadas; {genericChanged} outros objetos " +
                $"mexidos, {genericDeleted} apagados; {addedKeys.Count} adicionadas ou copiadas ({removedAdds} apagadas depois); " +
                $"{restored} voltaram ao lugar gerado" + (skippedNew > 0 ? $"; {skippedNew} objetos novos sem origem ficaram de fora (veja os avisos)" : "") + ".";
            Debug.Log($"[Ícaro] Ajustes manuais salvos em {ManualAdjustments.AssetPath}: {message} Valem na próxima geração.", data);
            if (!auto)
                EditorUtility.DisplayDialog("Ajustes manuais", "Ajustes salvos.\n\n" + message + "\n\nUma cópia do arquivo anterior fica em " +
                    "UserSettings/Icaro/Backups.", "OK");
        }

        static bool PieceGone(string parentRef, Dictionary<string, GeneratedPiece> present, GeneratedPieceIndex[] indices)
        {
            if (!parentRef.StartsWith("@"))
                return false;
            string key = parentRef.Substring(1);
            return !present.ContainsKey(key) && !key.StartsWith("+") && indices.Any(i => i.Keys.Contains(key));
        }

        // Desce pela cena achando o objeto mais alto de cada coisa nova
        static void FindNew(Transform t, Dictionary<Transform, Record> tracked, Dictionary<string, List<Transform>> byName,
            Dictionary<Transform, string> refOfNow, List<GeneratedPiece> addedPieces, ref int skipped)
        {
            if (t.hideFlags != HideFlags.None)
                return;
            if (tracked.ContainsKey(t))
            {
                foreach (Transform child in t)
                    FindNew(child, tracked, byName, refOfNow, addedPieces, ref skipped);
                return;
            }
            var piece = t.GetComponent<GeneratedPiece>();
            if (piece && !string.IsNullOrEmpty(piece.Key))
            {
                // Peça original: os filhos estão no retrato; cópia: tudo nela vem junto
                if (t.Cast<Transform>().Any(tracked.ContainsKey))
                    foreach (Transform child in t)
                        FindNew(child, tracked, byName, refOfNow, addedPieces, ref skipped);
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
            piece.GeneratedPosition = go.transform.position;
            piece.GeneratedRotation = go.transform.rotation;
            piece.GeneratedScale = go.transform.localScale;
            return piece;
        }

        static string BaseName(string name) => k_CopySuffix.Replace(name, "");

        static Dictionary<string, List<Transform>> KnownByName(IEnumerable<Transform> tracked)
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

        static ManualAdjustments.Entry Add(ManualAdjustments data, string scope, string key)
        {
            var e = new ManualAdjustments.Entry { Scope = scope, Key = key };
            data.Entries.Add(e);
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
                p.transform.SetPositionAndRotation(p.GeneratedPosition, p.GeneratedRotation);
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
            GeneratedPieceIndex index = Object.FindFirstObjectByType<GeneratedPieceIndex>(FindObjectsInactive.Include);
            Snapshot snapshot = index ? LoadSnapshot(index.Scope) : null;
            if (snapshot != null && snapshot.Generation == index.Generation)
            {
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
            if (!EditorUtility.DisplayDialog("Ajustes manuais", $"Esquecer os {data.Entries.Count} ajustes salvos? A próxima " +
                "geração põe tudo no lugar do código. (Uma cópia fica nos backups.)", "Esquecer", "Cancelar"))
                return;
            Backup();
            Undo.RecordObject(data, "Esquecer ajustes manuais");
            data.Entries.Clear();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }
    }
}
