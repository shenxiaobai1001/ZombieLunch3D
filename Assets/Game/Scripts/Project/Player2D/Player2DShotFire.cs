using UnityEngine;

namespace Game.Player2D
{
    /// <summary>枪口火光：启用时重播动画，结束后回池。</summary>
    public sealed class Player2DShotFire : MonoBehaviour
    {
        [Tooltip("回池时间；默认约等于 ShotFire 动画长度")]
        public float Lifetime = 0.42f;

        Animator _anim;

        void Awake()
        {
            _anim = GetComponent<Animator>();
        }

        void OnEnable()
        {
            if (_anim == null) _anim = GetComponent<Animator>();
            if (_anim != null && _anim.runtimeAnimatorController != null)
            {
                _anim.Rebind();
                _anim.Update(0f);
                _anim.Play(0, 0, 0f);
                _anim.Update(0f);
            }

            CancelInvoke(nameof(ReturnToPool));
            Invoke(nameof(ReturnToPool), Mathf.Max(0.05f, Lifetime));
        }

        void OnDisable()
        {
            CancelInvoke(nameof(ReturnToPool));
        }

        void ReturnToPool()
        {
            SimplePool.Despawn(gameObject);
        }
    }
}
