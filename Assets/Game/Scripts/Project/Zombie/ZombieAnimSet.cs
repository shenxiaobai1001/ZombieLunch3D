using System;
using UnityEngine;

namespace Game.Zombie
{
    [Serializable]
    public sealed class ZombieDirClip
    {
        public Sprite[] Frames = Array.Empty<Sprite>();
    }

    /// <summary>
    /// 挂在僵尸预制体上：八方向序列帧表。由编辑器工具填充，运行时无 Animator。
    /// 方向索引与 Player 八向一致：0右 1右上 2上 3左上 4左 5左下 6下 7右下。
    /// </summary>
    public sealed class ZombieAnimSet : MonoBehaviour
    {
        public ZombieType Type;

        [Header("身体")]
        public ZombieDirClip[] BodyIdle = CreateDirs();
        public ZombieDirClip[] BodyMove = CreateDirs();
        public ZombieDirClip[] BodyAtk = CreateDirs();
        public ZombieDirClip[] BodyAtk2 = CreateDirs();

        [Header("腿（可选）")]
        public bool HasLegs;
        public ZombieDirClip[] LegIdle = CreateDirs();
        public ZombieDirClip[] LegMove = CreateDirs();

        [Header("能力")]
        public bool HasIdle = true;
        public bool HasAttack = true;
        public bool HasAttack2;
        [Tooltip("序列帧播放帧率，可在 ZombieManager.AnimFpsByType 按类型覆盖")]
        public float AnimFps = 3f;

        public static ZombieDirClip[] CreateDirs()
        {
            var a = new ZombieDirClip[8];
            for (int i = 0; i < 8; i++) a[i] = new ZombieDirClip();
            return a;
        }

        public Sprite SampleBody(ZombieState state, int dir, float time01)
        {
            var clip = PickBody(state, dir);
            bool loop = state != ZombieState.Attack && state != ZombieState.Attack2;
            return Sample(clip, time01, loop);
        }

        public int GetAttackFrameCount(ZombieState state, int dir)
        {
            dir = ((dir % 8) + 8) % 8;
            ZombieDirClip clip = null;
            if (state == ZombieState.Attack2 && HasAttack2 && HasFrames(BodyAtk2, dir))
                clip = BodyAtk2[dir];
            else if (HasAttack && HasFrames(BodyAtk, dir))
                clip = BodyAtk[dir];
            return clip?.Frames != null ? clip.Frames.Length : 0;
        }

        public Sprite SampleLeg(ZombieState state, int dir, float time01)
        {
            if (!HasLegs) return null;
            // 攻击时下半身定格，避免上半身慢放时腿还在狂跑走路循环
            if (state == ZombieState.Attack || state == ZombieState.Attack2)
            {
                var idle = PickLeg(ZombieState.Idle, dir);
                return Sample(idle, 0f, loop: false);
            }
            var clip = PickLeg(state, dir);
            return Sample(clip, time01, loop: true);
        }

        ZombieDirClip PickBody(ZombieState state, int dir)
        {
            dir = ((dir % 8) + 8) % 8;
            switch (state)
            {
                case ZombieState.Attack2 when HasAttack2 && HasFrames(BodyAtk2, dir):
                    return BodyAtk2[dir];
                case ZombieState.Attack when HasAttack && HasFrames(BodyAtk, dir):
                    return BodyAtk[dir];
                case ZombieState.Idle when HasIdle && HasFrames(BodyIdle, dir):
                    return BodyIdle[dir];
                default:
                    if (HasFrames(BodyMove, dir)) return BodyMove[dir];
                    if (HasFrames(BodyIdle, dir)) return BodyIdle[dir];
                    if (HasFrames(BodyAtk, dir)) return BodyAtk[dir];
                    return BodyMove[dir];
            }
        }

        ZombieDirClip PickLeg(ZombieState state, int dir)
        {
            dir = ((dir % 8) + 8) % 8;
            if (state == ZombieState.Idle && HasFrames(LegIdle, dir))
                return LegIdle[dir];
            if (HasFrames(LegMove, dir)) return LegMove[dir];
            if (HasFrames(LegIdle, dir)) return LegIdle[dir];
            return LegMove[dir];
        }

        static bool HasFrames(ZombieDirClip[] dirs, int dir)
        {
            return dirs != null && dir < dirs.Length && dirs[dir] != null
                   && dirs[dir].Frames != null && dirs[dir].Frames.Length > 0;
        }

        static Sprite Sample(ZombieDirClip clip, float time01, bool loop)
        {
            if (clip?.Frames == null || clip.Frames.Length == 0) return null;
            int n = clip.Frames.Length;
            int idx;
            if (loop)
            {
                float t = time01 - Mathf.Floor(time01);
                idx = Mathf.Clamp(Mathf.FloorToInt(t * n), 0, n - 1);
            }
            else
            {
                // time01 = animTime * AnimFps：每帧持续 1/fps 秒，播完停在最后一帧
                idx = Mathf.Clamp(Mathf.FloorToInt(time01), 0, n - 1);
            }
            return clip.Frames[idx];
        }
    }
}
