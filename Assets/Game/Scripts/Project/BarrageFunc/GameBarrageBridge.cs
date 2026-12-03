using CardKeyAuth;
using Game.Common;
using Game.Plant;
using Game.Zombie;
using UnityEngine;

/// <summary>
/// 游戏弹幕功能桥：按 callName 分发到对应玩法。
/// 名称需与后台 / barrage.csv / BarrageController.Calls 一致。
/// 数量由弹幕配置「倍率 Count」控制：Enqueue 会拆成多次任务，每次 Handle 只生成 1 只。
/// 仅弹幕召唤的单位会挂头顶名字头像框。
/// </summary>
public static class GameBarrageBridge
{
    public const string CallNormal = "普通僵尸";
    public const string CallBall = "气球僵尸";
    public const string CallAllstar = "橄榄球僵尸";
    public const string CallGiant = "巨人僵尸";
    public const string CallIcecar = "冰车僵尸";
    public const string CallBoss = "僵王博士";
    public const string CallPea = "豌豆射手";
    public const string CallIcePea = "寒冰射手";
    public const string CallCherry = "樱桃炸弹";
    public const string CallPapper = "火爆辣椒";
    public const string CallNut = "坚果";
    public const string CallSunFlower = "太阳花";

    /// <summary>PrankUI Calls 默认列表。</summary>
    public static readonly string[] AllCalls =
    {
        CallNormal,
        CallBall,
        CallAllstar,
        CallGiant,
        CallIcecar,
        CallBoss,
        CallPea,
        CallIcePea,
        CallCherry,
        CallPapper,
        CallNut,
        CallSunFlower,
    };

    /// <summary>相对玩家的僵尸生成环半径（世界单位）。</summary>
    public const float PreferRadius = 20f;
    /// <summary>植物召唤外环半径（由 PlantManager 做防重叠；随间距放大）。</summary>
    public const float PlantPreferRadius = 8.5f;

    public static void Handle(ActionTask task, int barrageIndex)
    {
        if (task == null || string.IsNullOrEmpty(task.callName))
        {
            Finish(barrageIndex);
            return;
        }

        if (!CardKeyGate.TryAuthorize(task.callName, out var deny))
        {
            Debug.LogWarning($"[GameBarrage] 鉴权拒绝「{task.callName}」: {deny}");
            Finish(barrageIndex);
            return;
        }

        switch (task.callName)
        {
            case CallNormal:
                Spawn(ZombieType.Normal, task);
                break;
            case CallBall:
                Spawn(ZombieType.Ball, task);
                break;
            case CallAllstar:
                Spawn(ZombieType.Allstar, task);
                break;
            case CallGiant:
                Spawn(ZombieType.Giant, task);
                break;
            case CallIcecar:
                Spawn(ZombieType.Icecar, task);
                break;
            case CallBoss:
                Spawn(ZombieType.Boss, task);
                break;
            case CallPea:
                SpawnPlant(PlantType.PeaShooter, task);
                break;
            case CallIcePea:
                SpawnPlant(PlantType.IcePeaShooter, task);
                break;
            case CallCherry:
                SpawnPlant(PlantType.Cherry, task);
                break;
            case CallPapper:
                SpawnPlant(PlantType.Papper, task);
                break;
            case CallNut:
                SpawnPlant(PlantType.Nut, task);
                break;
            case CallSunFlower:
                SpawnPlant(PlantType.SunFlower, task);
                break;
            default:
                Debug.LogWarning($"[GameBarrage] 未处理功能: {task.callName}（请在 GameBarrageBridge.Handle 中接入）");
                break;
        }

        Finish(barrageIndex);
    }

    /// <summary>单次任务固定生成 1 只；倍率由弹幕队列拆分实现。</summary>
    static void Spawn(ZombieType type, ActionTask task)
    {
        int idx = ZombieSpawnApi.SpawnOneNearPlayer(type, PreferRadius);
        if (idx < 0)
        {
            Debug.LogWarning($"[GameBarrage] {task.callName} user={task.user} 生成失败（容量/预制体/占位）");
            return;
        }
        ApplyFanBadge(ZombieManager.Instance, idx, task);
        Debug.Log($"[GameBarrage] {task.callName} user={task.user} 生成成功 idx={idx}");
    }

    static void SpawnPlant(PlantType type, ActionTask task)
    {
        var mgr = PlantManager.Ensure();
        if (mgr == null)
        {
            Debug.LogError($"[GameBarrage] {task.callName} PlantManager 创建失败");
            return;
        }
        int idx = mgr.SpawnNearPlayer(type, PlantPreferRadius);
        if (idx < 0)
        {
            Debug.LogWarning($"[GameBarrage] {task.callName} user={task.user} 植物生成失败 idx=-1（看上方 [Plant] 日志：槽位/预制体）");
            return;
        }
        ApplyFanBadge(mgr, idx, task);
        Debug.Log($"[GameBarrage] {task.callName} user={task.user} 植物生成成功 idx={idx}");
    }

    static void ApplyFanBadge(ZombieManager mgr, int idx, ActionTask task)
    {
        if (mgr == null) return;
        string name = task != null ? task.user : null;
        mgr.SetFanInfo(idx, name, null);
        TryLoadAvatar(task, sprite =>
        {
            if (mgr != null && sprite != null)
                mgr.SetFanInfo(idx, name, sprite);
        });
    }

    static void ApplyFanBadge(PlantManager mgr, int idx, ActionTask task)
    {
        if (mgr == null) return;
        string name = task != null ? task.user : null;
        mgr.SetFanInfo(idx, name, null);
        TryLoadAvatar(task, sprite =>
        {
            if (mgr != null && sprite != null)
                mgr.SetFanInfo(idx, name, sprite);
        });
    }

    static void TryLoadAvatar(ActionTask task, System.Action<Sprite> onReady)
    {
        if (task == null || string.IsNullOrEmpty(task.avatar) || onReady == null)
            return;
        FanAvatarLoader.Request(task.avatar, onReady);
    }

    static void Finish(int barrageIndex)
    {
        EventManager.Instance.SendMessage(Events.OnBarryExecutEnd, barrageIndex);
    }
}
