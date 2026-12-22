# 项目概览

Unity 卡牌游戏，包含章节路线、探索事件、卡牌战斗与融合。另有独立试玩《白潮留名》。

## 技术与目录

- Unity 6000.6.4f1、C#、URP 17.6.0、uGUI、Input System。版本以 `ProjectSettings/ProjectVersion.txt` 和 `Packages/manifest.json` 为准。
- `Assets/Scripts/Core/` 下的 Battle、Rules 处理战斗规则，Run、SaveSystem 管理对局与存档，ChapterOneMap、ChapterEvents、ChapterTwo 负责路线与章节内容。
- `Assets/Scripts/UI/` 包含战斗舞台、融合特效与事件探索界面。界面预制体在 `Assets/Prefabs/CardGame/UI/`，第一章事件预制体在 `Assets/Resources/ChapterOneEvents/`。
- `Assets/Scripts/WhiteTide/` 包含独立试玩逻辑与界面。
- `参考文档/` 存放策划说明与配置表。数值导入工具在 `Assets/Scripts/Editor/BalanceImportWindow.cs` 和 `BalanceWorkbookImport*.cs`，运行时配置在 `Assets/Resources/Balance/*.json`。

## 运行与验证

用对应版本的 Unity 打开 `Assets/Scenes/CardGame.unity` 可独立游玩第一章。当前构建设置仅启用 `CardGame.unity`。`ChapterShowcase.unity` 保留两章汇报入口；`ChapterTwoExploration.unity` 保留为独立章节场景。

专项试玩在 `Assets/Scenes/Tests/`，按任务打开 ChapterOneMapTest、FusionVfxTest 或 WhiteTide 场景。旧原型在 `Assets/Scenes/Legacy/`。

编辑器菜单按改动范围选用 `CardGame/地图/验证第一章随机路线`、`CardGame/交互/验证事件快照`、`CardGame/场景/检查组件与引用` 或 `CardGame/测试/验证白潮留名`。验证脚本在 `Assets/Scripts/Editor/`。
