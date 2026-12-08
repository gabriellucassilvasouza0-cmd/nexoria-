using Godot;

namespace Nexoria.GodotApp.Game
{
    /// <summary>Câmera em terceira pessoa (mouse ou arrasto no lado direito da tela). Não atravessa paredes: encurta ao bater.</summary>
    public partial class FollowCamera : Camera3D
    {
        public Node3D Target;
        public InputState Reader;
        public float Distance = 7f, Height = 1.6f, MinPitch = -10f, MaxPitch = 60f;

        float _yaw = 180f, _pitch = 20f;   // começa olhando para o norte (+Z), como o mapa

        public override void _Ready() { ProcessPriority = 100; }   // depois do jogador

        public override void _Process(double delta)
        {
            if (Target == null || Reader == null) return;
            _yaw -= Reader.LookDelta.X;
            _pitch = Mathf.Clamp(_pitch + Reader.LookDelta.Y, MinPitch, MaxPitch);
            Basis b = Basis.FromEuler(new Vector3(-Mathf.DegToRad(_pitch), Mathf.DegToRad(_yaw), 0f));
            Vector3 focus = Target.GlobalPosition + new Vector3(0f, Height, 0f);
            Vector3 want = focus + b.Z * Distance;

            // encurta se houver parede entre o personagem e a câmera
            PhysicsRayQueryParameters3D q = PhysicsRayQueryParameters3D.Create(focus, want);
            CollisionObject3D self = Target as CollisionObject3D;
            if (self != null) q.Exclude = new global::Godot.Collections.Array<Rid> { self.GetRid() };
            global::Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
            if (hit.Count > 0) want = focus + (((Vector3)hit["position"]) - focus) * 0.9f;

            GlobalTransform = new Transform3D(b, want);
        }
    }
}
