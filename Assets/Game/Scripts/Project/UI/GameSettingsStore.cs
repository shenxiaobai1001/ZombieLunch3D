using UnityEngine;

namespace Game.UI
{
    /// <summary>设置面板持久化：音量、开局阳光/弹药。</summary>
    public static class GameSettingsStore
    {
        public const string KeyGameVolume = "Settings_GameVolume";
        public const string KeyBarrageVolume = "Settings_BarrageVolume";
        public const string KeyStartSun = "Settings_StartSun";
        public const string KeyStartAmmo = "Settings_StartAmmo";
        public const string KeyPlayerName = "Settings_PlayerName";

        public static float GetGameVolume(float fallback = 1f)
        {
            return PlayerPrefs.HasKey(KeyGameVolume)
                ? Mathf.Clamp01(PlayerPrefs.GetFloat(KeyGameVolume))
                : Mathf.Clamp01(fallback);
        }

        public static float GetBarrageVolume(float fallback = 1f)
        {
            return PlayerPrefs.HasKey(KeyBarrageVolume)
                ? Mathf.Clamp01(PlayerPrefs.GetFloat(KeyBarrageVolume))
                : Mathf.Clamp01(fallback);
        }

        public static int GetStartSun(int fallback)
        {
            return PlayerPrefs.HasKey(KeyStartSun)
                ? Mathf.Max(0, PlayerPrefs.GetInt(KeyStartSun))
                : Mathf.Max(0, fallback);
        }

        public static int GetStartAmmo(int fallback)
        {
            return PlayerPrefs.HasKey(KeyStartAmmo)
                ? Mathf.Max(0, PlayerPrefs.GetInt(KeyStartAmmo))
                : Mathf.Max(0, fallback);
        }

        public static void SetGameVolume(float v)
        {
            v = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyGameVolume, v);
            Sound.SetGameVolume(v);
            PlayerPrefs.Save();
        }

        public static void SetBarrageVolume(float v)
        {
            v = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat(KeyBarrageVolume, v);
            Sound.SetVolumeBarrage(v);
            PlayerPrefs.Save();
        }

        public static void SetStartSun(int amount)
        {
            amount = Mathf.Max(0, amount);
            PlayerPrefs.SetInt(KeyStartSun, amount);
            PlayerPrefs.Save();
        }

        public static void SetStartAmmo(int amount)
        {
            amount = Mathf.Max(0, amount);
            PlayerPrefs.SetInt(KeyStartAmmo, amount);
            PlayerPrefs.Save();
        }

        public static string GetPlayerName(string fallback = "Player")
        {
            if (!PlayerPrefs.HasKey(KeyPlayerName))
                return string.IsNullOrWhiteSpace(fallback) ? "Player" : fallback.Trim();
            string n = PlayerPrefs.GetString(KeyPlayerName, fallback);
            return string.IsNullOrWhiteSpace(n) ? "Player" : n.Trim();
        }

        public static void SetPlayerName(string name)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Player" : name.Trim();
            if (name.Length > 24) name = name.Substring(0, 24);
            PlayerPrefs.SetString(KeyPlayerName, name);
            PlayerPrefs.Save();
        }

        /// <summary>启动时从 PlayerPrefs 灌入 Sound 通道。</summary>
        public static void ApplySavedVolumes()
        {
            float game = GetGameVolume(Mathf.Max(Sound.VolumeSound, Sound.VolumeMusic));
            float barrage = GetBarrageVolume(Sound.VolumeBarrage);
            Sound.SetGameVolume(game);
            Sound.SetVolumeBarrage(barrage);
        }
    }
}
