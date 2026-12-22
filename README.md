# BrothelBusiness

BrothelBusiness 为 Elin 家园增加风俗店经营玩法，包含风俗店许可证、风俗业居民工作、风俗店区域立牌、服务项目与结算、经营账本，以及专属商人凯瑟琳。居民可在风俗店区域接待顾客并获得服务收入，经营记录可通过账本查看。

## 内容起点

风俗店主凯瑟琳位于特尔斐（Derphy），初始位置为地图坐标 **(92, 71)**。与她交谈可购买开店所需的配方、许可证计划书和经营账本。若初始坐标不可用，她会出现在附近可用的位置。

## 开始经营

1. 从凯瑟琳处购买并阅读风俗店许可证计划书，解锁家园政策。
2. 学习风俗店立牌配方，在家园制作立牌并设置风俗店区域。
3. 在居民工作列表中为居民选择「风俗业」，并通过立牌的指派界面分配居民。
4. 可在符合条件的拘束设备交互菜单中设置服务项目。服务收入、耗材与经营记录按游戏内结算规则处理。
5. 在家园使用风俗店账本查看经营记录与成员经营信息。

## 道具与政策 ID

以下物品 ID 可用于游戏控制台的物品生成命令。先启用作弊，再使用 `spawn <ID>`，例如 `spawn nyaa_thing_condom`。

| 内容 | ID | 控制台示例 |
| --- | --- | --- |
| 风俗店立牌 | `nyaa_thing_brothel_sign` | `spawn nyaa_thing_brothel_sign` |
| 精液 | `nyaa_thing_semen` | `spawn nyaa_thing_semen` |
| 安全套 | `nyaa_thing_condom` | `spawn nyaa_thing_condom` |
| 避孕药 | `nyaa_thing_contraceptive_pill` | `spawn nyaa_thing_contraceptive_pill` |
| 风俗店账本 | `nyaa_thing_brothel_ledger` | `spawn nyaa_thing_brothel_ledger` |
| 风俗业工作 | `990001` | 工作数据 ID，不是物品 |
| 风俗店许可证 | `990002` | 政策数据 ID，不是物品 |

## 配方与许可证计划书

配方书和许可证计划书是带有目标数据的书籍，不能直接用成品物品 ID 的 `spawn` 命令生成。可使用游戏内 C# 求值功能创建指定书籍并放入玩家背包：

| 内容 | 创建表达式 |
| --- | --- |
| 风俗店立牌配方 | `EClass.pc.AddThing(ThingGen.CreateRecipe("nyaa_thing_brothel_sign"));` |
| 避孕药配方 | `EClass.pc.AddThing(ThingGen.CreateRecipe("nyaa_thing_contraceptive_pill"));` |
| 安全套配方 | `EClass.pc.AddThing(ThingGen.CreateRecipe("nyaa_thing_condom"));` |
| 风俗店许可证计划书 | `EClass.pc.AddThing(ThingGen.CreatePlan(990002));` |

需要先在游戏控制台启用作弊。将表中表达式提交给游戏内的 C# 求值功能执行。配方材料为：风俗店立牌使用原版立牌材料，避孕药使用空瓶与任意奶类，安全套使用任意奶类与蘑菇类材料。许可证计划书阅读后解锁政策。

## ID 迁移

本版本将五个 Thing ID 从数字形式改为带 Mod 前缀的字符串。旧存档中的物品、配方书及已记录配方引用会在载入时迁移。居民工作 `990001` 和风俗店许可证 `990002` 保持原 ID。

## 制作与出售

凯瑟琳出售风俗店立牌、避孕药和安全套的配方，以及许可证计划书和风俗店账本。部分商品会按商店补货周期补充。配方书与计划书也可使用上表的 C# 表达式生成，便于测试。

## 创意工坊内容描述词约束

- PublishedFileId：`3857832267`
- 只允许保留一个内容描述词：**常见成人内容**。
- 后续发布前必须查询线上完整描述词列表。已有唯一的“常见成人内容”时不得追加其他描述词；发现其他描述词时必须先移除。
- 不得使用上传器默认值或旧发布脚本自动添加第二个 Steam 内容描述词。
