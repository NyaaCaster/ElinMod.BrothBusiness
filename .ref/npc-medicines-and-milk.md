# P2：产物、AI_Fuck 消耗品与共享容器调研

## 版本与范围

针对本机 Elin Stable `0.23.362.1`（EA 23.362 Patch 1）及 BrothelBusiness P1 当前实现进行静态源码和资源检查。结论仅覆盖 P2 的三项实现目标。运行时连接当前不可用，因此未做游戏内行为实测。

## 1. 新增「精液」作为服务产物

### 原版奶的物品数据入口

游戏中作为食物产出的奶 ID 是 `_milk`。`Card.MakeMilk` 通过 `ThingGen.Create("_milk")` 创建它；SourceThingV 行的 `_origin` 指向 `milk`，导入时先复制该来源 Thing 行的数据，再由派生行覆盖指定字段。因此新物品可沿用奶的派生数据路径，以 `_milk` 为数据模板，同时设置自己的 ID、名称、描述、贴图与营养。

本机资源可确认 `_milk` 的覆盖项包括：

- Trait 为 `DrinkMilkMother`，带 `supply` 标签。
- 元素数组为 `[10,3,440,40,76,10]`，其中营养元素 10 的基础值是 3。
- 游戏实际产奶入口创建的是 `_milk` 食品。制作新物品时沿用这条数据链，避免误选 ID `milk` 后直接照搬药水/饮料行为。
- `_milk` 有营养元素 10，因此满足 `Trait.CanEat` 的基础可食检查。NPC 日常自动取餐还要求 `TraitFoodPrepared`，不能仅凭这个基础检查断定居民会把它当作普通餐食。食物腐败受材质 `decay` 及 Trait 的 `DecaySpeed` 规则影响。以 `_milk` 为 `_origin` 可继承奶的基础材质与腐败配置，再核验新行覆盖字段。

Trait `DrinkMilkMother` 还带有母乳对特定角色的特殊饮用效果。若精液只需作为可食物品使用，此效果是否应保留要由新物品的 Trait 字段决定。若要求纯粹复用奶的基础食物及腐败数据，同时不触发母乳特殊效果，应在派生 SourceThingV 行覆盖 Trait，并在游戏加载后检查解析完成的新物品行。

### 产物调用和概率口径

原版 `AI_Fuck.Finish` 不负责常规奶、蛋掉落。普通 `LoveMiracle` 效果另有一套独立产物随机逻辑，不能当成每次风俗业服务的掉落规则。

BrothelBusiness P1 的服务结算已经实现了明确的产物入口：

- 实时 `AI_Fuck` 正常完成且结算成功时，调用 `MakeEgg` 与 `MakeMilk` 各创建 1 份产物，并存入家园共享储物。
- 每日模拟结算按服务数计算整数产物数量，再用小数部分随机取整，调用相同的产物创建与共享储物路径。

P2 精液若要“像奶一样掉落”，应接入这两个 P1 成功结算与每日模拟产出入口，使用与奶相同的服务数量和取整逻辑，独立创建、独立存储。P1 目前的「每次服务一份奶」是确定产出，不存在 `AI_Fuck` 奶掉落概率可供复制。

## 2. 安全套与避孕药在 AI_Fuck 开始时使用

原版 `bandage` 通过 `TraitItemProc.GetHealAction` 提供治疗委托，且只有目标没有 `ConBandage` 时才可用。普通 NPC 的 `AI_Idle.Run` 在非区域地图、通过约三分之一的随机检查且有魔力时，会在 HP 低于 60% 时从背包挑选首个可用治疗道具。该分支并非只限玩家队伍。安眠药 `334` 是饮用型 `TraitDrink`，会在 `TryUse` 时进入饮用效果，但普通 NPC 不会仅因背包里有安眠药，就按困倦状态主动寻找它。被定向交给 NPC 的物品存在一次性 `nextUse` 入口，此入口与自主状态筛选不同。

这两种范例说明原版可用 Trait 委托配合 Idle 低血量检查，也可通过 `TryUse` 使用饮用道具，但都不会在 `AI_Fuck` 开始时自动消耗指定物品。新道具应由 BrothelBusiness 的 `AI_Fuck` 服务行为在行为开始处按需检查工作单位背包、消耗道具并记录本次服务所用类型。P2 的规则可以沿用设计文档顺序：

1. 有安全套时消耗一个安全套并采用安全套效果。
2. 否则有避孕药时消耗一个避孕药并采用避孕药效果。
3. 两者均无时保留当前无道具的结算。

这使每次 `AI_Fuck` 行为至多消耗一件道具，且对奶、蛋、精液和疾病判定的影响可在同一个服务结算状态中应用。玩家通过对话菜单自行发起、未登记为风俗业服务的原版 `AI_Fuck` 不属于 P2 目标。

## 3. 风俗业居民从共享容器取用道具

原版居民的共享容器取物不提供此需求所需的通用路径：

- `Chara.TryTakeSharedItems` 从共享容器候选中挑选食物、`GetHealAction` 治疗物品、磨刀粉、毯子和装备等。安全套与避孕药不符合这些候选类别。
- `AI_Idle` 定期调用 `TryTakeSharedItems`，并非指定道具补给行为。
- 饥饿时的 `FactionBranch.GetMeal` 只筛可吃食物，从首个合格共享容器物品 `Split(1)` 并由居民直接 `Pick`，没有走到容器旁的寻路。
- `AI_Shopping.Run` 展示了原版 NPC 到地图容器的移动模式：先 `DoGoto(container.pos, 1)`，再对仍有效的容器执行后续操作。

因此 P2 应在 `AIWork_Whore` 工作行为中加入专用补给步骤，而不是依赖通用 Idle 或把道具伪装成食物/治疗品。工作行为从已安装的共享容器中筛选安全套、避孕药，按缺少的类型规划目的容器，使用 `DoGoto(container.pos, 1)` 到达旁边后重新确认容器和目标物品仍有效，再将该物品的整堆转入员工背包。单格堆叠量即拿取数量。员工已持有某类道具时不重复取该类，另一类仍可补取。两种物品应分别查找与补给。

`Thing.IsSharedContainer` 会要求容器未上锁、是容器、不是 NPC 专属财产，且共享状态为 `Shared`。筛选时沿用此属性，并确认容器仍在当前家园地图中。若容器库存或路径在抵达前变化，应重新扫描并安全结束本次补给步骤。

## 实现落点汇总

| 开发目的 | 复用路径 |
| --- | --- |
| 精液产物与每日模拟产出 | 以 `_milk` 的 SourceThingV 派生行为模板，接入 P1 `BrothelFinishPatch.CreateServiceProducts` 及 `BrothelDailyOutcomePatch` 的服务数量结算 |
| 开始 AI_Fuck 时消耗道具 | 在 BrothelBusiness 登记的服务 `AI_Fuck` 开始入口检查员工背包，安全套优先，每次最多消耗一个 |
| 从公共容器补给整堆 | 在 `AIWork_Whore` 中筛选 `IsSharedContainer`，借用 NPC `DoGoto(container.pos, 1)` 移动，再复核并整堆转移 |

本次没有实测物品导入、道具消耗、寻路或实际共享容器移动。P2 开发时需在目标游戏版本中验证派生 SourceThingV 行的最终 Trait 与腐败数据，以及两种新道具的整堆转移。

## 静态证据

本机源码符号包括：

- 产奶：`Card.MakeMilk`、`SourceThingV.OnAfterImportData`、`TraitDrinkMilkMother`、`Trait.Decay`。
- P1 服务及模拟产物：`BrothelFinishPatch.SettleService`、`BrothelFinishPatch.CreateServiceProducts`、`BrothelDailyOutcomePatch.SimulateBrothelWork`。
- NPC 使用和补给：`AI_Idle.Run`、`Chara.TryUse`、`TraitItemProc.GetHealAction`、`Chara.TryTakeSharedItems`、`FactionBranch.GetMeal`、`Zone.TryGetThingFromSharedContainer`、`Thing.IsSharedContainer`、`AI_Shopping.Run`。
