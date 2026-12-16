# P1开发计划
mod名：BrothelBusiness
mod说明：新增家园运营中的风俗店营业玩法，配套增加政策、居民工作、道具、设备
github仓库：https://github.com/NyaaCaster/ElinMod.BrothBusiness

## 新居民工作：风俗业
该居民工作的修改需要以文档 [娼妇与舞者付费互动机制考察](G:/game/ElinModDev/mods/BrothelBusiness/.ref/prostitute-dancer-interaction.md) 和 [resident-feel-work.md](G:/game/ElinModDev/mods/BrothelBusiness/.ref/resident-feel-work.md) 作为依据。
以居民工作 `爽一爽` （工作别名 `Feel` ）为基础建立新工作，工作条件、产出/作用、产出分类、相关技能、对应属性、以及 自然发电 能力数值均以 `爽一爽` 为基础，但 `爽一爽` 在`爱好池`，`风俗业`则在通用工作随机池
- 中文名：`风俗业` ，英文名：`Whore` （检查名称占用冲突，如果有冲突风险你适当修改），日文名：`風俗営業` 
- 台词池复用`TraitBitch`和`TraitBitchDancer`的台词池。
- 工作依赖：`风俗店区域`
- 工作为`风俗业`的居民对话中通过 CanWhore 提供选项，该行为效果效果完全复用`TraitBitch`和`TraitBitchDancer`的CanWhore全流程，与下文的政策无关。
- 工作为`风俗业`的居民必须在需要在 风度店区域 中工作， 当家园中使用 风度店立牌 标记 风度店区域 后，工作为`风俗业`的居民会自行移动到风度店区域进行工作，该行为尽量复用 钓鱼点立牌 产生的居民的逻辑。
- 访客会到 风度店区域 寻找 工作为`风俗业`的居民，进行`AI_Fuck`行为行为，整个实现路径参考`AI_Fuck`，保持`AI_Fuck`的AI行为推进与游戏表现，但在 风俗店区域 与工作居民进行`AI_Fuck`行为产生的奥伦金额，计入家园的营业收入，而不是`风俗业`工作居民的个人资产。此处资金流动路径沿用访客购买家园中标价商品价格的逻辑，便于结算。
- `风俗业`工作产出货币奥伦（同销售物品结算），同时按照工作 `爽一爽` 的计算规则，在每一次`AI_Fuck`行为后产出奶和蛋，蛋不产生自然发电。
- `风俗业`工作的产出货币奥伦价格以原本 `CalcMoney.Whore(seller, buyer)` 的计算方式为基础，然后追加 风俗店许可证 政策的影响，
    - 需要按照其他工作方式设计一个合理的日模拟结算金额产出。
- 居民`风俗业`工作发生，按照`爽一爽`工作逻辑增加角色的成长计算。

## 新政策：风俗店许可证
该政策详见文档 [food-shop-license.md](G:/game/ElinModDev/mods/BrothelBusiness/.ref/food-shop-license.md) 的考察结果。
### 政策元数据
- ID：避免与游戏后续版本的id冲突，用一个较大位数id命名，并确保游戏中可以被使用
- 别名：license_brothel
- 中文名：风俗店许可证
- 英文名：Brothel License
- 日文名：風俗店ライセンス
- 中文说明：使爽一爽产生的收入价格提升的许可证。
其余政策基础数据、升级数据等保持和 `license_food` 一致。
需要检查mod如何给政策元素添加类似自本机内置包的 [SourceElement](G:/SteamLibrary/steamapps/common/Elin/Package/_Elona/Data/Source/SourceElement)中的多语言条目数据。

### 新政策功能逻辑
实际效果依据原本的 Card.GetPrice 路径实现，条件为：
1. 计算的是角色`AI_Fuck`行为的价格。
2. 当前据点存在，且其政策 license_brothel 已启用。
4. 对象属于角色，而不是道具。
满足条件时，代码对玩家商店价格乘数增加：
```
0.05 + 0.005 × √政策有效值
```
这个增量加到家园中进行`观鸟`类交互行为的成交价格乘数上，该乘数起始为 1.25，还可能叠加其他已启用政策的增量。例如政策有效值为 1 时，license_brothel提供 0.055 的乘数增量。最终价格还受 GetPrice 其他计算、取整和其他政策影响。

政策有效值借鉴 FactionBranch.Evalue(2818) 获取实现方式。对于 category = policy 的元素，它继续读取 PolicyManager.GetValue，只有政策处于启用状态时才返回对应元素值。

### 学习、显示与启用
在家园的政策管理器中，按照食品店许可证的方式，增加一个平级的 风俗店许可证 政策条目，花费、启动用关闭方式，均与 食品店许可证 相同。

#### 政策书的实装方式
和 `食品店许可证` 一样，`风俗店许可证` 使用通用的 `计划书` 物品。
除特定政策的引用物品实例的 refVal 等于新id外，其余数据，包括TraitBookPlan、TraitBookSkill、SourceElement、计划书生成规则、计划书阅读规则、规则均以 食品店许可证 为模板建立。

阅读计划书时，TraitBookSkill.OnRead 要求阅读者为玩家、当前位置属于玩家势力，且当前据点尚未学会该元素。成功后，它让当前据点学习元素，并在政策尚未加入列表时调用 policies.AddPolicy(idEle)，然后消耗一本书。计划书的读取还要求角色没有失明。

`风俗店许可证` 的价格效果是 Card.GetPrice 中针对 Brothel License 的专门代码。要独立开发。

## 新立牌：风俗店立牌
以 钓鱼点立牌 为基础建立新立牌物品 风俗店立牌，参考文档：[fishing-sign.md](G:/game/ElinModDev/mods/BrothelBusiness/.ref/fishing-sign.md)
- `风俗店立牌` 用于生成工作区域 `风俗店区域`
- 风俗店立牌的配方加入立牌工坊的默认配方列表，即配方默认解锁，不需要购买配方图纸解锁
- 风俗店立牌 的图片资源复制一份 钓鱼点立牌 的图片资源，并告知我路径，随后等待我编辑图片
