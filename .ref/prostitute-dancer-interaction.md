# 娼妇与舞者的付费互动机制考察

## 考察范围与版本

依据本机 Elin Stable `0.23.362.1`（EA 23.362 Patch 1，2026-11-24 构建）随附程序集/资源及 Elin MCP Stable `23.362.1` 索引核查。这里记录从 NPC 对话菜单发起的付费互动，以及该调用创建的 `AI_Fuck` 行为。中文显示文本取自本机 `_Lang_Chinese` 资源。

## NPC 资格与菜单

| NPC 数据 ID | Trait | `CanWhore` |
| --- | --- | --- |
| `prostitute` | `TraitBitch` | `true` |
| `dancer` | `TraitBitchDancer` | `true` |

`DramaCustomSequence.Build(Chara c)` 先计算 `flag2 = c.bio.IsUnderAge(c) || EClass.pc.bio.IsUnderAge(EClass.pc)`。任一方年龄不足 18 岁，购买菜单使用 `daBirdBuy`，简中显示“一起去观鸟吧”；否则使用 `daTailBuy`，显示“去昏暗的角落”。年龄来自 `Biography.IsUnderAge`，规则为 `GetAge(c) < 18`。这是对话选项的文本选择条件，不代表互动过程中另有不同 AI 类型。

满足 `c.trait.CanWhore` 时，对话选项指向 `_whore`。正常 NPC 对话中，`_whore` 会先算出金额、设置 `GameLang.refDrama1`，再显示 `bird3` 或 `tail3` 询问确认。玩家确认后，若钱不足则显示 `nomoney` 并返回对话默认步骤；钱足够则播放 `SE.Pay()`，扣除费用，显示 `bird2` 或 `tail2`，并执行 `EClass.pc.SetAI(new AI_Fuck { target = c })`。

新建 AI 时只设置 `target`。`variation` 与 `sell` 均未赋值，因此取默认值 `Variation.Normal` 与 `false`。`Variation.Bitch` 是另一个枚举成员，不能因为 NPC Trait 名为 `Bitch` 就认为这条菜单事件使用该变体。

## 金额计算与交付

`CalcMoney.Whore(seller, buyer)` 使用以下公式，所有计算为整数运算。

```text
财富系数 = buyer.IsWealthy ? 2 : 1
卖方报价 = max(seller.CHA × 6, 20) × 财富系数
买方上限 = max(buyer.CHA × 12, 20) × 财富系数
成交价 = min(卖方报价, 买方上限)
```

`IsWealthy` 在 NPC 的 `source.works` 或 `source.hobbies` 包含 `Rich` 时为真。公式两侧都使用买方的财富状态。对话入口的 seller 是被交谈 NPC，buyer 是玩家，因此预付金额从玩家货币余额中一次扣除。该菜单不根据 NPC 手头的钱降低价格，也不做讨价还价。

确认后费用不足不会扣款或开始 AI。余额足够时先扣款再设置 AI。该入口创建的行为以玩家为 owner，完成阶段对应 `chara = owner = EClass.pc`。`AI_Fuck.Finish` 的额外 NPC 间结算分支要求 `chara != EClass.pc`，所以本流程不会在完成时二次付款，也不会把收入交给 NPC。此处可见的 `tail_pay` 与 `tail_nomoney` 是其他 NPC 买卖双方结算路径所用台词，不是玩家菜单预付之后的完成结算。

## AI 行为推进与游戏表现

`AI_Fuck.Run` 将 owner 移动到目标相邻格，距离为 1，然后建立 `fuck_start` 台词并开始行为。普通变体 `maxProgress = 25`，循环进度为 0 到 24。目标失去当前区域存活状态或与 owner 距离超过 3 时，失败条件会中止行为。普通变体的 `CancelOnAggro` 与 `CancelWhenDamaged` 为真，受击或敌对事件可打断行动。该代码没有在常规娼妇/舞者流程中主动对目标调用 `DamageHP`。

每轮表现如下。

| 触发条件 | 调用 | 表现与概率 |
| --- | --- | --- |
| 每轮 | `LookAt` | 双方相互转向 |
| `i % 4 == 0` | owner 播放 `AnimeID.Attack` | 玩家角色作为 owner 播放攻击动作 |
| `i % 4 == 0` | owner `Talk("tail")` | `rnd(3) == 0` 时出现，约 1/3 |
| `i % 4 == 2` | target 播放 `AnimeID.Shiver` | 目标播放颤抖动作 |
| `i % 4 == 2` | target `Talk("tailed")` | `rnd(3) == 0` 时出现，约 1/3 |
| 每轮 | `PlayEffect("love2")` | 未满足元素条件时约 20% 概率；owner 或 target 任一拥有元素 1216 时必触发。触发后随机显示在双方之一 |
| 每轮 | 目标 `ConWait(50, force: true)` | `rnd(3) == 0` 时施加，持续参数为 50 |

不满足元素 1216 时，`love2` 的判定为 `20 > rnd(100)`。拥有元素 1216 时判定值为 100，效果每轮触发。元素 1216 在本机简中元素表中名为“月光眷属”。

`AI_Fuck.Run` 在 25 轮结束后调用 `Finish()`。若参与者已死亡，Finish 直接返回。被中断时不会由此调用正常完成结算。

## 完成结算、状态与伤害

对本流程的 `Variation.Normal`，Finish 进入通用完成分支。玩家与目标双方都会移除 `ConDrunk`，并分别获得下列元素经验。

| 元素 ID | 名称 | 双方各获得 |
| --- | --- | ---: |
| 77 | CHA（魅力） | 250 |
| 71 | END（耐力） | 250 |
| 75 | WIL（意志） | 250 |

对双方分别进行疾病判定。没有元素 1216 时，`rnd(15) == 0` 会施加 `ConDisease(200)`，即每人独立约 1/15；拥有元素 1216 的角色免除此项判定。疾病持续参数为 200。

目标若没有元素 1216，还会单独接受两项判定。`rnd(5) == 0` 时施加 `ConParalyze(500)`，约 1/5，持续参数为 500。`rnd(3) == 0` 时施加 `ConInsane(100 + rnd(100))`，约 1/3，持续参数为 100 至 199。两项分别抽取，可能都不发生，也可能同时发生。玩家不会进入这两项目标侧判定。

这条普通互动的源码没有直接扣除任何一方 HP。疾病、麻痹与疯狂属于行为完成时的状态效果。受击导致行动取消时产生的 HP 损失来自造成该次受击的外部战斗行为。

## 好感变化

Finish 最初以 1/2 概率将结果标记为正向。随后目标对玩家执行 `ModAffinity`，正向增加 10，负向减少 5。

若目标当前好感阶段允许同睡（`Affinity.CanSleepBeside()` 默认要求至少达到 `Stage.Fond`），且随机分支未先判为正向，则对玩家这一条件使用 `rnd(10) != 0`，仍有 9/10 的概率改为正向。因此，在不考虑调试开关且目标已达到该好感阶段时，最终约 95% 为 +10、5% 为 -5；未达到时为 50% 为 +10、50% 为 -5。

`IsSacredLovemaking` 对本行为可能为真，例如目标已婚时。但其将 `flag` 强制改为正向的代码位于 `chara != EClass.pc` 的 NPC 结算分支内。本流程的 `chara` 是玩家，因此这段强制正向逻辑不会执行。结尾仍可能调用 `chara.Say("tender_hug", chara, chara2)`。

若至少一方属于玩家队伍（`IsPCParty`），双方各消耗随机耐力，计算式分别为 `-5 - rnd(stamina.max / 10 + 1)` 与 `-5 - rnd(stamina.max / 20 + 1)`。本流程属于此条件。完成后若玩家是任一参与者，增加玩家统计 `kimo` 1。

## 简中对话与用户可见台词

以下内容来自本机 `_Lang_Chinese\Lang\CN`。占位符 `{你}`、`{我}`、`{。}` 由游戏按说话者语境格式化。游戏会从多条随机文本中选择，台词出现还受行动阶段和随机判定控制。

| 资源键 | 简中内容 | 触发位置 |
| --- | --- | --- |
| `daBirdBuy` | 一起去观鸟吧 | 任一方被判定未成年时的购买选项 |
| `daTailBuy` | 去昏暗的角落 | 双方均未被判定未成年时的购买选项 |
| `bird3` | 这样啊{。}，那请先付{我}#1奥伦{。}。 | 未成年分支的确认询问，`#1` 替换为金额 |
| `tail3` | 好啊，先给{我}#1奥伦吧。 | 成年分支的确认询问，`#1` 替换为金额 |
| `nomoney` | 看起来钱不够的样子{。}。 | 玩家确认但余额不足 |
| `bird2` / `tail2` | 要上了{。}！\\n呜嘿嘿。 | 扣款后、开始 AI 前 |
| `tail` | {喂}。／{哇}。／嗅。／摸摸。／哈啊哈啊！／嘿嘿嘿。 | owner 的行动台词池 |
| `tailed` | {喂}！／{哇}！／讨厌。／不可以。／快住手。／不甘心，但是{。}…／哈啊哈啊。／啊啊！／这位客人！／{你}…对不起{。}…／…不要看！ | 目标的行动台词池 |
| `tail_after` | 好棒啊{。}！／太、太厉害了{。}！／已、已经不行了{。}！／太激烈了{。}！／{我}，完败了{。}！ | 完成时由 `chara` 发出。本菜单中 `chara` 是玩家角色 |

`Dialog/dialog.xlsx` 中 NPC 对话池 `bitch` 的简中内容为“啊～啦，{你}真是个好#gender人{。}。让{我}送{你}一夜好梦吧{。}。”，具体由对话 Topic 选择过程决定是否出现。

## 复用时可直接沿用的实现链

```text
DramaCustomSequence.Build
  → Trait.CanWhore 决定是否添加购买选项
  → CalcMoney.Whore(c, EClass.pc)
  → TempTalkTopic(bird/tail + "3") 与 yes2/no2 选择
  → SE.Pay 与 EClass.pc.ModCurrency(-cost)
  → TempTalkTopic(bird/tail + "2")
  → EClass.pc.SetAI(new AI_Fuck { target = c })
  → AI_Fuck.Run 的 25 轮动作/台词/效果
  → AI_Fuck.Finish 的经验、状态、好感与统计结算
```

创建自定义事件时需要明确 `AI_Fuck.variation` 是否继续使用默认 `Normal`。当前原版购买菜单没有设置它，也没有设置 `sell`。

## 本地实现与资源位置

- `DramaCustomSequence.Build`，菜单、年龄文本分支及 `_whore` 事件，`Elin/DramaCustomSequence.cs`。
- `CalcMoney.Whore`，`Elin/CalcMoney.cs`。
- `TraitBitch.CanWhore` 与 `TraitBitchDancer.CanWhore`，对应 Trait 源文件。
- `Biography.IsUnderAge` 与 `Biography.GetAge`，`Elin/Biography.cs`。
- `AI_Fuck.Variation`、`AI_Fuck.Run`、`AI_Fuck.Finish`、`AI_Fuck.IsSacredLovemaking`，`Elin/AI_Fuck.cs`。
- `Affinity.CanSleepBeside`，`Elin/Affinity.cs`。
- 简中购买选项，`Package\_Lang_Chinese\Lang\CN\Game\General.xlsx`。
- 简中互动与付费文本，`Package\_Lang_Chinese\Lang\CN\Dialog\dialog.xlsx`。
- 简中行为台词池，`Package\_Lang_Chinese\Lang\CN\Data\chara_talk.xlsx`。
- 简中元素名称，`Package\_Lang_Chinese\Lang\CN\Game\Element.xlsx`。

