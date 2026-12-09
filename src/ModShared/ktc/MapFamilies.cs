using System;
using System.Collections.Generic;

namespace KingdomMod.ModShared.Ktc;

/// <summary>
/// 名字阶梯的唯一所有者：清洗后的游戏对象名 → 名字族（i18n 键去掉 <c>name.</c> 前缀的后半段），
/// 以及原生类型名 → 类型族。
/// </summary>
/// <remarks>
/// <para>
/// 显示名（<see cref="MapNames.KeyOf"/>）与语义细分（<c>MapSubKinds.Classify</c>）此前各写一条阶梯：
/// 同一个名字前缀两处各判一遍，改一侧忘另一侧就分叉（<c>Wreck (1)</c> 的配色永不生效即此型）。
/// 本模块只回答一个问题——「这个对象属于哪个名字族」；键怎么拼、族怎么映射到子类是消费方的事。
/// </para>
/// <para>
/// 族名的命名口径就是 i18n 键的后半段（<c>wall</c> / <c>shop.bow</c> / <c>statue.ra</c>），
/// 因此显示名侧零翻译：<c>"name." + 族</c>。未命中返回 <c>null</c>，调用方诚实回落。
/// </para>
/// <para>纯静态算法，无游戏与 Unity 依赖，方法体自包含，可直接做截取式测试。</para>
/// </remarks>
internal static class MapFamilies
{
    /// <summary>名字族（<c>wall</c> / <c>shop.bow</c> / <c>statue.ra</c>）：一级按对象名模式；未命中 <c>null</c>。</summary>
    /// <remarks>
    /// 一级必须按名字：census 实证语义在名字而非类型——<c>PayableUpgrade</c> 大杂烩里
    /// <c>Wall0</c>、<c>Castle4</c>、<c>Wreck</c> 各有语义。皮肤变体尾缀先剥（表与理由见
    /// <see cref="BiomeSuffixes"/>），同族显示同名、聚组才正确。
    /// </remarks>
    internal static string NameFamilyOf(string cleanedName)
    {
        var name = cleanedName ?? string.Empty;

        // 皮肤变体尾缀先剥（复用既有条目与模式，同 P1/P2 房主后缀不进键的先例：同族显示同名，
        // 聚组才正确）。表与理由见 BiomeSuffixes。
        name = StripBiomeSuffix(name);

        // 一级：对象名模式（先长前缀后短前缀；数字后缀如 Wall0/1/2 归同族）
        if (name.StartsWith("Lighthouse", StringComparison.Ordinal))
            return IsUnbuiltLighthouse(name) ? "lighthouse.unbuilt" : "lighthouse";
        // 埃及群系拉神任务线：资源路径实名 egypt/Quests/RaLand/{StatueOfRaObject,MirrorOfRaObject}，
        // 同岛另有部件实名 LeftMirror / RightMirror（镜面谜题的左右两半，与根对象同为拉神之镜）。
        // 实例类型是泛用的 PayableComponent，类型面拿不到语义，只能走名字链。StatueOfRa 必须排在
        // 下面的 `Statue ` 通用分支之前——后者按空格切名，接不住无空格的实名。
        if (name.StartsWith("StatueOfRa", StringComparison.Ordinal)) return "statue.ra";
        if (name.StartsWith("MirrorOfRa", StringComparison.Ordinal)
            || name.StartsWith("LeftMirror", StringComparison.Ordinal)
            || name.StartsWith("RightMirror", StringComparison.Ordinal)) return "mirror.ra";
        // 传令官交互点：同群系布景家族 Herald_Location_{Rack,Table,Banner}_Egypt 的交互入口，
        // 与 Hermit 家族只差一个字母，但 Hermit 分支要求空格故不会互相吞。
        if (name.StartsWith("Herald", StringComparison.Ordinal)) return "herald";
        // 埃及群系其余任务点（资源清单实名在 egypt/Quests/{RaLand,AnubisApeshLand,BataLand,
        // SobekLand,SphinxLand,Set} 与 Quest_Egypt_Reward_*）：同一批物件与拉神像同族，
        // 类型多为 PayableComponent，语义只能由名字给出。按族前缀收，同族多态共用一族名。
        if (string.Equals(name, "RaSiteObject", StringComparison.Ordinal)) return "ra.site";
        if (name.StartsWith("Osiris", StringComparison.Ordinal)) return "osiris";
        // 资产实名是下划线式（Anubis_Statue），类型名是无下划线的 AnubisStatue，两式都要收。
        if (name.StartsWith("Anubis_Statue", StringComparison.Ordinal)
            || name.StartsWith("AnubisStatue", StringComparison.Ordinal)) return "anubis.statue";
        if (name.StartsWith("Apesh", StringComparison.Ordinal)) return "apesh";
        if (name.StartsWith("Bata", StringComparison.Ordinal)) return "bata";
        if (name.StartsWith("SphinxStatue", StringComparison.Ordinal)
            || string.Equals(name, "SphinxPuzzle_Site", StringComparison.Ordinal)) return "sphinx";
        if (name.StartsWith("Sobek_Altar", StringComparison.Ordinal)) return "sobek.altar";
        if (name.StartsWith("Duat_Puzzle", StringComparison.Ordinal)) return "duat.puzzle";
        if (name.StartsWith("PageOfTheDead", StringComparison.Ordinal)) return "pageofthedead";
        if (name.StartsWith("Quest_Egypt_Reward", StringComparison.Ordinal)) return "quest.reward.egypt";
        if (string.Equals(name, "Hint Greed Anubis", StringComparison.Ordinal)) return "hint.greed.anubis";
        // 隐士小屋与隐士本体必须分开命名：census 实证同岛同时存在 `Hermit House Ballista`
        // （类型 Cabin，小屋）与 `Hermit Ballista`（类型 Hermit，随玩家移动的 NPC）——两者都折到
        // `name.hermit.*` 会让随行 NPC 显示成「弩炮师小屋」。小屋走 `name.hermit.house.*`。
        if (name.StartsWith("Hermit House ", StringComparison.Ordinal) && name.Length > 13)
            return "hermit.house." + name.Substring(13).ToLowerInvariant();
        if (name.StartsWith("Hermit ", StringComparison.Ordinal) && name.Length > 7) // DLC 游民隐士（census 实名：Hermit Baker/Knight）
            return "hermit." + name.Substring(7).ToLowerInvariant();
        if (name.StartsWith("MountArea", StringComparison.Ordinal) && name.Length > 9)
        {
            var mount = name.Substring(9).ToLowerInvariant();
            // Bonus1/Bonus2 是资源里的编号巢位，没有种类语义；回落泛指坐骑点，不拼不存在的键。
            if (mount == "bonus1" || mount == "bonus2") return "spawn";
            return "mount." + mount;
        }
        if (name == "Bearcave") return "spawn.bearcave"; // DLC 坐骑点实名（census：SteedSpawn|Bearcave）
        if (name == "Egg") return "spawn.egg";           // 狮鹫蛋坐骑点实名（census：SteedSpawn|Egg）
        // 马厩实名是 PayableShop（资源清单 FarmhouseStable_{bamboo,greece,norselands}）；
        // 必须先于 Farmhouse——否则会误判成农舍。
        if (name.StartsWith("FarmhouseStable", StringComparison.Ordinal)) return "shop.stable";
        if (name.StartsWith("Farmhouse", StringComparison.Ordinal)) return "farmhouse";
        // 雕像实名与类型名不同构的先例：对象叫 `Statue Unlock Ruler`，而类型是 `UnlockNewRulerStatue`
        // （类型兜底已经映射到 name.statue.ruler）。空格式实名会生成 `name.statue.unlock ruler` 这个
        // 永远不存在的键 ⇒ 标签回落英文。别名必须在下面的 `Statue ` 通用分支之前。
        if (string.Equals(name, "Statue Unlock Ruler", StringComparison.Ordinal)) return "statue.ruler";
        // 限时农民雕像的 prefab 实名是 `Statue Farmer Timed`；通用分支会拼出
        // `name.statue.farmer timed` 这个不存在的键 ⇒ 标签回落英文。
        if (string.Equals(name, "Statue Farmer Timed", StringComparison.Ordinal)) return "statue.timed";
        // 希腊/派对雕像的实名不带空格（资源清单：StatueDay / StatueNight / Statue_Buildable_Party），
        // 通用 `Statue ` 分支接不住；语义就是雕像，回落族名。
        if (name.StartsWith("StatueDay", StringComparison.Ordinal)
            || name.StartsWith("StatueNight", StringComparison.Ordinal)
            || name.StartsWith("Statue_Buildable", StringComparison.Ordinal)) return "statue";
        if (name.StartsWith("CrownStatue", StringComparison.Ordinal)) return "statue.crown";
        if (name.StartsWith("BindingStatue", StringComparison.Ordinal)) return "statue.binding";
        // 三座摆位雕像（斯芬克斯谜题）。真机标签实证实名是 LeftStatue / RightStatue / Middle Statue，
        // 但资产清单与托管程序集里都搜不到这三个串——名字是运行时按方位拼出来的，静态清单只能
        // 看到 SphinxStatueOne/Two/Three。按真机实名收（与 Golem / Beetle 同款先例）。
        if (name.StartsWith("LeftStatue", StringComparison.Ordinal)) return "sphinx.left";
        if (name.StartsWith("RightStatue", StringComparison.Ordinal)) return "sphinx.right";
        if (name.StartsWith("Middle Statue", StringComparison.Ordinal)
            || name.StartsWith("MiddleStatue", StringComparison.Ordinal)) return "sphinx.middle";
        if (name.StartsWith("Statue ", StringComparison.Ordinal) && name.Length > 7)
            return "statue." + name.Substring(7).ToLowerInvariant();
        // 少数移动实体没有对应的托管类型可兜底（`Beetle` 在 dump.cs 里没有同类名），只能按实名收：
        // 真机标签实证出现过 `Golem` 与 `Beetle`。
        if (string.Equals(name, "Golem", StringComparison.Ordinal)) return "unit.golem";
        if (string.Equals(name, "Beetle", StringComparison.Ordinal)) return "unit.beetle";
        if (name.StartsWith("Horse ", StringComparison.Ordinal) && name.Length > 6)
        {
            // 联机/分屏后缀（Horse Regular P1/P2——房主与加入者各一匹）不进键：同族显示同名，聚组才正确
            var variant = StripSlotSuffix(name.Substring(6));
            return "steed." + variant.ToLowerInvariant();
        }
        if (name.StartsWith("Griffin", StringComparison.Ordinal)) return "steed.griffin"; // 含分屏后缀与 Griffin Skull 变体
        // 其余坐骑实名（不带 Horse 前缀）：真机实证 steed=Warhorse P1。
        // 席位尾缀（P1/P2）与皮肤尾缀（_greece / _norselands / Bamboo …）可能同时出现且顺序不定
        // （Reindeer_norselands P2 / Wolf Bamboo P1），循环剥净后再按实名原形匹配。
        var bareSteed = StripSteedDecorations(name);
        if (SteedKeys.TryGetValue(bareSteed, out var steedKey)) return steedKey;
        // 难民营家族：仅「残骸」实名落废墟——活动营地若同名前缀（Beggar_Camp）应落营地而非废墟
        if (name.StartsWith("Beggar_Camp", StringComparison.Ordinal))
            return name.IndexOf("Rubble", StringComparison.Ordinal) >= 0 ? "camp.rubble" : "camp";
        if (name.StartsWith("CastleShield", StringComparison.Ordinal)) return "shop.shield"; // 必须先于 Castle——否则误判基地中心
        if (name.StartsWith("BoatSail", StringComparison.Ordinal)) return "boat";
        // Call of Olympus 专有对象：实例类型是泛用的 PayableComponent，类型面拿不到语义，
        // 只能走名字链。Idol_Oracle 必须先于 Oracle。
        if (name.StartsWith("Shipyard", StringComparison.Ordinal)) return "shipyard";
        if (name.StartsWith("Idol_Oracle", StringComparison.Ordinal)) return "oracle.idol";
        if (name.StartsWith("Oracle", StringComparison.Ordinal)) return "oracle";
        if (name == "BBB") return "border.banner"; // PayableBorderBanner 实例名；缩写全称本地资产无出处，不编
        // Call of Olympus 神域物件（PayableComponent 实例，资源清单实证实名）：语义全在名字。
        // Idol_* 排在 Idol_Oracle / Oracle 之后，神谕圣石不会被吞成通用神像。
        // 四个神像各自带神名（资源清单实名 Idol_{Artemis,Athena,Hermes,Hepaestus}），
        // 压成同一个「神像」会让同图多个任务点无法区分。
        if (name.StartsWith("Idol_Artemis", StringComparison.Ordinal)) return "idol.artemis";
        if (name.StartsWith("Idol_Athena", StringComparison.Ordinal)) return "idol.athena";
        if (name.StartsWith("Idol_Hermes", StringComparison.Ordinal)) return "idol.hermes";
        // 资源实名的 Hepaestus 是官方拼写错误，与 Hephaestus 一并收。
        if (name.StartsWith("Idol_Hephaestus", StringComparison.Ordinal)
            || name.StartsWith("Idol_Hepaestus", StringComparison.Ordinal)) return "idol.hephaestus";
        if (name.StartsWith("Idol_", StringComparison.Ordinal)) return "idol";
        if (name.StartsWith("Artemis_Cage", StringComparison.Ordinal)) return "artemis.cage";
        if (name.StartsWith("Artemis_Clearing", StringComparison.Ordinal)) return "artemis.clearing";
        if (name.StartsWith("Athena_Tree", StringComparison.Ordinal)) return "athena.tree";
        // 珀耳塞福涅之笼与阿耳忒弥斯之笼是两个不同任务点（资源清单实名 Athena_Persephone_Cage_greece）。
        if (name.StartsWith("Athena_Persephone_Cage", StringComparison.Ordinal)) return "persephone.cage";
        if (name.StartsWith("Hephaestus_Forge", StringComparison.Ordinal)) return "hephaestus.forge";
        if (name.StartsWith("Hephaestus_Hammer", StringComparison.Ordinal)) return "hephaestus.hammer";
        // Hermes_Shade 挂 HermesShade 组件（任务收集物，不是赫尔墨斯本人的影子）；
        // Buyback tent 挂 GreedBuybackTrader（回购被盗的狗/猫/隐士/宝石）；
        // MtOlympus_Serpent_Weakpoint 挂 WorldEatingSerpentWeakPoint —— 标签保留「弱点」。
        if (name.StartsWith("Hermes_Dock", StringComparison.Ordinal)) return "hermes.dock";
        if (name.StartsWith("Hermes_Shade", StringComparison.Ordinal)) return "hermes.shade";
        if (name.StartsWith("Hermes Bag", StringComparison.Ordinal)) return "hermes.bag";
        if (name.StartsWith("TrojanHorse", StringComparison.Ordinal)) return "trojanhorse";
        if (name.StartsWith("MtOlympus_Serpent", StringComparison.Ordinal)) return "olympus.serpent";
        if (name.StartsWith("Athena_Farmhouse", StringComparison.Ordinal)) return "farmhouse";
        if (name.IndexOf("BlockedCaveEntrance", StringComparison.Ordinal) >= 0) return "cave.blocked";
        if (name.StartsWith("Mason Shrine", StringComparison.Ordinal)) return "shrine";
        // 未开发地块（PayableUpgrade 实名）：类型兜底拿不到语义，标签会直接画 prefab 名。
        if (name.StartsWith("Mine_undeveloped", StringComparison.Ordinal)) return "mine.unbuilt";
        if (name.StartsWith("Quarry_undeveloped", StringComparison.Ordinal)) return "quarry.unbuilt";
        // 埃及群系引入的建造物实名（资源清单实证：egypt/{Mine,Quarry}_egypt、ArtisansHut_egypt、
        // Windbreaker_egypt、Merchant_House_Egypt）。实例全是 PayableUpgrade，类型兜底拿不到语义，
        // 不按名字收就会把 prefab 名画到标签上。未开发变体已在上两行判掉，此处只剩成品。
        // 这几个族名太短（4~8 字符），必须按「族边界」匹配：宽松 StartsWith 会把 Minecart 之类
        // 的非本族实名一起吞进「矿场」。边界判定见 IsFamilyPrefix。
        if (IsFamilyPrefix(name, "Mine")) return "mine";
        if (IsFamilyPrefix(name, "Quarry")) return "quarry";
        if (name.StartsWith("ArtisansHut", StringComparison.Ordinal)) return "artisanshut";
        if (name.StartsWith("Windbreaker", StringComparison.Ordinal)) return "windbreaker";
        if (name.StartsWith("Merchant House", StringComparison.Ordinal)
            || name.StartsWith("Merchant_House", StringComparison.Ordinal)) return "merchant.house";
        // 跨群系的通用建造/物件（资源清单实名，各 DLC 变体只差群系尾缀，已在本方法开头剥净）。
        // 它们都是 PayableUpgrade，类型兜底拿不到语义，不按名字收就会把 prefab 名画到标签上。
        if (name.StartsWith("Wharf", StringComparison.Ordinal)) return "wharf";
        if (IsFamilyPrefix(name, "Workshop")) return "workshop";
        if (name.StartsWith("Signpost", StringComparison.Ordinal)) return "signpost";
        if (name.StartsWith("DogHouse", StringComparison.Ordinal)) return "doghouse";
        if (name.StartsWith("Farmland", StringComparison.Ordinal)) return "farmland";
        if (name.StartsWith("GemMerchant", StringComparison.Ordinal)) return "gemmerchant";
        if (IsFamilyPrefix(name, "Beach")) return "beach";
        if (name.StartsWith("WaterStatue", StringComparison.Ordinal)) return "waterstatue";
        if (name.StartsWith("TotalWreck", StringComparison.Ordinal)) return "wreck";
        if (name.StartsWith("Treasure BGN", StringComparison.Ordinal)) return "treasure";
        if (name.StartsWith("GreedMarketplace", StringComparison.Ordinal)) return "greedmarket";
        if (name.StartsWith("CatSpawner", StringComparison.Ordinal)) return "spawn";
        // 派对雕像的实名是下划线式（Statue_Pushable / Statue_Workshop），`Statue ` 空格分支接不住。
        if (name.StartsWith("Statue_Pushable", StringComparison.Ordinal)
            || name.StartsWith("Statue_Workshop", StringComparison.Ordinal)) return "statue";
        // 伐木场与神庙：判据必须在剥掉群系尾缀后仍然成立——`Logging_tier1_norselands` 剥完是
        // `Logging_tier1`、`Tholos_SpringEdict` 剥完是 `Tholos`，早先写成要求下划线的形态会漏判成 null。
        if (name.StartsWith("Logging", StringComparison.Ordinal))
            return name.IndexOf("undeveloped", StringComparison.Ordinal) >= 0 ? "logging.unbuilt" : "logging";
        if (name.StartsWith("Tholos", StringComparison.Ordinal))
            return name.IndexOf("Unbuilt", StringComparison.Ordinal) >= 0 ? "tholos.unbuilt" : "tholos";
        if (name.StartsWith("Temple_Oracle", StringComparison.Ordinal))
            return name.IndexOf("Unbuilt", StringComparison.Ordinal) >= 0 ? "oracle.unbuilt" : "oracle";
        // 节日/限时物件（复活节、派对、任务奖励）：实名即语义。
        if (name.StartsWith("Bunny Statue", StringComparison.Ordinal)) return "bunny.statue";
        if (name.StartsWith("Bunny_Idol", StringComparison.Ordinal)) return "bunny.idol";
        if (name.StartsWith("Easter Bag", StringComparison.Ordinal)) return "easter.bag";
        if (name == "Egg Mound") return "egg.mound";
        if (name.StartsWith("FishingRod", StringComparison.Ordinal)) return "fishingrod";
        if (name.StartsWith("Gold_nugget", StringComparison.Ordinal)) return "goldnugget";
        if (name.StartsWith("GreedGolem", StringComparison.Ordinal)) return "greedgolem";
        if (name.StartsWith("Buyback tent", StringComparison.Ordinal)) return "buyback.tent";
        if (name.StartsWith("Puzzle Shard", StringComparison.Ordinal)) return "puzzle.shard";
        // 北欧拼图四套（资源清单实名 HelPuzzle / ThorPuzzleStatue / HeimdallPuzzle /
        // puzzle_Heimdall_pillar1..3_norselands / puzzle_Loki_norselands）：类型兜底只覆盖单件，
        // 根对象与带下划线的变体落到名字链，不在这里收就会画 prefab 名。
        if (name.StartsWith("HelPuzzle", StringComparison.Ordinal)) return "puzzle.hel";
        if (name.StartsWith("ThorPuzzleStatue", StringComparison.Ordinal)) return "puzzle.thor.statue";
        if (name.StartsWith("HeimdallPuzzle", StringComparison.Ordinal)
            || name.StartsWith("puzzle_Heimdall", StringComparison.Ordinal)) return "puzzle.heimdall";
        if (name.StartsWith("puzzle_Loki", StringComparison.Ordinal)) return "puzzle.loki";
        if (name.StartsWith("Quest_Reward_Artemis", StringComparison.Ordinal)) return "quest.reward.artemis";
        if (name.StartsWith("Quest_Reward_Athena", StringComparison.Ordinal)) return "quest.reward.athena";
        if (name.StartsWith("Quest_Reward_Hephaestus", StringComparison.Ordinal)) return "quest.reward.hephaestus";
        if (name.StartsWith("Quest_Reward_Hermes", StringComparison.Ordinal)) return "quest.reward.hermes";
        if (name.StartsWith("Quest_Reward", StringComparison.Ordinal)) return "quest.reward";
        if (name.StartsWith("Pillar", StringComparison.Ordinal)) return "pillar";
        // 坐骑点巢位实名（节日/编号）：显示族名，不画 prefab 名。
        if (name.StartsWith("Steed_BirthdayParty", StringComparison.Ordinal)) return "spawn";
        if (name == "P2 stag spawner") return "spawn";
        // 敌方传送门：Portal 组件按类型名取名，PayableUpgrade 实名（Cliff_Portal / Dock_Portal）
        // 按名字取名，两路共用 PortalFamilyOf。
        if (name.IndexOf("Portal", StringComparison.Ordinal) >= 0) return PortalFamilyOf(name);
        if (name.StartsWith("Wreck", StringComparison.Ordinal)) return "wreck"; // 含带序号实例名（census 实名：Wreck (1)）
        if (name.StartsWith("Teleport", StringComparison.Ordinal)) return "teleport";
        if (name.StartsWith("Citizen_House", StringComparison.Ordinal) || name.StartsWith("CitizenHouse", StringComparison.Ordinal))
            return "citizenhouse";
        // 熔炉实名：客机 census 里 `Forge` 的类型是 PayableShop，只走类型兜底会显示成「商店」；
        // 语义在名字（与 `CastleShieldShop` 同款教训）。
        if (name == "Forge") return "forge";
        // 商店/塔的实名变体（资源清单实证）：语义在名字，通用 Tower 分支会把隐士塔画成箭塔。
        if (name.StartsWith("Bakery", StringComparison.Ordinal)) return "shop.bakery";
        if (name.StartsWith("BerzerkerTowerShop", StringComparison.Ordinal)) return "shop.berserker";
        if (name.StartsWith("Tower Baker", StringComparison.Ordinal)) return "tower.baker";
        if (name.StartsWith("Tower_upgrade_Bread", StringComparison.Ordinal)) return "tower.baker";
        if (name.StartsWith("Tower_upgrade_Fire", StringComparison.Ordinal)) return "tower.fire";
        if (name.StartsWith("Tower_upgrade_Mead", StringComparison.Ordinal)) return "tower.mead";
        // 埃及群系的两座隐士塔（资源清单实名 Tower Ballista_egypt / Tower Knight_egypt）。
        // 通用 Tower 分支刻意排除带空格的实名，不在这里收就会回落 prefab 名。
        if (name.StartsWith("Tower Ballista", StringComparison.Ordinal)) return "tower.ballista";
        if (name.StartsWith("Tower Knight", StringComparison.Ordinal)) return "tower.knight";
        if (name.StartsWith("Castle", StringComparison.Ordinal)) return "castle";
        // 箭塔是 `Tower0`..`Tower5`（数字紧跟）；`Tower <名>` 已在上面的实名变体分支处理。
        if (name.StartsWith("Tower", StringComparison.Ordinal) && !name.StartsWith("Tower ", StringComparison.Ordinal))
            return "tower";
        // 教程关的三段城墙（TutorialWall_LeftIntro / RightBeggars / RightCamp）：实名不以 Wall 开头，
        // 通用分支接不住。语义就是城墙，回落族名。
        if (name.StartsWith("TutorialWall", StringComparison.Ordinal)) return "wall";
        if (name.StartsWith("Wall", StringComparison.Ordinal)) return "wall";
        if (name.StartsWith("Shop", StringComparison.Ordinal) && name.Length > 4)
            return "shop." + name.Substring(4).ToLowerInvariant();
        switch (name)
        {
            case "Tree": return "tree";
            case "oakTree": return "tree.oak";
            case "birchTree": return "tree.birch";
            // 真机 census 实名的两种树（循 oak/birch 先例逐树命名）；未列出的树仍落类型兜底「树」，不猜。
            case "bambooTree": return "tree.bamboo";
            case "hickoryTree": return "tree.hickory";
            case "Wreck": return "wreck";
            case "SummonBell": return "bell";
            case "Border": return "border";
            case "Merchant": return "merchant";
            case "Beggar Camp":
            case "BeggarCamp": return "camp";
        }
        return null;
    }
    /// <summary>原生类型名 → 类型族（名字无模式时的语义下限）；未命中 <c>null</c>。</summary>
    /// <remarks>
    /// 类型面以 Cecil 枚举的 49 个 Payable 家族类型加 <c>BeggarCamp</c> 组件为准，不用 census：
    /// census 只是当前岛快照，是移动靶。平台专属 <c>PayableXbox</c> 不映射；组件基类
    /// <c>PayableComponent</c> 的类型面不映射，但 Call of Olympus 专有对象（Shipyard、Oracle、
    /// Idol_Oracle、BBB）正以它落实例，语义走名字阶梯。
    /// </remarks>
    internal static string TypeFamilyOf(string kind)
    {
        // 二级：原生类型名兜底（名字无模式时的语义下限）。覆盖 Cecil 枚举的 49 个 Payable 家族类型
        // 加 BeggarCamp；平台专属 PayableXbox 与组件基类 PayableComponent 的类型面不映射
        // （PC 不出现；PayableComponent 落实例时语义在名字，中性名诚实回落）。
        if (string.IsNullOrEmpty(kind)) return null;
        switch (kind)
        {
            // 商店家族（含 DLC 变体；名字先经一级 Shop 模式，此处兜其他实名）
            case "PayableShop": return "shop";
            case "PayableSidedShop": return "shop";
            case "PayableBombPurchase": return "shop.bomb";
            case "ChangeItemOfPowerShop": return "shop.power";
            case "ChangeRulerShop": return "shop.ruler";
            case "PayableShield": return "shop.shield";
            // 树木与植被
            case "PayableTree": return "tree";
            case "PayableBush": return "bush";
            // 炸弹系（Norse DLC）
            case "Bomb": return "bomb";
            case "PayableBombLeft":
            case "PayableBombRight": return "bombbanner";
            // 建筑与构件
            case "PayableBorder": return "border";
            // PayableBlocker 名为 Payable*，但 Cecil 复核其并非 Payable 派生（上游以组件解析器发现它，
            // 只读调用方只取 AllPayables，故永不出现）——不映射，避免死分支。
            case "PayableForge": return "forge";
            case "PayableHorn": return "horn";
            case "PayableShieldWallActivator": return "shieldwall";
            case "PayableWorkshop": return "workshop";
            case "PayableWorkshopBarrel": return "barrel";
            case "Wharf": return "wharf";
            case "Signpost": return "signpost";
            case "Snowman": return "snowman";
            // 航行
            case "PayableBoat": return "boat";
            case "BoatSummoningBell": return "bell";
            case "BoatSailPosition": return "boat";
            // 传送、人口与雕像
            case "PayableTeleporter": return "teleport";
            case "BeggarCamp": return "camp";
            case "CitizenHousePayable": return "citizenhouse";
            case "Merchant": return "merchant";
            case "Hermit": return "hermit";
            case "Statue": return "statue";
            case "TimeStatue": return "statue.time";
            case "TimedStatue": return "statue.timed";
            case "UnlockNewRulerStatue": return "statue.ruler";
            // 宝箱
            case "PayableGemChest": return "chest";
            case "PayableGemGuard": return "gemguard";
            // 坐骑
            case "Cabin": return "hermit.house"; // 小屋族的类型兜底（NPC 本体是 Hermit，见上）
            case "Steed": return "steed";
            case "SteedSpawn": return "spawn";
            // 拼图八件套（Hel/Thor/Loki/Heimdall DLC）与希腊 DLC
            case "HelPuzzleItem": return "puzzle.hel.item";
            case "HelPuzzlePillar": return "puzzle.hel.pillar";
            case "ThorPuzzleHammer": return "puzzle.thor.hammer";
            case "ThorPuzzlePillar": return "puzzle.thor.pillar";
            case "ThorPuzzleStatue": return "puzzle.thor.statue";
            case "LokiPuzzleStaff": return "puzzle.loki.staff";
            case "HeimdallPuzzleHorn": return "puzzle.heimdall.horn";
            case "HeimdallPuzzlePillar": return "puzzle.heimdall.pillar";
            case "Persephone": return "persephone";
            // 埃及群新增的 IPayable 实现（类型名与资产实名不同构：类型无下划线、资产有）。
            case "AnubisStatue": return "anubis.statue";
        }
        return null;
    }

internal static string PortalFamilyOf(string nameOrType)
    {
        var text = nameOrType ?? string.Empty;
        if (text.IndexOf("Dock", StringComparison.OrdinalIgnoreCase) >= 0) return "portal.dock";
        if (text.IndexOf("Cliff", StringComparison.OrdinalIgnoreCase) >= 0) return "portal.cliff";
        return "portal";
    }

internal static bool IsUnbuiltLighthouse(string name)
    {
        return !string.IsNullOrEmpty(name)
               && name.IndexOf("undeveloped", StringComparison.OrdinalIgnoreCase) >= 0;
    }

internal static string StripBiomeSuffix(string name)
    {
        if (string.IsNullOrEmpty(name)) return name ?? string.Empty;
        // 表里每个尾缀都含 '_' 或 ' '；两者都没有就不可能命中，先跳过整张表。
        if (name.IndexOf('_') < 0 && name.IndexOf(' ') < 0) return name;
        foreach (var suffix in BiomeSuffixes)
        {
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return name.Substring(0, name.Length - suffix.Length);
        }
        return name;
    }

private static readonly string[] BiomeSuffixes =
    {
        "_greece", " greece",
        "_egypt", " egypt",
        "_bamboo", " bamboo",
        "_deadlands", " deadlands",
        "_norselands", " norselands",
        "_springEdict", " springEdict",
        "_party", " party",
    };

internal static string StripSteedDecorations(string name)
    {
        for (var i = 0; i < 4 && !string.IsNullOrEmpty(name); i++)
        {
            var next = StripBiomeSuffix(StripSlotSuffix(name));
            if (string.Equals(next, name, StringComparison.Ordinal)) return next;
            name = next;
        }
        return name ?? string.Empty;
    }

private static readonly Dictionary<string, string> SteedKeys =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "Bear", "steed.bear" },
        { "BMXBike", "steed.bmxbike" },
        { "Camel", "steed.camel" },
        { "Catcart", "steed.catcart" },
        { "Cerberus", "steed.cerberus" },
        { "Chariot", "steed.chariotegypt" },
        { "Chariot Day", "steed.thechariotday" },
        { "Chariot Night", "steed.thechariotnight" },
        { "Chimera", "steed.chimera" },
        { "Crocodile", "steed.crocodile" },
        { "DayNight", "steed.daynight" },
        { "Donkey", "steed.donkey" },
        { "Gamigin", "steed.gamigin" },
        { "Gullinbursti", "steed.gullinbursti" },
        { "Hippocampus", "steed.hippocampus" },
        { "Kelpie", "steed.kelpie" },
        { "Kirin", "steed.kirin" },
        { "LargeBlackCat", "steed.largeblackcat" },
        { "Lizard", "steed.lizard" },
        { "Molossian Hound", "steed.molossianhound" },
        { "Pegasus", "steed.pegasus" },
        { "Rainbow Pony", "steed.rainbowpony" },
        { "Reindeer", "steed.reindeer" },
        { "Scarab", "steed.scarab" },
        { "Scorpion", "steed.scorpion" },
        { "Skeleton Horse Stamina", "steed.skeletonhorse" },
        { "Sleipnir", "steed.sleipnir" },
        { "Spider", "steed.spider" },
        { "Spookyhorse", "steed.spookyhorse" },
        { "Stag", "steed.stag" },
        { "Unicorn", "steed.unicorn" },
        { "Unicorn Dark", "steed.unicorndark" },
        { "Warhorse", "steed.warhorse" },
        { "Warhorse Plague", "steed.warhorseplague" },
        { "Wolf", "steed.wolf" },
    };

internal static string StripSlotSuffix(string name)
    {
        var text = name ?? string.Empty;
        if (text.EndsWith(" P1", StringComparison.Ordinal) || text.EndsWith(" P2", StringComparison.Ordinal))
            return text.Substring(0, text.Length - 3);
        return text;
    }

private static bool IsFamilyPrefix(string name, string prefix)
    {
        if (name == null || prefix == null || name.Length < prefix.Length) return false;
        if (!name.StartsWith(prefix, StringComparison.Ordinal)) return false;
        if (name.Length == prefix.Length) return true;
        var next = name[prefix.Length];
        return next == '_' || next == ' ';
    }
}
