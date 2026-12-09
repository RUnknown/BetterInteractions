using System;
using System.Globalization;

namespace KingdomMod.ModShared.Ktc;

/// <summary>
/// 显示名中文化映射：清洗后的游戏对象名或原生类型名 → i18n 键（<c>name.*</c>）。
/// </summary>
/// <remarks>
/// <para>
/// 名字族由 <see cref="MapFamilies"/> 单一给出（一级名模式 + 二级类型兜底），本类只负责把族拼成键：
/// <c>"name." + 族</c>。未命中返回 <c>null</c>，调用方以注入的 TextOr 回落清洗原名（不猜不造）。
/// 事件类型名另经 <see cref="EventKeyOf"/>。内置词条表在 <see cref="MapNameTexts"/>，
/// 调用方可注入自己的查找以叠加用户翻译。
/// </para>
/// <para>纯静态算法，无游戏与 Unity 依赖，方法体自包含，可直接做截取式测试。</para>
/// </remarks>
internal static class MapNames
{
    private static Func<string, string> _text = DefaultText;
    private static Func<string, string, string> _textOr = (key, fallback) => SharedText(key, fallback);
    private static Func<string, object, string> _format = (key, arg) =>
        string.Format(CultureInfo.InvariantCulture, DefaultText(key), arg);

    private static string SharedText(string key, string fallback)
    {
        if (string.IsNullOrEmpty(key)) return fallback ?? string.Empty;
        return MapNameTexts.TryGet(key, true, out var text) ? text : (fallback ?? key);
    }

    private static string DefaultText(string key) => SharedText(key, key);

    /// <summary>注入名称查找；未装配时走共享内置表，装配后可叠加调用方的用户词条。</summary>
    internal static void Configure(Func<string, string> text, Func<string, string, string> textOr,
        Func<string, object, string> format)
    {
        if (text != null) _text = text;
        if (textOr != null) _textOr = textOr;
        if (format != null) _format = format;
    }
    /// <summary>玩家占位对象的原生类型名。</summary>
    /// <remarks>
    /// 它不是兴趣点、也不是可交互物，点位通道与附近卡都按本常量排除。
    /// </remarks>
    internal const string PlayerKind = "PayablePlayer";

    /// <summary>
    /// 显示名 i18n 键（<c>name.*</c>）：名字族优先，类型族兜底，未命中 <c>null</c>。
    /// </summary>
    /// <remarks>
    /// 阶梯本身在 <see cref="MapFamilies"/>（与 <c>MapSubKinds.Classify</c> 共用同一份事实）；
    /// 本方法只做「族 → 键」的拼接，不再持有任何名字判据。
    /// </remarks>
    internal static string KeyOf(string kind, string cleanedName)
    {
        var family = MapFamilies.NameFamilyOf(cleanedName) ?? MapFamilies.TypeFamilyOf(kind);
        return family == null ? null : "name." + family;
    }

    /// <summary>
    /// 传送门的显示名键（<c>name.portal</c> / <c>name.portal.cliff</c> / <c>name.portal.dock</c>）。
    /// </summary>
    /// <remarks>
    /// 入参既可是 <c>Portal</c> 组件的类型名（<c>Regular</c> / <c>Cliff</c> / <c>Dock</c>），
    /// 也可是对象实名（<c>Cliff_Portal</c> / <c>Dock_Portal</c>）——两者都靠子串判定，
    /// 判定本身在 <see cref="MapFamilies.PortalFamilyOf"/>（与名字阶梯同一处）。未知一律「敌方传送门」。
    /// </remarks>
    internal static string PortalKeyOf(string nameOrType)
    {
        return "name." + MapFamilies.PortalFamilyOf(nameOrType);
    }

    /// <summary>坐骑点的显示名：优先用该巢的种类名，取不到时回落巢位原名。</summary>
    /// <remarks>
    /// 种类名来自巢的 <c>SteedSpawn.steeds</c> 预制体：联机上对象名是地点名（如 <c>King Grave</c>、
    /// <c>Meadow</c>），名字链拿不到种类。键走坐骑本体的 <c>name.steed.*</c>，口径与「坐骑点用后
    /// 即消失、与坐骑本体互斥不同屏」保持一致。地名保持原样——它们本来就是具体地名，回退成种类名
    /// 反而丢信息。种类未映射时诚实回落种类原名（不猜不造）。纯静态，可直接断言。
    /// </remarks>
    internal static string SteedSpawnDisplayName(string cleanedObjectName, string speciesRaw)
    {
        var obj = cleanedObjectName ?? string.Empty;
        if (obj == "Bearcave") return _text("name.spawn.bearcave");
        if (obj == "Egg") return _text("name.spawn.egg");
        // 联机/分屏与皮肤尾缀（Warhorse P1 / Reindeer_norselands P2）不进键：同族显示同名。
        var species = MapFamilies.StripSteedDecorations(speciesRaw);
        var key = KeyOf("Steed", species);
        // 必须拒收泛指键 `name.steed`：KeyOf 的类型兜底对 kind=Steed 一律返回它，
        // 不拒收的话任何未映射种类（Warhorse/Wolf/…）都会显示成「坐骑」——那正是本方法要摆脱的
        // 泛指名，只是换了个词。拒收后诚实回落种类原名（不猜不造）。
        if (key == "name.steed") key = null;
        return _textOr(key, species);
    }

    /// <summary>
    /// 君主囚笼的显示名：按游戏侧 <c>rulerToUnlock</c> 的枚举名取 <c>name.cage.&lt;小写&gt;</c>；
    /// 未覆盖的君主诚实回落枚举名（不猜不造译名），无身份时退回泛称「君主囚笼」。
    /// </summary>
    internal static string RulerCageDisplayName(string rulerName)
    {
        var ruler = rulerName ?? string.Empty;
        if (ruler.Length == 0 || ruler == "Error") return _text("name.cage");
        return _textOr("name.cage." + ruler.ToLowerInvariant(), ruler);
    }

    /// <summary>最终显示名；未命中两级查找时诚实回落清洗原名。</summary>
    /// <remarks>
    /// <para>
    /// 含等级族判定：城墙、箭塔、城堡、农舍的名字尾数字即等级，但显示名里不带等级。
    /// 通道在点位换代（0.5 Hz）时调用一次，结果随点位数组缓存（热路径纪律）。
    /// </para>
    /// <para>
    /// 去等级的取舍：箭塔、基地中心、农舍一律退为族名；城墙 0/1/2 保留——土堆、路障、木墙是三种
    /// 物件名而非等级标注，改掉会丢信息；墙 3 级以上同样只留「城墙」。等级数值并未删除：
    /// <see cref="LevelOf"/> 仍解析并写入 <c>MapPointInfo.Level</c>，继续供 <c>MapLevelFilter</c>
    /// 的「隐藏低级防御体」使用，只是不再出现在标签里。
    /// </para>
    /// </remarks>
    internal static string DisplayName(string kind, string cleanedName)
    {
        var name = cleanedName ?? string.Empty;
        var level = ParseLevel(name);
        if (level >= 0)
        {
            if (name.StartsWith("Wall", StringComparison.Ordinal))
                return level <= 2 ? WallTier(level) : _text("name.wall");
            if (name.StartsWith("Tower", StringComparison.Ordinal)) return _text("name.tower");
            if (name.StartsWith("Castle", StringComparison.Ordinal)) return _text("name.castle");
            if (name.StartsWith("Farmhouse", StringComparison.Ordinal)) return _text("name.farmhouse");
        }
        var key = KeyOf(kind, name);
        // 坐骑本体与坐骑点必须同口径：SteedSpawnDisplayName 拒收泛指键 `name.steed`、未映射种类
        // 回落英文原名；本体链此前走类型兜底显示成「坐骑」，同一只 Warhorse 在两条链上两个名字。
        // 这里对齐：未映射种类回落（剥席位尾缀后的）原名。
        if (key == "name.steed")
        {
            key = null;
            if (kind == "Steed") name = MapFamilies.StripSteedDecorations(name);
        }
        // 必须走 TextOr：KeyOf 的动态族（name.hermit./mount./statue./steed./shop.<后缀>）是按游戏名
        // 拼接的键，词条表只能覆盖 census 里见过的取值——未覆盖的取值在 Text 下会把键名本身画到屏幕上。
        // TextOr 回落清洗原名，与 PlayersChannel 的同类映射一致，也不会每次点位换代刷一条缺失告警。
        return _textOr(key, name);
    }

    /// <summary>名尾等级数字（取全部尾随数字——Wall10 不得误判为 Wall0；无则 <c>-1</c>）。</summary>
    private static int ParseLevel(string name)
    {
    // 等级链也要先剥皮肤尾缀：`LevelOf` 与 `DisplayName` 都经这里，故只此一处。不剥时
        // `Wall2_greece` 落 -1 ⇒ MapLevelFilter 的「隐藏 0 级」对它失效、路障档名也丢
        // （显示名那条链剥了、等级链没剥＝同一对象两条链分叉，同型）。
        // 尾缀表泛化后 `Wall2_Bamboo`（真机 census 实证形）同判。
        name = MapFamilies.StripBiomeSuffix(name);
        var level = 0;
        var scale = 1;
        var seen = false;
        for (var i = name.Length - 1; i >= 0; i--)
        {
            var c = name[i];
            if (c < '0' || c > '9') break;
            level += (c - '0') * scale;
            scale *= 10;
            seen = true;
        }
        return seen ? level : -1;
    }

    /// <summary>等级（等级筛选的输入）：仅城墙、箭塔、城堡、农舍四族的名字尾数字即等级。</summary>
    /// <remarks>
    /// 与 <see cref="DisplayName"/> 的等级解析同族同口径。其余对象无等级语义，返回 <c>-1</c>——
    /// 含「Wall1 Wreck」（名带数字但尾随非数字）、「Horse Regular P1」（联机后缀）等易误判形。
    /// 纯静态算法，无游戏与 Unity 依赖，可直接做截取式测试。
    /// </remarks>
    internal static int LevelOf(string cleanedName)
    {
        var name = cleanedName ?? string.Empty;
        if (!name.StartsWith("Wall", StringComparison.Ordinal)
            && !name.StartsWith("Tower", StringComparison.Ordinal)
            && !name.StartsWith("Castle", StringComparison.Ordinal)
            && !name.StartsWith("Farmhouse", StringComparison.Ordinal)) return -1;
        return ParseLevel(name);
    }

    /// <summary>城墙 0/1/2 的物件名（土堆、路障、木墙）。</summary>
    /// <remarks>
    /// 调用方 <see cref="DisplayName"/> 只在 <c>level &lt;= 2</c> 时进入，更高层级直接返回「城墙」，
    /// 故此处的 <c>default</c> 只是防御性兜底，生产路径不会到达。
    /// </remarks>
    private static string WallTier(int level)
    {
        switch (level)
        {
            case 0: return _text("name.wall.tier0");
            case 1: return _text("name.wall.tier1");
            case 2: return _text("name.wall.tier2");
            default: return _format("name.wall.tier", level);
        }
    }

    /// <summary>事件类型 i18n 键（<c>event.*</c>）；未命中 <c>null</c>。</summary>
    /// <remarks>
    /// 输入为 <c>DirectorEvent.Type</c> 的 ToString：PlayTrack、PushBlenderState、SpawnWave、
    /// OpenPortal、ScheduleWave、StartSeason。
    /// </remarks>
    internal static string EventKeyOf(string eventType)
    {
        switch (eventType)
        {
            case "SpawnWave": return "event.spawnwave";
            case "OpenPortal": return "event.openportal";
            case "ScheduleWave": return "event.schedulewave";
            case "StartSeason": return "event.startseason";
            case "PlayTrack": return "event.playtrack";
            case "PushBlenderState": return "event.blenderstate";
            default: return null;
        }
    }

    /// <summary>敌人种类 i18n 键（<c>enemy.*</c>）；未命中 <c>null</c>（诚实回落原文）。</summary>
    /// <remarks>输入为 <c>EnemyType</c> 的 ToString：TrollWeak、Ogre、Stealer、Crusher 等。</remarks>
    internal static string EnemyKeyOf(string enemyType)
    {
        switch (enemyType)
        {
            case "TrollWeak": return "enemy.trollweak";
            case "TrollMedium": return "enemy.trollmedium";
            case "ToughTroll": return "enemy.toughtroll";
            case "Ogre": return "enemy.ogre";
            case "Squid": return "enemy.squid";
            case "Boss": return "enemy.boss";
            case "KillerBoss": return "enemy.killerboss";
            case "Stealer": return "enemy.stealer";
            case "BossWithStealer": return "enemy.bossstealer";
            case "GauntletBoss": return "enemy.gauntletboss";
            case "Crusher": return "enemy.crusher";
            case "Knight": return "enemy.knight";
            case "Archer": return "enemy.archer";
            case "Object": return "enemy.object";
            default: return null;
        }
    }
}
