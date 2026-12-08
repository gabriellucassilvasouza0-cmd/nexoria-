// SOMENTE para checar sintaxe/tipos dos scripts de Gameplay fora da Unity (tests/check-gameplay.sh).
// Estes stubs são escritos por mim, não são a API real da Unity: não provam que o código funciona na engine.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int o) { } }
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)] public sealed class RequireComponent : Attribute { public RequireComponent(Type t) { } }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0, 0); } }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return new Vector2(a.x + b.x, a.y + b.y); }
        public static Vector2 operator -(Vector2 a, Vector2 b) { return new Vector2(a.x - b.x, a.y - b.y); }
        public static Vector2 operator *(Vector2 a, float f) { return new Vector2(a.x * f, a.y * f); }
        public static Vector2 operator /(Vector2 a, float f) { return new Vector2(a.x / f, a.y / f); }
        public static Vector2 ClampMagnitude(Vector2 v, float m) { return v; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 up { get { return new Vector3(0, 1, 0); } }
        public static Vector3 forward { get { return new Vector3(0, 0, 1); } }
        public static Vector3 zero { get { return new Vector3(0, 0, 0); } }
        public static Vector3 one { get { return new Vector3(1, 1, 1); } }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public float magnitude { get { return (float)Math.Sqrt(sqrMagnitude); } }
        public Vector3 normalized { get { float m = magnitude; return m > 0 ? new Vector3(x / m, y / m, z / m) : this; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator *(Vector3 a, float f) { return new Vector3(a.x * f, a.y * f, a.z * f); }
        public static Vector3 operator /(Vector3 a, float f) { return new Vector3(a.x / f, a.y / f, a.z / f); }
        public static Vector3 operator -(Vector3 a) { return new Vector3(-a.x, -a.y, -a.z); }
        public static float Distance(Vector3 a, Vector3 b) { return (a - b).magnitude; }
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) { return v; }
    }

    public struct Quaternion
    {
        public static Quaternion Euler(float x, float y, float z) { return new Quaternion(); }
        public static Quaternion LookRotation(Vector3 f, Vector3 up) { return new Quaternion(); }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) { return a; }
        public static Vector3 operator *(Quaternion q, Vector3 v) { return v; }
        public static Quaternion operator *(Quaternion a, Quaternion b) { return a; }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1; }
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1, 1, 1); } }
        public static Color yellow { get { return new Color(1, 1, 0); } }
        public static Color cyan { get { return new Color(0, 1, 1); } }
        public static Color clear { get { return new Color(0, 0, 0, 0); } }
        public static Color magenta { get { return new Color(1, 0, 1); } }
        public static Color black { get { return new Color(0, 0, 0); } }
        public static Color Lerp(Color a, Color b, float t) { return a; }
    }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; }
        public float yMax { get { return y + height; } }
        public bool Contains(Vector2 p) { return p.x >= x && p.x <= x + width && p.y >= y && p.y <= y + height; }
    }

    public static class Mathf
    {
        public static float Clamp(float v, float a, float b) { return Math.Min(b, Math.Max(a, v)); }
        public static float Clamp01(float v) { return Clamp(v, 0, 1); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static int RoundToInt(float v) { return (int)Math.Round(v); }
        public static int CeilToInt(float v) { return (int)Math.Ceiling(v); }
        public static int FloorToInt(float v) { return (int)Math.Floor(v); }
        public static float Sqrt(float v) { return (float)Math.Sqrt(v); }
        public static float Abs(float v) { return Math.Abs(v); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static int Min(int a, int b) { return Math.Min(a, b); }
        public static float Cos(float v) { return (float)Math.Cos(v); }
        public static float Sin(float v) { return (float)Math.Sin(v); }
        public const float PI = (float)Math.PI;
    }

    public static class Time { public static float unscaledDeltaTime; public static float deltaTime { get { return 0.016f; } } public static float unscaledTime { get { return 0f; } } public static int frameCount { get { return 0; } } }
    public static class StaticBatchingUtility { public static void Combine(GameObject root) { } }
    public enum FindObjectsSortMode { None, InstanceID }
    public static class Random
    {
        public static float value { get { return 0.5f; } }
        public static float Range(float a, float b) { return a; }
        public static int Range(int a, int b) { return a; }
    }
    public static class ColorUtility
    {
        public static string ToHtmlStringRGB(Color c) { return "FFFFFF"; }
        public static bool TryParseHtmlString(string s, out Color c) { c = new Color(1, 1, 1); return true; }
    }
    public static class PlayerPrefs { public static string GetString(string k, string d) { return d; } public static void SetString(string k, string v) { } public static void Save() { } }
    public static class Debug { public static void Log(object o) { } public static void LogWarning(object o) { } public static void LogError(object o) { } }
    public static class Resources
    {
        public static T Load<T>(string path) where T : Object { return null; }
        public static T GetBuiltinResource<T>(string path) where T : Object { return null; }
    }
    public class TextAsset : Object { public string text { get { return ""; } } }
    public class Font : Object { public static Font CreateDynamicFontFromOSFont(string name, int size) { return null; } }
    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public enum VerticalWrapMode { Truncate, Overflow }
    public class RectOffset { public RectOffset(int l, int r, int t, int b) { } }
    public struct RaycastHit { public Collider collider { get { return null; } } public Vector3 point; public float distance; }
    public enum ScreenOrientation { Portrait, PortraitUpsideDown, LandscapeLeft, LandscapeRight, AutoRotation }
    public static class Screen { public static int width { get { return 1920; } } public static int height { get { return 1080; } } public static bool autorotateToPortrait, autorotateToPortraitUpsideDown, autorotateToLandscapeLeft, autorotateToLandscapeRight; public static ScreenOrientation orientation; }
    public static class Application { public static bool isMobilePlatform { get { return false; } } public static int targetFrameRate; public static string persistentDataPath { get { return "/tmp"; } } }
    public enum CursorLockMode { None, Locked, Confined }
    public enum ShadowQuality { Disable, HardOnly, All }
    public static class QualitySettings { public static ShadowQuality shadows; public static float shadowDistance; public static int antiAliasing; public static float lodBias; public static int pixelLightCount; }
    public static class Cursor { public static CursorLockMode lockState; public static bool visible; }
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }
    public enum LightType { Spot, Directional, Point }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight }

    public class Object
    {
        public string name;
        public static void Destroy(Object o) { }
        public static void Destroy(Object o, float t) { }
        public static T FindFirstObjectByType<T>() where T : Object { return null; }
        public static T[] FindObjectsByType<T>(FindObjectsSortMode m) where T : Object { return new T[0]; }
    }

    public class Component : Object
    {
        public Transform transform { get { return null; } }
        public GameObject gameObject { get { return null; } }
        public T GetComponent<T>() { return default(T); }
        public T GetComponentInChildren<T>() { return default(T); }
        public T GetComponentInParent<T>() { return default(T); }
    }

    public class Transform : Component
    {
        public int childCount { get { return 0; } }
        public Transform GetChild(int i) { return null; }
        public void SetParent(Transform p, bool worldPositionStays) { }
        public Vector3 localPosition;
        public Quaternion localRotation;
        public Vector3 position, localScale;
        public Quaternion rotation;
        public Vector3 forward { get { return Vector3.forward; } }
        public Vector3 right { get { return Vector3.forward; } }
    }

    public class GameObject : Object
    {
        public string tag;
        public Transform transform { get { return null; } }
        public GameObject() { }
        public GameObject(string name) { }
        public GameObject(string name, params Type[] components) { }
        public bool activeSelf { get { return true; } }
        public bool isStatic;
        public void SetActive(bool v) { }
        public static GameObject CreatePrimitive(PrimitiveType t) { return null; }
        public T AddComponent<T>() where T : Component { return null; }
        public T GetComponent<T>() { return default(T); }
    }

    public class Behaviour : Component { public bool enabled; }
    public class MonoBehaviour : Behaviour { }
    public class Material : Object { public Color color; public Material(Material m) { } }
    public class Renderer : Component { public Material material; public Material sharedMaterial; public bool enabled; }
    public class Collider : Component { public bool enabled; }
    public class CharacterController : Collider { public bool isGrounded; public void Move(Vector3 v) { } }
    public class Camera : Behaviour { public static Camera main; public float farClipPlane; }
    public class Light : Behaviour { public LightType type; }
    public class Texture : Object { }
    public class Texture2D : Texture { public static Texture2D whiteTexture; }

    public class GUIStyleState { public Color textColor; }
    public class GUIStyle
    {
        public int fontSize; public TextAnchor alignment; public FontStyle fontStyle; public GUIStyleState normal = new GUIStyleState();
        public GUIStyle() { }
        public GUIStyle(GUIStyle o) { }
    }
    public class GUISkin { public GUIStyle label; }
    public static class GUI
    {
        public static Color color; public static GUISkin skin;
        public static void DrawTexture(Rect r, Texture t) { }
        public static void Label(Rect r, string s, GUIStyle st) { }
    }

    public static class Physics
    {
        public static Collider[] OverlapSphere(Vector3 c, float r) { return null; }
        public static RaycastHit[] SphereCastAll(Vector3 origin, float radius, Vector3 direction, float maxDistance) { return null; }
    }
    public class RectTransform : Transform
    {
        public Vector2 anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta, offsetMin, offsetMax;
    }
    public class Canvas : Behaviour { public RenderMode renderMode; public int sortingOrder; }
}

namespace UnityEngine.InputSystem
{
    public enum TouchPhase { None, Began, Moved, Ended, Canceled, Stationary }
    public class ButtonControl { public bool isPressed, wasPressedThisFrame; }
    public class Vector2Control { public Vector2 ReadValue() { return Vector2.zero; } }
    public class Keyboard
    {
        public static Keyboard current;
        public ButtonControl wKey, aKey, sKey, dKey, spaceKey, leftShiftKey, escapeKey, tabKey, iKey, cKey, vKey, jKey, mKey, fKey, rKey,
            f5Key, f6Key, f7Key, f8Key, f9Key;
    }
    public class Mouse
    {
        public static Mouse current;
        public ButtonControl leftButton, rightButton; public Vector2Control delta;
    }
}

namespace UnityEngine.InputSystem.EnhancedTouch
{
    public static class EnhancedTouchSupport { public static void Enable() { } public static void Disable() { } }
    public struct Touch
    {
        public int touchId { get { return 0; } }
        public Vector2 screenPosition { get { return Vector2.zero; } }
        public Vector2 delta { get { return Vector2.zero; } }
        public TouchPhase phase { get { return TouchPhase.None; } }
        public static IEnumerable<Touch> activeTouches { get { return new Touch[0]; } }
    }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction();
    public class UnityEvent { public void AddListener(UnityAction a) { } }
}

namespace UnityEngine.EventSystems
{
    public class UIBehaviour : MonoBehaviour { }
    public class EventSystem : UIBehaviour { }
}

namespace UnityEngine.InputSystem.UI
{
    public class InputSystemUIInputModule : UnityEngine.EventSystems.UIBehaviour { }
}

namespace UnityEngine.UI
{
    using UnityEngine.Events;
    using UnityEngine.EventSystems;

    public class Graphic : UIBehaviour
    {
        public Color color; public bool raycastTarget;
        public RectTransform rectTransform { get { return null; } }
    }
    public class MaskableGraphic : Graphic { }
    public class Image : MaskableGraphic { }
    public class Text : MaskableGraphic
    {
        public Font font; public int fontSize; public TextAnchor alignment; public string text; public FontStyle fontStyle;
        public HorizontalWrapMode horizontalOverflow; public VerticalWrapMode verticalOverflow; public bool supportRichText;
    }
    public struct ColorBlock
    {
        public Color normalColor { get; set; }
        public Color highlightedColor { get; set; }
        public Color pressedColor { get; set; }
        public Color selectedColor { get; set; }
        public Color disabledColor { get; set; }
        public float colorMultiplier { get; set; }
        public float fadeDuration { get; set; }
        public static ColorBlock defaultColorBlock { get { return new ColorBlock(); } }
    }
    public struct Navigation
    {
        public enum Mode { None = 0, Horizontal = 1, Vertical = 2, Automatic = 3, Explicit = 4 }
        public Mode mode { get; set; }
    }
    public class Selectable : UIBehaviour
    {
        public bool interactable { get; set; }
        public ColorBlock colors { get; set; }
        public Navigation navigation { get; set; }
        public Graphic targetGraphic { get; set; }
    }
    public class Button : Selectable
    {
        public class ButtonClickedEvent : UnityEvent { }
        public ButtonClickedEvent onClick { get { return new ButtonClickedEvent(); } }
    }
    public class CanvasScaler : UIBehaviour
    {
        public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize, ConstantPhysicalSize }
        public enum ScreenMatchMode { MatchWidthOrHeight, Expand, Shrink }
        public ScaleMode uiScaleMode; public Vector2 referenceResolution; public ScreenMatchMode screenMatchMode; public float matchWidthOrHeight;
    }
    public class GraphicRaycaster : UIBehaviour { }
    public class AspectRatioFitter : UIBehaviour
    {
        public enum AspectMode { None, WidthControlsHeight, HeightControlsWidth, FitInParent, EnvelopeParent }
        public AspectMode aspectMode; public float aspectRatio;
    }
    public class RectMask2D : UIBehaviour { }
    public class ScrollRect : UIBehaviour
    {
        public enum MovementType { Unrestricted, Elastic, Clamped }
        public bool horizontal, vertical; public MovementType movementType; public float scrollSensitivity;
        public RectTransform viewport, content;
    }
    public class ContentSizeFitter : UIBehaviour
    {
        public enum FitMode { Unconstrained, MinSize, PreferredSize }
        public FitMode verticalFit, horizontalFit;
    }
    public class LayoutElement : UIBehaviour
    {
        public float preferredWidth, preferredHeight, minHeight, minWidth, flexibleWidth, flexibleHeight;
    }
    public abstract class LayoutGroup : UIBehaviour { public RectOffset padding; public TextAnchor childAlignment; }
    public abstract class HorizontalOrVerticalLayoutGroup : LayoutGroup
    {
        public float spacing; public bool childControlWidth, childControlHeight, childForceExpandWidth, childForceExpandHeight;
    }
    public class VerticalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public class HorizontalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public class GridLayoutGroup : LayoutGroup
    {
        public enum Constraint { Flexible, FixedColumnCount, FixedRowCount }
        public Vector2 cellSize, spacing; public Constraint constraint; public int constraintCount;
    }
}
