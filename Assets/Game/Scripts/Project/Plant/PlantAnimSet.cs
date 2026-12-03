using System;
using UnityEngine;

namespace Game.Plant
{
    [Serializable]
    public sealed class PlantDirClip
    {
        public Sprite[] Frames = Array.Empty<Sprite>();
    }

    /// <summary>
    /// 植物序列帧表。八向索引与玩家一致：0右…6下…。
    /// 坚果仅四向（存于 NutIdle* 的 0右 1上 2左 3下）。
    /// </summary>
    public sealed class PlantAnimSet : MonoBehaviour
    {
        public PlantType Type;

        [Header("坐地")]
        public PlantDirClip[] SitAppear = CreateDirs(8);
        public PlantDirClip[] SitIdle = CreateDirs(8);
        public PlantDirClip[] SitAtk = CreateDirs(8);

        [Header("站立")]
        public PlantDirClip[] StandIdle = CreateDirs(8);
        public PlantDirClip[] StandMove = CreateDirs(8);
        public PlantDirClip[] StandAtk = CreateDirs(8);

        [Header("一次性 / 特殊")]
        public Sprite[] BoomFrames = Array.Empty<Sprite>();
        public PlantDirClip[] NutIdle1 = CreateDirs(4);
        public PlantDirClip[] NutIdle2 = CreateDirs(4);
        public PlantDirClip[] NutIdle3 = CreateDirs(4);
        public PlantDirClip[] SunIdle = CreateDirs(8);

        public float AnimFps = 12f;

        public static PlantDirClip[] CreateDirs(int n)
        {
            var a = new PlantDirClip[n];
            for (int i = 0; i < n; i++) a[i] = new PlantDirClip();
            return a;
        }

        public int GetFrameCount(PlantPose pose, PlantState state, int dir, float hp01 = 1f)
        {
            if (Type == PlantType.Cherry || Type == PlantType.Papper)
                return BoomFrames != null ? BoomFrames.Length : 0;
            var clip = Pick(pose, state, dir, hp01);
            return clip?.Frames != null ? clip.Frames.Length : 0;
        }

        public Sprite Sample(PlantPose pose, PlantState state, int dir, float timeScaled, float hp01 = 1f)
        {
            bool loop = state != PlantState.Appear && state != PlantState.Attack && state != PlantState.Trigger;
            if (Type == PlantType.Cherry || Type == PlantType.Papper)
                return SampleFrames(BoomFrames, timeScaled, loop: false);
            return SampleClip(Pick(pose, state, dir, hp01), timeScaled, loop);
        }

        PlantDirClip Pick(PlantPose pose, PlantState state, int dir, float hp01)
        {
            if (Type == PlantType.Nut)
                return PickNut(dir, hp01);

            if (Type == PlantType.SunFlower)
                return PickDir(SunIdle, dir);

            if (state == PlantState.Appear)
                return PickDir(SitAppear, dir);

            if (pose == PlantPose.Sit)
            {
                if (state == PlantState.Attack) return PickDir(SitAtk, dir);
                return PickDir(SitIdle, dir);
            }

            switch (state)
            {
                case PlantState.Attack: return PickDir(StandAtk, dir);
                case PlantState.Move: return PickDir(StandMove, dir);
                default: return PickDir(StandIdle, dir);
            }
        }

        PlantDirClip PickNut(int dir8, float hp01)
        {
            int d = Dir8ToCardinal(dir8);
            PlantDirClip[] set;
            if (hp01 > 0.66f) set = NutIdle1;
            else if (hp01 > 0.33f) set = NutIdle2;
            else set = NutIdle3;
            return PickDir(set, d);
        }

        static PlantDirClip PickDir(PlantDirClip[] dirs, int dir)
        {
            if (dirs == null || dirs.Length == 0) return null;
            dir = ((dir % dirs.Length) + dirs.Length) % dirs.Length;
            return dirs[dir];
        }

        /// <summary>八向 → 坚果四向：0右 1上 2左 3下。</summary>
        public static int Dir8ToCardinal(int dir8)
        {
            dir8 = ((dir8 % 8) + 8) % 8;
            switch (dir8)
            {
                case 0: case 1: case 7: return 0; // Right
                case 2: case 3: return 1;         // Up
                case 4: case 5: return 2;         // Left
                default: return 3;                // Under
            }
        }

        static Sprite SampleClip(PlantDirClip clip, float timeScaled, bool loop)
        {
            return SampleFrames(clip?.Frames, timeScaled, loop);
        }

        static Sprite SampleFrames(Sprite[] frames, float timeScaled, bool loop)
        {
            if (frames == null || frames.Length == 0) return null;
            int n = frames.Length;
            int idx;
            if (loop)
            {
                float t = timeScaled - Mathf.Floor(timeScaled);
                idx = Mathf.Clamp(Mathf.FloorToInt(t * n), 0, n - 1);
            }
            else
            {
                idx = Mathf.Clamp(Mathf.FloorToInt(timeScaled), 0, n - 1);
            }
            return frames[idx];
        }
    }
}
