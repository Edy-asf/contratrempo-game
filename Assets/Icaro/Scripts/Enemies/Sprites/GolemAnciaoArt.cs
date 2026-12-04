namespace Icaro
{
    // Golem Ancião (mini-chefe da sala 7, pedido do usuário em 2026-11-25): o mesmo corpo do Golem (GolemPedraArt), em
    // pedra quase preta e rachada que vaza a luz lilás do núcleo, sem musgo, com drusas de cristal lilás rompendo a
    // corcova, os ombros, os punhos e a cabeça. O prefab ainda é escalado (MiniBossScale).
    public sealed class GolemAnciaoArt : GolemPedraArt
    {
        public override string Key => "GolemAnciao";
        protected override bool Ancient => true;
    }
}
