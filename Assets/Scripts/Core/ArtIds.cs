// 美术资源命名单一来源（ArtIds）
// ─────────────────────────────────────────────────────────────
// 命名规范：{分类}_{子类}_{名称}，全中文、无序号、无空格。
// 名称本身即美术需求条目，可直接抄进美术需求文档。
// 替换流程：用同名 PNG 覆盖 Assets/Resources/Art/ 下的文件即可，
//           代码与导入设置（ArtImportPostprocessor）都不需要改动。
// 清单导出：菜单 CardGame/导出美术需求清单 → 生成 ArtManifest.csv 与表格。
// ─────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace CardGame.Core
{
    /// <summary>美术资源槽位清单：一个条目 = 一张需要美术产出的图。</summary>
    public class ArtSlot
    {
        public string file;      // 文件名（不含扩展名），也是 Resources 下的资源名
        public string category;  // 分类：随从/敌人/法术/场地/图标/UI/背景/战场/插画/特效
        public string size;      // 建议出图尺寸
        public string note;      // 用途说明（可直接作为美术需求描述）

        public ArtSlot(string file, string category, string size, string note)
        {
            this.file = file; this.category = category; this.size = size; this.note = note;
        }
    }

    public static class ArtIds
    {
        // ───────── 通用 UI ─────────
        public const string BtnCommon = "UI_按钮_通用";
        public const string BtnEndTurn = "UI_按钮_回合结束";
        public const string PanelBody = "UI_面板_底板";
        public const string PortraitPlayer = "头像_玩家首领";
        public const string ScreenFrame = "界面框";
        public const string HandAreaBase = "卡牌_卡牌区域底";
        public const string BtnSecondary = "按钮_通用按钮";
        public const string PortraitFrame = "头像框";

        // ───────── 卡牌框架 ─────────
        public const string FrameMinion = "卡框_随从";
        public const string FrameSpell = "卡框_服务牌";
        public const string FrameField = "卡框_场地";
        public const string CardBackFuse = "卡背_融合";
        public const string CardBackFuse2 = "卡背_融合2";
        public const string CardBackFuse3 = "卡背_融合3";

        // ───────── 属性图标 ─────────
        public const string IconCost = "图标_属性_费用";
        public const string IconAtk = "图标_属性_攻击";
        public const string IconHp = "图标_属性_血量";

        // ───────── 敌方意图 ─────────
        public const string IntentDeploy = "图标_意图_部署";
        public const string IntentAttack = "图标_意图_攻击";
        public const string IntentFuse = "图标_意图_融合";

        // ───────── 地图 ─────────
        public const string MapMarkerHere = "图标_地图_当前位置";
        public const string MapNodeBase = "地图_节点底";
        public const string MapNodeSelected = "地图_选中节点";
        public const string BgMap = "背景_地图";
        public const string BgCamp = "背景_营地";
        public const string BgBattle = "背景_战场_普通";
        public const string BgBattleBoss = "背景_战场_首领";

        // ───────── 战场 ─────────
        public const string BoardCell = "战场_格子";
        public const string BoardDivider = "战场_分割线";
        public const string FxVortex = "特效_融合漩涡";

        // ───────── 结算 ─────────
        public const string ArtWin = "插画_结算_胜利";
        public const string ArtLose = "插画_结算_失败";

        // ───────── 词条图标映射 ─────────
        public static string KwIcon(Kw k)
        {
            switch (k)
            {
                case Kw.Taunt: return "图标_词条_嘲讽";
                case Kw.Battlecry: return "图标_词条_战吼";
                case Kw.Deathrattle: return "图标_词条_亡语";
                case Kw.Shield: return "图标_词条_圣盾";
                case Kw.Lifesteal: return "图标_词条_吸血";
                case Kw.Reborn: return "图标_词条_复生";
                case Kw.Windfury: return "图标_词条_风怒";
                case Kw.Fork: return "图标_词条_分叉";
                case Kw.Flying: return "图标_词条_飞行";
            }
            return string.Empty;
        }

        // ───────── 地形叠加 ─────────
        public static string TerrainOverlay(TerrainKind k)
        {
            switch (k)
            {
                case TerrainKind.Lava: return "战场_地形叠加_熔岩";
                case TerrainKind.Thorns: return "战场_地形叠加_荆棘";
                case TerrainKind.Holy: return "战场_地形叠加_圣光";
            }
            return string.Empty;
        }

        // ───────── 地图节点图标 ─────────
        public static string NodeIcon(NodeKind k)
        {
            switch (k)
            {
                case NodeKind.Start: return "图标_节点_起点";
                case NodeKind.Elite: return "图标_节点_精英";
                case NodeKind.Event: return "图标_节点_事件";
                case NodeKind.Camp: return "图标_节点_营地";
                case NodeKind.Altar: return "图标_节点_祭坛";
                case NodeKind.Chest: return "图标_节点_宝箱";
                case NodeKind.Boss: return "图标_节点_首领";
            }
            return "图标_节点_战斗";
        }

        /// <summary>按键控抠底的资源（纯黑底、无 alpha 的图：占位图，或美术按「纯黑底」交付的稿）。
        /// 已有 alpha 通道的正式图不要放进来——键控会把暗部一起抠成噪点。
        /// 2026-10-13：卡框 / 属性图标 / 节点图标 / 按钮已换成自带 alpha 的正式图，故移出本表。</summary>
        public static readonly HashSet<string> Keyed = new HashSet<string>
        {
            "图标_词条_嘲讽", "图标_词条_战吼", "图标_词条_亡语", "图标_词条_圣盾",
            "图标_词条_吸血", "图标_词条_复生", "图标_词条_风怒", "图标_词条_分叉", "图标_词条_飞行",
            IntentDeploy, IntentAttack, IntentFuse,
            FxVortex,
            "战场_地形叠加_熔岩", "战场_地形叠加_荆棘", "战场_地形叠加_圣光",
        };

        // ─────────────────────────────────────────────────────────
        // 全量槽位清单：代码引用的资源必须都在这里，否则美术会漏图。
        // ─────────────────────────────────────────────────────────
        public static readonly ArtSlot[] All =
        {
            // —— 随从立绘（12）——
            S("随从_松鼠斥候", "随从", "768x768", "1 费 1/2，融合原料；小巧机敏的鼠类斥候"),
            S("随从_腐尸鸦", "随从", "768x768", "2 费 2/1，亡语：抽 1 张牌；腐烂的黑鸦"),
            S("随从_石甲龟", "随从", "768x768", "2 费 1/5，嘲讽；厚重石甲的龟"),
            S("随从_野狼", "随从", "768x768", "2 费 3/2；锋利的灰狼"),
            S("随从_圣盾甲虫", "随从", "768x768", "2 费 2/2，圣盾；金色甲壳的甲虫"),
            S("随从_疾风隼", "随从", "768x768", "3 费 2/3，风怒；高速振翅的隼"),
            S("随从_吸血蝠", "随从", "768x768", "3 费 2/2，吸血；暗红蝙蝠"),
            S("随从_荆棘熊", "随从", "768x768", "3 费 3/5，嘲讽；背生荆棘的巨熊"),
            S("随从_双头蛇", "随从", "768x768", "5 费 3/5，分叉攻击；两颗头的蛇"),
            S("随从_幼龙", "随从", "768x768", "5 费 5/5，战吼：对正对车道敌方前排造成 2 点伤害"),
            S("随从_幽翼枭", "随从", "768x768", "3 费 2/2，飞行（越过前排直击后排）；幽蓝猫头鹰（解锁 1）"),
            S("随从_不朽雕像", "随从", "768x768", "3 费 2/4，复生；裂痕中透出微光的石像（解锁 2）"),

            // —— 敌方随从（7）——
            S("敌人_哥布林杂兵", "敌人", "768x768", "1 费 1/2；丑恶的小哥布林"),
            S("敌人_石像守卫", "敌人", "768x768", "2 费 1/5，嘲讽；持盾石像"),
            S("敌人_腐骸犬", "敌人", "768x768", "2 费 3/2；皮包骨的腐犬"),
            S("敌人_疾风狼", "敌人", "768x768", "3 费 2/2，风怒；覆着风旋的狼"),
            S("敌人_毒蛛", "敌人", "768x768", "2 费 2/3；紫色毒蛛"),
            S("敌人_恶魔爪牙", "敌人", "768x768", "2 费 2/2；深红恶魔仆从"),
            S("敌人_融核雕像", "敌人", "768x768", "3 费 3/5，嘲讽+复生；镶嵌熔核的石像"),
            S("首领_守夜人", "敌人", "1024x1024", "BOSS 立绘/头像：守夜人，融合暴君"),

            // —— 法术牌（5）——
            S("服务牌_融合催化剂", "法术", "768x768", "1 费：本场战斗融合不消耗能量，且产物 +1/+1"),
            S("服务牌_铭刻嘲讽", "法术", "768x768", "1 费：指定我方随从获得【嘲讽】（本局永久）"),
            S("服务牌_铭刻吸血", "法术", "768x768", "2 费：指定我方随从获得【吸血】（本局永久）"),
            S("服务牌_铭刻圣盾", "法术", "768x768", "2 费：指定我方随从获得【圣盾】（本局永久）"),
            S("服务牌_铭刻风怒", "法术", "768x768", "3 费：指定我方随从获得【风怒】（本局永久，解锁 3）"),

            // —— 场地牌（3）——
            S("场地_熔岩倾泻", "场地", "768x768", "2 费：指定一条敌方车道变为【熔岩】（3 回合）"),
            S("场地_圣光洗礼", "场地", "768x768", "2 费：我方后排变为【圣光】（3 回合）"),
            S("场地_荆棘之墙", "场地", "768x768", "2 费：指定一条我方车道变为【荆棘】（3 回合）"),

            // —— 卡框 / 卡背 ——
            S(FrameMinion, "卡框", "360x500", "随从卡框，中间镂空露出立绘"),
            S(FrameSpell, "卡框", "360x500", "法术卡框，中间镂空露出原画"),
            S(FrameField, "卡框", "360x500", "场地卡框，中间镂空露出原画"),
            S(CardBackFuse, "卡框", "360x500", "抽牌堆（牌库）卡背"),
            S(CardBackFuse2, "卡框", "360x500", "弃牌堆卡背"),
            S(CardBackFuse3, "卡框", "360x500", "敌方增援储备卡背"),

            // —— 属性图标 ——
            S(IconCost, "图标", "50x58", "费用水晶"),
            S(IconAtk, "图标", "50x58", "攻击兽爪"),
            S(IconHp, "图标", "50x58", "血量红心"),

            // —— 词条图标（9）——
            S("图标_词条_嘲讽", "图标", "128x128", "词条【嘲讽】图标；纯黑底按键控抠底"),
            S("图标_词条_战吼", "图标", "128x128", "词条【战吼】图标；纯黑底按键控抠底"),
            S("图标_词条_亡语", "图标", "128x128", "词条【亡语】图标；纯黑底按键控抠底"),
            S("图标_词条_圣盾", "图标", "128x128", "词条【圣盾】图标；纯黑底按键控抠底"),
            S("图标_词条_吸血", "图标", "128x128", "词条【吸血】图标；纯黑底按键控抠底"),
            S("图标_词条_复生", "图标", "128x128", "词条【复生】图标；纯黑底按键控抠底"),
            S("图标_词条_风怒", "图标", "128x128", "词条【风怒】图标；纯黑底按键控抠底"),
            S("图标_词条_分叉", "图标", "128x128", "词条【分叉攻击】图标；纯黑底按键控抠底"),
            S("图标_词条_飞行", "图标", "128x128", "词条【飞行】图标；纯黑底按键控抠底"),

            // —— 敌方意图 ——
            S(IntentDeploy, "图标", "128x128", "意图：将部署；纯黑底按键控抠底"),
            S(IntentAttack, "图标", "128x128", "意图：将攻击；纯黑底按键控抠底"),
            S(IntentFuse, "图标", "128x128", "意图：将融合；纯黑底按键控抠底"),

            // —— UI ——
            S(BtnCommon, "UI", "280x60", "通用按钮底图（九宫格可拉伸）"),
            S(BtnEndTurn, "UI", "180x176", "回合结束按钮底图"),
            S(PanelBody, "UI", "409x362", "面板底板（九宫格可拉伸）"),
            S(PortraitPlayer, "UI", "512x512", "玩家首领头像（驯兽师）"),
            S(ScreenFrame, "UI", "1920x1080", "全屏装饰外框，叠在屏幕最上层"),
            S(HandAreaBase, "UI", "1774x260", "手牌区底板，垫在扇形手牌下方"),
            S(BtnSecondary, "UI", "280x60", "次级按钮底图（查看 / 取消 / 关闭类）"),
            S(PortraitFrame, "UI", "140x144", "英雄头像外框，套在英雄立绘上"),

            S("UI_tips底", "UI", "1212x56", "tips底"),
            S("UI_事件选择底-1", "UI", "600x150", "事件选择底-1"),
            S("UI_事件选择底", "UI", "600x150", "事件选择底"),
            S("UI_信息分界线", "UI", "20x2", "信息分界线"),
            S("UI_全屏遮罩", "UI", "100x100", "全屏遮罩"),
            S("UI_半屏弹窗-遮罩", "UI", "126x320", "半屏弹窗-遮罩"),
            S("UI_半屏弹窗-顶部", "UI", "100x80", "半屏弹窗-顶部"),
            S("UI_半屏弹窗底", "UI", "100x808", "半屏弹窗底"),
            S("UI_弹窗顶部", "UI", "403x83", "弹窗顶部"),
            S("UI_装饰条-右", "UI", "348x36", "装饰条-右"),
            S("UI_随从文字底", "UI", "140x24", "随从文字底"),
            S("UI_随从框-小", "UI", "128x128", "随从框-小"),
            S("UI_顶部底", "UI", "460x68", "顶部底"),
            S("UI_半屏弹窗-装饰", "UI", "166x166", "半屏弹窗-装饰"),
            S("UI_半屏弹窗-装饰字", "UI", "390x72", "半屏弹窗-装饰字"),
            S("UI_故事图标", "UI", "90x80", "故事图标"),
            S("UI_装饰点", "UI", "15x15", "装饰点"),
            S("UI_装饰星", "UI", "20x20", "装饰星"),
            S("UI_返回图标", "UI", "60x60", "返回图标"),

            // —— 地图 ——
            S("图标_节点_起点", "图标", "180x180", "地图节点：起点"),
            S("图标_节点_战斗", "图标", "180x180", "地图节点：普通战斗"),
            S("图标_节点_精英", "图标", "180x180", "地图节点：精英战"),
            S("图标_节点_事件", "图标", "180x180", "地图节点：随机事件"),
            S("图标_节点_营地", "图标", "180x180", "地图节点：营地"),
            S("图标_节点_祭坛", "图标", "180x180", "地图节点：融合祭坛"),
            S("图标_节点_宝箱", "图标", "180x180", "地图节点：宝箱"),
            S("图标_节点_首领", "图标", "180x180", "地图节点：首领（BOSS）"),
            S(MapMarkerHere, "图标", "50x56", "地图当前位置标记"),
            S(MapNodeBase, "图标", "136x128", "地图节点底座，垫在节点图标下方"),
            S(MapNodeSelected, "图标", "332x174", "地图节点选中高亮底（可前往的节点）"),
            S(BgMap, "背景", "1920x1080", "地图界面全屏背景"),
            S(BgCamp, "背景", "1920x1080", "营地界面全屏背景"),

            // —— 战场 ——
            S(BgBattle, "背景", "1920x1080", "普通战斗全屏背景"),
            S(BgBattleBoss, "背景", "1920x1080", "首领战全屏背景"),
            S(BoardCell, "战场", "428x284", "战场格子地块（单个格子底图）"),
            S(BoardDivider, "战场", "898x13", "战场前后排分割线"),
            S("战场_地形叠加_熔岩", "战场", "428x284", "熔岩地形叠加层，半透明；黑底按键控抠底"),
            S("战场_地形叠加_荆棘", "战场", "428x284", "荆棘地形叠加层，半透明；黑底按键控抠底"),
            S("战场_地形叠加_圣光", "战场", "428x284", "圣光地形叠加层，半透明；黑底按键控抠底"),
            S(FxVortex, "特效", "512x512", "融合发光漩涡；黑底按键控抠底"),

            // —— 结算 ——
            S(ArtWin, "插画", "1080x720", "胜利结算插图"),
            S(ArtLose, "插画", "1080x720", "失败结算插图"),

            // —— 事件 / 宝箱 ——
            S("插画_事件_荒废神龛", "插画", "900x600", "事件「荒废神龛」插图"),
            S("插画_事件_迷雾旅人", "插画", "900x600", "事件「迷雾旅人」插图"),
            S("插画_事件_幽泉", "插画", "900x600", "事件「幽泉」插图"),
            S("插画_宝箱_开启", "插画", "900x600", "宝箱开启插图"),
            S("插画_祭坛_融合", "插画", "900x600", "融合祭坛插图（两只随从融合为一只的仪式感画面）"),
        };

        private static ArtSlot S(string file, string category, string size, string note)
        {
            return new ArtSlot(file, category, size, note);
        }

        /// <summary>按分类筛选槽位（给美术分批次提需求用）。</summary>
        public static List<ArtSlot> ByCategory(string category)
        {
            List<ArtSlot> list = new List<ArtSlot>();
            foreach (ArtSlot s in All) if (s.category == category) list.Add(s);
            return list;
        }

        /// <summary>资源名 → 出图尺寸（占位图生成用）。</summary>
        public static string SizeOf(string file)
        {
            foreach (ArtSlot s in All) if (s.file == file) return s.size;
            return "256x256";
        }
    }
}