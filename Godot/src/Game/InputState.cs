using System.Collections.Generic;
using Godot;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Lê teclado/mouse (PC) e toque (Android). Mesmo esquema da versão Unity:
    /// PC: WASD mover, mouse olhar, clique atacar, Espaço esquivar, Shift/botão direito bloquear, R correr, Esc solta o cursor,
    /// G suprema da raça, T suprema da arma/estilo, H super evolução, Y voo (Dragão), F interagir.
    /// Menus: Tab, I inventário, C personagem, V evolução, J missões, M mapa, Esc fecha.
    /// Toque: metade esquerda = joystick; metade direita = câmera; botões à direita.
    /// Os eventos chegam entre quadros e ficam pendentes; no início de cada quadro (este nó roda primeiro)
    /// viram os campos públicos, que valem por aquele quadro inteiro.
    /// </summary>
    public partial class InputState : Node
    {
        public Vector2 Move, LookDelta;
        public bool AttackPressed, DodgePressed, BlockHeld, RunHeld, RunToggled;
        public bool SupremePressed, ArmPressed, FormPressed, FlyPressed;
        public bool Run { get { return RunHeld || RunToggled; } }

        public bool Blocked;
        public bool InteractAvailable;
        public bool MenuTogglePressed, CloseMenuPressed, InventoryPressed, CharacterPressed, EvolutionPressed, MissionsPressed, MapPressed, InteractPressed;

        public bool TouchUiActive;
        public bool JoystickActive;
        public Vector2 JoystickOrigin, JoystickCurrent;

        [System.Flags]
        enum P { None = 0, Attack = 1, Dodge = 2, Supreme = 4, Arm = 8, Form = 16, Fly = 32, MenuToggle = 64, Close = 128,
            Inventory = 256, Character = 512, Evolution = 1024, Missions = 2048, Map = 4096, Interact = 8192 }
        P _pending;

        public float MouseSensitivity = 0.12f;      // graus por pixel
        public float TouchLookSensitivity = 0.2f;
        public float JoystickRadiusPixels = 110f;

        readonly bool _mobile = OS.HasFeature("mobile");
        int _moveId = -1, _lookId = -1, _blockId = -1;
        readonly Dictionary<int, Vector2> _touches = new Dictionary<int, Vector2>();
        Vector2 _lookAccum;

        public override void _Ready()
        {
            ProcessPriority = -1000;   // roda antes de todo mundo: publica a entrada do quadro
            TouchUiActive = _mobile;
            if (!_mobile) SetCursorLocked(true);
        }

        public static void SetCursorLocked(bool locked)
        {
            if (OS.HasFeature("mobile")) return;
            Input.MouseMode = locked ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        }

        static bool Down(Key k) { return Input.IsPhysicalKeyPressed(k); }

        public override void _Input(InputEvent e)
        {
            // Teclas de menu valem mesmo com menu aberto (Tab/Esc fecham).
            InputEventKey k = e as InputEventKey;
            if (k != null && k.Pressed && !k.Echo)
            {
                switch (k.PhysicalKeycode)
                {
                    case Key.Tab: _pending |= P.MenuToggle; break;
                    case Key.I: _pending |= P.Inventory; break;
                    case Key.C: _pending |= P.Character; break;
                    case Key.V: _pending |= P.Evolution; break;
                    case Key.J: _pending |= P.Missions; break;
                    case Key.M: _pending |= P.Map; break;
                    case Key.Escape:
                        if (Blocked) _pending |= P.Close; else SetCursorLocked(false);
                        break;
                }
                if (!Blocked)
                {
                    switch (k.PhysicalKeycode)
                    {
                        case Key.F: _pending |= P.Interact; break;
                        case Key.Space: _pending |= P.Dodge; break;
                        case Key.G: _pending |= P.Supreme; break;
                        case Key.T: _pending |= P.Arm; break;
                        case Key.H: _pending |= P.Form; break;
                        case Key.Y: _pending |= P.Fly; break;
                    }
                }
            }
        }

        public override void _UnhandledInput(InputEvent e)
        {
            if (Blocked) return;
            if (!_mobile)
            {
                InputEventMouseButton mb = e as InputEventMouseButton;
                if (mb != null && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    if (Input.MouseMode != Input.MouseModeEnum.Captured) SetCursorLocked(true);
                    else _pending |= P.Attack;
                }
                InputEventMouseMotion mm = e as InputEventMouseMotion;
                if (mm != null && Input.MouseMode == Input.MouseModeEnum.Captured) _lookAccum += mm.ScreenRelative * MouseSensitivity;
            }

            InputEventScreenTouch t = e as InputEventScreenTouch;
            if (t != null)
            {
                TouchUiActive = true;
                if (t.Pressed) { _touches[t.Index] = t.Position; TouchBegan(t.Index, t.Position); }
                else
                {
                    _touches.Remove(t.Index);
                    if (t.Index == _moveId) _moveId = -1;
                    if (t.Index == _lookId) _lookId = -1;
                    if (t.Index == _blockId) _blockId = -1;
                }
            }
            InputEventScreenDrag d = e as InputEventScreenDrag;
            if (d != null)
            {
                _touches[d.Index] = d.Position;
                if (d.Index == _lookId) _lookAccum += d.ScreenRelative * TouchLookSensitivity;
            }
        }

        void TouchBegan(int id, Vector2 pos)
        {
            if (TouchLayout.Menu.HasPoint(pos)) _pending |= P.MenuToggle;
            else if (TouchLayout.Map.HasPoint(pos)) _pending |= P.Map;
            else if (InteractAvailable && TouchLayout.Interact.HasPoint(pos)) _pending |= P.Interact;
            else if (TouchLayout.Attack.HasPoint(pos)) _pending |= P.Attack;
            else if (TouchLayout.Dodge.HasPoint(pos)) _pending |= P.Dodge;
            else if (TouchLayout.Run.HasPoint(pos)) RunToggled = !RunToggled;
            else if (TouchLayout.Supreme.HasPoint(pos)) _pending |= P.Supreme;
            else if (TouchLayout.Arm.HasPoint(pos)) _pending |= P.Arm;
            else if (TouchLayout.Form.HasPoint(pos)) _pending |= P.Form;
            else if (TouchLayout.Fly.HasPoint(pos)) _pending |= P.Fly;
            else if (TouchLayout.Block.HasPoint(pos)) _blockId = id;
            else if (pos.X < TouchLayout.Screen.X * 0.5f && _moveId < 0) { _moveId = id; JoystickOrigin = pos; }
            else if (pos.X >= TouchLayout.Screen.X * 0.5f && _lookId < 0) _lookId = id;
        }

        bool Has(P f) { return (_pending & f) != 0; }

        public override void _Process(double delta)
        {
            // início do quadro: publica o que chegou desde o quadro anterior
            MenuTogglePressed = Has(P.MenuToggle); CloseMenuPressed = Has(P.Close); InventoryPressed = Has(P.Inventory);
            CharacterPressed = Has(P.Character); EvolutionPressed = Has(P.Evolution); MissionsPressed = Has(P.Missions); MapPressed = Has(P.Map);
            bool play = !Blocked;
            InteractPressed = play && Has(P.Interact); AttackPressed = play && Has(P.Attack); DodgePressed = play && Has(P.Dodge);
            SupremePressed = play && Has(P.Supreme); ArmPressed = play && Has(P.Arm); FormPressed = play && Has(P.Form); FlyPressed = play && Has(P.Fly);
            _pending = P.None;

            Move = Vector2.Zero;
            BlockHeld = false;
            RunHeld = false;
            LookDelta = _lookAccum;
            _lookAccum = Vector2.Zero;
            if (Blocked)
            {
                _moveId = _lookId = _blockId = -1;
                JoystickActive = false;
                LookDelta = Vector2.Zero;
                return;
            }
            float x = (Down(Key.D) ? 1f : 0f) - (Down(Key.A) ? 1f : 0f);
            float y = (Down(Key.W) ? 1f : 0f) - (Down(Key.S) ? 1f : 0f);
            if (x != 0f || y != 0f) Move = new Vector2(x, y).LimitLength(1f);
            if (Down(Key.Shift)) BlockHeld = true;
            if (Down(Key.R)) RunHeld = true;
            if (!_mobile && Input.IsMouseButtonPressed(MouseButton.Right)) BlockHeld = true;

            Vector2 p;
            if (_moveId >= 0 && _touches.TryGetValue(_moveId, out p))
            {
                JoystickCurrent = p;
                Vector2 d = ((p - JoystickOrigin) / JoystickRadiusPixels).LimitLength(1f);
                Move = new Vector2(d.X, -d.Y);   // tela: Y cresce para baixo; Move.Y > 0 = frente (igual ao W)
            }
            if (_blockId >= 0) BlockHeld = true;
            JoystickActive = _moveId >= 0;
        }
    }
}
