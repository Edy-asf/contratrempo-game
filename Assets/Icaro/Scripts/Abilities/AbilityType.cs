namespace Icaro
{
    // Habilidades ativas do Ícaro (vendidas pelo mercante; hoje pela loja depois do chefe). PlayerAbilities guarda
    // até duas nos espaços e as outras no inventário. Os números são salvos (RunCarry): novas sempre no fim.
    public enum AbilityType
    {
        None,
        TimeRewind,
        TimeSlow,

        // Habilidades novas (pedido do usuário em 2026-11-26; escolha livre, sem divisão ofensiva/defensiva nos espaços)
        Singularity, // granada de energia: puxa os inimigos e explode
        Glaive,      // disco que ricocheteia em até 4 inimigos e volta
        Overdrive,   // mira em toda a tela, dano dobrado e munição infinita
        PlasmaCannon, // tiro carregado que explode numa área grande
        Stomp,       // onda de choque (no ar, investida até o chão)
        Aegis,       // imortal por alguns segundos
        Decoy,       // holograma que atrai os inimigos próximos
    }
}
