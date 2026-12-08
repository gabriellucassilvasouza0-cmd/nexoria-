using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>Posição dos botões de toque. Coordenadas de tela da Input System (origem embaixo à esquerda).</summary>
    public static class TouchLayout
    {
        // lado menor da tela: funciona em pé (vertical) e deitado (horizontal)
        static float U { get { return Mathf.Min(Screen.width, Screen.height) * 0.1f; } }

        static Rect Circle(float cxFromRight, float cy, float radiusUnits)
        {
            float r = radiusUnits * U;
            return new Rect(Screen.width - cxFromRight * U - r, cy * U - r, r * 2f, r * 2f);
        }

        public static Rect Attack { get { return Circle(2.2f, 2.2f, 1.2f); } }
        public static Rect Dodge { get { return Circle(5.0f, 1.5f, 0.9f); } }
        public static Rect Block { get { return Circle(1.6f, 5.0f, 0.9f); } }
        /// <summary>CORRER: liga/desliga a corrida (o polegar direito fica livre para atacar).</summary>
        public static Rect Run { get { return Circle(5.0f, 3.6f, 0.8f); } }
        /// <summary>Botão MENU no canto superior direito.</summary>
        public static Rect Menu { get { return new Rect(Screen.width - 2.4f * U, Screen.height - 1.1f * U, 2.1f * U, 0.85f * U); } }
        /// <summary>Botão MAPA, ao lado do MENU.</summary>
        public static Rect Map { get { return new Rect(Screen.width - 4.7f * U, Screen.height - 1.1f * U, 2.1f * U, 0.85f * U); } }
        /// <summary>Botão de ação (entrar/sair de masmorra), acima do ataque; só aparece quando há algo para fazer.</summary>
        public static Rect Interact { get { return new Rect(Screen.width - 6.0f * U, 4.7f * U, 3.0f * U, 0.9f * U); } }

        /// <summary>Converte retângulo de tela (origem embaixo) para coordenadas do IMGUI (origem em cima).</summary>
        public static Rect ToGui(Rect r)
        {
            return new Rect(r.x, Screen.height - r.yMax, r.width, r.height);
        }
    }
}
