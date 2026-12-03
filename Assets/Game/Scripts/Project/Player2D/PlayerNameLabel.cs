using TMPro;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>头顶名字：世界空间 TextMeshPro，始终朝向相机。</summary>
    public sealed class PlayerNameLabel : MonoBehaviour
    {
        public TextMeshPro Label;
        public string DisplayName = "Player";
        public Vector3 Offset = new Vector3(0f, 1.2f, 0f);
        public bool FaceCamera = true;

        Transform _cam;

        void Awake()
        {
            if (Label == null)
                Label = GetComponentInChildren<TextMeshPro>(true);
            ApplyName(DisplayName);
        }

        void LateUpdate()
        {
            if (FaceCamera)
            {
                if (_cam == null && Camera.main != null)
                    _cam = Camera.main.transform;
                if (_cam != null)
                    transform.rotation = _cam.rotation;
            }
        }

        public void ApplyName(string name)
        {
            DisplayName = string.IsNullOrEmpty(name) ? "Player" : name;
            if (Label != null)
                Label.text = DisplayName;
        }
    }
}
