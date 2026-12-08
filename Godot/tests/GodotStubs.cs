// Subconjunto da API GodotSharp 4.x usado pelo Nexoria, só para COMPILAR fora do editor (checagem de tipos).
// Nada aqui roda: corpos vazios. Assinaturas conferidas com a documentação oficial (docs.godotengine.org, 4.x).
using System;
namespace Godot.Collections
{
    public class Array<T> : System.Collections.Generic.List<T> { }
    public class Dictionary : System.Collections.Generic.Dictionary<Variant, Variant> { }
}
namespace Godot
{
    public struct Variant
    {
        public static implicit operator Variant(string s) { return default(Variant); }
        public static implicit operator Variant(int s) { return default(Variant); }
        public static implicit operator Variant(float s) { return default(Variant); }
        public static explicit operator Vector3(Variant v) { return default(Vector3); }
        public static explicit operator string(Variant v) { return null; }
        public static explicit operator float(Variant v) { return 0; } public static implicit operator Variant(Color c) { return default(Variant); }
        public static implicit operator Variant(Vector3 c) { return default(Variant); }
        public static implicit operator Variant(bool b) { return default(Variant); }
        public string AsString() { return null; }
    }
    public struct Rid { }
    public struct Vector2
    {
        public float X, Y;
        public Vector2(float x, float y) { X = x; Y = y; }
        public static readonly Vector2 Zero = new Vector2(0, 0), One = new Vector2(1, 1);
        public float Length() { return 0; } public float LengthSquared() { return 0; }
        public Vector2 Normalized() { return this; } public Vector2 LimitLength(float l = 1f) { return this; }
        public float DistanceTo(Vector2 o) { return 0; } public float Dot(Vector2 o) { return 0; } public float Angle() { return 0; }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return a; } public static Vector2 operator -(Vector2 a, Vector2 b) { return a; }
        public static Vector2 operator -(Vector2 a) { return a; }
        public static Vector2 operator *(Vector2 a, float b) { return a; } public static Vector2 operator *(float b, Vector2 a) { return a; }
        public static Vector2 operator *(Vector2 a, Vector2 b) { return a; }
        public static Vector2 operator /(Vector2 a, float b) { return a; } public static Vector2 operator /(Vector2 a, Vector2 b) { return a; }
        public static bool operator ==(Vector2 a, Vector2 b) { return true; } public static bool operator !=(Vector2 a, Vector2 b) { return false; }
        public override bool Equals(object o) { return false; } public override int GetHashCode() { return 0; }
    }
    public struct Vector3
    {
        public float X, Y, Z;
        public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static readonly Vector3 Zero = default(Vector3), One = default(Vector3), Up = default(Vector3), Forward = default(Vector3), Back = default(Vector3), Right = default(Vector3), Down = default(Vector3), Left = default(Vector3);
        public float Length() { return 0; } public float LengthSquared() { return 0; }
        public Vector3 Normalized() { return this; } public float DistanceTo(Vector3 o) { return 0; } public float Dot(Vector3 o) { return 0; }
        public Vector3 Cross(Vector3 o) { return this; } public Vector3 Lerp(Vector3 t, float w) { return this; } public Vector3 MoveToward(Vector3 t, float d) { return this; }
        public Vector3 LimitLength(float l = 1f) { return this; }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return a; } public static Vector3 operator -(Vector3 a, Vector3 b) { return a; }
        public static Vector3 operator -(Vector3 a) { return a; }
        public static Vector3 operator *(Vector3 a, float b) { return a; } public static Vector3 operator *(float b, Vector3 a) { return a; }
        public static Vector3 operator *(Vector3 a, Vector3 b) { return a; } public static Vector3 operator /(Vector3 a, float b) { return a; }
        public static bool operator ==(Vector3 a, Vector3 b) { return true; } public static bool operator !=(Vector3 a, Vector3 b) { return false; }
        public override bool Equals(object o) { return false; } public override int GetHashCode() { return 0; }
    }
    public struct Rect2
    {
        public Vector2 Position, Size;
        public Rect2(Vector2 p, Vector2 s) { Position = p; Size = s; }
        public Rect2(float x, float y, float w, float h) { Position = default(Vector2); Size = default(Vector2); }
        public Vector2 End { get { return Position; } }
        public bool HasPoint(Vector2 p) { return false; } public Vector2 GetCenter() { return Position; }
    }
    public struct Color
    {
        public float R, G, B, A;
        public Color(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }
        public Color(Color c, float a) { R = c.R; G = c.G; B = c.B; A = a; }
        public Color(string html) { R = G = B = A = 0; }
        public static Color FromHtml(string s) { return default(Color); } public static bool HtmlIsValid(string s) { return true; }
        public string ToHtml(bool alpha = true) { return ""; } public Color Lerp(Color t, float w) { return this; }
        public Color Lightened(float a) { return this; } public Color Darkened(float a) { return this; }
        public static Color operator *(Color a, float b) { return a; }
    }
    public static class Colors { public static readonly Color White, Black, Transparent, Red, Gold, Yellow, Cyan, Green, Orange; }
    public struct Basis
    {
        public Vector3 X, Y, Z;
        public Basis(Vector3 axis, float angle) { X = Y = Z = default(Vector3); }
        public Basis(Vector3 x, Vector3 y, Vector3 z) { X = x; Y = y; Z = z; }
        public static readonly Basis Identity;
        public static Basis FromEuler(Vector3 e, EulerOrder o = EulerOrder.Yxz) { return default(Basis); }
        public static Basis FromScale(Vector3 s) { return default(Basis); }
        public static Basis LookingAt(Vector3 t, Vector3? up = null, bool useModelFront = false) { return default(Basis); }
        public Basis Scaled(Vector3 s) { return this; } public Vector3 GetEuler(EulerOrder o = EulerOrder.Yxz) { return default(Vector3); }
        public static Basis operator *(Basis a, Basis b) { return a; } public static Vector3 operator *(Basis a, Vector3 b) { return b; }
    }
    public enum EulerOrder { Xyz, Xzy, Yxz, Yzx, Zxy, Zyx }
    public struct Transform3D
    {
        public Basis Basis; public Vector3 Origin;
        public Transform3D(Basis b, Vector3 o) { Basis = b; Origin = o; }
        public static readonly Transform3D Identity;
        public static Vector3 operator *(Transform3D t, Vector3 v) { return v; }
    }
    public static class Mathf
    {
        public const float Pi = 3.14159265f, Tau = 6.2831853f;
        public static float Max(float a, float b) { return a; } public static int Max(int a, int b) { return a; }
        public static float Min(float a, float b) { return a; } public static int Min(int a, int b) { return a; }
        public static int RoundToInt(float v) { return 0; } public static int CeilToInt(float v) { return 0; } public static int FloorToInt(float v) { return 0; }
        public static float Atan(float v) { return 0; } public static float Atan2(float y, float x) { return 0; }
        public static float Sin(float v) { return 0; } public static float Cos(float v) { return 0; } public static float Sqrt(float v) { return 0; }
        public static float Clamp(float v, float a, float b) { return v; } public static int Clamp(int v, int a, int b) { return v; }
        public static float Abs(float v) { return v; } public static int Abs(int v) { return v; }
        public static float DegToRad(float d) { return d; } public static float RadToDeg(float d) { return d; }
        public static float Lerp(float a, float b, float t) { return a; } public static float LerpAngle(float a, float b, float t) { return a; }
        public static float MoveToward(float a, float b, float d) { return a; } public static float Sign(float v) { return v; }
        public static float PosMod(float a, float b) { return a; } public static float Pow(float a, float b) { return a; }
        public static float Exp(float a) { return a; } public static float Round(float a) { return a; } public static float Floor(float a) { return a; }
        public static float Wrap(float v, float a, float b) { return v; }
    }
    public static class GD
    {
        public static void Print(params object[] a) { } public static void PushError(string s) { } public static void PushWarning(string s) { }
        public static uint Randi() { return 0; } public static float Randf() { return 0; }
    }
    public static class OS
    {
        public static bool HasFeature(string f) { return false; } public static bool IsDebugBuild() { return true; } public static string GetLocale() { return ""; }
        public static string GetName() { return ""; }
    }
    public static class Engine { public static int MaxFps { get; set; } public static ulong GetProcessFrames() { return 0; } public static ulong GetPhysicsFrames() { return 0; } }
    public static class ProjectSettings { public static string GlobalizePath(string p) { return p; } }
    public static class DisplayServer
    {
        public enum ScreenOrientation { Landscape, Portrait, ReverseLandscape, ReversePortrait, SensorLandscape, SensorPortrait, Sensor }
        public static void ScreenSetOrientation(ScreenOrientation o, int screen = -1) { }
    }
    public static class Input
    {
        public enum MouseModeEnum { Visible, Hidden, Captured, Confined, ConfinedHidden }
        public static MouseModeEnum MouseMode { get; set; }
        public static bool IsPhysicalKeyPressed(Key k) { return false; } public static bool IsKeyPressed(Key k) { return false; }
        public static bool IsMouseButtonPressed(MouseButton b) { return false; }
    }
    public enum Key { None, A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z, Space, Shift, Ctrl, Alt, Tab, Escape, Enter, Up, Down, Left, Right, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, Key0, Key1, Key2, Key3, Key4, Key5 }
    public enum MouseButton { None, Left, Right, Middle, WheelUp, WheelDown }
    public enum HorizontalAlignment { Left, Center, Right, Fill }
    public enum VerticalAlignment { Top, Center, Bottom, Fill }
    public static class TextServer { public enum AutowrapMode { Off, Arbitrary, Word, WordSmart } public enum OverrunBehavior { NoTrimming, TrimChar, TrimWord, TrimEllipsis } }

    public class GodotObject : IDisposable
    {
        public void Dispose() { } public static bool IsInstanceValid(GodotObject o) { return o != null; }
        public ulong GetInstanceId() { return 0; }
        public void SetMeta(StringName n, Variant v) { } public Variant GetMeta(StringName n, Variant d = default(Variant)) { return d; } public bool HasMeta(StringName n) { return false; }
        public void SetDeferred(StringName p, Variant v) { } public void CallDeferred(StringName m, params Variant[] a) { } public void Set(StringName p, Variant v) { }
        public const long NotificationPredelete = 1;
    }
    public class RefCounted : GodotObject { }
    public class Resource : RefCounted { public string ResourceName { get; set; } }
    public class Node : GodotObject
    {
        public const long NotificationWMCloseRequest = 1006, NotificationApplicationPaused = 2015, NotificationApplicationFocusOut = 2017, NotificationWMWindowFocusOut = 1005;
        public StringName Name { get; set; }
        public int ProcessPriority { get; set; }
        public enum ProcessModeEnum { Inherit, Pausable, WhenPaused, Always, Disabled }
        public ProcessModeEnum ProcessMode { get; set; }
        public virtual void _Ready() { } public virtual void _Process(double d) { } public virtual void _PhysicsProcess(double d) { }
        public virtual void _Input(InputEvent e) { } public virtual void _UnhandledInput(InputEvent e) { } public virtual void _Notification(int what) { }
        public virtual void _EnterTree() { } public virtual void _ExitTree() { }
        public void AddChild(Node n, bool readable = false) { } public void RemoveChild(Node n) { } public void QueueFree() { }
        public Node GetParent() { return null; } public T GetParent<T>() where T : class { return null; }
        public int GetChildCount(bool i = false) { return 0; } public Node GetChild(int i, bool x = false) { return null; }
        public Godot.Collections.Array<Node> GetChildren(bool i = false) { return null; }
        public SceneTree GetTree() { return null; } public Viewport GetViewport() { return null; } public bool IsInsideTree() { return false; }
        public void SetProcess(bool b) { } public void SetPhysicsProcess(bool b) { } public void Reparent(Node p, bool keep = true) { }
        public bool IsQueuedForDeletion() { return false; }
    }
    public class StringName
    {
        public static implicit operator StringName(string s) { return null; } public static implicit operator string(StringName s) { return null; }
    }
    public class SceneTree : GodotObject { public Error ReloadCurrentScene() { return 0; } public bool Paused { get; set; } public Window Root { get { return null; } } public void Quit(int c = 0) { } }
    public enum Error { Ok }
    public class Viewport : Node
    {
        public enum Msaa { Disabled, Msaa2X, Msaa4X, Msaa8X }
        public Msaa Msaa3D { get; set; } public float Scaling3DScale { get; set; } public float MeshLodThreshold { get; set; }
        public Rect2 GetVisibleRect() { return default(Rect2); } public Camera3D GetCamera3D() { return null; }
        public void SetInputAsHandled() { } public World3D World3D { get; set; }
    }
    public class Window : Viewport { }
    public class World3D : Resource { public PhysicsDirectSpaceState3D DirectSpaceState { get { return null; } } }
    public class PhysicsDirectSpaceState3D : GodotObject
    {
        public Godot.Collections.Dictionary IntersectRay(PhysicsRayQueryParameters3D q) { return null; }
    }
    public class PhysicsRayQueryParameters3D : RefCounted
    {
        public static PhysicsRayQueryParameters3D Create(Vector3 from, Vector3 to, uint mask = 4294967295, Godot.Collections.Array<Rid> exclude = null) { return null; }
        public Godot.Collections.Array<Rid> Exclude { get; set; } public uint CollisionMask { get; set; }
    }

    // ---------- 3D ----------
    public class Node3D : Node
    {
        public Vector3 Position { get; set; } public Vector3 GlobalPosition { get; set; }
        public Vector3 Rotation { get; set; } public Vector3 RotationDegrees { get; set; } public Vector3 GlobalRotation { get; set; }
        public Vector3 Scale { get; set; } public Basis Basis { get; set; }
        public Transform3D Transform { get; set; } public Transform3D GlobalTransform { get; set; }
        public bool Visible { get; set; }
        public void LookAt(Vector3 t, Vector3? up = null, bool useModelFront = false) { }
        public World3D GetWorld3D() { return null; } public Vector3 ToGlobal(Vector3 v) { return v; } public Vector3 ToLocal(Vector3 v) { return v; }
        public void Show() { } public void Hide() { } public bool IsVisibleInTree() { return true; }
    }
    public class VisualInstance3D : Node3D { public uint Layers { get; set; } }
    public class GeometryInstance3D : VisualInstance3D
    {
        public Material MaterialOverride { get; set; } public Material MaterialOverlay { get; set; }
        public enum ShadowCastingSetting { Off, On, DoubleSided, ShadowsOnly }
        public ShadowCastingSetting CastShadow { get; set; } public float Transparency { get; set; }
        public float VisibilityRangeEnd { get; set; }
    }
    public class MeshInstance3D : GeometryInstance3D { public Mesh Mesh { get; set; } public void SetSurfaceOverrideMaterial(int s, Material m) { } }
    public class MultiMeshInstance3D : GeometryInstance3D { public MultiMesh Multimesh { get; set; } }
    public class MultiMesh : Resource
    {
        public enum TransformFormatEnum { Transform2D, Transform3D }
        public TransformFormatEnum TransformFormat { get; set; } public bool UseColors { get; set; }
        public int InstanceCount { get; set; } public int VisibleInstanceCount { get; set; } public Mesh Mesh { get; set; }
        public void SetInstanceTransform(int i, Transform3D t) { } public void SetInstanceColor(int i, Color c) { }
    }
    public class Mesh : Resource { public enum PrimitiveType { Points, Lines, LineStrip, Triangles, TriangleStrip } }
    public class ArrayMesh : Mesh { }
    public class PrimitiveMesh : Mesh { public Material Material { get; set; } }
    public class BoxMesh : PrimitiveMesh { public Vector3 Size { get; set; } }
    public class SphereMesh : PrimitiveMesh { public bool IsHemisphere { get; set; } public float Radius { get; set; } public float Height { get; set; } public int RadialSegments { get; set; } public int Rings { get; set; } }
    public class CylinderMesh : PrimitiveMesh { public bool CapTop { get; set; } public bool CapBottom { get; set; } public float TopRadius { get; set; } public float BottomRadius { get; set; } public float Height { get; set; } public int RadialSegments { get; set; } public int Rings { get; set; } }
    public class CapsuleMesh : PrimitiveMesh { public float Radius { get; set; } public float Height { get; set; } public int RadialSegments { get; set; } public int Rings { get; set; } }
    public class TorusMesh : PrimitiveMesh { public float InnerRadius { get; set; } public float OuterRadius { get; set; } }
    public class PlaneMesh : PrimitiveMesh { public Vector2 Size { get; set; } }
    public class QuadMesh : PrimitiveMesh { public Vector2 Size { get; set; } }
    public class Material : Resource { public int RenderPriority { get; set; } public Material NextPass { get; set; } }
    public class BaseMaterial3D : Material
    {
        public enum ShadingModeEnum { Unshaded, PerPixel, PerVertex }
        public enum TransparencyEnum { Disabled, Alpha, AlphaScissor, AlphaHash, AlphaDepthPrePass }
        public enum CullModeEnum { Back, Front, Disabled }
        public enum BlendModeEnum { Mix, Add, Sub, Mul }
        public Color AlbedoColor { get; set; } public ShadingModeEnum ShadingMode { get; set; } public TransparencyEnum Transparency { get; set; }
        public CullModeEnum CullMode { get; set; } public BlendModeEnum BlendMode { get; set; } public float Roughness { get; set; } public float Metallic { get; set; }
        public bool EmissionEnabled { get; set; } public Color Emission { get; set; } public float EmissionEnergyMultiplier { get; set; }
        public bool VertexColorUseAsAlbedo { get; set; } public bool NoDepthTest { get; set; }
        public bool BillboardKeepScale { get; set; }
        public enum BillboardModeEnum { Disabled, Enabled, FixedY, Particles } public BillboardModeEnum BillboardMode { get; set; }
    }
    public class StandardMaterial3D : BaseMaterial3D { }
    public class CollisionObject3D : Node3D { public uint CollisionLayer { get; set; } public uint CollisionMask { get; set; } public Rid GetRid() { return default(Rid); } }
    public class PhysicsBody3D : CollisionObject3D { }
    public class StaticBody3D : PhysicsBody3D { }
    public class CharacterBody3D : PhysicsBody3D
    {
        public Vector3 Velocity { get; set; } public bool MoveAndSlide() { return false; } public bool IsOnFloor() { return false; }
        public Vector3 UpDirection { get; set; } public float FloorSnapLength { get; set; } public float FloorMaxAngle { get; set; }
    }
    public class CollisionShape3D : Node3D { public new class PropertyName { public static readonly StringName Disabled = "disabled"; } public Shape3D Shape { get; set; } public bool Disabled { get; set; } }
    public class Shape3D : Resource { }
    public class BoxShape3D : Shape3D { public Vector3 Size { get; set; } }
    public class SphereShape3D : Shape3D { public float Radius { get; set; } }
    public class CylinderShape3D : Shape3D { public float Radius { get; set; } public float Height { get; set; } }
    public class CapsuleShape3D : Shape3D { public float Radius { get; set; } public float Height { get; set; } }
    public class Light3D : VisualInstance3D { public Color LightColor { get; set; } public float LightEnergy { get; set; } public bool ShadowEnabled { get; set; } }
    public class DirectionalLight3D : Light3D { public float DirectionalShadowMaxDistance { get; set; } }
    public class OmniLight3D : Light3D { public float OmniRange { get; set; } public float OmniAttenuation { get; set; } }
    public class Camera3D : Node3D
    {
        public float Far { get; set; } public float Near { get; set; } public float Fov { get; set; } public void MakeCurrent() { } public bool Current { get; set; }
        public Vector2 UnprojectPosition(Vector3 p) { return default(Vector2); } public bool IsPositionBehind(Vector3 p) { return false; }
        public Vector3 ProjectRayNormal(Vector2 p) { return default(Vector3); } public Vector3 ProjectRayOrigin(Vector2 p) { return default(Vector3); }
    }
    public class Label3D : GeometryInstance3D
    {
        public string Text { get; set; } public int FontSize { get; set; } public float PixelSize { get; set; } public Color Modulate { get; set; }
        public Color OutlineModulate { get; set; } public int OutlineSize { get; set; } public bool NoDepthTest { get; set; } public bool Shaded { get; set; }
        public BaseMaterial3D.BillboardModeEnum Billboard { get; set; } public HorizontalAlignment HorizontalAlignment { get; set; }
        public bool FixedSize { get; set; }
    }
    public class WorldEnvironment : Node { public Environment Environment { get; set; } }
    public class Environment : Resource
    {
        public enum BGMode { ClearColor, Color, Sky, Canvas, Keep, CameraFeed }
        public enum AmbientSource { Bg, Disabled, Color, Sky }
        public enum ToneMapper { Linear, Reinhardt, Filmic, Aces, Agx }
        public BGMode BackgroundMode { get; set; } public Color BackgroundColor { get; set; } public Sky Sky { get; set; }
        public AmbientSource AmbientLightSource { get; set; } public Color AmbientLightColor { get; set; } public float AmbientLightEnergy { get; set; }
        public ToneMapper TonemapMode { get; set; } public bool FogEnabled { get; set; } public float FogDensity { get; set; } public Color FogLightColor { get; set; }
        public bool GlowEnabled { get; set; } public bool SsaoEnabled { get; set; }
        public float AmbientLightSkyContribution { get; set; } public float FogAerialPerspective { get; set; } public float FogSkyAffect { get; set; }
        public bool AdjustmentEnabled { get; set; } public float AdjustmentSaturation { get; set; } public float AdjustmentContrast { get; set; }
        public float TonemapExposure { get; set; } public float GlowIntensity { get; set; } public float GlowBloom { get; set; } public float GlowHdrThreshold { get; set; }
    }
    public class Sky : Resource { public Material SkyMaterial { get; set; } }
    public class ProceduralSkyMaterial : Material { public float SkyCurve { get; set; } public float SunAngleMax { get; set; } public float SunCurve { get; set; } public Color SkyTopColor { get; set; } public Color SkyHorizonColor { get; set; } public Color GroundBottomColor { get; set; } public Color GroundHorizonColor { get; set; } }
    public class RandomNumberGenerator : RefCounted { public ulong Seed { get; set; } public float Randf() { return 0; } public float RandfRange(float a, float b) { return a; } public int RandiRange(int a, int b) { return a; } public void Randomize() { } }

    // ---------- Entrada ----------
    public class InputEvent : Resource { public bool IsPressed() { return false; } public bool IsEcho() { return false; } }
    public class InputEventFromWindow : InputEvent { }
    public class InputEventWithModifiers : InputEventFromWindow { public bool ShiftPressed { get; set; } public bool CtrlPressed { get; set; } public bool AltPressed { get; set; } }
    public class InputEventKey : InputEventWithModifiers { public Key Keycode { get; set; } public Key PhysicalKeycode { get; set; } public bool Pressed { get; set; } public bool Echo { get; set; } }
    public class InputEventMouse : InputEventWithModifiers { public Vector2 Position { get; set; } }
    public class InputEventMouseButton : InputEventMouse { public MouseButton ButtonIndex { get; set; } public bool Pressed { get; set; } }
    public class InputEventMouseMotion : InputEventMouse { public Vector2 Relative { get; set; } public Vector2 ScreenRelative { get; set; } }
    public class InputEventScreenTouch : InputEventFromWindow { public int Index { get; set; } public Vector2 Position { get; set; } public bool Pressed { get; set; } public bool Canceled { get; set; } }
    public class InputEventScreenDrag : InputEventFromWindow { public int Index { get; set; } public Vector2 Position { get; set; } public Vector2 Relative { get; set; } public Vector2 ScreenRelative { get; set; } }

    // ---------- Interface ----------
    public class CanvasItem : Node
    {
        public bool Visible { get; set; } public Color Modulate { get; set; } public Color SelfModulate { get; set; }
        public void Show() { } public void Hide() { } public void QueueRedraw() { } public virtual void _Draw() { }
        public void DrawRect(Rect2 r, Color c, bool filled = true, float width = -1f, bool aa = false) { }
        public void DrawLine(Vector2 a, Vector2 b, Color c, float width = -1f, bool aa = false) { }
        public void DrawCircle(Vector2 p, float r, Color c, bool filled = true, float width = -1f, bool aa = false) { }
        public void DrawArc(Vector2 c, float r, float s, float e, int pts, Color col, float width = -1f, bool aa = false) { }
        public void DrawColoredPolygon(Vector2[] pts, Color c, Vector2[] uvs = null, Texture2D tex = null) { }
        public void DrawString(Font f, Vector2 pos, string text, HorizontalAlignment al = HorizontalAlignment.Left, float width = -1f, int fontSize = 16, Color? modulate = null) { }
        public void DrawPolyline(Vector2[] pts, Color c, float width = -1f, bool aa = false) { }
        public Rect2 GetViewportRect() { return default(Rect2); } public bool IsVisibleInTree() { return true; }
    }
    public class Texture2D : Resource { }
    public class Font : Resource { public Vector2 GetStringSize(string t, HorizontalAlignment a = HorizontalAlignment.Left, float w = -1f, int fs = 16) { return default(Vector2); } }
    public class CanvasLayer : Node { public int Layer { get; set; } public bool Visible { get; set; } public void Show() { } public void Hide() { } }
    public class Theme : Resource
    {
        public Font DefaultFont { get; set; } public int DefaultFontSize { get; set; }
        public void SetStylebox(StringName name, StringName type, StyleBox sb) { } public void SetColor(StringName name, StringName type, Color c) { }
        public void SetConstant(StringName name, StringName type, int v) { } public void SetFontSize(StringName name, StringName type, int v) { }
    }
    public class StyleBox : Resource { public float ContentMarginLeft { get; set; } public float ContentMarginRight { get; set; } public float ContentMarginTop { get; set; } public float ContentMarginBottom { get; set; } public void SetContentMarginAll(float v) { } }
    public class StyleBoxEmpty : StyleBox { }
    public class StyleBoxFlat : StyleBox
    {
        public bool AntiAliasing { get; set; } public Color BgColor { get; set; } public Color BorderColor { get; set; } public bool DrawCenter { get; set; }
        public void SetCornerRadiusAll(int r) { } public void SetBorderWidthAll(int w) { } public void SetExpandMarginAll(float v) { }
        public int BorderWidthBottom { get; set; } public int BorderWidthLeft { get; set; } public int BorderWidthTop { get; set; } public int BorderWidthRight { get; set; }
    }
    public class Control : CanvasItem
    {
        public new class MethodName { public static readonly StringName GrabFocus = "grab_focus"; }
        [Flags] public enum SizeFlags { ShrinkBegin = 0, Fill = 1, Expand = 2, ExpandFill = 3, ShrinkCenter = 4, ShrinkEnd = 8 }
        public enum MouseFilterEnum { Stop, Pass, Ignore }
        public enum LayoutPreset { TopLeft, TopRight, BottomLeft, BottomRight, CenterLeft, CenterTop, CenterRight, CenterBottom, Center, LeftWide, TopWide, RightWide, BottomWide, VcenterWide, HcenterWide, FullRect }
        public enum LayoutDirectionEnum { Inherited, Locale, Ltr, Rtl }
        public enum FocusModeEnum { None, Click, All }
        public Vector2 Position { get; set; } public Vector2 Size { get; set; } public Vector2 CustomMinimumSize { get; set; } public Vector2 GlobalPosition { get; set; }
        public SizeFlags SizeFlagsHorizontal { get; set; } public SizeFlags SizeFlagsVertical { get; set; } public float SizeFlagsStretchRatio { get; set; }
        public MouseFilterEnum MouseFilter { get; set; } public LayoutDirectionEnum LayoutDirection { get; set; } public FocusModeEnum FocusMode { get; set; }
        public float OffsetLeft { get; set; } public float OffsetTop { get; set; } public float OffsetRight { get; set; } public float OffsetBottom { get; set; }
        public float AnchorLeft { get; set; } public float AnchorTop { get; set; } public float AnchorRight { get; set; } public float AnchorBottom { get; set; }
        public bool ClipContents { get; set; } public Theme Theme { get; set; } public string TooltipText { get; set; }
        public void SetAnchorsPreset(LayoutPreset p, bool keep = false) { } public void SetAnchorsAndOffsetsPreset(LayoutPreset p, int mode = 0, int margin = 0) { }
        public Rect2 GetRect() { return default(Rect2); } public Rect2 GetGlobalRect() { return default(Rect2); }
        public void AddThemeColorOverride(StringName n, Color c) { } public void RemoveThemeColorOverride(StringName n) { }
        public void AddThemeFontSizeOverride(StringName n, int s) { } public void AddThemeConstantOverride(StringName n, int v) { }
        public void AddThemeStyleboxOverride(StringName n, StyleBox s) { } public void RemoveThemeStyleboxOverride(StringName n) { }
        public Font GetThemeDefaultFont() { return null; } public int GetThemeDefaultFontSize() { return 16; }
        public virtual void _GuiInput(InputEvent e) { } public void GrabFocus() { } public void ReleaseFocus() { } public void AcceptEvent() { }
        public bool IsLayoutRtl() { return false; }
    }
    public class Container : Control { }
    public class BoxContainer : Container { public enum AlignmentMode { Begin, Center, End } public AlignmentMode Alignment { get; set; } }
    public class VBoxContainer : BoxContainer { } public class HBoxContainer : BoxContainer { }
    public class MarginContainer : Container { } public class CenterContainer : Container { } public class PanelContainer : Container { }
    public class GridContainer : Container { public int Columns { get; set; } }
    public class ScrollContainer : Container
    {
        public enum ScrollMode { Disabled, Auto, ShowAlways, ShowNever, Reserve }
        public ScrollMode HorizontalScrollMode { get; set; } public ScrollMode VerticalScrollMode { get; set; } public int ScrollVertical { get; set; } public int ScrollHorizontal { get; set; }
        public bool FollowFocus { get; set; }
    }
    public class ColorRect : Control { public Color Color { get; set; } }
    public class Label : Control
    {
        public string Text { get; set; } public HorizontalAlignment HorizontalAlignment { get; set; } public VerticalAlignment VerticalAlignment { get; set; }
        public TextServer.AutowrapMode AutowrapMode { get; set; } public bool ClipText { get; set; } public TextServer.OverrunBehavior TextOverrunBehavior { get; set; }
        public int MaxLinesVisible { get; set; }
    }
    public class RichTextLabel : Control
    {
        public string Text { get; set; } public bool BbcodeEnabled { get; set; } public bool FitContent { get; set; } public bool ScrollActive { get; set; }
        public TextServer.AutowrapMode AutowrapMode { get; set; } public bool SelectionEnabled { get; set; } public HorizontalAlignment HorizontalAlignment { get; set; }
    }
    public class BaseButton : Control
    {
        public bool Disabled { get; set; } public bool ToggleMode { get; set; } public bool ButtonPressed { get; set; }
        public event Action Pressed; public event Action ButtonDown; public event Action ButtonUp; public event Action<bool> Toggled;
        protected void Fire() { if (Pressed != null) Pressed(); if (ButtonDown != null) ButtonDown(); if (ButtonUp != null) ButtonUp(); if (Toggled != null) Toggled(false); }
    }
    public class Button : BaseButton
    {
        public string Text { get; set; } public HorizontalAlignment Alignment { get; set; } public bool ClipText { get; set; } public bool Flat { get; set; }
        public TextServer.AutowrapMode AutowrapMode { get; set; } public TextServer.OverrunBehavior TextOverrunBehavior { get; set; } public Texture2D Icon { get; set; }
    }
    public class OptionButton : Button
    {
        public int Selected { get; set; } public int ItemCount { get { return 0; } }
        public void AddItem(string label, int id = -1) { } public void Clear() { } public void Select(int i) { }
        public event Action<long> ItemSelected; void F() { if (ItemSelected != null) ItemSelected(0); }
    }
}
namespace Godot
{
    public class ConfigFile : RefCounted
    {
        public Error Load(string p) { return 0; } public Error Save(string p) { return 0; }
        public Variant GetValue(string s, string k, Variant def = default(Variant)) { return def; } public void SetValue(string s, string k, Variant v) { }
        public bool HasSectionKey(string s, string k) { return false; }
    }
}

namespace Godot { public static class Time { public static ulong GetTicksMsec() { return 0; } public static ulong GetTicksUsec() { return 0; } } }

namespace Godot
{
    public class Shader : Resource { public string Code { get; set; } }
    public class ShaderMaterial : Material { public Shader Shader { get; set; } public void SetShaderParameter(StringName n, Variant v) { } }
    public class SurfaceTool : RefCounted
    {
        public void Begin(Mesh.PrimitiveType t) { } public void SetNormal(Vector3 n) { } public void SetUV(Vector2 uv) { } public void SetColor(Color c) { }
        public void AddVertex(Vector3 v) { } public void AddIndex(int i) { } public void GenerateNormals(bool flip = false) { } public void Deindex() { }
        public ArrayMesh Commit(ArrayMesh existing = null) { return null; }
        public void CreateFrom(Mesh m, int surface) { }
    }
    public static class Geometry2D { public static int[] TriangulatePolygon(Vector2[] poly) { return null; } }
}
