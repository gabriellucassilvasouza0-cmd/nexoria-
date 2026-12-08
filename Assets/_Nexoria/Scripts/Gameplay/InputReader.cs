using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// Lê teclado/mouse (PC) e toque (Android). Controles:
    /// PC: WASD mover, mouse olhar, clique esquerdo atacar, Espaço esquivar, Shift ou botão direito bloquear, Esc solta o cursor.
    /// Menus: Tab abre/fecha, I inventário, C personagem, V evolução, J missões, M mapa, Esc fecha. F interage (masmorras).
    /// Toque: metade esquerda da tela = joystick; metade direita = câmera; botões na direita = atacar/esquivar/bloquear; MENU no alto.
    /// Com Blocked = true (menu aberto) os comandos de jogo são ignorados; os menus usam o EventSystem da UI.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class InputReader : MonoBehaviour
    {
        public Vector2 Move;
        public Vector2 LookDelta;
        public bool AttackPressed;
        public bool DodgePressed;
        public bool BlockHeld;
        /// <summary>Correr: R segurado no teclado (PC/emulador) ou botão CORRER no toque (liga/desliga).</summary>
        public bool RunHeld;
        public bool RunToggled;
        public bool Run { get { return RunHeld || RunToggled; } }

        public bool Blocked;
        /// <summary>Há uma ação de interação por perto (o HUD mostra o botão de toque). Atualizado pelo HUD a cada quadro.</summary>
        public bool InteractAvailable;
        public bool MenuTogglePressed;
        public bool CloseMenuPressed;
        public bool InventoryPressed;
        public bool CharacterPressed;
        public bool EvolutionPressed;
        public bool MissionsPressed;
        public bool MapPressed;
        public bool InteractPressed;

        public bool TouchUiActive;
        public bool JoystickActive;
        public Vector2 JoystickOrigin;
        public Vector2 JoystickCurrent;

        public float MouseSensitivity = 0.12f;
        public float TouchLookSensitivity = 0.15f;
        public float JoystickRadiusPixels = 120f;

        int _moveId = -1, _lookId = -1, _blockId = -1;

        void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            if (!Application.isMobilePlatform) SetCursorLocked(true);
            TouchUiActive = Application.isMobilePlatform;
        }

        void OnDisable()
        {
            EnhancedTouchSupport.Disable();
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            AttackPressed = false;
            DodgePressed = false;
            BlockHeld = false;
            RunHeld = false;
            MenuTogglePressed = CloseMenuPressed = false;
            InventoryPressed = CharacterPressed = EvolutionPressed = MissionsPressed = MapPressed = InteractPressed = false;

            ReadMenuKeys();
            if (Blocked)
            {
                _moveId = _lookId = _blockId = -1;
                JoystickActive = false;
                return;
            }
            ReadKeyboardMouse();
            ReadTouch();
        }

        void ReadMenuKeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.tabKey.wasPressedThisFrame) MenuTogglePressed = true;
            if (kb.iKey.wasPressedThisFrame) InventoryPressed = true;
            if (kb.cKey.wasPressedThisFrame) CharacterPressed = true;
            if (kb.vKey.wasPressedThisFrame) EvolutionPressed = true;
            if (kb.jKey.wasPressedThisFrame) MissionsPressed = true;
            if (kb.mKey.wasPressedThisFrame) MapPressed = true;
            if (!Blocked && kb.fKey.wasPressedThisFrame) InteractPressed = true;
            if (Blocked && kb.escapeKey.wasPressedThisFrame) CloseMenuPressed = true;
        }

        void ReadKeyboardMouse()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                if (x != 0f || y != 0f) Move = Vector2.ClampMagnitude(new Vector2(x, y), 1f);
                if (kb.spaceKey.wasPressedThisFrame) DodgePressed = true;
                if (kb.leftShiftKey.isPressed) BlockHeld = true;
                if (kb.rKey.isPressed) RunHeld = true;
                if (kb.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
            }

            Mouse ms = Mouse.current;
            if (ms != null && !Application.isMobilePlatform)
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                if (ms.leftButton.wasPressedThisFrame)
                {
                    if (!locked) SetCursorLocked(true);
                    else AttackPressed = true;
                }
                if (ms.rightButton.isPressed) BlockHeld = true;
                if (locked) LookDelta += ms.delta.ReadValue() * MouseSensitivity;
            }
        }

        void ReadTouch()
        {
            bool moveSeen = false, lookSeen = false, blockSeen = false;

            foreach (Touch t in Touch.activeTouches)
            {
                TouchUiActive = true;
                int id = t.touchId;
                Vector2 pos = t.screenPosition;

                if (t.phase == TouchPhase.Began)
                {
                    if (TouchLayout.Menu.Contains(pos)) MenuTogglePressed = true;
                    else if (TouchLayout.Map.Contains(pos)) MapPressed = true;
                    else if (InteractAvailable && TouchLayout.Interact.Contains(pos)) InteractPressed = true;
                    else if (TouchLayout.Attack.Contains(pos)) AttackPressed = true;
                    else if (TouchLayout.Dodge.Contains(pos)) DodgePressed = true;
                    else if (TouchLayout.Run.Contains(pos)) RunToggled = !RunToggled;
                    else if (TouchLayout.Block.Contains(pos)) _blockId = id;
                    else if (pos.x < Screen.width * 0.5f && _moveId < 0)
                    {
                        _moveId = id;
                        JoystickOrigin = pos;
                    }
                    else if (pos.x >= Screen.width * 0.5f && _lookId < 0) _lookId = id;
                }

                if (id == _moveId)
                {
                    moveSeen = true;
                    JoystickCurrent = pos;
                    Move = Vector2.ClampMagnitude((pos - JoystickOrigin) / JoystickRadiusPixels, 1f);
                }
                else if (id == _lookId)
                {
                    lookSeen = true;
                    LookDelta += t.delta * TouchLookSensitivity;
                }
                else if (id == _blockId)
                {
                    blockSeen = true;
                    BlockHeld = true;
                }
            }

            if (!moveSeen) _moveId = -1;
            if (!lookSeen) _lookId = -1;
            if (!blockSeen) _blockId = -1;
            JoystickActive = _moveId >= 0;
        }
    }
}
