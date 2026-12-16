# 食品店许可证机制考察

## 版本与依据

- 目标游戏版本为 Elin Stable `0.23.362.1`，EA 23.362 Patch 1。
- 本机游戏版本取自 `G:\SteamLibrary\steamapps\common\Elin\version.json`。
- 代码结构和方法实现对照同版本 Elin 知识索引，并以本机运行中的游戏读取 `SourceElement` 数据行。
- 本机核心数据位于 `G:\SteamLibrary\steamapps\common\Elin\Package\_Elona\Data\Source\SourceElement`。简体中文名称和说明由 `_Lang_Chinese\Lang\CN\Game\Element.xlsx` 提供。

## 政策身份

| 字段 | 值 |
|---|---|
| 中文名称 | 食品店许可证 |
| 英文名称 | Restaurant License |
| 日文名称 | 飲食店ライセンス |
| 元素别名 | `license_food` |
| 元素 ID | `2818` |
| 代码常量 | `POLICY.license_food` |
| 元素组 | `POLICY` |
| 类别 | `policy` |
| 政策子类 | `economy` |
| 政策点数消耗 | `cost[0] = 4` |
| 中文说明 | 使标价后的食品和标价后的饮品的贩卖价格提升的许可证。 |
| 英文说明 | A license that increases the prices of tagged food and beverages. |
| 日文说明 | 値札を付けた食品や飲み物の販売価格を上昇させるライセンス。 |

数据行还包含以下数值字段。

```text
id=2818, alias=license_food, type=Skill, group=POLICY
category=policy, categorySub=economy, cost=[4]
parentFactor=0, lvFactor=0, encFactor=100, encSlot=""
mtp=1, LV=1, chance=1000, value=0, geneSlot=1, sort=0
eleP=50, cooldown=0, charge=10, radius=5, max=0, partySkill=0, idMold=0
```

以下数组为空。

```text
proc, abilityType, tag, req, foodEffect, langAct
textAlt_JP, textAlt, adjective_JP, adjective
```

以下字符串字段为空。

```text
altname_JP, altname, aliasParent, aliasRef, aliasMtp, target, thing
idTrainer, tagTrainer, levelBonus_JP, levelBonus
textPhase_JP, textPhase, textExtra_JP, textExtra
textInc_JP, textInc, textDec_JP, textDec
```

`isAttribute`、`isPrimaryAttribute`、`isSkill`、`isSpell` 和 `isTrait` 均为 `false`。`_index` 为 `590`。这些字段是当前版本加载后的行数据，功能是否读取某个字段需以具体调用代码为准。

## 实际价格效果

核心实现位于 `Elin/Card.cs` 的 `Card.GetPrice`。食品店许可证仅参与玩家商店的出售价格计算，条件为：

1. `priceType == PriceType.PlayerShop` 且 `sell == true`。
2. 当前据点的政策 `2818` 已启用。
3. 物品不是角色，且类别属于 `food` 或 `drink`，包括对应子类别。

满足条件时，玩家商店价格乘数增加：

```text
0.05 + 0.005 × √(EClass.Branch.Evalue(2818))
```

该分量加在玩家商店默认乘数 `1.25` 及其他适用许可证增量上。比如政策有效值为 `1` 时，本许可证增加 `0.055`。最终售价仍会经过 `GetPrice` 中其余计算与取整逻辑。

`EClass.Branch.Evalue(2818)` 对 `category == "policy"` 的元素转到 `PolicyManager.GetValue(2818)`。该方法仅在对应政策已启用时返回其元素值，未启用时返回 `0`。相关代码中的条件先检查 `IsActive(2818)`，再使用有效值计算增量。

## 政策对象、点数和界面

- `PolicyManager` 持有据点的 `Policy` 列表。`Policy` 记录元素 ID、启用状态、持续天数和所属据点。
- `Policy.Ele` 从所属据点的元素管理器按 ID 获取元素，`Policy.Cost` 读取 `source.cost[0]`。食品店许可证消耗 4 点。
- `PolicyManager.AddPolicy(id)` 在据点尚无该元素时将基础值设为 `1`，创建并加入默认未启用的政策对象。`AddPolicy(string id)` 支持用元素别名查询 ID 后调用数字 ID 版本。
- `PolicyManager.CurrentAP()` 将所有启用政策的 `Cost` 相加。
- `LayerPolicy.RefreshPolicyList` 按 `Policy.source.categorySub` 组织政策列表。食品店许可证的数据子类为 `economy`。启用前检查现有消耗加本政策消耗是否超过据点的 `MaxAP`，随后切换 `active` 并刷新政策效果和图标。
- `Policy.IsActive` 可按 ID 和可选的剩余天数检查政策是否启用。
- `Policy.OnAdvanceHour` 对政策元素执行 `EClass._zone.elements.ModExp(id, 10f)`，也就是每次该政策获得小时推进时增加 10 点经验。调用入口为 `PolicyManager.OnSimulateHour`。

## 政策书与阅读流程

政策计划书采用通用物品 `book_plan`，不为每一项政策单独建立一个物品 ID。计划书基于 `TraitBookPlan`，后者继承 `TraitBookSkill` 并将 `IsPlan` 设为 `true`。每本书实例通过 `refVal` 指向具体元素 ID。

### 计划书物品数据

| 字段 | 值 |
|---|---|
| 物品 ID | `book_plan` |
| 中文名称 | 计划书 |
| 英文名称 | plan |
| Trait | `BookPlan`，类为 `TraitBookPlan` |
| 物品类别 | `_book` |
| 基础价值 | `9000` |
| 等级字段 | `LV = 10` |
| 生成概率字段 | `chance = 20` |
| 重量 | `200` |
| 默认材质 | `paper` |
| 引用政策 ID | 物品实例的 `refVal = 2818` |

计划书的简体中文说明是“这是一本关于行政的深奥专业书籍。可以通过阅读来学习据点的技能和政策。”

### 候选生成

`TraitBookSkill.OnCreate` 在创建书籍时从 `SourceElement` 中随机选择候选。计划书候选须满足：

- `chance` 不为 `0`。
- `tag` 不包含 `hidden` 或 `unused`。
- `category` 为 `policy` 或 `tech`。
- `cost` 数组非空。对于 `tech`，还要求 `cost[0]` 不为 `0`。

食品店许可证的 `chance = 1000`、类别为 `policy` 且 `cost = [4]`，因此符合计划书候选筛选。该方法将选中元素 ID 写入书实例的 `refVal`。`chance` 在这里明确用于排除零值，候选的实际抽取权重由 `RandomItem()` 实现决定。

### 阅读和学习

`TraitBookSkill.OnRead` 对计划书执行以下检查与处理：

1. 阅读者必须是玩家角色。
2. 当前区域必须属于玩家势力。
3. 当前据点不能已经学会该元素。
4. 条件通过后，当前据点通过 `elements.Learn(idEle)` 学习元素。
5. 当元素类别为 `policy` 且政策管理器尚无此政策时，调用 `policies.AddPolicy(idEle)` 加入政策列表。
6. 对玩家派系下的子据点执行 `ValidateUpgradePolicies()`。
7. 消耗一本书。

`idEle` 直接返回书实例的 `owner.refVal`。计划书的 `SetName` 根据该 ID 读取元素名称，并为政策名称附加政策类别标记。`TraitBookSkill.CanRead` 要求阅读者没有失明，阅读行动时间为 `5`。

## 另一个同名物品

`tool_policy` 的中文名称也是“政策书”，但它是政策界面的入口物品，不是装有某个具体政策 ID 的计划书。

| 字段 | 值 |
|---|---|
| 物品 ID | `tool_policy` |
| 中文名称 | 政策书 |
| Trait | `PolicyBoard`，类为 `TraitPolicyBoard` |
| 物品类别 | `util` |
| 基础价值 | `1000` |
| 等级字段 | `LV = 1` |
| `chance` | `0` |
| 标签 | `noWish` |

`TraitPolicyBoard.OnUse` 在非玩家势力区域提示没有效果，在玩家势力区域打开 `LayerPolicy` 界面。

## 新政策复用要点

- 给新政策分配稳定且唯一的元素 ID 与别名，并在 `SourceElement` 中定义它。
- 计划书复用 `book_plan` 和 `TraitBookPlan`。新政策元素需要 `category = policy`、非空 `cost`，且不能带 `hidden` 或 `unused` 标签，才能进入通用计划书候选。
- `categorySub` 决定政策界面中的分类。新政策若使用现有 `economy` 子类，将沿用经济政策列表。
- 阅读计划书可沿用元素学习和 `PolicyManager.AddPolicy` 流程。政策学习与启用是两个状态，加入列表时默认未启用。
- 价格加成由 `Card.GetPrice` 对 `POLICY.license_food` 的专门分支实现。新政策若需不同实际效果，仍需在对应的游戏行为中实现效果逻辑并检查政策启用状态。

## 关键代码入口

| 用途 | 类型与成员 |
|---|---|
| 政策 ID 常量 | `Elin/POLICY.cs`，`POLICY.license_food` |
| 政策对象及数据展示 | `Elin/POLICY.cs`，`Policy` |
| 政策列表与点数 | `Elin/PolicyManager.cs`，`AddPolicy`、`IsActive`、`GetValue`、`CurrentAP` |
| 政策界面 | `Elin/LayerPolicy.cs`，`RefreshPolicyList` |
| 价格加成 | `Elin/Card.cs`，`Card.GetPrice` 的 `PriceType.PlayerShop` 分支 |
| 计划书基类 | `Elin/TraitBookSkill.cs`，`OnCreate`、`OnRead`、`SetName` |
| 计划书子类 | `Elin/TraitBookPlan.cs`，`IsPlan`、`GetValue` |
| 创建指定技能书 | `Elin/ThingGen.cs`，`ThingGen.CreateSkillbook(int ele, int num = 1)`，此入口创建 `book_skill`，将 `ele` 存入 `refVal` |
| 政策界面入口物品 | `Elin/TraitPolicyBoard.cs`，`TraitPolicyBoard.OnUse` |
