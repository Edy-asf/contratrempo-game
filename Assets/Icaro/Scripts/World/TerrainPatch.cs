using UnityEngine;

namespace Icaro
{
    // Ajuste de relevo feito à mão no Bosque (pedido do usuário em 2026-11-17: poder consertar ele mesmo buracos e
    // morros do chão gerado, como o da frente da escadaria do penhasco). Caixa no plano: a escala x e z do objeto é o
    // lado inteiro, girada pelo objeto no eixo vertical; a altura do objeto (posição y) é a altura alvo do chão. Só vale
    // na próxima geração do Bosque: "Ícaro > Relevo do Bosque > Salvar ajustes de relevo" guarda as caixas (gerar de novo
    // também guarda sozinho antes de apagar a cena) e a geração aplica e põe as caixas de volta na cena.
    [ExecuteAlways]
    public class TerrainPatch : MonoBehaviour
    {
        public enum PatchMode
        {
            Nivelar,   // o chão fica na altura da caixa
            Baixar,    // só o que passa da altura da caixa desce até ela (tapa morros e rocha por cima)
            Subir,     // só o que fica abaixo da altura da caixa sobe até ela (tapa buracos)
        }

        public PatchMode Mode = PatchMode.Subir;

        [Tooltip("Metros fora da caixa em que o chão volta aos poucos ao gerado")]
        public float Feather = 2f;

        void OnDrawGizmos()
        {
            Color color = Mode == PatchMode.Subir ? new Color(0.3f, 1f, 0.4f) :
                Mode == PatchMode.Baixar ? new Color(1f, 0.45f, 0.3f) : new Color(0.4f, 0.7f, 1f);
            Vector3 scale = transform.lossyScale;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f),
                Vector3.one);
            color.a = 0.9f;
            Gizmos.color = color;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(Mathf.Abs(scale.x), 0.05f, Mathf.Abs(scale.z)));
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(Mathf.Abs(scale.x) + 2f * Feather, 0.05f,
                Mathf.Abs(scale.z) + 2f * Feather));
            color.a = 0.25f;
            Gizmos.color = color;
            Gizmos.DrawCube(Vector3.zero, new Vector3(Mathf.Abs(scale.x), 0.05f, Mathf.Abs(scale.z)));
        }
    }
}
