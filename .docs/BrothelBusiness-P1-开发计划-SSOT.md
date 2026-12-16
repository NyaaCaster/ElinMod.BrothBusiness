# BrothelBusiness P1 开发计划（SSOT）

## 文档状态

- 状态：开发基线已定，可按本文执行。
- 适用范围：BrothelBusiness 的 P1 功能。
- 目标游戏：Elin Stable `0.23.362.1`（EA 23.362 Patch 1）。
- 工作区 Mod 路径：`G:\game\ElinModDev\mods\BrothelBusiness`。
- 本文是 P1 实现决策的唯一事实来源。若实现中发现目标游戏版本与本文依据不同，先暂停受影响的工作包，核对目标版本后更新本文再继续。
- P2 仅列入边界，不在本阶段实现。

## 1. P1 交付目标

在玩家家园中新增居民工作「风俗业」、风俗店区域立牌、政策「风俗店许可证」及其计划书。风俗业居民在指定区域接待符合条件的访客。每次正常完成的 `AI_Fuck` 作为一笔服务成交，金额计入家园商店营业收入，并给居民和家园储物产生对应产出。玩家从风俗业居民对话菜单发起的 `CanWhore` 行为继续使用原版独立流程，不受风俗店许可证影响。

P1 必须交付：

1. 可加载的 Mod 工程和包元数据。
2. 新工作、新政策、新计划书、新立牌及默认可用配方。
3. 专属工作 AI、区域访客筛选、原版互动动作、价格与入账处理。
4. 实时产出与离线日模拟产出。
5. 简体中文、英语、日语名称和政策说明。
6. 按第 10 节逐项完成的游戏内验证记录。

## 2. 开发依据与复用决定

以以下现有考察文档和本机版本源码为实现依据：

- [食品店许可证机制考察](../.ref/food-shop-license.md)
- [娼妇与舞者付费互动机制考察](../.ref/prostitute-dancer-interaction.md)
- [居民工作“爽一爽”机制考察](../.ref/resident-feel-work.md)
- [钓鱼点立牌考察](../.ref/fishing-sign.md)

复用原版 `SourceHobby` 工作池、`WorkSession`、工作效率和居民工作元素刷新；以 `license_food` 的 SourceElement 与 `book_plan` 计划书流程为政策模板；以 `sign` 原型、`factory_sign` 工坊和立牌覆盖格为新立牌模板；以 `AI_Fuck` 的 Normal 变体承担互动推进、动作、台词、特效、好感与状态结算。

明确不复用的路径：互动服务价格不走 `Card.GetPrice`。该方法面向 Card/Thing 的物品价格。`AI_Fuck.Finish` 的 NPC 买卖金额来自 `CalcMoney.Whore(seller, buyer)`，营业入账必须在该服务结算链上实现。玩家对话中的原版购买菜单保持原价和原版付款流程。

## 3. 已定产品与规则

### 3.1 名称、别名和数据 ID

| 内容 | ID | 系统别名 | 英文名 | 日文名 | 简中名 |
|---|---:|---|---|---|---|
| 居民工作 | `990001` | `Whore` | `Whore` | `風俗営業` | `风俗业` |
| 政策元素 | `990002` | `license_brothel` | `Brothel License` | `風俗店ライセンス` | `风俗店许可证` |
| 立牌物品与配方 | `990003`（SourceThing 的字符串 `id`） | —（SourceThing 没有独立 alias 列） | `Brothel Sign` | `風俗店の立札` | `风俗店立牌` |

三个值均为本 Mod 保留标识。工作和政策使用整数 ID；立牌使用 SourceThing 的字符串 `id`，值为 `"990003"`。SourceThing 不定义独立 alias 列，因此代码通过物品 ID 与 `workTag=brothel` 定位，不使用 `sign_brothel` 作为游戏源表别名。实现前扫描本机游戏包和当前工作区所有 Mod 源表确认没有重复；发现重复时，整体迁移到未占用的 `990xxx` 值，并先更新本文。所有交叉引用只引用本表中的 ID。Mod 包 ID 使用项目自己的稳定唯一字符串，不以数据 ID 代替包 ID。

### 3.2 工作数据

新增一条 `SourceHobby` 行，数据基线如下：

| 字段 | 决定值 |
|---|---|
| `id` / `alias` / `type` | `990001` / `Whore` / `Work` |
| `ai` | `Whore`，由 Mod 的 `Hobby.GetAI` Harmony Postfix 为此 ID 构造 `AIWork_Whore` |
| `talk` | `farm`，沿用原版工作台词池 |
| `destTrait` | 空 |
| `workTag` | `brothel`，与立牌 `workTag` 完全一致 |
| `resources` | `[0,0,0]`，货币只由实际服务和日模拟服务写入营业账本 |
| `things` | 空数组，不触发原版 Feel 式额外日结物品，避免重复发奶蛋 |
| `elements` | `[2201,20]`，沿用 Feel 的自然发电工作元素贡献 |
| `skill` | `magicDevice`，沿用 Feel 的工作技能成长与效率技能 |
| `modifiers` / `randomRange` / `tax` | 分别沿用 Feel 的 `nature` / `50` / `160` |

`type=Work` 使工作进入通用工作池。居民实际工作由 `Chara.ListWorks()` 返回的实例工作列表决定，初始 Source.works 配置和原版随机工作分配均可获得该工作。P1 不会自动把全体居民现有工作替换成风俗业，也不新增居民角色。

工作效率、技能成长和自然发电沿用 Feel 的原版口径。新工作不把奶或蛋物品设置为发电来源。P2 的额外体力消耗、受伤与避孕逻辑不加入工作 AI；Normal `AI_Fuck` 自身原版完成结算带来的体力、好感及状态效果保留。

### 3.3 立牌与区域

新增物品以 `sign` 为原型，使用 `TraitSpot` 派生的 Mod Trait `TraitSpotBrothel`，覆盖半径沿用钓鱼立牌的 4 格、房间使用规则和格子高亮路径。由于 `Card.ApplyTrait` 会自动为 SourceThing 的 `trait` 字段添加 `Trait` 前缀，Thing 行必须填写 `SpotBrothel`，由类型注册路径解析为 `TraitSpotBrothel`。Thing 行使用独立完整数据行，以便写入 `workTag=brothel`。渲染沿用原版 `obj_S` 图集的 3102 号图块，与钓鱼点立牌使用相同外观。Thing 行直接引用原版图块，不复制整张共享图集到 Mod 目录，避免替换全局贴图。

工作 AI 仅通过 `workTag=brothel` 找风俗店立牌，不以 `SpotFish` 作为新工作的目标 Trait。工作可选格必须同时满足：属于立牌计算出的覆盖格、与立牌同一房间（若立牌位于房间）、有地板、无方块、未 blocked、可达。找不到合格格时本轮不开始服务，不使用原版“首个候选格”回退。

立牌配方加入 `factory_sign`，材料为原木 1，等级 4，`recipeKey=["*"]`，默认配方可见并由打开立牌工坊的原版配方发现流程加入已知配方。无需配方书或商店解锁。该配方仅以立牌工坊为加工位置。

### 3.4 访客选择和互动启动

由员工的 `AIWork_Whore` 扫描该立牌覆盖区内现存访客并发起服务。P1 不另写访客寻路或全地图强制招客 AI。访客进入家园和区域的移动使用游戏既有访客行为；员工负责在服务区内寻找顾客。

访客必须同时符合以下条件：

- 存活、在当前地图，且由原版 `Biography.IsUnderAge` 判定年满 18 岁。居民员工和访客均须成年。
- 访客须为原版 FactionMemberType.Guest，且非玩家本人或玩家队伍成员。
- 不是当前玩家家园的居民或该工作员工。
- 位于风俗店立牌当前有效覆盖格内，且不在其他 AI 行为中。
- 对玩家家园非敌对，不在战斗中，当前 AI 的 `Current.IsIdle` 为 true，且没有被 Mod 的其他服务预约。

居民对话菜单通过 `TraitChara.CanWhore` Harmony Postfix 接入：当玩家与 Trait owner 对应居民均年满 18 岁，且居民的 `ListWorks()` 包含工作 ID `990001` 时，将结果设为 `true`；其他角色保留原值。原版 `DramaCustomSequence.Build` 继续决定年龄分支、选项文本、付费确认、取消和玩家发起的普通 `AI_Fuck`。此菜单流程不登记风俗店服务会话，政策与营业入账均不影响它。

每名员工每次只接待一名访客。选择多个访客时，从符合条件者中随机选择。员工 AI 以员工为 `AI_Fuck.owner`，访客为 `target`，使用 `Variation.Normal` 并设置 `sell=true`，使原版结算把访客识别为买方、员工识别为卖方。两个参与者必须继续通过 `AI_Fuck` 的原版存活、距离和取消检查。

员工或访客未成年、员工不在有效区域、区域没有合格工作格、访客不合格、行为被中断或任一参与者死亡时，不收费、不产出奶蛋、不记服务次数。仅 `AI_Fuck.Finish` 正常执行并且交易金额大于零时，计为一次成功服务。

### 3.5 实时成交价格与收入入账

实际访客价格为：

```text
原价 = CalcMoney.Whore(员工, 访客)
若家园启用 license_brothel：
    最终应付价 = floor(原价 × (1 + 0.05 + 0.005 × √政策有效值))
否则：
    最终应付价 = 原价
```

最终价格在至少 1 奥伦时才建立交易。政策值读取 `EClass.Branch.Evalue(990002)`，并通过 `policies.IsActive(990002)` 检查启用状态。只有被标记为风俗店服务的 `AI_Fuck` 执行该价格增量。许可证不改变玩家与 TraitBitch/TraitBitchDancer 对话时的菜单价格，不影响普通 NPC 间的非 Mod 互动，也不改任何 `Card.GetPrice` 结果。

服务由员工执行且 `sell=true`，在 `AI_Fuck.Finish` 的原版流程中先完成买方扣款和卖方个人资产/津贴入账。Mod 对被标记的服务在 Finish 前记录员工的货币与 `c_allowance`，原版 Finish 后读取卖方实际所得增量，将这笔增量从员工货币/津贴回收，并等额累加到当前家园的 `incomeShop`。买方实际扣款以原版结算结果为准。若卖方所得增量为零，则家园不记收入。该处理不复制或替换 `AI_Fuck.Finish` 的其他原版结算逻辑。

隔离与回收通过 Harmony `AI_Fuck.Finish` Prefix/Postfix 和 Mod 侧的弱引用会话标记实现。`AIWork_Whore` 创建的 `AI_Fuck` 实例登记在 `ConditionalWeakTable<AI_Fuck, ServiceSession>`。Prefix 只对已登记实例开启本次结算上下文；`CalcMoney.Whore` Postfix 仅在此上下文中加许可证乘数；Finish Postfix 仅回收已登记服务的卖方所得并写入 `incomeShop`。所有上下文在 Finalizer 中恢复，避免异常污染后续普通互动。标记仅属于一次 AI 实例，取消或完成后自然失效。

`incomeShop` 复用原版 `FactionBranch.GetDailyIncome` 的家园商店营业金发放与 `statistics.shop` 统计路径。不改访客物品购买交易，不把服务收入直接发给玩家，也不套用旅店和旅游收入的额外税扣。

### 3.6 离线日模拟

模拟只在 `FactionBranch.DailyOutcome(date)` 的 `date.IsRealTime == false` 时补算。实时日不发模拟服务收入，避免已完成的互动与日结重复计费。每名未随队、存在于家园且列有 `Whore` 工作的居民，使用原版 `Hobby.GetEfficiency` 与 `GetProductBonus`：

```text
有效效率 E = max(0, Hobby.GetEfficiency(员工) × GetProductBonus(员工) / 100)
模拟服务次数 N = 3.0 × E / 100
每次模拟基础客价 = min(max(员工.CHA × 6, 20), 120)
模拟日目标收入 = round(N × 每次模拟基础客价 × 已启用政策价格乘数)
```

每日每次 `DailyOutcome` 调用按有效效率 100 计 3 次标准服务；小数服务量直接折算为期望收入并四舍五入到整数。代表访客固定为非富裕、CHA 10，120 奥伦上限由 `CalcMoney.Whore` 的买方报价限制得出。离线模拟不生成临时 NPC。所得金额加到 `incomeShop`，由原版营业收入领取流程发放。原版在 luckyMonth 的 05:00 会调用两次 `DailyOutcome`，本 Mod 每次调用分别结算一个模拟周期，因此该情形的模拟收入与物品也按原版日结机制结算两次。

每次实时成功服务生成 1 份蛋和 1 份奶。离线模拟按 N 生成对应整数份数，小数部分对两种产物分别使用同一个 0–99 随机判定进行随机取整。产物由 `MakeEgg(effect: date.IsRealTime, num: count, addToZone: false)` 和 `MakeMilk(effect: date.IsRealTime, num: count, addToZone: false)` 生成，再调用 `TryPutShared` 放入家园共享储物；共享储物无法接收时沿用原版 `TryPutShared` 的地面掉落回退，不转入工作居民个人背包。新工作行 `things` 留空，避免原版 `DailyOutcome` 再额外按 Feel 的 `_egg,10` 规则产蛋。蛋物品不添加自然发电元素。

### 3.7 政策、政策书和本地化

政策元素以 `license_food` 行为模板，使用：

- `type=Skill`、`group=POLICY`、`category=policy`、`categorySub=economy`。
- `cost=[4]`，升级、启用/关闭、排序及其余未专门指定字段沿用 `license_food`。
- 别名 `license_brothel`，政策有效值由 `PolicyManager.GetValue` 提供，关闭时为 0。
- 计划书使用通用 `book_plan` 和 `TraitBookPlan`。不建立专属计划书源表行；原版 `TraitBookSkill.OnCreate` 从合格政策元素中抽取 ID 并写入实例 `refVal`。新政策按 `chance=1000`、`category=policy`、`cost=[4]` 且不带 `hidden`/`unused` 标签进入同一候选池，因此与食品店许可证同池等概率抽取。沿用 `TraitBookSkill.OnRead` 的玩家身份、玩家势力区域、未学习检查、加入政策列表、子势力升级验证及消耗物品流程。
- 游戏政策管理器平级显示新政策，无专用 UI 窗口。启用成本和操作方式沿用原版 POLICY 管理流程。

英文与日文名称、说明写入 SourceElement 源表对应列。简中内容写入 `LangMod/CN/SourceLocalization.json`，通过本机游戏为新元素导出条目后填写。计划书、工作名和立牌的简中文本按各自源表本地化键导出并填写。不得修改 `_Lang_Chinese` 或 `_Elona` 内置文件。

政策三语说明固定如下：

| 语言 | 说明 |
|---|---|
| 简体中文 | 提高风俗业居民服务收入价格的许可证。 |
| English | A license that increases the service prices of brothel workers. |
| 日本語 | 風俗業に従事する住人のサービス価格を上昇させるライセンス。 |

工作说明留空并沿用原版工作名展示方式。立牌三语说明固定为 `A sign designating the area for brothel workers.`、`風俗業の仕事区域を指定する立札。`、`指定风俗业工作区域的立牌。`。政策书使用通用计划书物品名，不建立自定义书名。

## 4. 实现技术边界

1. 采用本机 Modding Kit C# Script Mod，脚本放在 `mods/BrothelBusiness/package/Script/`，包元数据及资源均位于 `mods/BrothelBusiness/package/`。Modding Kit 的 `EScriptLoader` 遍历已启用包的 `Script/*.cs`，因此脚本必须处于包目录下。包 ID 固定为 `nyaacaster.brothelbusiness`，兼容版本按目标游戏版本填写，不将 Mod 发布版本写入游戏兼容字段。
2. `Hobby.GetAI` 使用 Harmony Postfix，仅对 ID `990001` 返回 Mod 自有 `AIWork_Whore`，其他工作返回值不变。
3. `AIWork_Whore` 复用原版目的地、WorkSession 和等待推进，在 `workTag=brothel` 范围中扫描访客。定时扫描，不使用每帧或每个 AI step 的全图遍历。
4. `TraitChara.CanWhore` 使用 Harmony Postfix 仅对成年人按居民 `ListWorks()` 实际工作列表决定是否追加资格；不改 `DramaCustomSequence.Build` 的菜单步骤和年龄分支。
5. 新 Trait 使用 Modding Kit 的 `ClassCache`/`TypeQualifier` 类型注册路径。Trait 只提供覆盖格、半径和显示；工作查牌依赖 `workTag`，不要求 `AIWork.SetDestination` 通过 Mod 程序集类型名反射解析自定义 `destTrait`。
6. `AI_Fuck` 价格和卖方资产回收按第 3.5 节的会话标记方案隔离。普通 `CanWhore` 菜单所创建的 AI 不登记服务会话。
7. 离线收入和产物通过 `FactionBranch.DailyOutcome` Postfix 添加，不覆盖原版整段日结方法。Postfix 只处理 `date.IsRealTime == false` 的风俗业居民。
8. Harmony 补丁使用唯一 ID、明确目标方法和失败日志。所有 P1 补丁作为一个完整加载单元，任一必需补丁初始化失败时撤销本包补丁与类型注册，记录错误并抛出，防止工作、价格和账本链路部分启用。
9. 配方复用 `recipeKey=["*"]` 的原版自动发现路径，不创建第二套配方学习逻辑。
10. P1 不新增自定义政策 UI，不修改原版全局语言表，不实现强制访客寻路。

## 5. 开发顺序与依赖

| 顺序 | 工作包 | 依赖 | 输出 |
|---:|---|---|---|
| 0 | ID 与版本复核 | 无 | 确认三个数据 ID、包 ID、版本兼容字段及游戏版本 |
| 1 | Mod 脚手架与加载入口 | 0 | 可加载的 C# Script Mod、`package.xml`、Harmony 初始化/卸载 |
| 2 | 数据与资源 | 0、1 | SourceHobby、SourceElement、SourceThing、渲染资源、EN/JP/CN 本地化 |
| 3 | 政策管理和计划书 | 2 | 政策平级显示、学习、加入政策列表、启用/关闭、政策值读取 |
| 4 | 立牌、区域与配方 | 2 | 立牌可生成、安装、显示覆盖格、工坊直接制作 |
| 5 | 居民工作调度 | 2、4 | 工作进入随机池，配置居民能领取工作，专属 AI 找牌与停留在有效区域 |
| 6 | 居民对话、区域访客与 AI_Fuck | 5 | CanWhore 菜单资格、合格访客筛选、Normal AI_Fuck，取消和死亡边界 |
| 7 | 价格和实时营业入账 | 3、6 | 基础报价、政策增量、资产回收、incomeShop 及店铺统计 |
| 8 | 每次互动奶蛋产出 | 6 | 正常完成各产 1 蛋、1 奶，正确存入共享储物 |
| 9 | 离线日模拟 | 3、5、7、8 | 非实时 DailyOutcome 计算模拟次数、收入及奶蛋 |
| 10 | 整合验证与修复 | 1–9 | 本文第 10 节验证项通过，更新开发记录 |

工作包 3 和 4 可以在工作包 2 完成后并行实现。工作包 7、8 依赖 AI_Fuck 会话标记和正常完成入口。工作包 9 必须最后接入，避免实时与离线产出规则分叉。

## 6. 各工作包执行说明

### WP0：ID 与版本复核

- 读取安装目录 `version.json`，确认 Stable `0.23.362.1`。
- 扫描本机 `_Elona`、Modding Kit、工作区及已安装 Mod 的 SourceElement、SourceHobby、SourceThing 行，确认 `990001–990003` 无冲突。
- 记录项目包唯一 ID，并保持 `package.xml` `<id>`、C# 插件/脚本 Mod 身份一致。
- 若目标安装版本发生变化，暂停受影响实现并更新本文版本依据。

### WP1：Mod 脚手架

- 使用随包 Modding Kit / 官方模板要求建立脚本 Mod 工程，不在 `.ref` 开发。
- 创建 `package/` 元数据和 `Script/` 入口；建立 Harmony 创建、异常日志和 `UnpatchSelf` 卸载路径。
- 首次构建只确认包能加载、脚本可编译和版本字段可识别，不在此阶段实现业务功能。

### WP2：数据和资源

- 从本机目标版本源表复制表头和原型行，添加本 Mod 行，不修改原版包。
- SourceHobby 行按第 3.2 节固定字段录入。
- SourceElement 行复制 `license_food` 数据，并逐字段比较，仅修改 ID、alias、三语名称/说明及必要的唯一排序值。
- 不创建独立计划书数据行。新政策元素满足 `TraitBookSkill.OnCreate` 的候选条件，通用 `book_plan` 实例由原版流程写入 `refVal=990002`。
- SourceThing 行以 `sign` 为原型，复用原版摆放、材质、图块尺寸和工坊字段，写入唯一 `workTag=brothel`。
- 新立牌复用 `_idRenderData=obj_S` 与 `tiles=[3102]`，不新增独立 Texture 文件。原版图集由游戏资源加载，不在 Mod 中复制或覆盖。

### WP3：政策

- 确认 SourceElement 加载后新政策出现在家园政策管理器，并按 `license_food` 消耗 4 AP、可启用/关闭。
- 验证阅读者限制、玩家势力区域限制、已学习限制、政策加入列表和消耗一本书。
- 验证政策关闭时 `PolicyManager.GetValue(990002)==0`，启用时返回政策有效值。

### WP4：立牌

- 将立牌放入玩家家园，验证 Trait 创建、覆盖格高亮和房间/室外工作格。
- 在立牌工坊确认配方默认可见、材料为原木 1、等级 4，可制作。
- 验证没有合格工作格时居民不把立牌中心或区域外格子误作工作格。

### WP5：工作调度

- 将新工作配置给测试居民，验证居民工作列表中显示风俗业，随机工作池包含该工作。
- 验证工作 AI 仅以 `workTag=brothel` 找立牌；移除或搬走立牌后，本轮停止接待并安全等待。
- 验证原版 Feel 的技能经验、工作效率、工作元素刷新继续生效，且新工作不触发原版 `_egg,10` 日结产出。

### WP6：访客与 AI_Fuck

- 对 `TraitChara.CanWhore` 加 Postfix，仅对 `ListWorks()` 包含工作 ID `990001` 且成年的居民追加返回 `true`，由原版对话构建器处理成人选项、价格确认和付款流程。
- 在工作区域放入或等待一个符合筛选的非队伍访客，确认员工接待且访客为 `AI_Fuck.target`。
- 验证 `Variation.Normal`、`sell=true`、参与者动画/台词/特效、完成好感/状态和取消条件沿用原版行为。
- 分别验证访客忙碌、敌对、已死亡、离开区域、员工离岗和无合格格子时不会错误开始服务。
- 玩家对话 `CanWhore` 仍能运行原版流程且不进入营业收入标记路径。

### WP7：价格与营业收入

- 无政策、政策启用有效值 1、较高政策值三种情况下分别比对价格；值 1 时价格乘数增量为 `0.055`。
- 确认报价与 `CalcMoney.Whore` 原价乘政策乘数一致，整数向下取整。原版会在结算中为 NPC 买方补入随机货币并按其余额限价，买方净资产变化与报价可能不同，营业额须按卖方实际到账核对。
- 服务完成后员工个人货币与津贴恢复到结算前，实际卖方所得等额进入 `incomeShop`；家园 `statistics.shop` 在原版领取时增加。
- 取消、死亡、零金额、无许可证和普通 NPC 买卖互动均不得误记或受到政策影响。
- 从家园领取营业收入，确认实际奥伦只发放一次。

### WP8：互动产物

- 每次完整正常完成产出 1 蛋和 1 奶，取消或死亡不产出。
- 产物进入共享储物，不进入员工个人背包。
- 验证蛋没有自然发电元素，员工的工作元素 2201 仍按 Feel 基线刷新。

### WP9：日模拟

- 以有效效率 100、员工 CHA=10 和非富裕代表访客为基准，模拟次数为 3，单次原价为 60 奥伦；关闭许可证时日收入为 180 奥伦。
- 同一基准启用有效值 1 时，价格因子为 1.055，日目标收入按公式四舍五入至 190 奥伦。
- 验证非实时日结每名合格风俗业员工只计算一次；实时日结不发模拟收入或模拟产品。
- 验证 luckyMonth 的 05:00 两次 `DailyOutcome` 调用各结算一次模拟周期。
- 验证模拟奶蛋数量按服务次数生成，并与工作行 `things=[]` 一起确认没有重复的 Feel 式产物。
- 验证收入经 `incomeShop` 领取并计入 `statistics.shop`。

## 7. 边界与暂缓项

- P1 不修改 `AI_Fuck` 的 Normal 动作循环、疾病/麻痹/疯狂判定、好感、角色统计或原版取消规则。
- Mod 新增的居民服务、对话资格和离线服务仅适用于 `Biography.IsUnderAge(chara) == false` 的成年人；年龄检查沿用对话菜单规则中的原版 `Biography.IsUnderAge`。
- P1 不让访客从其他地图或家园区域被强制传送/寻路到风俗店区域。只有已经进入区域且符合筛选的现存访客会被员工接待。
- P1 不提供工作区域半径配置 UI。立牌半径使用钓鱼立牌的固定范围与高亮方式。
- P1 不将玩家从娼妇/舞者对话菜单购买互动计入家园营业额。该菜单独立于居民工作。
- P1 不改变居民个人工资系统、家园税务政策或其他政策的价格效果。
- P1 不添加新居民、家具设备、避孕道具、额外工作体力消耗、风俗业专属受伤或设备互动。
- P2 包含额外体力消耗与受伤、避孕套、避孕药、拘束具和三角木马。

## 8. 失败处理与数据一致性

- 任何访客服务必须以当前家园派系和已安装风俗店立牌为前提。分支为空、非玩家家园、服务会话丢失或目标无效时跳过 Mod 结算。
- Harmony 会话上下文使用 try/finally 或 Finalizer 恢复。任何异常不得留下静态“当前服务”标记。
- 价格和卖方收入只对成功 Finish 的登记会话处理。回收金额按员工货币与津贴的实际前后差计算，不能用预估报价代替实际到账。
- 若原版 Finish 后卖方资产差额为负、超过预期报价或发生整数溢出，记录错误并回滚 Mod 的入账步骤，不改动买方资产。
- 日模拟收入和实时交易分别走唯一入口。实时日 `IsRealTime=true` 不运行日模拟补算；非实时日不生成真实 AI_Fuck，也不创建 NPC。
- 日模拟新增的数值均使用 `long` 中间值，累加至 `incomeShop` 前限制在可表示的正整数范围。
- 道具经原版 `MakeEgg`、`MakeMilk` 和共享储物交付路径生成。生成失败时跳过该件物品并记录一次诊断日志，不影响服务收入。

## 9. 开发记录约定

- 计划完成顺序按第 5 节执行。每完成一个工作包，在本文件工作包标题处标记完成并记录实际验证结果。
- 任何需要改变本文已定产品规则、公式、边界或原版调用路径的情况，先更新 SSOT，再实现变更。
- 新发现只影响代码写法且不改变外部行为时，记录在对应工作包，不另建互相冲突的需求文档。
- P1 完成时，回报包内源码和资源位置、立牌图片路径、逐项验证结果、未通过项与对应原因。

## 10. 源码核查锚点

以下锚点均以目标 Stable 版本 `23.362.1` 为准：

| 功能 | 类型/方法 |
|---|---|
| 工作池分类 | `SourceHobby.OnInit` |
| 工作 AI 创建 | `Hobby.GetAI` |
| 对话资格和菜单 | `TraitChara.CanWhore`、`DramaCustomSequence.Build` |
| 居民工作行为 | `AIWork.Run`、`AIWork.SetDestination`、`AIWork.GetSession` |
| Feel 效率和日结基线 | `Hobby.GetEfficiency`、`Chara.PerformWork`、`FactionBranch.DailyOutcome` |
| Normal 互动表现和完成效果 | `AI_Fuck.Run`、`AI_Fuck.Finish` |
| 互动基础报价 | `CalcMoney.Whore` |
| 物品价格（本功能不用于互动报价） | `Card.GetPrice` |
| 政策有效值 | `FactionBranch.Evalue`、`PolicyManager.GetValue` |
| 计划书学习与政策加入 | `TraitBookSkill.OnRead` |
| 家园营业收入领取 | `FactionBranch.GetDailyIncome`，字段 `incomeShop` 与统计 `statistics.shop` |
| 立牌覆盖与显示 | `TraitSpot`、`Trait.ListPoints`、`Trait.OnRenderTile`、`AIWork.SetDestPos` |

## 11. SSOT 验收状态

本文建立后，P1 的规则、价格、收入模型、产出频率、数据身份、复用路径、范围边界和开发顺序均已确定。WP0 已于 2026-12-16 对当前 Stable 安装版本、已加载游戏源数据和启用 Mod 完成核验，ID 无冲突，包 ID 确认为 `nyaacaster.brothelbusiness`。本机 Modding Kit 的脚本实际目录要求已核对，并据此将脚本路径决策明确为 `package/Script/`。WP1 已完成，基础脚本入口于运行时成功编译、加载和卸载。WP2 的源表和本地化文件已建立，脚本编译诊断无错误。已通过运行时孤立导入验证工作、政策和立牌数据，确认工作元素解析为 `[2201,20]`、政策满足通用计划书候选条件、配方为 `factory_sign` 且默认已知、立牌 `trait=SpotBrothel` 可由已注册类型解析为 `TraitSpotBrothel` 并取得半径 4。随后已通过游戏入口加载并验证核心流程，逐项结果见下文。立牌直接复用原版 `obj_S` 图集 3102 号图块，因此没有新增 Texture 文件，也避免整图集覆盖。

开发事实修订：游戏没有每个政策各自独立的计划书源表行。政策计划书通过通用 `book_plan` 在创建时选择 SourceElement 并写入 `refVal`。本 SSOT 已据此删除专属计划书数据行，改为令政策元素按食品店许可证相同候选条件加入原版计划书生成池并同池等概率抽取。SourceThing 的 `id` 是字符串且无独立 alias 列，立牌固定 ID `"990003"`，不再把 `sign_brothel` 描述为 SourceThing alias。


### 2026-12-16 开发记录补充

- 修正 SourceThing 的 `trait` 字段为 `SpotBrothel`。`Card.ApplyTrait` 会自动拼接 `Trait` 前缀，运行时验证创建出的物品 trait 为 `TraitSpotBrothel`，覆盖半径为 4。
- 运行时孤立导入并验证 `ThingGen.Create("990003")`。由于孤立对象未完整初始化全局 SourceCard，直接创建会在元素容器阶段失败，因此验证使用 `SourceCard.AddRow` 完整注册路径，再在 finally 中移除临时映射和行，未改变活动存档源表。
- 配方验证结果为 `alwaysKnown=true`、工坊 `factory_sign`、原木 1、等级 4。
- 脚本重新编译结果为 0 errors、60 warnings。警告为游戏 API 依赖身份和可空性提示，未发现编译错误。
- 调整 `AIWork_Whore` 的寻路调用。工作格候选筛选不再为每个格子立即请求路径，仅在选中目标格时检查可达性，降低全覆盖区寻路开销。

- 运行时已在孤立源表上下文验证 `Hobby.GetAI` 入口返回 `AIWork_Whore`、owner 正确设置、工作进入 `listWorks`，中文本地化键与源表导出键一致。
- 修正登记服务在 `AI_Fuck.Finish` 前失效时的会话释放，避免访客预约残留。
- 政策独立对象测试通过。关闭因子 1、有效值 1 因子 1.055、有效值 100 因子 1.1、再次关闭因子 1，成本 4 AP。
- 脚本入口采用整包事务式补丁初始化。任一必需补丁失败时撤销本包所有补丁与类型注册并抛出加载错误，避免工作、报价与账本处理只加载一部分。卸载仅撤销本包 Harmony ID。
- 增加自定义 Trait 类型缓存清理。卸载和重新注册时仅移除 `TraitSpotBrothel` 对应的 ClassCache 与 TypeQualifier 缓存，避免重复内存加载仍返回旧程序集类型。测试后确认补丁数 0、类型注册数 0、两个类型缓存均已清除，活动源表不含测试 ID。

- 会话边界回归通过。失效服务释放访客预约、重复完成调用安全跳过、普通 Finish 异常经 Finalizer 后恢复原有上下文。验证使用临时对象，未触发主存档 NPC 付款。
- Hobby.elements 源表填写 `fElec/20`，由 Core.ParseElements 解析为 `[2201,20]`。不得直接填写 `2201,20`。

### 2026-12-16 游戏入口验收补充

- 使用 `Package/Mod_BrothelBusiness` 本地部署目录启动当前 Stable 版本。启动日志确认包被识别并激活，Source.xlsx 识别 Element、Hobby、Thing 三张表各一行，Script 下 3 个 C# 文件由游戏 Roslyn 编译成功并记录 `[BrothelBusiness] P1 script entry loaded.`。本包没有 `Failed to activate mod` 或脚本编译错误。游戏另有一条 Steam App List HTTP 404 警告，与本包无关。
- 所有会改变地图、NPC、政策和日结的运行时验收都在 `world_4_brothel_test` 存档副本执行。原始 `world_4` 未加载用于这些操作。
- 运行时读到 `SourceHobby.Whore.elements == [2201,20]`、中文名“风俗业”，工作进入通用 `listWorks`；政策、立牌中文条目正确加载。
- 通用 `book_plan` 实际生成 `TraitBookPlan`。模拟非玩家阅读时书未消耗且未学会；玩家阅读后书被消耗，政策进入 `PolicyManager`。家园政策 UI 实际出现“风俗店许可证”，切换启用时 `Evalue(990002)==1`，AP 变化为 4；关闭时有效值回到 0。
- 在立牌工坊打开 `LayerCraft` 后，游戏将 `990003` 加入已知配方。配方名称“风俗店立牌”、工坊 `factory_sign`、原木需求 1，选择后 `Recipe.IsCraftable()==true`，并通过原版 `LayerCraft.OnClickCraft` 发起制作。使用原版安装状态放置后，Trait 实例为 `TraitSpotBrothel`，半径 4，工作行显示“风俗业”。
- 实际工作调度核验：成年人居民加入 ID `990001` 后，原版 `GoalWork.FindWork` 成功选择 Mod 的 `AIWork_Whore`，WorkSession id 为 `990001`。在测试地图上调用工作 AI 时，候选访客从 `GoalIdle` 的空闲子行为中被选中，目标位于立牌工作区域。该实测发现促使空闲判断改用 `AI.Current.IsIdle`。
- 成年员工与成年访客的 Normal `AI_Fuck` 行为正常结束。原版报价 78 奥伦，许可证有效值 1 的乘数为 1.055，家园 `incomeShop` 增加 82 奥伦。原版给访客补入随机货币后扣款，访客货币从 1000 变为 992，员工货币与津贴在结算前后相同。共享储物中各找到 1 个对应测试员工的 `_egg` 与 `_milk`。
- 重复执行同一已完成 AI 的 Finish，营业收入没有重复增加。Reset 取消、立牌撤下及无效服务均释放访客预约，失效服务没有写入收入。
- 离线模拟测试以有效效率 142、CHA 13、政策有效值 1 为例，单次目标日收入 351，与 `round(3 × 142/100 × 78 × 1.055)` 一致。一次实时 DailyOutcome 收入增量为 0；随后一次非实时结算收入增量 351、蛋 4、奶 4。领取前累积营业收入 828，`GetDailyIncome` 后玩家所得增加 828、`statistics.shop` 增加 828、账本归零；再次领取没有重复发放。
- 加入年龄边界：Mod 新增的对话资格、实时工作服务和非实时模拟服务都要求 `Biography.IsUnderAge` 返回 false。测试居民年龄 13 时不能取得新工作目标或 CanWhore 追加资格；年龄 24 的测试员工与年龄 30 的访客可正常服务。该边界已同步进本 SSOT。
- 副本验收已退出游戏。退出后已将测试存档、临时部署与截图移到回收站。已验证核心流程。覆盖高亮、自动抽到本政策计划书、区域外阅读、逐项取消条件与幸运月 05:00 双结算仍需独立复验。
