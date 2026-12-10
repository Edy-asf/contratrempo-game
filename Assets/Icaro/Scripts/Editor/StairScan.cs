using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Procura escadas sem rampa invisível (pedido do usuário em 2026-12-08): varre a cena com raios de cima para baixo em
    // linhas norte-sul e leste-oeste (0,1 m entre os raios) e acha onde o chão que o jogador pisa sobe em degraus (4 ou
    // mais espelhos iguais de 0,1 a 0,45 m com pisos de 0,2 a 1,1 m). Onde há rampa o raio bate nela e o perfil sai liso,
    // então o que aparece é escada sem rampa. Lances vizinhos viram uma escada só; o relatório lista o lugar, o tamanho e
    // a peça. No Editor: "Ícaro > Diagnóstico > Escadas sem rampa (cena aberta)"; em batch (Unity fechada):
    //   Unity.exe -batchmode -projectPath <projeto> -executeMethod Icaro.EditorTools.StairScan.Run
    //             -stairScene <caminho da cena> -stairOut <arquivo> -quit
    public static class StairScan
    {
        const float k_Step = 0.1f;          // entre os raios de uma linha
        const float k_LineGap = 1f;         // entre as linhas
        const float k_MinRise = 0.1f, k_MaxRise = 0.45f;
        const float k_MinTread = 0.2f, k_MaxTread = 1.1f;
        const int k_MinRisers = 4;

        public struct Flight
        {
            public Vector3 Low, High;       // pé e alto do lance, na linha
            public float Rise, Tread;
            public int Risers;
            public bool AlongX;
            public string Piece;
        }

        public class Stair
        {
            public List<Flight> Flights = new List<Flight>();
            public Bounds Area;
        }

        [MenuItem("Ícaro/Diagnóstico/Escadas sem rampa (cena aberta)")]
        static void ScanOpen()
        {
            string report = Report(EditorSceneManager.GetActiveScene().name, Scan());
            string path = Path.Combine(Application.dataPath, "..", "Logs", "escadas_sem_rampa.txt");
            File.WriteAllText(path, report);
            Debug.Log(report);
        }

        public static void Run()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string scene = Arg(args, "-stairScene"), output = Arg(args, "-stairOut");
            var text = new StringBuilder();
            foreach (string one in scene.Split(';'))
            {
                EditorSceneManager.OpenScene(one, OpenSceneMode.Single);
                text.AppendLine(Report(Path.GetFileNameWithoutExtension(one), Scan()));
            }

            File.WriteAllText(output, text.ToString());
            Debug.Log("[Ícaro] Escadas sem rampa: relatório em " + output);
        }

        static string Arg(string[] args, string name)
        {
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == name)
                    return args[i + 1];
            return "";
        }

        static string Report(string scene, List<Stair> stairs)
        {
            var b = new StringBuilder($"== {scene}: {stairs.Count} escadas sem rampa\n");
            foreach (Stair s in stairs)
            {
                Flight f = s.Flights[0];
                float width = s.Flights.Count * k_LineGap;
                b.AppendLine($"centro {Fmt(s.Area.center)} | {f.Risers} degraus de {f.Rise:0.00} m, piso {f.Tread:0.00} m, " +
                             $"largura ~{width:0} m, {(f.AlongX ? "sobe em x" : "sobe em z")} | pé {Fmt(f.Low)} alto {Fmt(f.High)} | {f.Piece}");
            }

            return b.ToString();
        }

        static string Fmt(Vector3 v) => $"({v.x:0.0}, {v.y:0.0}, {v.z:0.0})";

        // Caixa do que dá para pisar: colisores fixos, sem os gigantes (mar, paredes do mapa)
        static Bounds WalkableBounds()
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
            {
                if (c.isTrigger || !c.enabled)
                    continue;
                Bounds b = c.bounds;
                if (b.size.x > 3000f || b.size.z > 3000f)
                    continue;
                if (!any)
                    bounds = b;
                else
                    bounds.Encapsulate(b);
                any = true;
            }

            return bounds;
        }

        public static List<Stair> Scan()
        {
            Physics.SyncTransforms();
            Bounds area = WalkableBounds();
            float top = area.max.y + 5f, length = area.max.y - area.min.y + 10f;
            var flights = new List<Flight>();
            int linesX = Mathf.CeilToInt(area.size.z / k_LineGap), linesZ = Mathf.CeilToInt(area.size.x / k_LineGap);
            int samplesX = Mathf.CeilToInt(area.size.x / k_Step), samplesZ = Mathf.CeilToInt(area.size.z / k_Step);
            try
            {
                // Linhas ao longo de x (uma por z) e ao longo de z (uma por x)
                ScanLines(area, top, length, linesX, samplesX, true, flights);
                ScanLines(area, top, length, linesZ, samplesZ, false, flights);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            return Group(flights);
        }

        static void ScanLines(Bounds area, float top, float length, int lines, int samples, bool alongX, List<Flight> flights)
        {
            const int batchLines = 64;
            var heights = new float[samples];
            var pieces = new Collider[samples];
            for (int first = 0; first < lines; first += batchLines)
            {
                EditorUtility.DisplayProgressBar("Ícaro", $"Escadas sem rampa ({(alongX ? "x" : "z")}): linha {first} de {lines}",
                    (float)first / lines);
                int count = Mathf.Min(batchLines, lines - first);
                var commands = new NativeArray<RaycastCommand>(count * samples, Allocator.TempJob);
                var hits = new NativeArray<RaycastHit>(count * samples, Allocator.TempJob);
                var parameters = new QueryParameters(Physics.DefaultRaycastLayers, false, QueryTriggerInteraction.Ignore, false);
                for (int l = 0; l < count; l++)
                {
                    float across = (alongX ? area.min.z : area.min.x) + (first + l + 0.5f) * k_LineGap;
                    for (int i = 0; i < samples; i++)
                    {
                        float along = (alongX ? area.min.x : area.min.z) + i * k_Step;
                        var origin = alongX ? new Vector3(along, top, across) : new Vector3(across, top, along);
                        commands[l * samples + i] = new RaycastCommand(origin, Vector3.down, parameters, length);
                    }
                }

                RaycastCommand.ScheduleBatch(commands, hits, 256, 1).Complete();
                for (int l = 0; l < count; l++)
                {
                    for (int i = 0; i < samples; i++)
                    {
                        RaycastHit hit = hits[l * samples + i];
                        Collider c = hit.collider;
                        heights[i] = c ? hit.point.y : float.NaN;
                        pieces[i] = c;
                    }

                    float across = (alongX ? area.min.z : area.min.x) + (first + l + 0.5f) * k_LineGap;
                    FindFlights(heights, pieces, area, across, alongX, flights);
                }

                commands.Dispose();
                hits.Dispose();
            }
        }

        // Espelhos (saltos de altura entre dois raios vizinhos) em fila, iguais, com pisos planos e iguais entre eles
        static void FindFlights(float[] h, Collider[] pieces, Bounds area, float across, bool alongX, List<Flight> flights)
        {
            var risers = new List<(int index, float rise)>();
            for (int i = 0; i + 1 < h.Length; i++)
            {
                if (float.IsNaN(h[i]) || float.IsNaN(h[i + 1]))
                {
                    Close(risers, h, pieces, area, across, alongX, flights);
                    continue;
                }

                float d = h[i + 1] - h[i];
                if (Mathf.Abs(d) < 0.03f)
                    continue;
                bool riser = Mathf.Abs(d) >= k_MinRise && Mathf.Abs(d) <= k_MaxRise;
                if (riser && risers.Count > 0)
                {
                    (int index, float rise) last = risers[risers.Count - 1];
                    float tread = (i - last.index) * k_Step;
                    bool sameWay = Mathf.Sign(d) == Mathf.Sign(last.rise) && Mathf.Abs(Mathf.Abs(d) - Mathf.Abs(last.rise)) < 0.08f;
                    bool sameTread = risers.Count < 2 || Mathf.Abs(tread - (last.index - risers[risers.Count - 2].index) * k_Step) < 0.16f;
                    if (!sameWay || !sameTread || tread < k_MinTread || tread > k_MaxTread)
                        Close(risers, h, pieces, area, across, alongX, flights);
                }
                else if (!riser)
                {
                    // Rampa, terreno ou quina: o que vinha acaba aqui
                    Close(risers, h, pieces, area, across, alongX, flights);
                    continue;
                }

                if (riser)
                    risers.Add((i, d));
            }

            Close(risers, h, pieces, area, across, alongX, flights);
        }

        static void Close(List<(int index, float rise)> risers, float[] h, Collider[] pieces, Bounds area, float across,
            bool alongX, List<Flight> flights)
        {
            if (risers.Count >= k_MinRisers)
            {
                // Pisos planos: entre dois espelhos a altura quase não muda (terreno em ondas e pedras soltas ficam de fora)
                bool flat = true;
                for (int r = 0; r + 1 < risers.Count && flat; r++)
                    for (int i = risers[r].index + 1; i < risers[r + 1].index && flat; i++)
                        flat = Mathf.Abs(h[i + 1] - h[i]) < 0.03f;
                if (flat)
                {
                    int a = risers[0].index, b = risers[risers.Count - 1].index + 1;
                    float rise = 0f;
                    foreach ((int index, float rise) r in risers)
                        rise += Mathf.Abs(r.rise);
                    Vector3 Point(int i)
                    {
                        float along = (alongX ? area.min.x : area.min.z) + i * k_Step;
                        return alongX ? new Vector3(along, h[i], across) : new Vector3(across, h[i], along);
                    }

                    bool up = risers[0].rise > 0f;
                    Collider piece = pieces[(a + b) / 2];
                    flights.Add(new Flight
                    {
                        Low = Point(up ? a : b), High = Point(up ? b : a), Rise = rise / risers.Count,
                        Tread = (risers[risers.Count - 1].index - risers[0].index) * k_Step / (risers.Count - 1),
                        Risers = risers.Count, AlongX = alongX, Piece = piece ? PathOf(piece.transform) : "?"
                    });
                }
            }

            risers.Clear();
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (int i = 0; t && i < 4; i++, t = t.parent)
                parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        // Lances na mesma direção, em linhas vizinhas e no mesmo lugar, viram uma escada
        static List<Stair> Group(List<Flight> flights)
        {
            var stairs = new List<Stair>();
            foreach (Flight f in flights)
            {
                Stair home = null;
                foreach (Stair s in stairs)
                {
                    Flight o = s.Flights[s.Flights.Count - 1];
                    if (o.AlongX != f.AlongX)
                        continue;
                    Vector3 d = f.Low - o.Low;
                    float acrossGap = f.AlongX ? Mathf.Abs(d.z) : Mathf.Abs(d.x);
                    float alongGap = f.AlongX ? Mathf.Abs(d.x) : Mathf.Abs(d.z);
                    if (acrossGap <= k_LineGap * 1.5f && alongGap < 1.5f && Mathf.Abs(d.y) < 0.6f)
                    {
                        home = s;
                        break;
                    }
                }

                if (home == null)
                {
                    home = new Stair { Area = new Bounds(f.Low, Vector3.zero) };
                    stairs.Add(home);
                }

                home.Flights.Add(f);
                home.Area.Encapsulate(f.Low);
                home.Area.Encapsulate(f.High);
            }

            // Um lance numa linha só (1 m) é mureta em degraus, banzo ou empena escalonada, não escada de andar
            stairs.RemoveAll(s => s.Flights.Count < 2);
            stairs.Sort((a, b) => b.Flights.Count.CompareTo(a.Flights.Count));
            return stairs;
        }
    }
}
