using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Tela de créditos (o GameMenus cria ao abrir a página Credits), no estilo dos menus (MenuStyle): placa do título,
    // painel azul-escuro com o texto e "Voltar" embaixo à esquerda. Esc também volta (tratado pelo GameMenus); Enter
    // volta por aqui.
    public class CreditsScreen : MonoBehaviour
    {
        const string k_Text =
            "<size=120%><b>ÍCARO</b></size>\n\n" +
            "Base: Unity FPS Microgame\n" +
            "Chefes: Ultimate Monsters Pack, de Quaternius (CC BY 4.0)\n" +
            "Nave Dédalo: SPACESHIP - CARGO, de Keremz (CC BY 4.0)\n" +
            "Texturas e céu: Poly Haven (CC0)\n" +
            "Sons de combate: Kenney (CC0)\n" +
            "Música: composta em código para o jogo\n\n" +
            "<size=80%><color=#8CA6C7>Lista completa em Assets/Icaro/CREDITOS.md</color></size>";

        CanvasGroup m_Group;
        float m_Start;
        MenuStyle.PlateButton m_Back;
        readonly List<UnityEngine.Object> m_Owned = new List<UnityEngine.Object>();

        public static CreditsScreen Create(RectTransform layer, MenuKit kit, Action back)
        {
            var screen = MenuStyle.FullRect("TelaCreditos", layer).gameObject.AddComponent<CreditsScreen>();
            screen.Build(kit, back);
            return screen;
        }

        void Build(MenuKit kit, Action back)
        {
            var root = (RectTransform)transform;
            m_Start = Time.unscaledTime;
            m_Group = gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;

            MenuStyle.Backdrop(root, false, m_Owned);
            MenuStyle.Header(root, "Créditos", new Vector2(40f, -70f), 480f, m_Owned);

            // Painel do texto: fundo azul-escuro, contorno e um traço ciano no canto
            const float width = 1100f, height = 640f;
            Image panel = ItemUI.Panel("Painel", root, new Vector2(0f, 1f), new Vector2(50f, -180f),
                new Vector2(width, height), MenuStyle.Fill);
            Color border = MenuStyle.Border;
            ItemUI.Panel("BordaCima", panel.transform, new Vector2(0f, 1f), Vector2.zero, new Vector2(width, 2f), border);
            ItemUI.Panel("BordaBaixo", panel.transform, new Vector2(0f, 0f), Vector2.zero, new Vector2(width, 2f), border);
            ItemUI.Panel("BordaEsq", panel.transform, new Vector2(0f, 1f), Vector2.zero, new Vector2(2f, height), border);
            ItemUI.Panel("BordaDir", panel.transform, new Vector2(1f, 1f), Vector2.zero, new Vector2(2f, height), border);
            ItemUI.Panel("Marca", panel.transform, new Vector2(0f, 1f), Vector2.zero, new Vector2(160f, 6f),
                MenuStyle.Title);

            TextMeshProUGUI text = ItemUI.Text("Texto", panel.transform, new Vector2(0f, 1f), new Vector2(50f, -44f),
                new Vector2(width - 100f, height - 80f), 30f, TextAlignmentOptions.TopLeft, MenuStyle.Text);
            text.lineSpacing = 12f;
            text.text = k_Text;

            m_Back = MenuStyle.Button(root, "Voltar", new Vector2(0f, 0f), new Vector2(50f, 100f), 300f, back,
                m_Owned);
            kit.Add(m_Back);
        }

        void OnDestroy()
        {
            foreach (UnityEngine.Object owned in m_Owned)
            {
                if (owned) Destroy(owned);
            }
        }

        void Update()
        {
            float t = Time.unscaledTime - m_Start;
            m_Group.alpha = Mathf.Clamp01(t / 0.25f);
            // "Voltar" fica aceso: é a única opção (Enter confirma)
            m_Back.Animate(1f, Time.unscaledDeltaTime, true);

            Keyboard keyboard = Keyboard.current;
            if (t > 0.15f && keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                m_Back.OnClick?.Invoke();
        }
    }
}
