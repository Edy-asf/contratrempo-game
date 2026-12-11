using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Game view em tela cheia de verdade dentro do Editor (pedido do usuário em 2026-12-10: o Play Maximized deixava as
    // barras do Unity). "Ícaro > Game view em tela cheia" (Ctrl+Alt+Shift+F) abre uma segunda Game view sem bordas e sem a
    // barra dela, cobrindo o monitor principal; o mesmo atalho fecha. Ao sair do Play ela fecha sozinha. A Game view
    // normal continua aberta por trás (as duas desenham a mesma câmera). No Windows a janela vira "sempre por cima"
    // (SetWindowPos com HWND_TOPMOST), senão a barra de tarefas fica na frente dela. O atalho não é um atalho do Unity
    // (Ctrl+Shift+F e Ctrl+Alt+F já eram dele e abriam a janela de conflito, escondida atrás da tela cheia): é lido
    // direto do teclado do Windows a cada atualização do Editor, só com o Unity em primeiro plano. Ctrl+P (parar o
    // Play) também fecha.
    [InitializeOnLoad]
    public static class GameViewFullscreen
    {
        static EditorWindow s_Window;
        static int s_TopmostTries;

#if UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy,
            uint flags);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        static readonly IntPtr k_Topmost = new IntPtr(-1);
        static bool s_ComboDown;

        // Ctrl+Alt+Shift+F com uma janela do Unity em primeiro plano abre ou fecha a tela cheia
        static void PollShortcut()
        {
            bool down = (GetAsyncKeyState(0x11) & 0x8000) != 0 && (GetAsyncKeyState(0x12) & 0x8000) != 0 &&
                        (GetAsyncKeyState(0x10) & 0x8000) != 0 && (GetAsyncKeyState(0x46) & 0x8000) != 0;
            if (down && !s_ComboDown)
            {
                GetWindowThreadProcessId(GetForegroundWindow(), out uint process);
                if (process == (uint)System.Diagnostics.Process.GetCurrentProcess().Id)
                    Toggle();
            }
            s_ComboDown = down;
        }
        const uint k_ShowWindow = 0x0040;
#endif

        static GameViewFullscreen()
        {
#if UNITY_EDITOR_WIN
            EditorApplication.update += PollShortcut;
#endif
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    Close();
            };
        }

        [MenuItem("Ícaro/Game view em tela cheia (Ctrl+Alt+Shift+F)", priority = 2000)]
        static void Toggle()
        {
            if (s_Window)
            {
                Close();
                return;
            }

            System.Type type = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            if (type == null)
            {
                Debug.LogWarning("[Ícaro] Não achei a Game view nesta versão do Unity.");
                return;
            }

            s_Window = (EditorWindow)ScriptableObject.CreateInstance(type);
            // Sem a barra de cima da Game view (propriedade interna; se não existir, a barra fica)
            PropertyInfo toolbar = type.GetProperty("showToolbar",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (toolbar != null && toolbar.CanWrite)
                toolbar.SetValue(s_Window, false);

            s_Window.ShowPopup();
            // Monitor principal inteiro, em pontos (com a escala do Windows)
            float scale = Mathf.Max(0.01f, EditorGUIUtility.pixelsPerPoint);
            Resolution screen = Screen.currentResolution;
            s_Window.position = new Rect(0f, 0f, screen.width / scale, screen.height / scale);
            s_Window.Focus();
            s_TopmostTries = 30;
            EditorApplication.update -= MakeTopmost;
            EditorApplication.update += MakeTopmost;
        }

        // Alguns frames depois de abrir, a janela em foco é a nossa: põe na frente da barra de tarefas, cobrindo o monitor
        static void MakeTopmost()
        {
            if (!s_Window || s_TopmostTries-- <= 0)
            {
                EditorApplication.update -= MakeTopmost;
                return;
            }
#if UNITY_EDITOR_WIN
            Resolution screen = Screen.currentResolution;
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out RECT rect))
                return;
            // Só a janela sem bordas que abrimos (do tamanho do monitor, no canto)
            if (Mathf.Abs(rect.Left) > 8 || Mathf.Abs(rect.Top) > 8 || Mathf.Abs(rect.Right - rect.Left - screen.width) > 16)
            {
                s_Window.Focus();
                return;
            }
            SetWindowPos(hwnd, k_Topmost, 0, 0, screen.width, screen.height, k_ShowWindow);
#endif
            EditorApplication.update -= MakeTopmost;
        }

        static void Close()
        {
            if (s_Window)
                s_Window.Close();
            s_Window = null;
        }
    }
}
