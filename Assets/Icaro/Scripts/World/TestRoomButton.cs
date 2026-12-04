using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Icaro
{
    // Botão do painel da sala de testes (TestRoom): clique esquerdo e direito com ações diferentes e destaque ao passar
    // o mouse
    public class TestRoomButton : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Action Left;
        public Action Right;
        public Image Background;
        public Color Normal;
        public Color Hover;

        public void OnPointerClick(PointerEventData eventData)
        {
            Action action = eventData.button == PointerEventData.InputButton.Right ? Right ?? Left : Left;
            if (action == null)
                return;
            UiSounds.Play(UiSounds.Click, 0.5f);
            action();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Background)
                Background.color = Hover;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Background)
                Background.color = Normal;
        }

        void OnDisable()
        {
            if (Background)
                Background.color = Normal;
        }
    }
}
