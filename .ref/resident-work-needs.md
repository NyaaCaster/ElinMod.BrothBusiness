# 家园居民工作中的疲劳、困倦、饥饿与收益

本机 Elin Stable `0.23.362.1`（EA 23.362 Patch 1）。依据本机 `Elin.dll` 反编译、Elin MCP Stable `23.362.1` 的符号索引和游戏随包的 `Package/_Elona/Data/Source/SourceStat`。本轮为静态核对，未在存档中运行测试。

## 数值方向与地图内变化

`Stats.GetPhase()` 用 `clamp(10 × value / max, 0, 9)` 取整后的下标查询阶段表。下表为 `SourceStat` 的实际数组。

| 数值 | 方向与范围 | 阶段表（下标 0 至 9） | 普通居民在地图内的变化 |
| --- | --- | --- | --- |
| `stamina`，剩余耐力（`fatigue`） | 越低越疲劳。最大值为 `_maxStamina × Evalue(62) / 100`，允许负值 | `0,0,1,1,2,2,2,3,3,3`。负值也归阶段 0 | `TickConditions` 到达恢复分支时，每回合有 `1/20` 概率在未满时恢复 `1–5` 点。具体工作动作可扣除耐力 |
| `sleepiness`，困倦 | `0–100`，越高越困 | `0,0,0,0,1,1,2,2,3,4` | 每 50 个角色回合检查一次，`1/2` 概率 `+1`。`ConAwakening` 阻止该增量 |
| `hunger`，饥饿 | `0–100`，越高越饿 | `0,1,2,2,3,3,3,3,4,5` | 每 50 个角色回合检查一次，`1/3` 概率 `+1`。进食结算减少饥饿 |

`Chara.Tick` 在推进 AI 前调用 `TickConditions`。以下以玩家家园内、未加入玩家队伍的普通居民为基准。

### 居民工作动作对需求的直接结算

`Hobby.GetAI` 按 `source.ai` 或 `alias` 查找 `AIWork_…` 类型，找不到时回退到 `AIWork`。基础工作循环与小时汇总 `Chara.PerformWork` 都没有统一的需求扣值。

| 工作行为 | 工作动作直接改变的需求 | 结算方式 |
| --- | --- | --- |
| 基础工作及“爽一爽” `Feel` | 无 | `AIWork.Run` 先执行 `DoIdle(100)`，随后寻路并执行 `GetWork` 返回的动作。默认动作是 `AI_Idle`，可能触发日常进食。`100` 是 `maxRepeat` 参数，不能直接折算为 100 个角色回合 |
| 钓鱼 `AIWork_Fish → AI_Fish` | 耐力 | `ProgressFish.OnProgressComplete` 按渔获和钓竿计算，详见下文 |
| 农活 `AIWork_Farm → AI_Farm` | 无 | 进度回调播放声音，完成回调为空。非实时小时回调重新选择目的地 |
| 研究 `AIWork_Research` | 无 | 进度间隔为 5，开始时播放阅读声音 |
| 伐木 `AIWork_Lumberjack` | 无 | 进度回调播放木材声音，小时工作回调为空 |
| 杂务、清洁 `AIWork_Chore / Clean` | 无 | 杂务的小时回调为空，清洁在小时回调中抽查 30 格并清除贴花 |
| 探索 `AIWork_Explore` | 无 | `Run` 只调用 `DoIdle()` |

**钓鱼的基础耐力消耗。** 进度完成时，若 `hit < 100` 或未生成渔获，`Fail()` 请求扣 1 点。成功时令 `n = 渔获堆叠数 + 5`（NPC 的额外值）。找到钓竿时再令 `n = floor(n × 100 / (50 + 2 × 钓竿材质硬度))`。若 `n > 1`，请求扣 `n` 点，否则有一半概率请求扣 1 点。例，渔获 1 件、硬度 25 时请求扣 6 点，硬度 50 时请求扣 4 点。工作寻路取消与调用 `Fail()` 是不同结果。

**P1 的实际服务。** [工作入口](../package/Script/BrothelWorkAI.cs#L113) 使用 `Variation.Normal` 和 `sell = true`。普通居民与访客都在玩家队伍外时，`AI_Fuck.Finish` 的双方耐力扣除分支不会执行，工作单位的基础扣值为 0。只有至少一方属于玩家队伍时，普通变体才对卖方请求扣 `5 + rnd(floor(卖方最大耐力 / 20) + 1)`，对买方请求扣 `5 + rnd(floor(买方最大耐力 / 10) + 1)`。`rnd(k)` 的取值为 0 到 k−1。卖方最大耐力为 100 时，该分支请求扣 5–10 点。`Run` 中的另一处扣 1 点属于 `FuckType.tame` 的 `Brush`。P1 的常规服务没有额外的困倦、饥饿增量。

### 工作期间的通用变化与恢复计算

- 每个角色行动回合都会推进 `turn`。当 `turn % 50 == 1` 时，普通角色以 `1/2` 概率 `sleepiness.Mod(1)`，以 `1/3` 概率 `hunger.Mod(1)`。因此按长时间平均，约每 100 个角色行动回合困倦增加 1 点，约每 150 个行动回合饥饿增加 1 点。两项增长不会根据工作成功、服务次数或工作效率结算。持有 `ConAwakening` 会阻止困倦增加。
- 通过 `preventRegen` 等检查且耐力未满时，普通 NPC 每回合有 `1/20` 概率恢复 1–5 点。若有足够恢复空间，期望为 `(1+2+3+4+5)/5/20 = 0.15` 点/回合，即每 100 个符合条件的回合平均恢复 15 点。实际恢复受上限截断。工作期间也能恢复。
- `StatsStamina.Mod` 会按元素 1330、1403 修正负向变动。扣除后若耐力为负，调用 `DamageHP(-value, AttackSource.Fatigue)`。P2 若要避免引入疲劳扣血，须处理耐力透支边界。
- P2 的额外消耗要与回合自然变化一起评估。三角木马对 P1 普通服务的原有扣值乘 1.2 仍为 0，需要先定义工作专属基础耐力消耗。

## 睡眠

居民在 `Chara.Tick` 发现当前 AI 已结束或没有目标时，调用 `ChooseNewGoal`。在家园的普通居民此时读取 `TimeTable`。实时场景的 `GoalSleep` 要求同时满足当前时段为 `Sleep` 和 `sleepiness.value > 10`。耐力耗尽没有独立的睡眠触发入口，工作时段也没有以困倦值抢占正在运行的 `AIWork` 的通用分支。

`GoalSleep.Run` 先查找或分配床，有床就尝试走过去。无床时，非牲畜居民尝试前往公共区域，随后由该目标施加 `ConSleep`。`ConSleep` 会消耗行动回合。其专门的每回合耐力恢复 `1–2` 点和睡眠倒计时，在 `GoalSleep` 且仍为 `Sleep` 时段时会跳过，离开该时段后才走这一分支。通用 NPC 耐力恢复由 `TickConditions` 单独处理。`ConSleep.OnRemoved` 将非玩家角色的 `sleepiness` 设为 `0`。

回访地图时，`Zone.Simulate` 重选当前时刻的目标并运行 `OnSimulatePosition`。此时 `isSimulating` 允许 `Sleep` 时段忽略 `>10` 门槛。`GoalSleep.OnSimulatePosition` 直接施加睡眠并定位到床或公共区域。

## 进食与共享容器

普通居民的 `AI_Idle.Run` 每次执行到检查点时掷 `1/100` 概率，玩家队伍成员为 `1/10`。通过后要求 `hunger.GetPhase() >= 3`，本版本即原始值 **`>=40`**。时间表的 `Eat` 时段会选 `GoalIdle`，由同一套随机检查觅食。基础 `AIWork.Run` 开头会运行 `DoIdle(100)`，部分工作本身也包含 `AI_Idle`，因此这些空闲阶段允许进餐。正在运行的专用工作子动作没有一套饥饿达到阈值就立即抢占的通用规则。

1. `Chara.FindBestFoodToEat()` 先查居民可访问的背包物品，按近期食用次数和食物元素评分。`CanEat(..., shouldEat: true)` 要求食物属于 `TraitFoodPrepared`，并排除重要物品和角色不适用的料理。
2. 找不到时，身处玩家势力区域的玩家势力 NPC 通过 `FactionBranch.GetMeal` 查找已安装的共享容器。容器须未上锁且无 NPC 所有权，并设为 `Shared`。背包满时会跳过取餐。`Zone.TryGetThingFromSharedContainer` 遍历容器并返回首个合格物品，取餐路径没有距离、视线或寻路检查。
3. `GetMeal` 通过 `Split(1)` 取一份，`AI_Idle` 立即调用 `owner.Pick(thing)`。正常路径直接转入背包，无须走到容器旁。多个叠放时，分堆就减少容器数量。单件时转移该物品本身。
4. 实时地图随后运行 `AI_Eat`。可移动、非队伍、非牲畜的家园居民会尝试前往可用的 `TraitSpotDining` 就餐点。吃完调用 `FoodEffect.Proc`，减少饥饿并消耗一份，或减少可留余量食品的剩余营养。背包与共享容器均无餐食时，普通家园居民继续走 Idle 的其余逻辑。

**每餐减少的饥饿值。** `FoodEffect.Proc` 先取 `N = clamp(food.Evalue(10), 0, 10000)`，再应用特殊饮食和腐败修正。对非队伍居民，令 `E(i)` 为该角色的 `Evalue(i)`，实际请求减少量为 `max(1, floor(2 × N × (100 + 10 × E(1235)) / (100 + 10 × E(1234) + 15 × E(1236))))`。饥饿值最低为 0。普通居民无相关修正时，营养 10 的正常餐食可将饥饿从 40 降至 20。饥饿阶段达到 3 时的 1.1 倍系数用于 `ProcNutrition` 的营养收益，饱腹计算单独使用 N。

**离线取餐**由 `FactionBranch.OnSimulateHour` 处理。对 `!date.IsRealTime` 下非队伍、在地图上存活且 `!noMove` 的默认居民，每小时以 `2/3` 概率执行 `hunger.Mod(1)`，随后检查是否已到 `40`。达到后直接从共享容器取餐并执行 `FoodEffect.Proc`，不检查居民背包。无可用餐食时直接 `hunger.Mod(-50)`，最低为 `0`。这段逻辑只检查 `noMove`，未检查 `isRestrained`。只设置拘束标记的设备不会因此自动禁用模拟取餐。

## 工作收益

| 结算路径 | 原版依据 | 三项状态的影响 |
| --- | --- | --- |
| 家园小时汇总 | `FactionBranch.OnSimulateHour → Chara.TickWork → Chara.PerformWork`。实时小时推进和离线补算均使用此路径。`Work`/`Free` 时段读取已有 `WorkSession`，按 `source.resources` 和 `session.efficiency` 累计 `WorkSummary`。会话效率来自工作目标家具、区域，或默认 `80` | 公式与工作准入均无三项读数。只要满足时段、会话及居民资格，居民正在吃饭或睡觉仍可获得小时汇总。人口超限可通过 `starveChance` 随机跳过工作小时，概率来自超出人口量 |
| 家园每日物品产出 | 05:00 调用 `FactionBranch.DailyOutcome`，遍历在地图上的非队伍居民的工作和爱好。物品数量由 `source.things` 的基数、`Hobby.GetEfficiency` 和 `GetProductBonus` 决定。效率读取工作地点、床、技能、好感及家园加成等 | 公式不读三项数值，也不按工作完成次数、当前 AI 或 `WorkSummary.progress` 折算日产量 |
| 地图上的实际动作产物 | 例如 `AI_Fish` 成功时产生鱼，随后结算耐力消耗 | 睡眠消耗行动回合，进餐占用 Idle 子行为时间，因此可能减少同一段实时时间里完成的工作动作。耐力透支造成的伤害或死亡也可能影响后续工作可用性。`Chara.RefreshSpeed` 的三项阶段减速都在 `IsPC` 分支，普通 NPC 居民不受该减速 |

`Hobby.GetEfficiency` 还用于 `Chara.RefreshWorkElements` 中部分家园工作元素的贡献计算，同样无三项状态项。`TickConditions` 会把饥饿和耐力用于一个独立的 `happiness` 字段，工作效率与产品加成公式均不读取该字段。

## P2 可复用范围

- `GoalSleep` 已包含找床、前往和添加睡眠状态。若风俗业工作要在服务完成后立即根据疲劳或困倦离岗，需要在该工作的调度或结算后显式切换目标。
- `FindBestFoodToEat`、`GetMeal`、`AI_Eat` 已覆盖筛选、拆分、就餐点和食物消耗。若设计要求实际走到食品容器，需在取餐前增加对选中容器的寻路。若拘束同时禁止取餐和睡眠，需检查拘束状态，覆盖原地进食与离线进食入口。
- 三项状态对奥伦收入的影响应接入 `风俗业` 自己的结算。原版从工作 AI 切到休息，不会自动为家园小时汇总或每日物品扣减。

关联 [P2 状态与道具设计 §2.2](<../.docs/P2·状态与道具 设计.md>)、[原版居民工作调研](resident-feel-work.md)和[拘束设备调研](restraint-devices.md)。
