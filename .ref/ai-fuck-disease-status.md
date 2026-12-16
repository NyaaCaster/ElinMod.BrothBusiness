# AI_Fuck 结算疾病与精神状态判定考察

## 版本与范围

目标游戏为 Stable `0.23.362.1`（EA 23.362 Patch 1，构建日期 2026-11-24）。本机版本与 Elin MCP Stable 源码索引一致。

本文记录 `AI_Fuck` 完成时的疾病与精神状态判定，并给出 P2 安全套跳过本次 `ConDisease` 判定的接入点。

需求依据为 [P2·状态与道具 设计.md](../.docs/P2·状态与道具%20设计.md) 的 2.2 与 2.3 节。原版娼妇／舞者菜单创建 `Variation.Normal` 行为，Mod P1 的风俗业服务也明确创建 `Variation.Normal`、`sell=true` 的行为。

## Normal 结算调用链

`AI_Fuck.Run` 在循环正常结束后调用 `Finish()`。`Finish` 在双方存活时，按 `variation` 进入 `FuckType.fuck` 的状态结算。行为被打断而未调用正常 `Finish` 时，不会经过这里的正常结算判定。

角色结算位置受 `sell` 影响：

| 字段 | `sell=false` | `sell=true` |
| --- | --- | --- |
| `chara` | owner | target |
| `chara2` | target | owner |
| `chara3` | 上述双方，循环分别处理 | 上述双方，循环分别处理 |

普通菜单调用未设置 `sell`，所以默认为 `false`，目标 NPC 是 `chara2`。P1 风俗业调用设置 `sell=true`，工作居民是 `chara2`，来访者是 `chara`。

### Normal 变体的判定顺序

`Variation.Normal` 进入状态结算的通用分支，处理顺序如下。

1. 对 `chara`、`chara2` 各运行一次疾病判定。每一方分别抽取 `EClass.rnd(15) == 0`。抽中且该角色没有元素 1216 时，调用 `AddCondition<ConDisease>(200)`。因此双方的疾病抽取互相独立，且每人基础概率为 1/15。
2. 对 `chara2` 另做麻痹判定。没有元素 1216 时，`EClass.rnd(5) == 0` 会调用 `AddCondition<ConParalyze>(500)`，基础概率为 1/5。
3. 仍在 `chara2` 没有元素 1216 的条件下，另做疯狂判定。`EClass.rnd(3) == 0` 会调用 `AddCondition<ConInsane>(100 + EClass.rnd(100))`，基础概率为 1/3，传入值为 100 至 199。

因此普通菜单互动的疾病判定覆盖双方，麻痹与疯狂只针对目标 NPC。P1 风俗业的 `sell=true` 会令工作居民承担 `chara2` 角色，该 NPC 接受疾病判定并接受额外的麻痹与疯狂判定，访客只接受疾病判定。

元素 1216（月光眷属）在结算中有两处独立检查。疾病分支先抽取 `rnd(15)`，抽中后才检查当前角色的元素 1216。持有该元素的角色仍消耗这次随机抽取，但不会获得本次 `ConDisease`。麻痹和疯狂的分支则先检查 `chara2` 的元素 1216，持有者直接跳过两次抽取。

## 条件的实际应用

以上概率描述的是源码是否尝试添加状态。调用为 `AddCondition<T>(power)`，未传 `force=true`。随后游戏的通用状态系统会处理否定元素、抗性、减益防御、实际时长计算、现有同类状态及其他状态互斥规则。因此通过随机判定不保证状态一定成功添加。

三个传入值为 `ConDisease(200)`、`ConParalyze(500)`、`ConInsane(100–199)`。它们先作为 Condition 的 power 输入，再由 `BaseCondition.EvaluateTurn` 根据状态数据中的时长曲线转换为最终持续值，不能直接把传入值当成固定回合数。

`ConInsane` 生效后，其 `Tick` 还有独立后续效果。每次 Tick 分别有 1/5 概率尝试添加 `ConConfuse`、`ConDim` 和 `ConFear`，并按疯狂状态自己的剩余值递减。这些后续状态不是 `AI_Fuck.Finish` 的随机判定块，只有在疯狂成功添加后才可能由该状态后续触发。

## 变体边界

P2 风俗业服务当前使用 `Variation.Normal`。其他变体有不同的结算状态分支，不能假定它们等同于普通服务。

| 变体 | `Finish` 状态结算差异 |
| --- | --- |
| `Normal`、`Bitch`、`Succubus`、`NTR` | 进入通用状态分支，含双方疾病判定与 `chara2` 麻痹、疯狂判定。各变体另有其他专属行为 |
| `Bloodsuck`、`Slime` | 进入专属分支，对 `chara2` 分别做混乱、眩晕、麻痹各 1/2 及疯狂 1/10 判定，不走双方 `ConDisease` 与普通目标侧判定块 |
| `MotherMilk` | 此状态结算块不添加上述疾病、麻痹或疯狂状态 |
| `FuckType.tame` | 进入独立刷毛结算，不走性交类型的状态分支 |

本次 P2 改造范围按风俗业实际构造的 `Variation.Normal` 服务定义。若将来把状态跳过扩展到其他变体，需要重新梳理其专属状态路径，包括 `ConBleed` 等结算后状态。

## P2 安全套的接入流程

按本轮确认的疾病处理范围，安全套跳过本次服务双方的 `ConDisease` 判定。麻痹和疯狂是独立的状态分支，沿用原版判定。既有疾病由原版状态系统继续处理。避孕药沿用原版疾病判定。

1. 在 P2 服务行为实际开始时消耗道具，安全套优先于避孕药。仅在成功消耗一个安全套后，在当前 `ServiceSession` 记录本次跳过疾病的标记。P1 已通过 `BrothelServiceSessions.TryGet(action, out session)` 按 `AI_Fuck` 实例关联会话。
2. 在 `AI_Fuck.Finish` 的疾病循环内，定位 `rnd(15)`、针对当前参与者的 `HasElement(1216)`、`AddCondition<ConDisease>(200)` 组成的分支。在 `rnd(15)` 之前检查当前实例是否为带安全套标记的 `Variation.Normal` 服务。命中时，跳到该分支原有的跳过目标，也就是本轮第一条 `ModExp` 的位置。循环对双方各执行一次，两人都跳过自己的疾病抽取。
3. 其余流程沿用原版。疾病前的 `RemoveCondition<ConDrunk>`、疾病后的经验计算和独立的 `ConParalyze`／`ConInsane` 分支照常执行。元素 1216 的原版判定也保留在原位置。该元素还参与 `Run` 的表现与 `Finish` 的潜力经验逻辑，因此使用会话标记表达道具效果。
4. 完成或中止时沿用原有的会话清理。安全套在行为开始时消耗一次，完成判定只是读取该次行为的标记。

### Harmony 补丁定位

本机 `Elin.dll` 的 `AI_Fuck.Finish` 中，疾病分支的两条原版跳转共用同一个目标。以该调用链定位唯一的疾病分支，复用其跳转目标，并保留指令上的标签与异常块元数据。IL 偏移和局部变量编号只用于核对本机版本。

| 本机 IL 位置 | 指令用途 |
| --- | --- |
| `IL_00ef` | 加载疾病随机上限 15 |
| `IL_00f6` | 疾病抽取未命中时跳到 `IL_0115` |
| `IL_0105` | 有元素 1216 时跳到 `IL_0115` |
| `IL_010f` | 调用 `Chara.AddCondition<ConDisease>(int, bool)`，输入 200、`force=false` |
| `IL_0115` | 继续当前参与者的经验结算 |
| `IL_014a` 起 | 循环结束后进入 `chara2` 的独立状态判定 |

若在其他版本无法唯一定位该分支，保留原始方法并记录补丁未应用。P1 的 `BrothelFinishPatch` 已有会话校验、结算及清理入口，疾病处理可以和现有结算共用同一份会话数据。源码和 IL 已核对，P2 补丁与游戏内验收尚未执行。

### 开发验收

| 场景 | 预期结果 |
| --- | --- |
| 本次服务消耗安全套 | 双方各自的疾病分支均跳过，工作居民仍进入原版目标侧状态分支 |
| 本次服务消耗避孕药或无道具 | 继续按各角色的元素条件和原版概率判定疾病 |
| 普通菜单或其他未注册的行为 | 保留原版疾病分支 |
| 角色已有疾病 | 安全套效果不清除现有状态 |
| 会话中止或下一次服务 | 本次标记随会话清理，后续行为依据自己的道具消耗重新判断 |

## 关键源码符号

| 符号 | 用途 |
| --- | --- |
| `AI_Fuck.Run` | 完成进度后调用 `Finish` |
| `AI_Fuck.Finish` | 按 variation 执行行为完成后的疾病和精神状态判定 |
| `Chara.AddCondition<T>` | 创建并尝试添加状态的通用入口 |
| `Chara.AddCondition(Condition, Chara, bool)` | 处理抗性、否定条件、持续时长、现有状态及状态添加 |
| `BaseCondition.EvaluateTurn` | 按 SourceStat 时长数据计算实际状态持续值 |
| `ConInsane.Tick` | 疯狂状态后续添加混乱、眩晕和恐惧的判定 |
| `BrothelServiceAction` | Mod P1 为风俗业服务建立的 AI_Fuck 子类 |
| `BrothelServiceSessions` | Mod P1 按 AI 实例保存服务上下文 |
| `BrothelFinishPatch` | Mod P1 在 `AI_Fuck.Finish` 处处理结算会话 |

## 本地参考

- Stable 索引的 `Elin/AI_Fuck.cs` 第 87–312 行与第 314–653 行，以及本机 `Elin_Data/Managed/Elin.dll` 的 `AI_Fuck.Finish` IL。
- `Chara.cs` 中的 `AddCondition` 重载。
- `BaseCondition.cs` 中的 `EvaluateTurn`。
- `ConInsane.cs` 中的 `Tick`。
- Mod P1 的 `package/Script/BrothelWorkAI.cs` 与 `package/Script/BrothelBusinessSettlement.cs`。
- P2 当前设计，`.docs/P2·状态与道具 设计.md` 的 2.2 与 2.3 节。
- Harmony 官方文档 [Transpiler Codes](https://harmony.pardeike.net/articles/patching-transpiler-codes.html)，指令标签与异常块的处理。
