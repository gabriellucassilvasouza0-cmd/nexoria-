using Godot;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Botões de toque (coordenadas da tela da Godot: origem no canto superior esquerdo).
    /// Unidade = 10% do lado menor da tela: funciona em pé e deitado.
    /// </summary>
    public static class TouchLayout
    {
        public static Vector2 Screen = new Vector2(1600f, 900f);   // atualizado pelo HUD a cada quadro
        static float U { get { return Mathf.Min(Screen.X, Screen.Y) * 0.1f; } }

        static Rect2 Circle(float cxFromRight, float cyFromBottom, float radiusUnits)
        {
            float r = radiusUnits * U;
            return new Rect2(Screen.X - cxFromRight * U - r, Screen.Y - cyFromBottom * U - r, r * 2f, r * 2f);
        }

        public static Rect2 Attack { get { return Circle(2.2f, 2.2f, 1.2f); } }
        public static Rect2 Dodge { get { return Circle(5.0f, 1.5f, 0.9f); } }
        public static Rect2 Block { get { return Circle(1.6f, 5.0f, 0.9f); } }
        /// <summary>CORRER liga/desliga a corrida (o polegar direito fica livre para atacar).</summary>
        public static Rect2 Run { get { return Circle(5.0f, 3.6f, 0.8f); } }
        public static Rect2 Supreme { get { return Circle(7.4f, 1.3f, 0.75f); } }
        public static Rect2 Arm { get { return Circle(7.6f, 3.0f, 0.75f); } }
        public static Rect2 Form { get { return Circle(3.4f, 6.6f, 0.7f); } }
        public static Rect2 Fly { get { return Circle(1.6f, 7.6f, 0.7f); } }
        public static Rect2 Menu { get { return new Rect2(Screen.X - 2.4f * U, 0.25f * U, 2.1f * U, 0.85f * U); } }
        public static Rect2 Map { get { return new Rect2(Screen.X - 4.7f * U, 0.25f * U, 2.1f * U, 0.85f * U); } }
        /// <summary>Ação de contexto (entrar/sair de masmorra), acima do ataque; só aparece quando há algo para fazer.</summary>
        public static Rect2 Interact { get { return new Rect2(Screen.X - 6.0f * U, Screen.Y - 5.6f * U, 3.0f * U, 0.9f * U); } }
    }
}
