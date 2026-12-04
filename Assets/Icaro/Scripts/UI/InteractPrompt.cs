using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Icaro
{
    // Aviso de interação no meio da tela ("[G] Ligar o guincho"), no estilo do "[G] Conversar" dos NPCs, para objetos do
    // mundo que o jogador usa (o elevador de carga do Bosque). Quem pede o aviso é o dono; o último que pediu fica na
    // tela até soltar. Pressed diz se a tecla de interagir (a da loja, G) foi apertada agora, só com o jogo livre (sem
    // conversa, loja, cartas nem menu).
    public static class InteractPrompt
    {
        static TextMeshProUGUI s_Text;
        static Object s_Owner;

        // Jogo livre para interagir (cursor preso e nenhuma tela aberta)
        public static bool Free =>
            Cursor.lockState == CursorLockMode.Locked && !DialogueUI.Talking &&
            !(ShopUI.Instance && ShopUI.Instance.IsOpen) && !(ItemDraft.Instance && ItemDraft.Instance.IsOpen);

        public static bool Pressed
        {
            get
            {
                Keyboard keyboard = Keyboard.current;
                return Free && keyboard != null && keyboard[GameSettings.ShopKey].wasPressedThisFrame;
            }
        }

        // Mostra 'label' (null ou vazio esconde, se o aviso for deste dono)
        public static void Set(Object owner, string label)
        {
            bool show = !string.IsNullOrEmpty(label) && Free;
            if (!show)
            {
                if (s_Owner == owner && s_Text)
                {
                    s_Text.gameObject.SetActive(false);
                    s_Owner = null;
                }
                return;
            }

            Ensure();
            s_Owner = owner;
            string text = $"[{GameSettings.KeyName(GameSettings.ShopKey)}] {label}";
            if (s_Text.text != text)
                s_Text.text = text;
            if (!s_Text.gameObject.activeSelf)
                s_Text.gameObject.SetActive(true);
        }

        static void Ensure()
        {
            if (s_Text)
                return;
            var root = new GameObject("AvisoInteracao");
            Canvas canvas = ItemUI.CreateCanvas(root.transform, "AvisoInteracao", 45);
            s_Text = ItemUI.Text("Aviso", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -120f),
                new Vector2(700f, 40f), 28f, TextAlignmentOptions.Center, MenuKit.Accent);
            TMP_FontAsset font = ItemFonts.VisorWide;
            if (font)
                s_Text.font = font;
            s_Text.gameObject.SetActive(false);
        }
    }
}
