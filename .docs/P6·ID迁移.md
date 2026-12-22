# P6·Thing ID 迁移

迁移规则参照工作区文档 [Elin Mod ID 安全迁移规范](../../../.docs/Elin-Mod-ID-Safe-Migration.md)。物品卡片与配方引用的迁移实现参考 [BreastPump](../../BreastPump/package/Script/BreastPumpLogic.cs)。

本阶段只迁移已发布的五个 Thing ID。居民工作和家园政策继续使用原有整数 ID。

| 内容 | 旧 Thing ID | 新 Thing ID |
| --- | --- | --- |
| 风俗店立牌 | `990003` | `nyaa_thing_brothel_sign` |
| 精液 | `990004` | `nyaa_thing_semen` |
| 安全套 | `990005` | `nyaa_thing_condom` |
| 避孕药 | `990006` | `nyaa_thing_contraceptive_pill` |
| 风俗店账本 | `990007` | `nyaa_thing_brothel_ledger` |

以下 ID 保持不变，不纳入迁移：

| 内容 | 保留 ID | 类型 |
| --- | ---: | --- |
| 风俗业工作 | `990001` | Hobby 整数 ID |
| 风俗店许可证 | `990002` | Element 整数 ID |

## 实施范围

- 将 EN 源表中的五个 Thing 行 ID 改为新字符串，并同步中文本地化键、立牌贴图文件名及全部运行时引用。
- 在 `Card._OnDeserialized()` 的原版 `SetSource()` 前迁移旧物品卡片、旧配方书目标和 `Thing/<旧ID>` 自定义引用。
- 游戏载入后迁移玩家已知配方、已知材料、已制作/悬停/新配方集合、最近材料和最近配方记录中的旧 ID。
- 迁移应可重复运行。发现新旧配方记录同时存在时，保留新 ID 记录，并合并能安全合并的数据。
- 不改工作、政策、政策计划书 `refVal`、Mod ID 或 Steam 工坊 ID。

## 验证

需要用旧版本存档副本确认旧物品在地面、容器、居民背包及商店库存中载入后保留名称、贴图、Trait 和功能；旧配方书能够解锁新 ID 配方；保存并重新载入后旧 Thing ID 不再生成或留在玩家配方记录中。测试前复制存档，完成后删除临时测试副本。
