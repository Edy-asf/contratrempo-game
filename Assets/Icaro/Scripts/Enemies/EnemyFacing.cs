using UnityEngine;

namespace Icaro
{
    // Regra dos inimigos que atiram (pedido do usuário em 2026-11-13): o aviso e o disparo só acontecem com o inimigo
    // de frente para o jogador, porque o sprite do aviso e do tiro só existe na vista de frente (como o Golem). A IA gira
    // o corpo com Turn e só conta o aviso e só dispara quando o ângulo que falta fica dentro de FaceAngle da ficha
    // (EnemyDefinition.FaceTurnSpeed/FaceAngle). Inimigo novo que atira usa isto, e a arte dele desenha os clipes de
    // aviso e de ataque só de frente (Draw troca a vista para EnemyView.Front nesses clipes).
    public static class EnemyFacing
    {
        public const float DefaultTurnSpeed = 360f;
        public const float DefaultAngle = 12f;

        // Gira a raiz no plano até o alvo (graus/s a 1,0x, no relógio dos inimigos); devolve o ângulo que ainda falta
        public static float Turn(Transform body, Vector3 target, float degreesPerSecond)
        {
            Vector3 direction = Vector3.ProjectOnPlane(target - body.position, Vector3.up);
            if (direction.sqrMagnitude < 0.01f)
                return 0f;
            Quaternion goal = Quaternion.LookRotation(direction);
            body.rotation = Quaternion.RotateTowards(body.rotation, goal,
                degreesPerSecond * TimeManager.CurrentMultiplier * CombatTiming.DeltaTime);
            return Quaternion.Angle(body.rotation, goal);
        }

        // Ângulo no plano entre a frente do corpo e o alvo
        public static float AngleTo(Transform body, Vector3 target)
        {
            Vector3 direction = Vector3.ProjectOnPlane(target - body.position, Vector3.up);
            Vector3 forward = Vector3.ProjectOnPlane(body.forward, Vector3.up);
            if (direction.sqrMagnitude < 0.01f || forward.sqrMagnitude < 0.0001f)
                return 0f;
            return Vector3.Angle(forward, direction);
        }

        public static float TurnSpeedOf(EnemyStats stats) =>
            stats && stats.Definition ? stats.Definition.FaceTurnSpeed : DefaultTurnSpeed;

        public static float AngleOf(EnemyStats stats) =>
            stats && stats.Definition ? stats.Definition.FaceAngle : DefaultAngle;
    }
}
