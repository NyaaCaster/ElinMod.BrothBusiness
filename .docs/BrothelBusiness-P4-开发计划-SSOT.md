# BrothelBusiness P4 开发计划（SSOT）

## 文档状态

- 阶段为「添加专属 NPC」。P3 验收基线为 `5c0a4a1`，游戏版本为 Elin Stable `0.23.362.1`（EA 23.362 Patch 1）。P4 已实现并通过用户验收。见 §7。
- 依据 [P4 设计](<P4·添加专属NPC 设计.md>) 和用户最终决策编写。本文覆盖 [P1](BrothelBusiness-P1-开发计划-SSOT.md) 和 [P2](BrothelBusiness-P2-开发计划-SSOT.md) 的默认配方与计划书投放规则。家园工作、服务、指派与结算沿用 [P3](BrothelBusiness-P3-开发计划-SSOT.md) 的已验收实现。
- 本文是 P4 开发与验收依据。遇到版本差异时，将核验结果、修订理由和对应验收项同步记录在本文。

## 1. 六项决策

| 事项 | 执行规则 | 验收 |
| --- | --- | --- |
| 商品补货 B | 首次开店四种各 1 件。每次成功补货后满 5 个游戏日，下次开店时各补至 1 件。 | C1–C2 |
| 旧档配方 A | 按存档逐条保留已学习进度。尚未学习的配方和新档均通过读配方书解锁。 | B1–B3 |
| 位置 | 特尔斐 `derphy`，地图坐标 `(92,71)`。固定坐标优先，市长和矮人的位置只作视觉参照。 | A1–A2 |
| 驻留 A | 首次放置时遇占用取最近可用格，之后由原版 AI 自由活动。 | A2–A3 |
| 对白 | 由玩家主动发起交谈，沿用原版唯一角色对白池与兴趣判定。 | D1 |
| 招募与迁移 B | 按原版条件招募。迁居后由同一名凯瑟琳继续营业，沿用其库存和补货期限。 | E1–E2 |

## 2. 固定数据和文本

### 2.1 角色源表

在 [Source.xlsx](../package/LangMod/EN/Source.xlsx) 增加 `Chara` 工作表，按本机同版表头建立一条独立角色行。以 `merchant_black` 为外观和动作模板，复制有效字段，清除模板专属身份、商店参数和随机生成入口。以 `loytel` 的 `TraitLoytel : TraitUniqueMerchant` 为继承参考。

| 字段 | 决定值 |
| --- | --- |
| 角色字符串 ID / Trait token | `bb_catherine` / `BrothelBusiness` |
| 外观与行为核对值 | `tiles=1028`、`race=norland`、`job=predator`、`actIdle=buffThief`、`actCombat=ActStealMoney/40`。其余外观、闲置、战斗和移动字段逐项对照模板。 |
| 生成 | `chance=0`，在 `tag` 中加入一次 `addZone(derphy)`。专属商店由 Trait 负责。 |
| 头像 | 在 `tag` 加入 `addStr(portrait_override=c_f-51)`，由 `CustomCharaContent.OnCharaCreated` 写入，`Chara.GetIdPortrait()` 读取。验证 `Portrait.allIds` 包含 `c_f-51.png`。 |
| 英文 `name` / `aka` | Catherine / Brothel Master |
| 日文 `name_JP` / `aka_JP` | キャサリン / 風俗店の店主 |
| 简体中文 | [SourceLocalization.json](../package/LangMod/CN/SourceLocalization.json) 增加 `SourceChara.bb_catherine.name` = 凯瑟琳、`SourceChara.bb_catherine.aka` = 风俗店主。 |

姓名与称号分栏，交给游戏按当前语言组合。以角色 ID 和 Trait 识别凯瑟琳，显示名称、头像与地图位置均可独立变化。

### 2.2 商品与价格

价格币种固定为 `CurrencyType.Money2`，即金块。按书籍类型、目标 ID 和玩家购买方向采用以下整数固定单价，不受魅力、商店投资、价格技能、折扣或通用价格修正影响。

| 商品 | ID / 创建方式 | 数量 | 单价（金块） |
|---|---|---:|---:|
| 风俗店立牌配方 | `ThingGen.CreateRecipe("990003")` | 1 | 1 |
| 避孕药配方 | `ThingGen.CreateRecipe("990006")` | 1 | 2 |
| 安全套配方 | `ThingGen.CreateRecipe("990005")` | 1 | 3 |
| 风俗店许可证计划书 | `ThingGen.CreatePlan(990002)` | 1 | 10 |

三个配方目标使用字符串，政策目标使用整数。四项共计 **16 金块**。同一份商品表驱动创建、识别、补货和定价。三张配方书均为 `rp_random`，用 `TraitRecipe.ID`（即 `GetStr(53)`）区分。计划书为 `book_plan`，用 `refVal == 990002` 识别。成品立牌、药品及其他目标的同类书籍均走原版定价。

### 2.3 对话文本

将下列三组文本作为 `unique` 对话表中 `bb_catherine` 的候选对白。保留原意，运行时对三条随机抽取。英文和日文采用以下固定译文。

| 简体中文 | English | 日本語 |
|---|---|---|
| 阁下是否要尝试一下不一样的经营方式？ | Would you be interested in trying a different kind of business? | いつもとは違う商売を試してみませんか？ |
| 令人愉悦的服务也可以成为商品。 | Pleasure can be offered as a service, too. | 心地よいサービスも商品になりますよ。 |
| 试一试打造一个属于阁下自己的风俗店吧。 | Why not try building a brothel of your own? | あなた自身の風俗店を作ってみませんか？ |

新建一份 `package/LangMod/EN/Dialog/dialog.xlsx`，按本机 `_Elona/Lang/_Dialog/dialog.xlsx` 的 `unique` 表保留表头与数据起始行，仅写入 `id=bb_catherine` 一行。`text` 写简中、`text_JP` 写日文、`text_EN` 写英文。每个单元格内以换行分隔三句候选，去掉首尾空行。中文语言码 `CN` 在没有 `text_CN` 列时由原版 `GetDialog` 回退到 `text`。由 `ModUtil.LoadExcelDialog` 通过 `PackageIterator` 的语言目录回退读取该工作簿。

玩家与凯瑟琳交谈时，`DramaCustomSequence.Build` 通过 `HasTopic("unique", c.id)` 判断闲聊入口，`GetRumor → GetText → Lang.GetDialog` 从当前语言文本等概率抽一句，允许连续重复。原版兴趣耗尽、队伍问候和偶发喜好话题按原条件触发。商店、路过和每日刷新均无需额外对白调用。

## 3. 实现方案

### 3.1 注册与全局唯一性

扩展 [BrothelBusinessEntry.cs](../package/Script/BrothelBusinessEntry.cs)，共用 `nyaacaster.brothelbusiness` 和现有 `EScriptLoad/EScriptUnload`。在 `PatchAll` 前将 `TraitSpotBrothel` 和公开类型 `TraitBrothelBusiness` 统一注册到 `TypeQualifier.Declared` 与 `ClassCache.modTypes`，按两个类型名清理 `ClassCache.caches.dict`、`_qualifiedResults`。加载失败或卸载时执行 `UnpatchSelf`、撤回本次注册并清缓存。日志标识更新到 P4。

`CustomCharaContent.CreateFromRow` 解析标签，通过 `GetSpawnTypeFromTrait` 识别唯一角色。`OnGameLoad` 对新档和旧档按 `game.cards.globalCharas` 中的角色 ID 计数。单一目标城镇只需一名角色。已有实例即复用，即使她已在其他地图。重复实例只记录 UID 和位置供排错，避免误删存档角色。目标地图尚未激活时，沿用 `SetHomeZone` 和 `MoveZone(..., RandomVisit)` 的原版入图流程。

### 3.2 一次性放置与迁移

1. 在 `Zone.Activate()` 后检查当前激活的 `derphy`，等待 `AddGlobalCharasOnActivate` 完成。旧档若直接载入特尔斐，`Game.Load` 初始化场景在先，原版 `CustomCharaContent.OnGameLoad` 生成角色在后，因此也在凯瑟琳的内容加载后执行同一检查。角色须已在本图、存活、归属特尔斐、尚未加入玩家阵营且 `GetInt("BrothelBusiness.P4.InitialPlaced") == 0`。
2. 先检查 `Point(92,71)`。可用格须在地图内、有地板、可站立、无障碍或阻塞、无其他角色占据。自身当前格也可选。目标失效时按 `(x−92)² + (z−71)²` 最小选择，等距按 `z` 再按 `x` 升序。
3. 通过 `MoveImmediate(point, focus:false, cancelAI:false)` 移动并复核实际坐标，已在目标格则直接确认。成功后在该角色上用 `SetInt` 写入标记值 1。找不到可用格时沿用原版落点，下次激活该地图再试。只在初次定位时查找空格。
4. 后续行走、离图、重载和日刷新均由原版管理。招募走 `affinity.CanInvite()`、`NeedBoutToJoin` 和原版邀请条件。迁居沿用原版队伍与居民入口，交易条件绑定角色身份。验收以迁居后在家园正常交谈营业为准，随队外出时沿用原版菜单限制。

### 3.3 专属商店与补货

在 `BrothelMerchant.cs` 实现 `public class TraitBrothelBusiness : TraitUniqueMerchant`。Mod 内定义 `const ShopType BrothBusiness = (ShopType)1000`。覆盖 `ShopType` 返回该常量、`CurrencyType` 返回 `Money2`、`RestockDay` 返回 5。原版 `ShopType` 枚举保留原定义。通过原版 `TextNextRestock`、`_buy` 和交易窗口开店。`Money2` 下原版 `CostRerollShop` 为 0。

覆盖 `OnBarter(bool reroll = false)`，跳过基类随机进货主体。按下面顺序处理。

1. 从 `owner.things` 取 `chest_merchant`，缺失时创建并加入角色，设置 `c_lockLv=0`。库存以同一商人箱为准，禁止清空角色背包。
2. 初次建箱或到期时补货。用 `world.date.GetRaw() >= owner.c_dateStockExpire` 包含到期分钟，原版 `Date.IsExpired` 对恰好相等返回假。未到期时即使售罄也保留现状，重开、读档、招募及 `reroll` 参数均不能缩短周期。
3. 按 §2.2 在箱中核对每个目标，未售商品保留 1 件，售罄目标补 1 件。先在箱外创建并验证全部缺件，再加入箱内。只处理本店管理的书籍，保留原版回购物品。用普通可补货库存路径，避开 `NoRestock` 的永久限购标记。
4. 四个目标均各 1 件后才写 `owner.c_dateStockExpire = world.date.GetRaw(24 * RestockDay)`。手动跨过多个周期也只补一轮。用本次调用的重入保护并在 `finally` 释放，失败时撤回本次新增并保留旧期限，记录出错目标供下次重试。

### 3.4 询价、扣款与交易记录

`InvOwner.GetTextDetail → InvOwner.GetPrice → ShopTransaction.GetPrice` 负责显示和询价。`ShopTransaction.Process` 会再次调用 `t.GetPrice` 记录买卖单价。两个入口共用 `BrothelMerchantPricing.cs` 的单价函数，金额与物品转移由游戏完成。

- 在 `ShopTransaction.GetPrice(Thing,int,bool)` 和 `Process(Thing,int,bool)` 内分别用 Harmony Transpiler 定位购买单价的 `Card.GetPrice(..., sell:false, ...)` 调用，将原单价、当前交易和目标书籍传给同一函数。保留卖出单价调用、数量处理、余额检查、原版同窗口退回和交易日志。按签名与购买方向唯一匹配，失败走 §3.1 回滚。
- 仅当 `trader.Chara` 为 `bb_catherine` 且具有 `TraitBrothelBusiness`、`trader.currency == Money2`、目标命中 §2.2 时返回固定购买单价。其余情况返回原单价。原版退回本次购买时按对应实付价抵销，普通出售依原版规则。
- 两个方法的抵销循环原以物品 ID 和单价配对。对本店的 `rp_random` 与 `book_plan`，在原 ID 相等判定上增加相同目标检查，防止价格碰巧相同的不同书籍互相抵销。其他交易保留原有匹配。固定金块价不写入 `c_priceFix`，该字段表示百分比修正。

### 3.5 配方和计划书投放

直接修改现有工作簿的三个 `Thing` 行和一个 `Element` 行。以下为 P3 基线到 P4 的数据差异。

| 表与 ID | 字段修改 | 关联数据 |
| --- | --- | --- |
| Thing `990003` | `recipeKey` 从 `*` 改为 `-` | `factory_sign`，`log` |
| Thing `990006` | `recipeKey` 从 `*` 改为 `-` | `tool_alchemy`，`potion_empty,#milk` |
| Thing `990005` | `recipeKey` 从 `*` 改为 `-` | `tool_alchemy`，`#milk,#mushroom` |
| Element `990002` | `chance` 从 `1000` 改为 `0` | `license_brothel`，`policy`，`cost=4` |

1. `SourceThing.Row.RecipeID` 返回成品 ID，`RecipeManager.BuildList/Create` 为三行建立同 ID 的配方。`RecipeSource.GetIngredients` 解析 `-` 后 `alwaysKnown=false`、`noRandomRecipe=true`。原版 `GetUnlearnedRecipe` 和已学回退 `GetLearnedRecipe` 均排除此标记。原版商人按 `recipeKey` 比对 `ShopType.ToString()` 的固定投放也无法命中 `-`。
2. 旧档以升级前 `knownRecipes` 实际键和值为准，保留学习次数。P3 的 `*` 可以让配方在工坊列表可见，只有已写入学习记录的条目算已解锁。只见过默认列表且无记录者，按未学处理。购买书时仅取得实物，阅读时由 `TraitRecipe.OnRead` 调用 `RecipeManager.Add(recipe.id)` 并消耗 1 件。重复阅读沿用原版学习计数。
3. `ComeUpWithRecipe(idRecipe,...)` 定向领悟能绕过随机池过滤。在该方法前置补丁中仅拦截这三个尚未学习的 ID，防止凭成品领悟跳过读书。保留原版阅读、已知配方与其他物品的领悟流程。
4. `TraitBookSkill.OnCreate` 跳过 `chance=0` 的政策。凯瑟琳通过 `ThingGen.CreatePlan(990002)` 定向写入 `book_plan.refVal`。由玩家在家园阅读，按 `TraitBookSkill.OnRead` 学习并加入政策列表。启用、成本与收益按 P1–P3 规则执行。旧档已持有的书、已学政策及其他商人先前生成的库存随原版保存和轮换。

## 4. 文件与职责

| 项目内文件 | 工作 |
| --- | --- |
| `package/LangMod/EN/Source.xlsx`、`package/LangMod/CN/SourceLocalization.json` | §2.1 和 §3.5 的源表与简中名称 |
| `package/LangMod/EN/Dialog/dialog.xlsx` | §2.3 的三语对白 |
| `package/Script/BrothelBusinessEntry.cs` | 双 Trait 注册、补丁装卸及缓存清理 |
| `package/Script/BrothelMerchant.cs` | 角色常量、Trait、首次落点、商品表、库存及三种配方的领悟限制 |
| `package/Script/BrothelMerchantPricing.cs` | 交易上下文、目标识别与报价、记录接入 |

复用 [BrothelBusinessRules.PolicyId](../package/Script/BrothelBusinessSettlement.cs) 和 [BrothelSupplies](../package/Script/BrothelServiceProducts.cs) 的耗材 ID。家园工作补给由原有居民 AI 处理，凯瑟琳的补货只操作她的商人箱。P5 统计与成长另行规划。

## 5. 开发工作包与依赖顺序

| 工作包 | 依赖 | 实现与完成判据 |
| --- | --- | --- |
| WP0 基线核验 | P3 | 核对版本、合并前角色 ID、类型名、枚举值 1000 与头像。取 P3 副本，记录三条配方的实际学习次数和既有政策状态。 |
| WP1 角色与定位 | WP0 | 实施 §2.1、§3.1–3.2，载入后核对唯一角色、头像、自由活动与存读档，执行 A1–A3。 |
| WP2 解锁与投放 | WP0 | 实施 §3.5，用定向创建的书核对已学与未学、随机过滤、材料及学习路径，执行 B1–B4。 |
| WP3 库存与补货 | WP1、WP2 | 实施 §2.2、§3.3，执行 C1–C2。 |
| WP4 金块交易 | WP3 | 实施 §3.4，执行 C3–C5，用实际购买所得书重测 B2、B4。 |
| WP5 主动对白 | WP1 | 实施 §2.3，用三种游戏语言执行 D1。 |
| WP6 集成验收 | WP1–WP5 | 完整重启加载 P4，执行 E1–E2、F1–F2 以及全表回归，在 §7 记录实测与用户验收结论。 |

## 6. 验收矩阵

用游戏随附脚本编译器重启加载，分别使用新档与 P3 存档副本，关闭 `allRecipe`、`godCraft` 等测试开关。记录版本、启用模组、角色 UID、游戏时间、金块余额和相关目标字段。以下均为预期结果。

| 编号 | 操作 | 通过条件 |
| --- | --- | --- |
| A1 | 新档和已到访特尔斐的旧档首次加载 P4 | 各档仅一位凯瑟琳。对照三语姓名与称号、头像、动作、行为字段和唯一 Trait。普通黑市店主仍读取自己的原版行。 |
| A2 | 分别预置目标格空闲、被角色占据、被地形阻塞、周围等距可用 | AI 移动前空闲时位于 `(92,71)`，其他情况按 §3.2 选最近格。原占用者位置正常，无可用格时下次激活可重试。 |
| A3 | 先在外地图保存，首次进城，再让她走动、跨日、换区及重载 | 首次定位标记持久化。全局 UID 唯一，后续位置由原版决定。 |
| B1 | 用已学、部分已学和仅默认可见的 P3 副本升级 | 逐项对照升级前后 `knownRecipes` 的键与学习次数。已学可制作，无记录者须读书。已学许可证与原有实物可用。 |
| B2 | 新档在工坊检查，逐本购买、阅读、重载并制作 | 起初三项均未学。买入后仍未学，阅读才消耗书并解锁对应一项。立牌用原木，奶与蘑菇按分类，空瓶按指定 ID。 |
| B3 | 在目标已学和未学两组运行随机抽取、商人补货与定向领悟 | 检查两个配方池的过滤标记与政策权重。随机库存排除四项目标，未学配方不能由成品领悟。对照原版配方与计划书仍正常生成。 |
| B4 | 在特尔斐和家园分别尝试阅读许可证计划书 | 异地按原版提示，回家可学会 `990002`，政策列表可启用。已学时沿用原版提示。 |
| C1 | 首开商店并核对四件货物 | 三张 `rp_random` 的 `GetStr(53)` 和一张 `book_plan` 的 `refVal` 与 §2.2 一致，各 1 件，无随机附加货。 |
| C2 | 从补货时刻 T 起部分买走、重开、读档、跨日、售罄及跨多个周期 | T+119 小时 59 分仍缺货，T+120 小时首次开店各恢复到 1。未售项和跨期均不累加。补货失败重试后数量正确。 |
| C3 | 同一窗口连续购买三种配方书和计划书 | 标价、交易记录和实扣依次为 1、2、3、10 金块，前三项共扣 6，四项共扣 16。改变魅力、投资或议价能力后复测。 |
| C4 | 余额 9 金块时购买计划书，再测试取消、同窗口原件退回及其他商人 | 余额不足和取消均无扣款或货物流失。按原版允许的退回操作准确抵销。其他目标、其他商人和普通出售使用原版价格。 |
| C5 | 同窗口持有不同目标的配方书、同 ID 的其他政策书 | 逐笔核对买卖明细和余额，目标之间无串价或相互抵销。 |
| D1 | 简中、英语、日语分别主动交谈 | 三种语言的候选均能逐条命中，文本、姓名和称号与 §2 一致。正常兴趣下验证闲聊，兴趣耗尽走原版分支。路过及单纯刷新库存时无弹窗。 |
| E1 | 在未满足和满足原版邀请条件时分别尝试招募 | 原版限制、必要的比试和招募流程正常。比对加入前后角色 UID、商人箱及补货期限。 |
| E2 | 售出一张配方后迁居家园，再回特尔斐并重载 | 家园仍可按原标价购买剩余货物，到期正常补货，特尔斐无新副本。 |
| F1 | 重启、卸载脚本和重新注册，检查 Player.log 与 BepInEx 日志 | 脚本编译成功，两个 Trait 均正确解析。补丁、类型和缓存随脚本生命周期正确清理。 |
| F2 | 对照罗伊特尔、黑市店主、普通配方店和家园营业 | 原版商店库存、币种和报价正常。风俗店立牌依赖提示、指派、项目选择、耗材、政策加成与入账通过回归。 |

测试后清理临时探针、测试包和存档副本，恢复测试前的运行配置。每项以实际入口的结果记录通过、失败或待测。

## 7. 开发记录

### 2026-12-17 建立 P4 SSOT

已对照修订设计、P3 工作簿与脚本、游戏版本文件和同版源码索引。六项用户决策见 §1。计划补定了角色 ID、商店分类数值、坐标等距排序、英日对白译文、满 120 小时的到期边界和定向领悟限制。后续按工作包追加改动文件、游戏版本、测试条件、实测结果、修复与复测记录。

### P4 实现与验证

| 项目 | 本轮结果 | 待游戏验收 |
| --- | --- | --- |
| 版本与脚本 | 在 Elin `0.23.362.1` 对照实际托管程序集编译全部 11 个脚本。分类值 `1000` 未被原版占用，`c_f-51.png` 存在。 | F1 的正式加载、卸载与重新注册，F2 的原版及 P3 功能回归。 |
| NPC 与对白 | 游戏的 `SourceChara.ImportData` 成功导入角色源表，中文名与称号的导出键与 JSON 一致。`ExcelData` 读到三语各三句，CN、JP、EN 的文件映射均指向 P4 对白工作簿。已核对 `Game.Load` 的旧档生成顺序。正在运行的 `world_4` 中原目标格有阻挡，按当时地图状态选 `(93,71)`。 | A1–A3 的实际生成、落点与持久化，D1 的三语界面和主动交谈，E1–E2 的招募和迁居。 |
| 配方与政策 | 对比 P3 工作簿，已有数据只修改三条 `recipeKey` 和一条政策 `chance`。升级前 `world_4` 的三项已学次数均为 1。核对原版配方池的过滤标志和计划书随机池权重。 | B1–B4 的升级、购买后阅读、工作台制作及政策启用。 |
| 库存与交易 | 在游戏进程中用未入图的临时角色执行 `OnBarter`，首开四项各 1 件，到期前 1 分钟维持缺货，到期分钟补齐，下一次到期为 120 小时后。对本机交易方法的独立副本应用定价补丁，验证报价、买入记录和退回价格均为 1、2、3、10 金块，其他目标的配方沿用原版卖价。原版金块商店仅允许退回当前交易窗口内购得的原件。 | C1–C5 的实际界面、余额、交易取消、跨存读档及异常补货回归。 |

开发验证使用内存编译、脱离地图的对象和独立交易方法。上表最后一列记录交付前待测的游戏入口。

### P4 验收

P4 已部署到正式游戏目录。用户完成游戏内测试并确认验收通过。
