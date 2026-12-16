# 钓鱼点立牌的物品、配方与居民工作区域

## 版本与结论

目标版本是本机 Elin Stable **0.23.362.1**（EA 23.362 Patch 1，2026-11-24 构建）。物品和工作数据来自本机 `Elin_Data/sharedassets0.assets` 中的序列化源表，简中显示来自本机语言包，行为依据为同版 Elin MCP Stable 23.362.1 反编译索引。

「钓鱼点立牌」的物品 ID 和配方 ID 都是 **364**。立牌安装后由居民根据 **`TraitSpotFish`** 选中，再按该 Trait 的覆盖格抽取工作点。工作项用 **Fish（ID 40）** 进入居民调度，实际钓鱼由 **`AIWork_Fish` → `AI_Fish`** 执行。覆盖区域是按立牌位置和当前地图数据即时计算的格子集合，无须创建专属 AreaType 或在区域编辑器里登记钓鱼区域。

## 物品数据

| 项目 | 值 |
| --- | --- |
| ID / 英文 / 日文 | 364 / fishing sign / 釣り場の立札 |
| 简中 | 钓鱼点立牌。说明为“指定渔民钓鱼区域的立牌。”单位为“个” |
| 基础物品 | _origin=sign。原型 sign 自身用 SpotSearch，364 的变体 Trait 改为 `SpotFish` |
| 外观 | _idRenderData=obj_S，tiles=[3102]，序列化缓存 _tiles=[1986]，1×1。新工作若复用外观，应引用源图块 3102，缓存由游戏计算 |
| 类别 / 默认材质 | util / pine，可随制作材料变化，数据行 fixedMaterial=false |
| 等级 / 基础价值 / 重量 | LV=4，value=507，weight=1500 |
| Trait / 工作标签 | trait=["`SpotFish`"]，`workTag`=""。原版在此走类型匹配 |
| 配方 | components=["log"]，factory=["`factory_sign`"]，`recipeKey`=["*"] |
| 其他 | HP=100，electricity=0，chance=0，quality=0，tag=[] |

<details>
<summary>364 展开后 Thing 行的序列化字段</summary>

pref.ints、_tiles、_altTiles 和 _index 是序列化结构或缓存字段。制作源表时应以目标表头和游戏加载逻辑为准。

```json
{
  "_index": 1895,
  "id": "364",
  "_origin": "sign",
  "name": "fishing sign",
  "name_JP": "釣り場の立札",
  "detail": "A sign designating the area for anglers to fish.",
  "detail_JP": "釣り人が釣りをする区域を指定するための立札だ。",
  "unit": "",
  "unit_JP": "本",
  "unknown": "",
  "unknown_JP": "",
  "naming": "",
  "tiles": [3102],
  "_tiles": [1986],
  "skins": [],
  "colorMod": 100,
  "sort": 100,
  "value": 507,
  "LV": 4,
  "chance": 0,
  "tempChance": 0,
  "snowTile": 0,
  "_idRenderData": "obj_S",
  "_tileType": "",
  "defMat": "pine",
  "colorType": "",
  "category": "util",
  "idSound": "",
  "aliasPref": "",
  "components": ["log"],
  "factory": ["factory_sign"],
  "recipeKey": ["*"],
  "tag": [],
  "W": 1,
  "H": 1,
  "multisize": false,
  "fixedMaterial": false,
  "pref": {"ints": [7, 1, 0, 43, 0, 0, 2, -20, 0, 2, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]},
  "idExtra": "",
  "tierGroup": "",
  "lightData": "",
  "idShadow": 0,
  "quality": 0,
  "elements": [],
  "shadow": [],
  "size": [],
  "light": [],
  "loot": [],
  "filter": [],
  "trait": ["SpotFish"],
  "idActor": [],
  "vals": [],
  "name2": [],
  "name2_JP": [],
  "altTiles": [],
  "anime": [],
  "disassemble": [],
  "HP": 100,
  "weight": 1500,
  "electricity": 0,
  "range": 1,
  "attackType": "",
  "offense": [],
  "substats": [],
  "defense": [],
  "idToggleExtra": "",
  "idActorEx": "",
  "workTag": "",
  "roomName_JP": [],
  "roomName": [],
  "_altTiles": [],
  "ignoreAltFix": false,
  "animeNoSync": false
}
```

</details>

## 配方生成与解锁

| 成品 | 配方 ID | 加工位置 | 材料 | 配方等级 | 学习方式 |
| --- | --- | --- | --- | ---: | --- |
| 制作台 | `workbench` | self（简易制造） | 原木×2 | 1 | `recipeKey`=*，打开匹配制作界面即可列出 |
| 立牌工坊 | `factory_sign` | `workbench`（制作台） | 木板×2、绳×2、木棍×2 | 5 | 空 `recipeKey`。可从「工匠之路」奖励取得专用配方，也可从 StarterEx 类商店购买该配方 |
| 钓鱼点立牌 | 364 | `factory_sign`（立牌工坊） | 原木×1 | 4 | `recipeKey`=*，使用立牌工坊即可列出 |

- `RecipeManager.BuildList` 遍历卡片数据，把可纳入配方列表的物品行交给 Create。对普通物品，RecipeID 就是物品 ID。配方的站点、材料和已知规则分别来自 factory、components 和 `recipeKey`。364 的配方直接由物品行生成。
- `RecipeManager.ListSources` 先按站点和 ShouldList 过滤。未学习项在 `recipeKey` 首字符为 * 时仍可列出。工坊打开后，`LayerCraft.RefreshCategory` 会传入 newRecipes 容器，ListSources 此时会调用 Add，把新的可见配方登记到玩家 `knownRecipes`。该自动列出分支没有比较玩家技能与配方等级。
- 立牌工坊的 Trait 参数为 ["Workbench", "`handicraft`"]。TraitWorkbench 继承 TraitFactory，需求技能由 TraitCrafter.IDReqEle 读取第二个参数，即制造技能 `handicraft`，RecipeSource.GetReqSkill 使用成品行 LV，所以立牌的配方等级为 4。
- “工匠之路”（crafter）由 QuestCrafter 处理。交谈推进依次检查地图上已安装制作台、装备槽 45 装备 torch_held、当前地图至少有一个 Lot。任务发奖时，QuestCrafter.OnDropReward 投放 ThingGen.CreateRecipe("`factory_sign`")。Trait.OnBarter 的 StarterEx 分支也把该配方加入不重复补货的商品。
- 定向配方物品是 rp_random，通过 SetStr(53, id) 指定配方 ID。阅读时 TraitRecipe.OnRead 调用玩家的 RecipeManager.Add，并消耗一份物品。这个流程适用于有意让新立牌通过奖励、商店或定向配方打开的设计。把 * 改成空值后，需为玩家安排一个学习入口。

## 立牌安装、范围和显示

1. `Card.ApplyTrait` 读 sourceCard.trait[0]，用 ClassCache 创建 `TraitSpotFish` 并绑定 owner。`TraitSpotFish` 是一个空子类，继承 `TraitSpot` 的 `radius`=4、`CanBeMasked`=true，以及 Trait 默认的 `radiusType`=Default、`CanUseRoomRadius`=true。它没有在安装时额外创建区域对象。
2. `AIWork.SetDestination` 在地图的已安装物品列表中找立牌。指定工作区域时，用 Point.HasRoomOrArea 判定立牌是否位于该区域或房间。全地图回退时，用 IsPublicSpace 判定立牌所在区域或房间的 AreaType 是否公开。没有区域和房间的格子也视为公共空间。多块合格立牌随机选择，传入 owner 的重载没有按距离排序。
3. Trait.ListPoints 以立牌为中心。如果中心在房间内且允许房间范围，候选来自整个房间的 room.points。没有房间时使用 Map.ForeachSphere(center, `radius` + 1)，因此室外判断是 dx² + dz² < 25，另裁掉地图边界。默认只收有地板、无方块且未 blocked 的格，室外还要求与中心有视线。默认允许有角色占用。空集合回退到中心格。
4. AIWork.SetDestPos 对立牌调用 GetRandomPoint(_FuncWorkPoint)。该方法从候选随机抽最多 50 次。_FuncWorkPoint 额外要求候选与立牌的 cell.room 相同，再跑工作自己的过滤。未抽中合格格时，GetRandomPoint 仍会交回列表首格。能选中一块立牌只表明找到了目的物，河岸、水面和路径要到后续才检查。
5. Trait.OnRenderTile 使用同一个 ListPoints 把覆盖格画到 passGuideFloor。冒险模式的 AM_Adv.OnRenderTile 在开启 highlightArea、指向已安装物品且位于玩家家园或帐篷时调用它。高亮显示整个候选集合，钓鱼 AI 在取点时再检查水面和同房间条件。

同一个 Trait 的交叉使用值得保留在设计里。地图上已安装的钓鱼桶 **`bucket_fish`** 也具有 `SpotFish`，因此能充当钓鱼工作锚点。另有同名杂物 **849**，其类别是 junk，Trait 为空。「洗涤」工作 **Wash（ID 24）** 也填 `destTrait`=`SpotFish`，使用 weaving 技能和基础 AIWork，因为没有内置 AIWork_Wash。复制 `SpotFish` 会使新立牌进入钓鱼和洗涤的候选集合。

## 居民钓鱼工作

### SourceHobby 行

```json
{
  "_index": 40,
  "id": 40,
  "alias": "Fish",
  "type": "Both",
  "name_JP": "釣り",
  "name": "Fishing",
  "ai": "Fish",
  "talk": "farm",
  "area": "",
  "destTrait": "SpotFish",
  "workTag": "",
  "expedition": "",
  "resources": [0, 0, 0],
  "randomRange": 50,
  "modifiers": ["nature"],
  "tax": 100,
  "things": ["fish", "1000"],
  "elements": [2207, 20],
  "skill": "fishing",
  "detail_JP": "",
  "detail": ""
}
```

`SourceHobby.OnInit` 将 Both 同时加入工作池和爱好池。GoalWork 使用居民工作列表，按列表顺序尝试，GoalHobby 从爱好列表随机取项。FindWork 依次尝试居民自己的房间、同 Lot 的其他非私人房间、全地图公共位置。TryWork 调用 `Hobby.GetAI`，设置 destArea，找到目的物后记录 WorkSession，并在 setAI=true 时把新 AI 交给居民。Fish 的工作 AI 名称取自 ai=Fish。

### 地图内实际钓鱼

1. AIWork.Run 启动 DoIdle(100)（给 AI_Idle 的 maxRepeat 上限），计算工作点并移动。`AIWork_Fish` 将移动目标距离设为 1，允许 Point.IsWater 或水下区域。Point.IsWater 只查顶层地形，桥面存在时以桥面的 tileType 为准。
2. 取点后 `AIWork_Fish`.GetWork 复制目标格给 `AI_Fish`，并由基础 AIWork 发出 `work_farm` 台词。`AI_Fish`.Run 的实际开钓条件更严格，要求目标格 IsTopWaterAndNoSnow 或地图为水下区域，且居民移动后到该格的距离不超过 1。积雪覆盖、不可达、没有有效水格等情况可能在这一阶段取消。找牌成功的班次仍可能空转。
3. `AI_Fish` 对 NPC 先尝试拾取地上的鱼或轻物品。抛竿播放 fish_cast，有装备工具时用 fish_start，否则用 fish_start2。ProgressFish 上限为 100，进度达到 10 后才有咬钩机会，钓鱼技能影响咬钩及拉杆判定。鱼咬钩后播放 AnimeID.Fishing、fish_fight 与水波效果。鱼竿、装备鱼饵及消耗鱼饵的强制检查针对玩家，居民经工作入口可以开始钓鱼进度。
4. 完成时若未达到命中、或 Makefish 返回空，NPC 失去 1 点耐力。普通鱼的生成等级取 rnd(钓鱼技能×2)+1，由 ThingGen 按 fish 原型的候选行抽出具体鱼种。Makefish 还能走杂物及低概率特殊掉落分支。普通物品数量受技能、鱼种等级、品质及大鱼获判定影响。立牌的等级不参与这条鱼获公式。
5. 有鱼获时，把物品加到角色脚下并播放 AnimeID.Jump 和 fish_get，钓鱼技能经验为 tier×200 + 80 + curve(堆叠数量, 5, 75)×20。NPC 的成功耐力成本以堆叠数量加 5 为基础，装备钓竿时乘 100/(50+材质硬度×2)，再按 OnProgressComplete 的最低 1 点规则扣除。非队伍 NPC 的背包容量可能令鱼获被销毁。下一阶段等待 2 步后会再尝试拾取和整理背包，随后 `AI_Fish` 返回成功，外层 AIWork 重启。
6. AI_Idle.Run 还有特定 Trait 的自主钓鱼和队友跟随玩家钓鱼入口。它们通过 `AI_Fish`.GetFishingPoint 从站位周围检查水格。排查立牌时，调用链或日志里出现 `AI_Fish` 只能确认角色在钓鱼，还需要看其父级或来源是否为 `AIWork_Fish`。

### 每小时与日结

| 执行阶段 | 原版行为 |
| --- | --- |
| 按小时统计 | Chara.TickWork 从工作或空闲时段的 session 进 Chara.PerformWork。resources=[0,0,0]，四项常规 WorkSummary 资源产出皆为零；工作时段仍增加 5–9 进度。`AIWork_Fish` 沿用空实现 OnPerformWork |
| Session 效率 | AIWork.GetSession 先给 80，找到立牌后用立牌的 Thing.GetEfficiency。公式为 50 + 实例等级×10 + 强化等级×10 + 稀有度枚举值×10 + 祝福状态枚举值×10 |
| 日结效率 | FactionBranch.DailyOutcome 处理未随队且在地图上的居民工作和爱好。Hobby.GetEfficiency 校验家园和目标物，从基础 50 加床位项 30+总品质+床的 Evalue(750)（有可用床时）和技能等级，扣负好感，再乘 (100+家园 Evalue(3708)×10)/100 并取非负值。随后与 GetProductBonus 相乘除以 100，和 session 效率分别计算 |
| 日结技能、鱼产出 | 每项给予 fishing 100 点经验。按 things 的 fish/1000 生成概率性鱼获，并经 TryPutShared 处理。此处用 ThingGen.Create("fish", -1, 工作技能等级)，无需地图 AI 当天完成抛竿 |
| 家园元素 | Chara.RefreshWorkElements 汇入 elements=[2207,20]，2207 为“应急食品”。它适用特殊 num3=100，故每条配置贡献 max(1, 20×100/1000)=2，跳过通常的效率缩放。刷新仍受成员归属和工作/爱好列表条件约束 |

日结数量先算有效效率 E=Hobby.GetEfficiency×GetProductBonus/100。对 Fish，千分单位为 Q=max(1, 1000×E/1000)，基础数量 Q/1000，Q%1000 大于 rnd(1000) 时加一，全部为整数运算。例如 E=100 时，进入后续物品生成的概率为 10%。生成后还可能乘上物品 Trait 的 CraftNum、调整品质和数量，最终由通用日结物品路径处理。FactionBranch.OnSimulateHour 在模拟时间 05:00 调用 DailyOutcome，luckyMonth 为真时调用两次。普通居民的 GetProductBonus 为 max(1,(90+家园 Evalue(2116)/2)×家园效率/100)，死亡或随队时该函数返回 0。原生公式把 Q 下限设为 1，即使效率为零也仍有 1/1000 的抽取机会。

另有居民税。政策 2512 激活时，FactionBranch.GetResidentTax 在每位普通居民的工作与爱好中取最大的 tax。Fish 的 100 是这一最大值的一个候选。基础税按 (富裕时 50，否则 10，加居民等级×2) × 最大 tax/100 × (50+floor(sqrt(Evalue(2512)))×5)/100 计算，再应用财富税、宗教税和家园效率修正。完整数值入口见 FactionBranch.GetResidentTax。对本机 Elin.dll 的字段引用检查中，只在源表读取路径看到 randomRange、modifiers、area 的写入，未找到直接读取消费者。expedition 由远征路径读取，Fish 留空。

## 给新工作与新立牌的接入点

| 要改动的层 | 可复用的入口 |
| --- | --- |
| 新物品及配方 | 建立独立 Thing ID，用 components、factory、`recipeKey` 复用立牌工坊。以 SourceThingV 从原型 sign 派生可复用外观与摆放属性。当前 SourceThingV 的普通列没有 `workTag`，需要该字段时可用完整 Thing 行，或在变体展开后补字段 |
| 新工作的专用立牌 | 同时给物品 SourceThing.workTag 和工作 SourceHobby.workTag 写入一个唯一且相同的值。Props.Add 将其加入 workMap，`AIWork.SetDestination` 优先查这个索引。将新工作 `destTrait` 留空即可避免找不到标签时落入共享 Trait 的回退 |
| 覆盖范围与显示 | 自定义或复用 `TraitSpot` 的 `radius`、`CanUseRoomRadius`、ListPoints 及 OnRenderTile。区域需要沿用房间、固定半径或自定义选点时，对应落点都在 Trait 的覆盖格路径 |
| 新工作动作 | 按新 Hobby ID/alias 在 `Hobby.GetAI` 返回自有 AIWork，并设置 owner 与 sourceWork。可复用工作调度和 WorkSession，按需求覆写 FuncWorkPoint、SetDestPos、GetWork 和 OnPerformWork。若有效格是硬性条件，在目的地选择或具体 AI 开始时显式检查，避免原版的首格回退 |
| 新工作的收益 | 每小时累加用 resources 或 OnPerformWork，日结副产物用 things，常驻家园元素用 elements。自己的 AI 事件如果已有即时收益，设计时同时核对日结是否需要再发放 |

自定义 Trait 与自定义工作 AI 的类型解析入口不同。`Card.ApplyTrait` 直接调用 ClassCache，随附 Modding Kit 给它注册了 TypeQualifier.TryQualify 回退，可以查找已登记的 Mod 类型。`Hobby.GetAI` 先用 Type.GetType(..., Elin) 检查内置 AI，`AIWork.SetDestination` 的 `destTrait` 也直接用这一方式解析。普通 Mod 程序集里的新类不能只靠 ai 或 `destTrait` 填名称接入这两个入口。工作目标可优先选 `workTag`，专属行为从 `Hobby.GetAI` 按 ID 接入。后续若在同一个立牌上按房间定义工作区，需验证房门、可访问性、高亮范围和实际 AI 选点一致。

## 核查入口

- 本机数据：`Elin_Data/sharedassets0.assets` 中的 SourceThing.Row（364、`factory_sign`、`workbench`、`bucket_fish`、849）和 SourceHobby.Row（40、24）。简中资源为 Package/_Lang_Chinese/Lang/CN/Game/ 下的 Thing.xlsx、Hobby.xlsx、Element.xlsx、Quest.xlsx。
- 变体与配方：`SourceThingV.OnAfterImportData`、`Card.ApplyTrait`、`RecipeManager.BuildList` / Create / ListSources / Add、RecipeSource.GetIngredients / GetReqSkill、TraitCrafter.OnUse、`LayerCraft.RefreshCategory`、QuestCrafter.OnDropReward、Trait.OnBarter、TraitRecipe.OnRead。
- 地图与范围：`TraitSpotFish`、`TraitSpot`、Trait.ListPoints / GetRandomPoint / OnRenderTile、AM_Adv.OnRenderTile、Map.ForeachSphere / FindThing、Point.IsPublicSpace / HasRoomOrArea、Props.Add。
- 居民工作：GoalWork.FindWork / TryWork、`Hobby.GetAI` / GetEfficiency、`AIWork.SetDestination` / SetDestPos / _FuncWorkPoint / GetSession、`AIWork_Fish`、`AI_Fish`.Run / Makefish / ProgressFish、Chara.TickWork / PerformWork / RefreshWorkElements、FactionBranch.DailyOutcome / OnSimulateHour / GetResidentTax。
- 本次检查读取了安装包与同版本源码索引。当前运行时服务没有监听实例，未在存档中进行制作、安装或居民调度验证。
