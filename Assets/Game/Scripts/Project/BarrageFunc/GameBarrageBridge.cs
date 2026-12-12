using CardKeyAuth;
using Game.BarrageFunc;
using Game.Common;
using Game.Plant;
using Game.Player2D;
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

    public const string CallAddSun = "加阳光";
    public const string CallSubSun = "减阳光";
    public const string CallAddAmmo = "加子弹";
    public const string CallSubAmmo = "减子弹";
    public const string CallAddGas = "加汽油";
    public const string CallSubGas = "减汽油";
    public const string CallFillFood = "加满食物";
    public const string CallClearFood = "清空食物";
    public const string CallRandomBombardment = "随机轰炸";
    public const string CallSneakyZombie = "偷偷僵尸";

    public const int BarrageSunAmount = 100;
    public const int BarrageAmmoAmount = 100;
    public const float BarrageGasAmount = 100f;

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
        CallAddSun,
        CallSubSun,
        CallAddAmmo,
        CallSubAmmo,
        CallAddGas,
        CallSubGas,
        CallFillFood,
        CallClearFood,
        CallRandomBombardment,
        CallSneakyZombie,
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
            case CallAddSun:
                AdjustSun(+BarrageSunAmount, task);
                break;
            case CallSubSun:
                AdjustSun(-BarrageSunAmount, task);
                break;
            case CallAddAmmo:
                AdjustAmmo(+BarrageAmmoAmount, task);
                break;
            case CallSubAmmo:
                AdjustAmmo(-BarrageAmmoAmount, task);
                break;
            case CallAddGas:
                AdjustGas(+BarrageGasAmount, task);
                break;
            case CallSubGas:
                AdjustGas(-BarrageGasAmount, task);
                break;
            case CallFillFood:
                FillOrClearFood(fill: true, task);
                break;
            case CallClearFood:
                FillOrClearFood(fill: false, task);
                break;
            case CallRandomBombardment:
                StartRandomBombardment(task);
                break;
            case CallSneakyZombie:
                StartSneakyZombie(task);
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

    static Player2DStats ResolveStats()
    {
        if (Player2DStats.Instance != null) return Player2DStats.Instance;
        var p = Object.FindObjectOfType<Player2DController>();
        return p != null ? Player2DStats.EnsureOn(p.gameObject) : null;
    }

    static void AdjustSun(int delta, ActionTask task)
    {
        var stats = ResolveStats();
        if (stats == null)
        {
            Debug.LogWarning($"[GameBarrage] {task.callName} 无玩家数值");
            return;
        }
        stats.AddSun(delta);
        Debug.Log($"[GameBarrage] {task.callName} user={task.user} sun={stats.Sun}");
    }

    static void AdjustAmmo(int delta, ActionTask task)
    {
        var stats = ResolveStats();
        if (stats == null)
        {
            Debug.LogWarning($"[GameBarrage] {task.callName} 无玩家数值");
            return;
        }
        stats.AddAmmo(delta);
        Debug.Log($"[GameBarrage] {task.callName} user={task.user} ammo={stats.Ammo}");
    }

    static void AdjustGas(float delta, ActionTask task)
    {
        var stats = ResolveStats();
        if (stats == null)
        {
            Debug.LogWarning($"[GameBarrage] {task.callName} 无玩家数值");
            return;
        }
        stats.AddGasoline(delta);
        Debug.Log($"[GameBarrage] {task.callName} user={task.user} gas={stats.Gasoline}");
    }

    static void FillOrClearFood(bool fill, ActionTask task)
    {
        var stats = ResolveStats();
        if (stats == null)
        {
            Debug.LogWarning($"[GameBarrage] {task.callName} 无玩家数值");
            return;
        }
        stats.SetFood(fill ? stats.MaxFood : 0f);
        Debug.Log($"[GameBarrage] {task.callName} user={task.user} food={stats.Food}");
    }

    static void StartRandomBombardment(ActionTask task)
    {
        var runner = BarrageShellBombardment.Ensure();
        if (runner == null)
        {
            Debug.LogError($"[GameBarrage] {task.callName} BarrageShellBombardment 创建失败");
            return;
        }
        runner.StartBombardment();
        Debug.Log($"[GameBarrage] {task.callName} user={task.user} 开始轰炸 count={runner.ShellCount}");
    }

    static void StartSneakyZombie(ActionTask task)
    {
        if (!BjStealZombie.TrySpawnOne())
        {
            Debug.LogWarning($"[GameBarrage] {task.callName} user={task.user} 生成失败（无可偷植物或预制体）");
            return;
        }
        Debug.Log($"[GameBarrage] {task.callName} user={task.user} 偷偷僵尸出动");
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
