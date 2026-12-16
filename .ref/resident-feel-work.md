# 家园居民工作“爽一爽”机制考察

## 版本与范围

目标安装版本为 Stable `0.23.362.1`（EA 23.362 Patch 1，构建日期 2026-11-24），与 Elin MCP Stable `23.362.1` 索引一致。核查范围包括 `SourceHobby` 数据、居民工作调度、`AIWork` 的执行路径、日结产出及与 `AI_Fuck` 的交集。运行时数据通过只读查询读取。

## 数据定义

`SourceHobby` 中该行的别名为 `Feel`，ID 为 `34`，中文名为“爽一爽”，英文名为 `Personal Pleasure`，日文名为 `気持ちいいこと`。

| 字段 | 原始值 | 说明 |
| --- | --- | --- |
| `id` | `34` | Hobby 数据行 ID，同时写入 `WorkSession.id` |
| `alias` | `Feel` | 代码中引用的系统别名 |
| `type` | `Hobby` | 进入爱好池，不进入通用工作随机池 |
| `name` | `Personal Pleasure` | 英文显示名 |
| `ai` | 空 | `Hobby.GetAI` 以 alias 回退查找 `AIWork_Feel`，类型不存在时使用基础 `AIWork` |
| `talk` | `farm` | 基础工作执行时调用 `owner.Talk("work_" + talk)`，即 `work_farm` 台词池 |
| `area` | 空 | 数据行未指定工作区域 |
| `destTrait` | `Bed` | 目标家具类型，解析为 `TraitBed` |
| `workTag` | 空 | 没有指定工作标签目标 |
| `expedition` | 空 | 未指定远征类型 |
| `resources` | `[0, 0, 0]` | 常规 WorkSummary 金钱、食物、知识三项资源输入均为零，未提供第 4 项时材料也为零 |
| `randomRange` | `50` | 原始字段值，当前已追踪的工作执行/日结方法未使用它 |
| `modifiers` | `["nature"]` | 原始字段值，当前已追踪的工作执行/日结方法未直接读取它 |
| `tax` | `160` | 原始字段值，居民工作调度与本行日结产出方法未直接读取它 |
| `things` | `["_egg", "10"]` | 日结产物配置，表示 `_egg` 条目的基数为 10，具体产出仍按效率概率折算 |
| `elements` | `[2201, 20]` | `Chara.RefreshWorkElements` 将其作为元素 ID/数值对写入居民的 `workElements`；2201 是 `fElec`，名称为 Natural Power Generation（自然发电） |
| `skill` | `magicDevice` | 该工作的等级/效率技能来源 |
| `detail` / `detail_JP` | 空 / 空 | 未设置详细说明 |

完整行的 JSON 表示如下：

```json
{
  "id": 34,
  "alias": "Feel",
  "type": "Hobby",
  "name": "Personal Pleasure",
  "ai": "",
  "talk": "farm",
  "area": "",
  "destTrait": "Bed",
  "workTag": "",
  "expedition": "",
  "resources": [0, 0, 0],
  "randomRange": 50,
  "modifiers": ["nature"],
  "tax": 160,
  "things": ["_egg", "10"],
  "elements": [2201, 20],
  "skill": "magicDevice",
  "detail": "",
  "detail_JP": ""
}
```

运行时 `SourceHobby` 的 `OnInit` 按 `type` 分类。`Hobby` 行加入 `listHobbies`，`Work` 行加入 `listWorks`，`Both` 同时加入两者。随机重掷工作使用工作池，因此 `Feel` 不会作为普通随机工作选中。这个分类不禁止居民数据直接把 `Feel` 放进 works 列表。

运行时居民 Source 中，当前使用该别名的条目为：

| 居民 Source ID | `works` | `hobbies` |
| --- | --- | --- |
| `prostitute` | `["Feel"]` | `[]` |
| `raphael` | `["Romance"]` | `["Feel"]` |
| `nun_mother` | `["Feel"]` | `[]` |

所以“爽一爽”虽然数据类型是 `Hobby`，却也会被娼妇和 `nun_mother` 明确配置为工作；Raphael 则将它配置为爱好。通过 `Chara.GetWork("Feel")` 也无法仅凭别名判断其身份，因为该方法同时查 works 和 hobbies。

## 调度与 AI 执行

居民时间表处于 `Work` 时，由 `Chara.TickWork` 从 `WorkSummary.work` 执行工作；处于 `Free` 时从 `WorkSummary.hobbies` 选爱好。工作和爱好最终均构造 `WorkSession` 并调用 `Chara.PerformWork`。日常模拟由家园派系的小时更新推进。

`Hobby.GetAI` 根据 `source.ai`，若为空便用 `source.alias` 拼出类型名。`Feel` 因此尝试创建 `AIWork_Feel`，当前游戏没有该类，退回基础 `AIWork`。基础工作执行的关键步骤如下：

1. `AIWork.Run` 先执行 `DoIdle(100)`。
2. 调用 `SetDestPos()`，并前往可用目标位置。
3. `GetWork(destPos)` 创建工作子行为。基础 `AIWork.GetWork` 返回 `AI_Idle`。
4. 调用 `owner.Talk("work_" + sourceWork.talk)`，本行对应 `work_farm`，再执行上一步的子行为。
5. 行为结束后 `Restart()`，等待下一次工作调度。

`SetDestination` 对 `destTrait="Bed"` 解析 `TraitBed`，在当前工作区域或以居民为中心寻找床。找不到可用床时返回失败，工作不会正常选中该目的地。`SetDestPos` 随后使用床的工作点。床不只是动画背景，它也是工作目的地和效率计算的输入。

基础 `AIWork` 没有 `AIWork_Feel` 专属的亲密行为逻辑。`AIWork.GetSession` 初始效率为 80，有 `destThing` 时改用目标家具的 `GetEfficiency()`。`Feel` 的基础路径没有 `OnPerformWork` 覆写，故其即时 `OnPerformWork` 为空。

### `AI_Idle` 中的自动亲密行为

`AI_Idle.Run` 存在独立的通用行为判定：`EClass.rnd(100) == 0` 时，再检查 owner 是否有 `TraitBitch`，或拥有元素 1291。符合者会在 owner 可见的相邻角色中随机挑选符合过滤条件的目标并启动 `AI_Fuck`。目标过滤包含目标处于 Idle、目标不是玩家队伍角色、目标不是 `TraitBitch`、目标的元素 418 值不大于 0。此调用按 owner 状态把 `AI_Fuck.variation` 设为 `Bitch` 或 `MotherMilk`。

这条判定不检查 `Feel` 别名，也不等价于“每次爽一爽工作必定进行一次性行为”。不过 `AIWork.Run` 会在工作开始时调用 `DoIdle(100)`，且基础工作子行为本身又是 `AI_Idle`，因此居民处于此工作路径时也可能经过通用 Idle AI 并随机触发相关行为。触发概率和目标能否通过筛选还取决于具体 AI 推进与当前地图状态。玩家从娼妇/舞者对话菜单购买互动则是另一条入口，见本目录的 [prostitute-dancer-interaction.md](prostitute-dancer-interaction.md)，该入口创建的是玩家 owner、默认 `Variation.Normal` 的 `AI_Fuck`。

这一区别是后续改造的关键：改 `Feel` 的数据或 `AIWork` 可改变工作调度、床目标、效率与工作提示；要改变 Idle 自动发起的 `AI_Fuck` 条件，还要处理 `AI_Idle.Run` 中的 Trait/元素判定。改对话付费事件则应检查 `DramaCustomSequence`，它不经过 `Feel` 工作调度。

## 效率、等级与日结产出

`Hobby.GetEfficiency(Chara)` 的基础值为 50。必须能关联到有效家园派系，且居民当前区域符合条件，否则返回 0。对本行而言，因 `destTrait` 非空，还需要 `GetAI(c).SetDestination()` 成功。非牲畜居民有床时额外增加 `30 + 床的总品质 + 床上 Evalue(750)`。之后增加该工作的技能等级 `GetLv`，对应元素为 `magicDevice`。负好感值会扣减效率，最后乘以家园元素 3708 对应的产品加成 `(100 + Evalue(3708) * 10) / 100`，最低归零。

这里的 `Hobby.GetEfficiency` 与 `AIWork.GetSession().efficiency` 是两条不同调用中的数值。前者用于日结效率和展示类计算，后者供一次工作时段的 WorkSummary 资源计算使用，通常由 `AIWork` 目标家具的效率提供，基础值为 80。不要把其中一个当作另一个的固定值。

家园日结 `FactionBranch.DailyOutcome` 遍历非队伍且在地图上的成员，分别处理其 hobbies 和 works。每项先计算 `num3 = h.GetEfficiency(m) * GetProductBonus(m) / 100`，确保工作技能有基础值并给技能增加 100 点经验。随后读取 `things` 中的物品/基数对。

对 `Feel` 的 `_egg, 10`，每项按以下整数过程计算：

```text
num5 = max(1, 10 × num3 / 1000)
num6 = num5 / 1000
若 num5 % 1000 > rnd(1000)，则 num6 += 1
若 num6 > 0，则 MakeEgg(date.IsRealTime, num6)
```

这是基于效率的概率性日结副产物，并非每次工作或每个模拟日固定得到一个蛋。效率较低时 `num5` 会被下限抬到 1，随后仍须随机命中余数条件；效率升高后产出概率/数量随之增加。`date.IsRealTime` 作为 `MakeEgg` 的 effect 参数传入。`MakeEgg` 默认按 1/20 概率生成受精蛋，其余为普通蛋，随后调用 `GiveBirth` 处理物品交付。注意 `SourceHobby` 行的 `things` 与即时 `resources` 是不同产出系统。

即时 `Chara.PerformWork` 对资源数组前三项分别累加 money、food、knowledge，第四项累加 material。资源按区间随机与 `WorkSession.efficiency` 计算，非爱好工作使用 100% 系数，爱好使用 50% 系数。`Feel.resources` 全零，因此这一路径不产生常规资源收入。`PerformWork` 对工作时段还会增加 5–9 的 `WorkSummary.progress`。这不代表它一定产钱，资源仍取决于 `resources`。

`elements=[2201,20]` 由 `Chara.RefreshWorkElements` 消费，分别遍历居民的 hobby/work，把各行元素写入 `workElements`。2201 是 `fElec`，名称为自然发电。该元素值为 `max(1, 20 × (Hobby.GetEfficiency × homeBranch.efficiency / 100) / 1000)`，均为整数运算，若括号内结果不大于 0 则跳过。日结 `FactionBranch.DailyOutcome` 另给 `skill="magicDevice"` 对应技能 100 点经验。

## 对后续 Mod 的实现参考

- 单独新增/调整 `SourceHobby` 行可以复用原生工作池、`WorkSession`、床目的地和日结产物逻辑，但需要正确处理 `type` 与居民 Source 的 `works` / `hobbies` 列表。
- 想改变床目标、工作 AI 类型或专属即时动作，重点检查 `Hobby.GetAI`、`AIWork.SetDestination`、`AIWork.Run`、`AIWork.GetWork` 与 `AIWork.OnPerformWork`。若另建 `AIWork_<alias>` 类型，需核对当前版本的反射命名和脚本类加载方式。
- 想改每日 `_egg` 收益，复用 `FactionBranch.DailyOutcome` 的 `GetOutcome` 对 `things` 的算法；若 Harmony 覆盖该方法，要评估对所有居民工作/爱好的影响。
- 想让亲密行为仅与这项工作关联或调整其触发率，`AI_Idle.Run` 的通用随机机制是独立目标。对整段 `AI_Idle.Run` 做全局替换影响范围很广，优先寻找可局部围绕 `AI_Fuck` 创建条件的兼容补丁点，并保留其他 Trait/元素触发行为。
- 娼妇与舞者面向玩家的菜单付费流程及普通变体结算已有独立考察，见 `prostitute-dancer-interaction.md`。不要将其付款、价格计算、普通变体与家园居民的 Idle 自动行为合并成一条逻辑。

## 核查入口

- `SourceHobby.OnInit`，按 `type` 建立工作/爱好池。
- `Hobby.GetAI`、`Hobby.GetEfficiency`、`Hobby.GetLv`，别名类型选择、目的地校验与效率。
- `AIWork.Run`、`AIWork.SetDestination`、`AIWork.GetSession`、`AIWork.GetWork`，工作目标与执行框架。
- `GoalWork`、`GoalHobby`、`Chara.TickWork`、`Chara.PerformWork`，工作与爱好调度和即时资源。
- `FactionBranch.DailyOutcome`，包括 `things`、技能经验及专属日结效果。
- `AI_Idle.Run`，通用 Idle AI 与 `AI_Fuck` 的 Trait/元素随机触发。
- `prostitute-dancer-interaction.md`，玩家对话菜单购买及普通变体 `AI_Fuck`。

