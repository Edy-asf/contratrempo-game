using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Tiros inimigos que podem ser rebatidos agora (IParryable): cada um entra ao ligar e sai ao desligar.
    public static class ParryRegistry
    {
        static readonly List<IParryable> s_Items = new List<IParryable>();
        static readonly List<IParryable> s_Found = new List<IParryable>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Items.Clear();

        public static void Add(IParryable item)
        {
            if (item != null && !s_Items.Contains(item))
                s_Items.Add(item);
        }

        public static void Remove(IParryable item) => s_Items.Remove(item);

        // Os que estão a até 'range' de 'eye' e dentro do cone de meio ângulo 'angle' em volta de 'forward' (lista
        // reaproveitada: copiar se for guardar)
        public static List<IParryable> Within(Vector3 eye, Vector3 forward, float range, float angle)
        {
            s_Found.Clear();
            float cos = Mathf.Cos(angle * Mathf.Deg2Rad);
            for (int i = s_Items.Count - 1; i >= 0; i--)
            {
                IParryable item = s_Items[i];
                if (item == null || (item is Object unity && !unity))
                {
                    s_Items.RemoveAt(i);
                    continue;
                }

                if (!item.CanBeParried)
                    continue;
                Vector3 to = item.ParryPosition - eye;
                float distance = to.magnitude;
                if (distance > range)
                    continue;
                // Colado no rosto conta mesmo de lado
                if (distance > 0.6f && Vector3.Dot(to / distance, forward) < cos)
                    continue;
                s_Found.Add(item);
            }

            return s_Found;
        }
    }
}
