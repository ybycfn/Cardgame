# 邪恶冥刻机制与操作手感拆解 v0.1

本次以本机《Inscryption》的程序、序列化场景、卡牌数据和动画为依据，重点分析第一章的桌面卡牌战斗，并对照当前 Unity Demo，给出下一轮交互与玩法改造的依据。

本文中的 Demo 对照记录的是优化前基线。第一轮改造已落地，当前操作、参数与验收结果见 [Demo 交互优化 v0.3](Demo交互优化_v0.3.md)。

最值得优先借鉴的是：**拿起牌再选落点的连续反馈、清晰的阶段与取消边界、卡牌形式的敌方预告，以及命中瞬间同步发生的动作、音效和数字变化。** 当前 Demo 已有点击选牌、槽位高亮、手牌悬停和战斗事件队列，适合在现有架构上逐项补强。

## 1. 提取结果与入口

源目录：`E:\邪恶冥刻\A3354\A3354 V1.07\Inscryption`。

构建文件实际记录的引擎版本为 **Unity 2019.4.24f1**，脚本后端为 Mono；`PlayerSettings.bundleVersion` 为 `Release`。目录名中的 `V1.07` 不作为经程序验证的版本号。

所有反编译代码和资源配置位于工程外：`D:\UnityProjects\ReferenceAnalysis\Inscryption`。当前工程只新增本报告。

| 产物 | 内容 | 入口 |
| --- | --- | --- |
| 主程序集反编译 | 2,022 个 C# 文件，含游戏逻辑和程序集内的第三方代码 | [decompiled/Assembly-CSharp](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp) |
| 构建与对象索引 | 53 个序列化文件、525,568 个对象；含 25 个构建场景的索引 | [file_inventory.json](../../ReferenceAnalysis/Inscryption/extracted/file_inventory.json)、[objects.csv](../../ReferenceAnalysis/Inscryption/extracted/objects.csv) |
| 组件字段 | 成功解读 87,228 个 MonoBehaviour；保留对象 ID、脚本类型、层级路径和序列化值 | [serialized](../../ReferenceAnalysis/Inscryption/extracted/serialized) |
| 第一章交互配置 | 212 个相关组件，按场景实际配置整理 | [part1_interaction_components.json](../../ReferenceAnalysis/Inscryption/analysis/part1_interaction_components.json) |
| 卡牌 | 243 份 CardInfo，覆盖多个章节，包含衍生牌、敌方牌等 | [cards.csv](../../ReferenceAnalysis/Inscryption/analysis/cards.csv)、[cards.json](../../ReferenceAnalysis/Inscryption/extracted/cards.json) |
| 技能 | 98 份 AbilityInfo 与能力代码 | [abilities.json](../../ReferenceAnalysis/Inscryption/extracted/abilities.json) |
| 遭遇战 | 67 份蓝图；Odin 二进制数据已解读为波次、替换条件和卡牌名称 | [encounter_turns.json](../../ReferenceAnalysis/Inscryption/extracted/encounter_turns.json) |
| 镜头 | 54 个含直接配置赋值的 View 分支；保留 C# 表达式 | [view_presets.json](../../ReferenceAnalysis/Inscryption/analysis/view_presets.json) |
| 动画与交互素材 | 32 个动画片段的完整序列化数据、3 个 AnimatorController、6 张交互贴图、15 个音频银行 | [interaction_assets](../../ReferenceAnalysis/Inscryption/extracted/interaction_assets) |
| 动画节奏表 | 片段时长、采样率与动画事件 | [animation_timing.csv](../../ReferenceAnalysis/Inscryption/analysis/animation_timing.csv) |
| 输入 | Rewired 原始键鼠映射与动作名 | [input_bindings.json](../../ReferenceAnalysis/Inscryption/analysis/input_bindings.json) |
| 代码导航 | 文件、命名空间、方法签名和行号 | [source_index.json](../../ReferenceAnalysis/Inscryption/analysis/source_index.json) |

本次是静态提取与代码分析。反编译结果可用于阅读逻辑，不等于原作者源码，也不等于可直接打开、编译的原始 Unity 工程。编译后的动画与控制器导出为 JSON，不能直接当作 `.anim`、`.controller` 拖入当前工程。

尚有 40 个无法解析脚本身份的 MonoBehaviour，详见 [extraction_errors.json](../../ReferenceAnalysis/Inscryption/extracted/extraction_errors.json)；已识别的游戏组件均通过字段读取长度与脚本引用校验。15 个音频保留原始 FSB5 数据，当前解码器未转出 WAV。未将整套高清贴图、音乐和视频展开，也未进行原游戏实机操作与录屏验证。

## 2. 玩法机制与当前 Demo 的区别

### 2.1 战场与敌方队列

第一章实际场景 `level5` 对应 `Assets/DiskCardGame/Scenes/Part1/Part1_Cabin.unity`。

`GameTable/CardBattle/Board` 上的 `BoardManager3D` 序列化配置为：我方 4 个槽、敌方 4 个槽、敌方待入场 4 个槽。待入场区是未来敌人的展示区，不能理解成另一排同时攻击的单位。

`Opponent.PlayCardsInQueue()` 先按车道排序，将未被阻挡的预备牌放入战场；`QueueNewCards()` 再从 `TurnPlan` 安排后续预备牌。敌方回合中的基本顺序是：回合开始触发 → 预备牌进场 → 安排新的预备牌 → 攻击 → 回合结束触发。特殊战斗序列可以改写流程。

**Demo 对照：** 当前为 3 车道 × 前后排，每方 6 个战斗格。`UpdateIntent()` 主要以文字和小图标预告增援。因此原作的敌方预备区不能直接映射成 Demo 的敌方后排。可借鉴的是增加一个清楚标注“下回合入场”的独立预览区，让玩家直接看到牌的攻血、能力和目标车道。

依据：[BoardManager.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/BoardManager.cs)、[Opponent.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/Opponent.cs)、[TurnManager.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/TurnManager.cs)。

### 2.2 抽牌与起手保障

第一章的 `Part1CardDrawPiles` 生成 10 张松鼠的副牌堆；获得相关雕像后可以替换为蜜蜂。默认普通抽牌阶段抽 1 张，由玩家选择主牌堆或副牌堆；额外抽牌等效果可改变这一流程。

起手先从副牌堆获得一张牌，再通过 `Deck.GetFairHand(4, ...)` 补齐。`GetFairHand` 会检查手中是否存在被其算法判定为“两回合内可打出”的非零费、非毛皮牌，并在可能时补入合适的牌。它包含明确的起手修正，不是完全随机发四张。

**Demo 对照：** 当前首回合 4 张、后续每回合自动抽 2 张，使用统一能量体系。若直接改成原作每回合抽 1 张，而不同时增加副牌堆和费用保障，会改变铺场与融合的速度。建议先做独立的抽牌飞行动画与低费起手保障，再决定是否引入“稳定资源牌／主牌堆”的选择。

依据：[Part1CardDrawPiles.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/Part1CardDrawPiles.cs)、[CardDrawPiles3D.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/CardDrawPiles3D.cs)、[Deck.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/Deck.cs)。

### 2.3 费用与献祭

`PlayableCard.CanPlay()` 同时检查血费、骨费、能量、宝石需求与腾出落点的可能性。第一章主要体验来自血费和骨费；其他章节也共用这套检查接口，不能把四种费用全都归为第一章的常规规则。

选中血费牌后，流程为：展示待出牌 → 进入献祭选择 → 达到献祭价值 → 执行献祭 → 选择空槽 → 落牌。献祭前可以取消；献祭已执行后的落点选择不再提供同样的取消条件。`ChooseSlot(validSlots, !requiresSacrifices)` 明确体现了这个边界。

**Demo 对照：** 当前使用能量支付与两张随从融合。可以先借鉴“候选 → 预览 → 确认 → 消耗”的操作链，尤其是让融合主体、材料和结果在场景内持续可见。是否加入献祭属于玩法规则变更，应单独验证，不宜混入手感调整。

依据：[PlayerHand.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/PlayerHand.cs)、[PlayableCard.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/PlayableCard.cs)、[BoardManager.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/BoardManager.cs)。

### 2.4 攻击与天平

第一章的直击伤害累计到天平，`Balance = OpponentDamage - PlayerDamage`，目标净差为 5。战斗阶段会处理溢出伤害及特殊触发，不能简单套成两个各有 5 点血的英雄。

攻击通常由阶段统一发动，能力系统可以改写目标与攻击行为。`CombatPhaseManager.SlotAttackSlot()` 中先处理针对槽位和受攻击的触发，再推进动作与伤害。对敌方前线造成的过量伤害，在满足代码条件时还可能伤及对应的预备牌。

**Demo 对照：** 当前为英雄独立生命值、每方两排随从，前排承担后排保护。可先借鉴逐个目标展示攻击与伤害的可读性。改成天平制会改变英雄生命、治疗、吸血和整局容错，应作为另一套战斗模式评估。

依据：[LifeManager.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/LifeManager.cs)、[CombatPhaseManager.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/CombatPhaseManager.cs)。

### 2.5 两种局外合成需要区分

`CardMergeSequencer` 是献祭材料牌，将能力转移给主体的流程；`CardModificationInfo(CardInfo)` 在该路径中复制能力列表。`DuplicateMergeSequencer` 则处理同名牌合并，并有攻击、生命与合成痕迹等处理。这两类不能统称为“任意两张牌攻血与技能全部相加”。

**Demo 对照：** 当前的局内相邻融合与局外融合已有各自规则。值得借鉴的是主体／材料槽位、有效候选筛选、结果预览和消耗确认，而不是将两个原作系统混合后替换现有规则。

依据：[CardMergeSequencer.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/CardMergeSequencer.cs)、[DuplicateMergeSequencer.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/DuplicateMergeSequencer.cs)、[CardModificationInfo.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/CardModificationInfo.cs)。

### 2.6 遭遇战不是纯随机铺怪

67 份遭遇战蓝图已从 Odin 数据中解析。每个波次的卡牌可包含 `difficultyReplace`、`difficultyReq`、`replacement`、`randomReplaceChance` 等条件。

例如 `WolfPack` 的难度范围为 1–4：第一波包含 `WolfCub`，并有达到难度 4 后才可能替换出现的额外牌；后续波次包含 `Alpha`／`Wolf` 等替换条件。这些是构建实际 `TurnPlan` 的输入，运行时还会结合难度、随机种子和 AI 选择落点，不能将蓝图直接当成唯一实战结果。

**Demo 对照：** 当前 `EncounterDef`、波次配置和 Boss 特定回合融合已具备类似基础。可增加清楚的预告和按难度替换的配置，优先改善读招，再增加随机内容。

依据：[encounter_turns.json](../../ReferenceAnalysis/Inscryption/extracted/encounter_turns.json)、[EncounterBuilder.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/EncounterBuilder.cs)。

## 3. 操作手感的具体实现

### 3.1 选牌与悬停

`PlayerHand3D.SetCardPositions()` 每帧计算手牌位置、扇形角度和悬停目标；`PlayableCard.UpdateHandPosition()` 用 `Lerp(current, target, deltaTime * 8)` 跟随。卡面悬停抬升由 `CardAnimationController3D` 以相同系数平滑处理。

第一章 `GameTable/CardBattle/Hand` 的实际参数如下。单位为原作世界坐标，不能直接当作 Canvas 像素。

| 参数 | 实际序列化值 | 作用 |
| --- | --- | --- |
| `cardZSpacing` | 0.02 | 手牌前后层次 |
| `cardPlacementRangeX` | 1.75 | 普通手牌横向范围 |
| `cardPlacementLeftAnchor` | -1.9 | 普通左锚点 |
| `expandedCardPlacementRangeX` | 3.0 | 展开后的横向范围 |
| `expandedCardPlacementLeftAnchor` | -2.55 | 展开后的左锚点 |
| `numCardsToExpand` | 6 | 查看手牌时触发展开的张数阈值 |
| 扇形角度系数 | -11° | 来自代码，不是场景字段 |
| 悬停卡面 Y 抬升 | 0.1 | 来自代码 |
| 普通位置跟随系数 | 8 / 秒 | 来自代码；不是固定 0.125 秒完成 |

查看某张牌时，还会调整其前后深度，让它在视觉上位于其他手牌之前，并播放纸牌翻动声。

**当前 Demo：** 已有扇形排列、独立命中区、抬起后保持命中、选牌置顶。`HandCard.Update()` 在约 0.09 秒内完成线性进度变化；选牌后的抬升比例为 0.55。`RebuildHand()` 会清空并重建所有手牌视图，选择／取消等操作也会触发它，现有动画状态因此无法连续保留。

建议优先按卡牌 `iid` 保留视图，只更新目标位置与选中状态，让选中、取消、抽牌和出牌发生在同一张可见卡牌上。悬停时先保证图文清楚、命中稳定，再调倾斜和缩放。

依据：[PlayerHand3D.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/PlayerHand3D.cs)、[CardAnimationController3D.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/CardAnimationController3D.cs)、[Demo HandCard.cs](../Assets/Scripts/UI/HandCard.cs)、[Demo BattleScreen.cs](../Assets/Scripts/UI/BattleScreen.cs)。

### 3.2 拿牌到落牌的连续动作

第一章的主要出牌路径是点击选牌后选择落点。底层光标支持拖离事件，但不能因此把主要出牌交互描述为任意拖拽释放。

`BoardManager3D.ShowCardNearBoard()` 把选中的牌移到棋盘旁的独立展示位置：位置动画 0.15 秒、延迟 0.05 秒；旋转动画 0.1 秒、延迟 0.1 秒。取消时重新交给手牌容器；落牌通过 `ResolveCardOnBoard()` 与 `AssignCardToSlot()` 完成，默认过渡时长 0.1 秒，并触发落地效果和能力。

**Demo 建议：** 在当前点击选牌 → 点击空格的基础上，为选中牌提供持续可见的预备位置，落牌时从该位置飞入目标槽。取消时回到手牌原位。保留现有点击路径即可先验证手感，无需先加入新的拖拽规则。

### 3.3 输入锁与无效反馈

原作区分 `PlayingLocked`、`InspectingLocked`、选落点状态、镜头控制锁和全局触发栈。抽牌阶段限制出牌；选落点期间限制其他手牌；战斗阶段控制输入；按铃还会检查对话、触发栈与道具使用状态。

无法打出的牌被点击时，代码调用原因提示与轻摇反馈。结束回合铃只有在允许发起战斗、且未在选落点等状态时才可按。

**Demo 建议：** 将 `Idle / Placing / Targeting / Fusing` 与战斗阶段、弹窗状态统一形成交互许可判断。无效目标给出短促反馈和具体原因；结算期间要区分“允许看牌”和“允许提交操作”。

依据：[PlayerHand.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/PlayerHand.cs)、[CombatBell.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/CombatBell.cs)、[CombatBell3D.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/CombatBell3D.cs)。

### 3.4 攻击动作与命中反馈

以下时长直接来自 `resources.assets` 中的动画片段，不包含协程等待、动画暂停、Animator 播放速度和特殊能力追加时间。

| 动画 | 片段时长 | 命中事件时刻 |
| --- | ---: | ---: |
| `card_attack_creature` | 0.35 秒 | 0.1667 秒，`OnImpactKeyframe` |
| `card_attack_creature_left/right` | 0.40 秒 | 0.1667 秒 |
| `card_attack_player` | 0.50 秒 | 0.20 秒，`OnImpactAttackPlayerKeyframe` |
| `card_takehit` | 0.1833 秒 | 无对应动画事件 |
| `card_death` | 0.50 秒 | 无对应动画事件 |
| `card_lightshake` | 0.1167 秒 | 无对应动画事件 |
| `card_flyon` | 0.3333 秒 | 无对应动画事件 |
| `combatbell_ring` | 0.40 秒 | 无对应动画事件 |

`CardAnimationController` 接收动画命中事件，并提供回调；`PaperCardAnimationController.PlayHitAnimation()` 组合受击动画、伤痕和 `card_attack_damage` 音效。战斗协程本身也使用短等待和动画暂停处理能力触发，所以不能将所有伤害结算都简化成动画回调驱动。

**当前 Demo 有两个优先修正点：**

1. `LungeRoutine()` 的前冲 0.1 秒、回收 0.12 秒，总计约 0.22 秒；`strike` 事件返回等待 0.26 秒，随后才处理伤害事件。由代码推断，常规路径会出现攻击已回到原位后才出现伤害反馈的时序错位。应给攻击表现明确的命中时点，让受击、飘字和音效在该时点发生。
2. `Battle.EndTurn()` 先同步推进整个回合，再由 `PlayEvents()` 播放事件。事件已带有部分中间血量，但 `HandleEvent()` 多处重新读取已经推进后的 `_battle` 和 `Unit`。由代码推断，连续受伤、死亡、复生等过程可能提前显示后续状态。应建立独立的展示状态，按事件中的数据依次更新，播放完成后再与逻辑状态核对。

第二项应保留现有纯逻辑引擎与事件队列，通过补齐事件快照或展示状态实现；无需把原作“逻辑与协程交织”的写法整体搬进 Demo。

依据：[原作动画节奏表](../../ReferenceAnalysis/Inscryption/analysis/animation_timing.csv)、[CardAnimationController.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/CardAnimationController.cs)、[PaperCardAnimationController.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/PaperCardAnimationController.cs)、[Demo Battle.cs](../Assets/Scripts/Core/Battle.cs)、[Demo BattleScreen.cs](../Assets/Scripts/UI/BattleScreen.cs)。

## 4. UI 设置与镜头结构

### 4.1 桌面 UI 与屏幕 UI 混合

第一章序列化场景含 92 个 Canvas，其中 90 个为 World Space、2 个为 Screen Space Camera；这个统计包含场景中的隐藏与备用对象，不代表它们始终同时可见。战斗牌桌还使用 3D 卡面、碰撞体与独立摄像机。

`InteractionCursor` 通过主摄像机射线检测交互对象，并按层排除不可交互内容；不同操作会切换选牌、落牌、献祭等光标。规则书、卡面快照和部分 UI 使用各自的摄像机／RenderTexture。

实际读取到的屏幕 UI 配置包括：

| 对象 | CanvasScaler 配置 |
| --- | --- |
| `UI/OrthographicUICamera/OrthoUICanvas` | Scale With Screen Size，1920 × 1080，Match Height |
| `VideoCameraRig/VideoUICamera/VideoCamUICanvas` | Scale With Screen Size，1066 × 600，宽高匹配 0.5 |
| `UI/PerspectiveUICamera/TextDisplayer/TextCanvas` | Constant Pixel Size，动态 Pixels Per Unit = 100 |

**Demo 对照：** 当前场景创建脚本使用 Screen Space Overlay、1920 × 1080、Expand。可以继续使用 UGUI，通过分层、透视倾斜、局部位移和聚焦状态实现主要交互体验；转成完整 3D 牌桌应作为后续表现升级单独评估。

### 4.2 镜头预设

以下是 `ViewManager.GetViewInfo()` 中的部分代码配置；位置和角度属于原作世界坐标。

| 视图 | 相机位置 | 欧拉角 | FOV |
| --- | --- | --- | ---: |
| Default | (0, 7.65, -6.86) | (17.4, 0, 0) | 60 |
| Hand | 同 Default | (25.75, 0, 0) | 55 |
| Board | (0.475, 9.71, -1.36) | (79.9, 0, 0) | 50 |
| OpponentQueue | 同 Board | (60, 0, 0) | 55 |
| CardPiles | (1.87, 8.64, -6.86) | (39.8, 28, 11.3) | 45 |
| Scales | (0.34, 7.89, -4.8) | (14.96, -22.93, -6.647) | 60 |

切换通常为 0.2 秒并使用 EaseInOut，Default 与 Hand 之间缩短为 0.16 秒。相机与手牌位置、角度一起移动，形成“看手牌／看桌面／看预备牌／看天平”的视线引导。

**Demo 建议：** 第一版可用同屏的区域聚焦替代完整镜头移动：选牌时强调手牌与有效落点，敌人进场时强调预备区，攻击时突出当前车道。聚焦应保留玩家需要决策的上下文。

### 4.3 高亮与纸牌声音

第一章 `CardSlot` 的实际配置是颜色切换模式 `changeAlphaOnly = false`。普通颜色约为 RGBA `(0.682, 0.357, 0.173, 0.529)`，可交互时同色且 Alpha = 1，悬停约为 `(0.965, 0.506, 0.145, 1)`；`immediateHighlight = true`。虽然类中还有 0.2／0.4／0.7 的 Alpha 默认字段，它们不是该实例当前采用的高亮方式。

槽位悬停音效 ID 为 `cardslot_glow`，音量 0.4。牌面翻动使用 `card`／`cardquick` 等声音及轻微随机化，攻击、受击、献祭和按铃各有声音。当前 Demo 的脚本中未检索到对应的 AudioClip／PlayOneShot 播放实现。

建议先补选牌、取消、落牌、受击、死亡、融合确认和结束回合这几类短音效，并与动作时点同步。小幅音高与音量随机化可降低连续选牌时的机械重复感。

### 4.4 像素化不等于改 Canvas 分辨率

`PixelCamera` 使用低分辨率中间 RenderTexture 与 Point 采样。`ReferenceResolutionSetter` 根据屏幕尺寸和宽高比选取 450–550 之间的偶数参考高度，再进行整数倍显示；窄屏还有额外宽高比约束。

这属于渲染风格。它与选牌、取消、落牌和命中反馈的逻辑独立，可以在交互验证后再接入；不能把 1920 × 1080 的 UI 参考尺寸直接替换为 450–550 并期待获得同样画面。

依据：[InteractionCursor.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/InteractionCursor.cs)、[ViewManager.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/ViewManager.cs)、[HighlightedInteractable.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/DiskCardGame/HighlightedInteractable.cs)、[PixelCamera.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/PixelCamera.cs)、[ReferenceResolutionSetter.cs](../../ReferenceAnalysis/Inscryption/decompiled/Assembly-CSharp/ReferenceResolutionSetter.cs)。

## 5. Demo 改造顺序与验收

以下为基于拆解提出的实施建议，不是本次已完成的 Demo 修改。

| 优先级 | 改造 | 当前代码入口 | 可检查的结果 |
| --- | --- | --- | --- |
| P0 | 按 iid 保留手牌视图，选中／取消只更新状态 | `BattleScreen.RebuildHand`、`HandCard` | 连续选牌和取消时卡面不销毁、不跳回初始姿态 |
| P0 | 待出牌移动到预备位置，再飞入槽位 | `OnHandClick`、部署事件表现 | 选中的同一张牌始终可跟踪，取消能回位 |
| P0 | 伤害表现使用独立展示状态和事件快照 | `Battle` 的事件数据、`BattleScreen.HandleEvent` | 连续两次受伤、死亡／复生均逐步显示正确血量 |
| P0 | 攻击设置命中时点，并同步音效与受击 | `LungeRoutine`、`PlayEvents` | 命中时出现伤害反馈，回收后不再补报前一次命中 |
| P0 | 统一出牌、目标、弹窗与结算期间的许可 | `ModeKind`、`_anim`、结束回合入口 | 无重复出牌、重复结算或被弹窗穿透的操作 |
| P1 | 独立敌方预备卡区 | `GetIntent`、`UpdateIntent` | 玩家能直接读出即将入场的牌与车道，且与后排战斗格区分 |
| P1 | 抽牌、洗牌和满手牌反馈 | `draw`、`reshuffle`、`noDraw` | 每张牌有可跟踪的来源和去向 |
| P1 | 融合主体／材料／结果的场景内预览 | `Fusing`、确认弹层 | 确认前可看清结果，取消不消耗牌或能量 |
| P2 | 镜头聚焦、桌面层次、像素化 | UI 场景与表现配置 | 在多种分辨率下保持卡牌文字与有效目标可读 |
| 独立玩法实验 | 献祭／副牌堆／天平／4 车道 | `Rules`、`Battle`、`Run` | 分别验证卡手率、回合数、融合使用率和胜负容错 |

第一轮建议范围是“保留当前 3×2 战场、能量和融合规则，完成 P0”。这能单独验证交互和反馈改善，之后再测新增玩法规则的影响。本文不会覆盖或替换项目已有策划文档中的规则定义。

## 6. 如何继续查询

可使用随提取产物保存的查询脚本，按脚本类名、对象名、层级、类型或文件筛选；加 `--full` 返回完整字段：

```powershell
$refRoot = 'D:\UnityProjects\ReferenceAnalysis\Inscryption'
& "$refRoot\tooling\venv\Scripts\python.exe" "$refRoot\query_reference.py" `
    --script PlayerHand3D --file '^level5$' --full

& "$refRoot\tooling\venv\Scripts\python.exe" "$refRoot\query_reference.py" `
    --script CardSlot --file '^level5$' --full --limit 8

& "$refRoot\tooling\venv\Scripts\python.exe" "$refRoot\query_reference.py" `
    --name card_attack --type AnimationClip
```

对象引用使用 `(file, path_id)` 定位；引用的 `m_FileID` 为 0 时指向本文件，否则需通过 `file_inventory.json` 中的 externals 表解析。对场景里的值优先查看序列化配置，代码字段初始化值可能被场景覆盖。

提取脚本、Odin 解码脚本和索引生成脚本均保存在产物根目录。核心工具来源：[ILSpy](https://github.com/icsharpcode/ILSpy)、[UnityPy](https://github.com/K0lb3/UnityPy)、[Odin 二进制格式实现](https://github.com/TeamSirenix/odin-serializer/tree/master/OdinSerializer/Core/DataReaderWriters/Binary)。
