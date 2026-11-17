using System.Collections;
using UnityEngine;

namespace Icaro
{
    // Acontecimentos do Pé-de-Musgo nos caminhos do Bosque (etapa 5 do Bosque, 2026-11-16): ele ronda o jogador antes da
    // luta, sem nunca atacar fora da arena. Posto pelo gerador do Bosque (BosqueMoments); uma vez por cena carregada,
    // fora de luta, de diálogo e da abertura.
    // - Silhouette: quando o jogador chega a 'Radius' e olha para o lado de 'Source', o vulto enorme aparece parado lá
    //   (como o mundo, congelado no meio do passo, sem o contorno de destaque) com um rosnado baixo; quando o jogador
    //   desvia o olhar (ou chega perto demais), ele some.
    // - Growl: ao passar pelas pegadas, um rosnado sai da mata em 'Source' (com a seta de ameaça apontando para lá) e,
    //   pouco depois, um baque mais longe, em 'Away', como se ele tivesse saltado para longe.
    public class MossStalkerEvent : MonoBehaviour
    {
        public enum EventKind { Silhouette, Growl }

        public EventKind Kind;
        public float Radius = 20f;
        public Transform Source;
        public Transform Away;
        public EnemySpriteSet Set;

        [Tooltip("Silhouette: o vulto só aparece com ele a menos deste ângulo do centro da vista (graus)")]
        public float LookAngle = 40f;

        [Tooltip("Silhouette: some quando sai deste ângulo da vista (graus) ou com o jogador a menos de 'VanishDistance'")]
        public float LoseAngle = 75f;
        public float VanishDistance = 14f;

        bool m_Done;

        void Update()
        {
            if (m_Done || !BossTarget.Exists || !Source || TimeManager.CurrentlyRunning || IntroSequence.Playing ||
                DialogueUI.Talking)
                return;
            if (BossTarget.FlatDistance(transform.position) > Radius)
                return;
            if (Kind == EventKind.Silhouette && (!Set || ViewAngle(Source.position + Vector3.up * 5f) > LookAngle))
                return;

            m_Done = true;
            StartCoroutine(Kind == EventKind.Silhouette ? Sighting() : Growl());
        }

        static float ViewAngle(Vector3 point)
        {
            Camera cam = Camera.main;
            if (!cam)
                return 180f;
            return Vector3.Angle(cam.transform.forward, point - cam.transform.position);
        }

        IEnumerator Sighting()
        {
            var root = new GameObject("PeDeMusgo_Vulto");
            root.SetActive(false);
            root.transform.position = Source.position;
            Vector3 to = BossTarget.Feet - Source.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                root.transform.rotation = Quaternion.LookRotation(to.normalized);
            root.AddComponent<MossStalkerVision>();
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.AddComponent<EnemySpriteView>().Set = Set;
            root.SetActive(true);

            EnemySounds.Play(EnemySounds.MossGrowl, Source.position, 0.9f, 0.8f, 0.05f, 25f);

            // Fica pelo menos 1,2 s; some quando o jogador desvia o olhar ou chega perto
            float shown = 0f;
            while (root)
            {
                shown += Time.deltaTime;
                bool lost = ViewAngle(Source.position + Vector3.up * 5f) > LoseAngle ||
                            BossTarget.Exists && BossTarget.FlatDistance(Source.position) < VanishDistance;
                if (shown > 1.2f && lost || shown > 40f)
                    break;
                yield return null;
            }

            if (root)
                Destroy(root);
        }

        IEnumerator Growl()
        {
            EnemySounds.Play(EnemySounds.MossGrowl, Source.position, 1f, 0.75f, 0.05f, 30f);
            ThreatSignals.Report(Source, 2.5f);
            CameraShake.AddTrauma(0.12f);
            yield return new WaitForSeconds(2.2f);
            if (Away)
                EnemySounds.Play(EnemySounds.MossLand, Away.position, 0.7f, 0.85f, 0.05f, 30f);
        }
    }
}
