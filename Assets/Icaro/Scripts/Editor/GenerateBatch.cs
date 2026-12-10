using System.Reflection;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Gera uma cena em batch (Unity fechada), o mesmo que o menu do gerador: guarda antes os ajustes manuais da cena e
    // salva a cena gerada. Ex.: Unity.exe -batchmode -projectPath <projeto> -executeMethod Icaro.EditorTools.GenerateBatch.Picos -quit
    public static class GenerateBatch
    {
        public static void Picos() => Call(typeof(PicosBuilder), "Generate");

        static void Call(System.Type type, string method)
        {
            MethodInfo m = type.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (m == null)
                throw new System.MissingMethodException(type.Name, method);
            m.Invoke(null, null);
            Debug.Log($"[Ícaro] GenerateBatch: {type.Name}.{method} terminou");
        }
    }
}
