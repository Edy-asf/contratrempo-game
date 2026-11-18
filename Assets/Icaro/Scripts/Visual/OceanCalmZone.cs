using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Água parada no mar Icaro/Ocean (pedido do usuário em 2026-11-17: no pátio inundado do Palácio Afogado e na bacia
    // do Santuário dos Guardiões a água fica parada). Retângulo no plano: a escala x e z do objeto é o lado inteiro,
    // girado pelo objeto no eixo vertical; dentro dele as ondas, as marolas e a espuma somem, e voltam aos poucos até
    // 'Feather' metros fora dele. O OceanSurface manda as zonas para o shader a cada quadro (até 8).
    [ExecuteAlways]
    public class OceanCalmZone : MonoBehaviour
    {
        public const int Max = 8;

        [Tooltip("Metros fora do retângulo até as ondas voltarem inteiras")]
        public float Feather = 3f;

        static readonly List<OceanCalmZone> s_Zones = new List<OceanCalmZone>();

        public static IReadOnlyList<OceanCalmZone> Zones => s_Zones;

        void OnEnable() => s_Zones.Add(this);

        void OnDisable() => s_Zones.Remove(this);

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.3f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f),
                new Vector3(transform.lossyScale.x, 0.2f, transform.lossyScale.z));
            Gizmos.DrawCube(Vector3.zero, Vector3.one);
        }
    }
}
