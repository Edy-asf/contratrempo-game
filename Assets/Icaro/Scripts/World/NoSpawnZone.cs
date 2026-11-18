using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Caixa onde inimigo nenhum nasce (pedido do usuário em 2026-11-17: nada surgindo dentro das construções feitas no
    // Blender, casas, torres, mercado, termas). Posta pelo gerador em cada construção com parte de dentro; a caixa é a
    // escala do objeto (lado inteiro) em volta da posição dele, girada pelo objeto. O RoomManager confere cada ponto de
    // spawn e cada ponto achado no NavMesh antes de fazer um inimigo nascer.
    [ExecuteAlways]
    public class NoSpawnZone : MonoBehaviour
    {
        static readonly List<NoSpawnZone> s_Zones = new List<NoSpawnZone>();

        void OnEnable() => s_Zones.Add(this);

        void OnDisable() => s_Zones.Remove(this);

        public bool Contains(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            return Mathf.Abs(local.x) <= 0.5f && Mathf.Abs(local.y) <= 0.5f && Mathf.Abs(local.z) <= 0.5f;
        }

        // Algum ponto proibido? 'margin' alarga a conferência pelos lados (o corpo do inimigo)
        public static bool Blocked(Vector3 point, float margin = 0f)
        {
            for (int i = 0; i < s_Zones.Count; i++)
            {
                NoSpawnZone zone = s_Zones[i];
                if (!zone)
                    continue;
                if (zone.Contains(point))
                    return true;
                if (margin <= 0f)
                    continue;
                Transform t = zone.transform;
                Vector3 right = t.right * margin, forward = t.forward * margin;
                if (zone.Contains(point + right) || zone.Contains(point - right) || zone.Contains(point + forward) ||
                    zone.Contains(point - forward))
                    return true;
            }

            return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, Vector3.one);
        }
    }
}
