using UnityEngine;

namespace Game.Common
{
    /// <summary>
    /// 兼容旧调用：改为创建动画黑影 <see cref="SpriteAnimShadow"/>。
    /// </summary>
    [System.Obsolete("Use SpriteAnimShadow instead")]
    public sealed class GroundShadow : MonoBehaviour
    {
        public static SpriteAnimShadow EnsureOn(Transform host, int baseOrder, float radiusHint = 0.8f)
        {
            var sources = host != null ? host.GetComponentsInChildren<SpriteRenderer>(true) : null;
            // 过滤掉已有影子节点
            if (sources != null && sources.Length > 0)
            {
                var list = new System.Collections.Generic.List<SpriteRenderer>(2);
                for (int i = 0; i < sources.Length; i++)
                {
                    var sr = sources[i];
                    if (sr == null) continue;
                    string p = sr.transform.name;
                    if (p.Contains("Shadow") || p.Contains("AnimShadow") || p.Contains("SimContact")) continue;
                    if (sr.transform.IsChildOf(host) && (sr.name == "Body" || sr.name == "Leg" || sr.name == "Visual"))
                        list.Add(sr);
                }
                if (list.Count == 0)
                {
                    // 回退：取非影子的前 2 个
                    for (int i = 0; i < sources.Length && list.Count < 2; i++)
                    {
                        var sr = sources[i];
                        if (sr == null) continue;
                        if (sr.transform.name.Contains("Shadow") || sr.transform.name.Contains("AnimShadow")) continue;
                        list.Add(sr);
                    }
                }
                return SpriteAnimShadow.EnsureOn(host, list.ToArray());
            }
            return SpriteAnimShadow.EnsureOn(host);
        }

        public void SetVisible(bool on)
        {
            var anim = GetComponent<SpriteAnimShadow>();
            if (anim != null) anim.SetVisible(on);
        }
    }
}
