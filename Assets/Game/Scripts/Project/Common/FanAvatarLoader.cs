using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Game.Common
{
    /// <summary>弹幕头像 URL 加载（带简易缓存）。</summary>
    public static class FanAvatarLoader
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(64);
        static readonly HashSet<string> Inflight = new HashSet<string>();
        static readonly Dictionary<string, List<Action<Sprite>>> Waiters = new Dictionary<string, List<Action<Sprite>>>(16);
        static Runner _runner;

        public static void Request(string url, Action<Sprite> onReady)
        {
            if (string.IsNullOrEmpty(url) || onReady == null) return;
            if (Cache.TryGetValue(url, out var cached) && cached != null)
            {
                onReady(cached);
                return;
            }

            if (!Waiters.TryGetValue(url, out var list))
            {
                list = new List<Action<Sprite>>(2);
                Waiters[url] = list;
            }
            list.Add(onReady);

            if (Inflight.Contains(url)) return;
            Inflight.Add(url);
            EnsureRunner().StartCoroutine(Load(url));
        }

        static IEnumerator Load(string url)
        {
            Sprite result = null;
            using (var req = UnityWebRequestTexture.GetTexture(url))
            {
                yield return req.SendWebRequest();
#if UNITY_2020_2_OR_NEWER
                bool ok = req.result == UnityWebRequest.Result.Success;
#else
                bool ok = !req.isNetworkError && !req.isHttpError;
#endif
                if (ok)
                {
                    var tex = DownloadHandlerTexture.GetContent(req);
                    if (tex != null)
                    {
                        tex.filterMode = FilterMode.Bilinear;
                        result = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), Mathf.Max(tex.width, tex.height));
                        Cache[url] = result;
                    }
                }
            }

            Inflight.Remove(url);
            if (Waiters.TryGetValue(url, out var list))
            {
                Waiters.Remove(url);
                for (int i = 0; i < list.Count; i++)
                {
                    try { list[i]?.Invoke(result); }
                    catch (Exception e) { Debug.LogWarning("[FanAvatar] callback: " + e.Message); }
                }
            }
        }

        static Runner EnsureRunner()
        {
            if (_runner != null) return _runner;
            var go = new GameObject("~FanAvatarLoader");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
            return _runner;
        }

        sealed class Runner : MonoBehaviour { }
    }
}
