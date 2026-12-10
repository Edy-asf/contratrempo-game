using UnityEngine;

namespace Icaro
{
    // Uma posição de câmera de um plano do trailer, relativa à âncora do plano (um objeto da cena achado pelo nome):
    // Offset em metros nos eixos da âncora girados só pelo giro Y dela (x direita, y cima, z frente), Euler em graus
    // (inclinação, giro, rolagem) somado ao giro Y da âncora e o campo de visão vertical.
    [System.Serializable]
    public struct TrailerKey
    {
        public Vector3 Offset;
        public Vector3 Euler;
        public float Fov;

        public TrailerKey(Vector3 offset, Vector3 euler, float fov)
        {
            Offset = offset;
            Euler = euler;
            Fov = fov;
        }

        public static TrailerKey Lerp(TrailerKey a, TrailerKey b, float t) => new TrailerKey(
            Vector3.Lerp(a.Offset, b.Offset, t),
            new Vector3(Mathf.LerpAngle(a.Euler.x, b.Euler.x, t), Mathf.LerpAngle(a.Euler.y, b.Euler.y, t),
                Mathf.LerpAngle(a.Euler.z, b.Euler.z, t)),
            Mathf.Lerp(a.Fov, b.Fov, t));

        // Lido de "ox,oy,oz|pitch,yaw,roll|fov" (o formato dos candidatos no pedido de gravação)
        public static bool TryParse(string text, out TrailerKey key)
        {
            key = default;
            string[] parts = text.Split('|');
            if (parts.Length != 3 || !TryVector(parts[0], out Vector3 offset) || !TryVector(parts[1], out Vector3 euler) ||
                !float.TryParse(parts[2], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float fov))
                return false;
            key = new TrailerKey(offset, euler, fov);
            return true;
        }

        static bool TryVector(string text, out Vector3 value)
        {
            value = default;
            string[] p = text.Split(',');
            if (p.Length != 3)
                return false;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            var s = System.Globalization.NumberStyles.Float;
            bool ok = float.TryParse(p[0], s, c, out value.x) & float.TryParse(p[1], s, c, out value.y) &
                      float.TryParse(p[2], s, c, out value.z);
            return ok;
        }
    }
}
