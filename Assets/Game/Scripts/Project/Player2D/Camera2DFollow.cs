using UnityEngine;

namespace Game.Player2D
{
    /// <summary>正交相机平滑跟随 2D 玩家（无倾斜/无遮挡偏移）。</summary>
    public sealed class Camera2DFollow : MonoBehaviour
    {
        public Transform Target;
        public string PlayerTag = "Player";
        public float SmoothTime = 0.12f;
        public float OrthographicSize = 18f;
        public float CameraZ = -10f;

        Camera _cam;
        Vector3 _velocity;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                _cam.orthographic = true;
                _cam.orthographicSize = OrthographicSize;
                _cam.nearClipPlane = 0.1f;
                _cam.farClipPlane = 100f;
                _cam.useOcclusionCulling = false;
            }

            // 立刻纠正旧 3D 残留的 Z（例如 -63），避免开局几帧裁错
            var p = transform.position;
            p.z = CameraZ;
            transform.position = p;
            transform.rotation = Quaternion.identity;
        }

        /// <summary>开局/传送后立刻对齐目标，避免 SmoothDamp 飞过去。</summary>
        public void SnapToTarget()
        {
            if (Target == null)
            {
                var tagged = GameObject.FindGameObjectWithTag(PlayerTag);
                if (tagged != null) Target = tagged.transform;
            }
            if (Target == null) return;
            _velocity = Vector3.zero;
            transform.position = new Vector3(Target.position.x, Target.position.y, CameraZ);
            transform.rotation = Quaternion.identity;
        }

        void LateUpdate()
        {
            if (Target == null)
            {
                var tagged = GameObject.FindGameObjectWithTag(PlayerTag);
                if (tagged != null) Target = tagged.transform;
            }

            if (Target == null)
            {
                var keep = transform.position;
                keep.z = CameraZ;
                transform.position = keep;
                return;
            }

            var desired = new Vector3(Target.position.x, Target.position.y, CameraZ);
            var next = Vector3.SmoothDamp(transform.position, desired, ref _velocity, SmoothTime);
            next.z = CameraZ;
            transform.position = next;
            transform.rotation = Quaternion.identity;
        }
    }
}
