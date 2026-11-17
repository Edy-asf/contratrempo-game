using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Raiz de uma região dos ajustes manuais (um gerador: "Picos", "Bosque", "Arquipelago"...): a lista de todas as
    // chaves que a geração pôs, para o salvamento perceber as peças que o usuário apagou. Uma cena pode ter várias (a Via
    // tem o Bosque, o desfiladeiro e o Arquipélago); cada objeto pertence à região mais próxima acima dele.
    public class GeneratedPieceIndex : MonoBehaviour
    {
        public string Scope;
        public List<string> Keys = new List<string>();
        public string Generation;   // marca da geração: o retrato dos objetos gerados (UserSettings) só vale para ela
        // Referências a partir desta raiz ("~/filho/neto"), em vez de a partir da cena: a região vale em cenas
        // diferentes (o Arquipélago sozinho e dentro da Via). Sem isto, a região cobre a cena toda (menos as outras
        // regiões), como os Picos e o Bosque.
        public bool RootRelative;
    }
}
