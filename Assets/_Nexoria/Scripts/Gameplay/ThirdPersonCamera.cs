using UnityEngine;

namespace Nexoria.Gameplay
{
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        public Transform Target;
        public InputReader Reader;
        public float Distance = 7f;
        public float Height = 1.6f;
        public float MinPitch = -10f;
        public float MaxPitch = 60f;

        float _yaw;
        float _pitch = 20f;

        void LateUpdate()
        {
            if (Target == null || Reader == null) return;
            _yaw += Reader.LookDelta.x;
            _pitch = Mathf.Clamp(_pitch - Reader.LookDelta.y, MinPitch, MaxPitch);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 focus = Target.position + Vector3.up * Height;
            transform.position = focus - rot * Vector3.forward * Distance;
            transform.rotation = rot;
        }
    }
}
