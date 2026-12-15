# PartsFlow 核心表结构设计 — 工单 / 销售单 / 会员卡

版本：v1.0（2026-12-15）
范围：三大单据域的核心表 + 必要的支撑主数据表 + 库存/采购域（第11节）+ 审批流与报表域（第12节）。财务报表等后续单独出。

v1.1 变更：阶段5 员工提成（第18节）——新增 `commission_policy`（提成规则：规则名/提成类型/适用对象/计算方式/比例或定额/生效日期/启用）与 `commission_record`（提成记录：来源单/结算单/员工/基数/比例/金额/状态 pending→confirmed→paid/reversed）；既有 `commission_rule`（早期技师等级覆写表）保留不动；操作码扩展到 62 个（59-62 提成查看/规则/结算/本人）。

v1.0 变更：阶段3 基础资料（第16节）——新增 `part_price_policy`（配件价格政策：零售/批发/会员/最低售价、按门店独立、生效日期、全网默认 store_id=0）与 `service_item_store_price`（服务项目门店工时价覆盖）；`supplier` 新增 `credit_code`（18 位统一社会信用代码，唯一查重）；停用占用校验（配件/仓库）；底价守卫改用最低售价并回退采购价；员工主属门店（app_user.store_id）与兼管门店（user_store）分离落地。

v0.9 变更：权限矩阵对齐（第15节）——报表 4 个视图补充 `store_id` 并纳入分组，操作码扩展到 47 个（30-47 为模块查看码/报表码/数据视角码/采购申请），表结构无新增。

v0.8 变更：新增**多门店底座**（第14节）——store / user_store 两表，store_id 从“预留”转为生效；业务单据按当前门店过滤，主数据全网共享（C-05）；跨店写请求默认拦截（C-06）。

v0.6 变更：新增**审批流 approval_log**（第12节）+ **报表域四视图**与销售单出库联动——39 表 17 视图；六类△审批接入（报价底价/整单优惠/结算金额/超信用挂账/退卡退款/库存调整）；销售单出库写 sale_out 流水并扣减 stock（序列号件 sold + 单件成本）。
v0.5 变更：新增**库存/采购域**（第11节）——supplier/warehouse/purchase_order(_item)/stock/stock_txn/part_serial 七表，v_part_avg_cost/v_purchase_order_amount/v_wo_cost 三视图；移动加权平均与序列号单件成本按 9.1 决策落地；工单领料出库→成本归集闭环打通。
v0.4 变更：**严格三范式修订**——删除全部派生冗余字段（工单/报价金额合计、客户应收余额、车辆里程与保养快照、配件加权成本、结算实收、会员卡余额与剩余次数），改为第10节视图实时计算；单据行名称/价格快照保留（事务事实，理由见10.1）。
v0.3 变更：4项待决事项已拍板（见第9节），落地为成本核算约定、提成规则表、预收报表口径、保司协议价表；vehicle 增加车型级别字段。

v0.2 变更（吸收竞品流程分析 9 项 + 拍板决议）：
- 次卡折算倍率（card_template_item.times_cost）、卡绑定车牌上限 max_vehicles（默认3）
- 报价/工单四费分列：新增辅料费、管理费（管理费≤总价10%校验）
- 工单新增：随车物品、保修标记、旧件带走勾选、残值登记
- 理赔规则：定损误差率3%预警、追加定损书面确认
- 卡过期：到期前30天提醒 + 30天宽限期 + 延期一次收手续费
- 核销防误：同车牌5分钟内重复核销二次确认
- 权限边界独立成篇：docs/permission-matrix.md

## 0. 全局约定

- 数据库：MySQL 8.x，InnoDB，utf8mb4
- 主键：`id BIGINT UNSIGNED AUTO_INCREMENT`
- 金额：`DECIMAL(12,2)`；数量：`DECIMAL(12,3)`（配件有按米/升/公斤卖的）
- 公共字段（所有表都有，下文不再重复列出）：
  - `store_id BIGINT` 门店（多店预留）
  - `created_by / updated_by BIGINT`
  - `created_at / updated_at DATETIME`
  - `deleted_at DATETIME NULL` 软删除
- 单据编号规则：`前缀 + 日期 + 流水号`，如 `WO20261211001`、`SO20261211001`
- 状态字段统一用 `VARCHAR(32)` 存英文枚举值，展示层翻译中文

## 1. ER 总览

```
customer 1──n vehicle
customer 1──n member_card n──n vehicle (member_card_vehicle)
member_card n──1 card_template
member_card 1──n card_txn
part 1──n part_oenumber / part_fitment
service_item（工时项目库）

work_order（维修/保养/洗车核销/理赔/返修 五型一体）
 ├─ work_order_item（配件/工时/其他费用 三类明细）
 ├─ work_order_status_log（状态流转留痕）
 ├─ quotation（报价单，可独立存在，确认后转工单）
 ├─ work_order_quality（三检记录）
 └─ settlement 1──n settlement_payment（混合收款，含会员卡核销）

sales_order（零售/批发）
 ├─ sales_order_item
 └─ settlement（与工单共用结算表）
```

核心决策：
1. **一张工单表承载五种类型**（`wo_type`），复杂度差异用状态机和明细类型表达，不拆表
2. **结算单独立于工单/销售单**，通过 `biz_type + biz_id` 多态关联，两种单据共用一套收款逻辑
3. **会员卡核销是一种支付方式**，落在 `settlement_payment`，卡流水表记录余额/次数变动

---

## 2. 支撑主数据（简版）

### 2.1 customer 客户

| 字段 | 类型 | 说明 |
|---|---|---|
| customer_no | VARCHAR(32) | 客户编号，唯一 |
| cust_type | VARCHAR(16) | `individual` 个人车主 / `fleet` 车队单位 / `insurer` 保险公司 / `peer` 同行批发 |
| name | VARCHAR(128) | 姓名/单位名称 |
| phone | VARCHAR(20) | 主联系电话，建索引 |
| id_card_no | VARCHAR(32) | 身份证（保险理赔资料需要） |
| addr | VARCHAR(256) | 地址 |
| credit_limit | DECIMAL(12,2) | 信用额度（车队/同行/保司挂账用），个人默认 0 |
| member_level_id | BIGINT | 会员等级（折扣率来源） |
| tags | VARCHAR(256) | 标签：流失预警/高价值等 |
| remark | VARCHAR(512) | |

### 2.2 vehicle 车辆

| 字段 | 类型 | 说明 |
|---|---|---|
| customer_id | BIGINT | 车主 |
| plate_no | VARCHAR(16) | 车牌，唯一索引（一牌一车） |
| vin | VARCHAR(17) | 车架号，唯一索引 |
| brand / series / model_year | VARCHAR(64) | 品牌/车系/年款 |
| engine_no | VARCHAR(32) | 发动机号 |
| displacement | VARCHAR(16) | 排量（保养套餐分档用） |
| car_type | VARCHAR(16) | `sedan/suv/mpv/...`（洗车次卡车型补差用） |
| car_level | VARCHAR(16) | 车型级别：`luxury` 豪华 / `mid` 中档 / `economy` 经济（保司协议价、工时定价用，按品牌车系默认带出+手工改） |
| insure_expire_date | DATE | 保险到期日（提醒引擎输入） |
| inspect_expire_date | DATE | 年检到期日 |

### 2.3 part 配件档案（一品多码多适配）

| 字段 | 类型 | 说明 |
|---|---|---|
| part_no | VARCHAR(32) | 内部编码，唯一 |
| name | VARCHAR(128) | 品名 |
| pinyin_code | VARCHAR(32) | 拼音码检索，索引 |
| brand | VARCHAR(64) | 品牌 |
| quality_grade | VARCHAR(16) | `original` 原厂 / `brand` 品牌件 / `used` 拆车件（合规：副厂件需客户书面确认） |
| spec | VARCHAR(128) | 规格型号 |
| unit | VARCHAR(8) | 计量单位 |
| barcode | VARCHAR(32) | 条码，唯一索引 |
| category_id | BIGINT | 分类 |
| purchase_price | DECIMAL(12,2) | 参考进价 |
| retail_price / wholesale_price / member_price | DECIMAL(12,2) | 多级售价 |
| stock_lower / stock_upper | INT | 库存上下限 |
| serial_managed | TINYINT | 是否序列号管理（轮胎/电瓶） |
| shelf_life_months | INT | 保质期（机油/电瓶等，先进先出+过期预警） |
| is_active | TINYINT | 在售状态 |

### 2.4 part_oenumber 配件OE号关联

| 字段 | 类型 | 说明 |
|---|---|---|
| part_id | BIGINT | |
| oe_no | VARCHAR(32) | OE号/互换号，索引（一号可对应多配件，一配件可有多个号） |
| oe_type | VARCHAR(16) | `oe` 原厂号 / `interchange` 互换号 / `custom` 自定义 |

### 2.5 part_fitment 配件适配车型

| 字段 | 类型 | 说明 |
|---|---|---|
| part_id | BIGINT | |
| brand / series / year_from / year_to | | 适配范围 |
| engine_spec | VARCHAR(32) | 排量/发动机型号限定 |

### 2.6 service_item 服务项目库（工时项目）

| 字段 | 类型 | 说明 |
|---|---|---|
| item_code | VARCHAR(32) | 项目编号，唯一 |
| name | VARCHAR(128) | 如"更换前刹车片" |
| std_hours | DECIMAL(6,2) | 标准工时 |
| hour_price | DECIMAL(12,2) | 工时单价（散客价） |
| category_id | BIGINT | 机修/钣金/喷漆/美容/快保 |
| need_qc | TINYINT | 是否强制质检 |

---

## 3. 工单域

### 3.1 work_order 工单主表

| 字段 | 类型 | 说明 |
|---|---|---|
| wo_no | VARCHAR(32) | 工单号，唯一 |
| wo_type | VARCHAR(16) | `repair` 维修 / `maintain` 保养 / `carwash` 洗车核销 / `insurance` 理赔 / `rework` 返修 |
| status | VARCHAR(32) | 见 3.2 状态机 |
| customer_id | BIGINT | 送修客户（理赔单=车主） |
| vehicle_id | BIGINT | |
| sa_id | BIGINT | 服务顾问 |
| main_tech_id | BIGINT | 主修技师 |
| source | VARCHAR(16) | `walkin` / `appoint` 预约 / `tow` 拖车 / `insurer_push` 保司推送 |
| intake_mileage | INT | 接车里程（必填） |
| fuel_level | VARCHAR(16) | 油量 |
| belongings | JSON | 随车物品登记：[{品名,数量,备注}] |
| fault_desc | VARCHAR(1024) | 客户诉求/故障现象（规范要求≥3项记录） |
| intake_photos | JSON | 环检照片URL数组 |
| diagnosis | VARCHAR(1024) | 诊断结论 |
| urgency | VARCHAR(16) | 紧急程度：`normal` / `urgent` / `safety` 安全隐患（预检报告输出） |
| warranty_flag | TINYINT | 在保车辆：本次维修是否影响厂家保修（预检时标记） |
| promise_deliver_at | DATETIME | 承诺交车时间 |
| actual_deliver_at | DATETIME | 实际交车时间 |
| insurer_id | BIGINT NULL | 保险公司（理赔单） |
| claim_no | VARCHAR(64) | 保司报案号/赔案号 |
| loss_assess_amount | DECIMAL(12,2) | 定损金额（保司核定输入值，非派生） |
| loss_over_bearer | VARCHAR(16) | 超定损差额承担方：`store` 门店自担 / `customer` 车主自补 / `supplement` 追加定损 |
| salvage | JSON | 旧件残值登记：[{品名,残值金额,归属说明}]（残值>100元须向车主和保司说明） |
| parent_wo_id | BIGINT NULL | 返修单关联原工单 |
| quotation_id | BIGINT NULL | 来源报价单 |
| discount_amount | DECIMAL(12,2) | 整单优惠金额（人工输入值，非派生；金额合计走视图 v_work_order_amount） |
| old_part_choice | VARCHAR(16) | 旧件处理：`customer_take` 客户带走 / `store_recycle` 门店回收（报价时勾选，交车时校验执行） |
| settlement_id | BIGINT NULL | 结算单（1对1） |
| suspend_reason | VARCHAR(256) | 挂起原因（待配件/待确认/待追加定损） |

### 3.2 工单状态机

```
created 已接车 → inspecting 检测中 → quoted 已报价 → confirming 待客户确认
   ├─(客户拒绝)→ cancelled 已取消
   └─(确认)→ waiting_parts 待配件(挂起) / working 施工中
working → adding 增项中(挂起,二次确认) → working
working → completed 已完工 → qc 质检中
   ├─(不合格)→ working 返工
   └─(合格)→ settling 待结算 → settled 已结算 → delivered 已交车 → closed 已回访/关闭
理赔单变体：quoted 后插入 loss_assessed 已定损；施工中可 → waiting_supplement 待追加定损(挂起)
洗车核销单简化路径：created → working → settled → delivered（跳过报价/质检）
```

规则：
- 状态只能沿定义流转，回退需权限（店长级）
- 每次流转写 `work_order_status_log`
- 挂起状态（waiting_parts / adding / confirming / waiting_supplement）在车间看板独立分区显示
- 交车节点打印：结算单 + 出门证；旧件按 `old_part_choice` 勾选结果交回客户或门店回收
- 施工中支持上传进度照片、旧件实拍（挂 status_log 附件或明细行 photos 字段）

### 3.7 理赔工单业务规则（wo_type=insurance）

1. **四费分列**：报价单按配件费、工时费、辅料费、管理费分列，管理费自动校验 ≤ 总报价 10%，超出需店长审批
2. **误差控制**：结算时由领域服务计算误差率 = (报价总额 − loss_assess_amount) / loss_assess_amount（报价总额取视图 v_work_order_amount），> 3% 触发预警并强制登记 `loss_over_bearer`（门店自担/车主自补/发起追加定损）
3. **增项复核**：定损清单外新增损伤，须定损员到场书面确认后才可施工——增项明细 `confirm_evidence` 必须含定损员签字件，否则不允许转 working
4. **残值归属**：换下旧件残值 > 100 元时，登记 `salvage` 并留存向车主和保司说明的记录
5. **直赔结算**：结算走挂账（settlement status=credit → 应收保险公司视图 v_customer_ar），车主只付免赔额部分（deductible_amount）
6. **合规公示**：维修价格、配件来源（quality_grade）、维修工期（promise_deliver_at）须可导出公示

### 3.3 work_order_item 工单明细

| 字段 | 类型 | 说明 |
|---|---|---|
| wo_id | BIGINT | |
| item_type | VARCHAR(16) | `part` 配件 / `labor` 工时 / `aux_material` 辅料 / `manage_fee` 管理费 / `other` 其他费用 / `outsource` 外修 |
| ref_id | BIGINT | part_id 或 service_item_id（other 类为空） |
| item_name | VARCHAR(128) | 下单时名称快照（防主数据改名影响历史单） |
| quality_grade | VARCHAR(16) | 配件品质快照（原厂/品牌/拆车件） |
| qty | DECIMAL(12,3) | 数量 |
| unit_price | DECIMAL(12,2) | 单价（配件=售价快照；工时=工时单价） |
| std_hours | DECIMAL(6,2) | 标准工时（labor 行） |
| actual_hours | DECIMAL(6,2) | 实际工时（labor 行，技师报工填写，提成依据） |
| tech_id | BIGINT | 施工技师（labor 行，提成归属） |
| discount_rate | DECIMAL(5,2) | 行折扣 % |
| item_source | VARCHAR(16) | `intake` 接车开单 / `add` 增项 / `supplement` 追加定损 |
| confirm_status | VARCHAR(16) | `pending` / `confirmed` / `rejected`（增项必须 confirmed 才可施工） |
| confirm_evidence | JSON | 确认凭证：签字图/微信确认截图/照片 |
| loss_assess_flag | TINYINT | 理赔单：该项是否在定损单内（对账用） |
| status | VARCHAR(16) | `open` / `done` / `cancelled` |

### 3.4 quotation 报价单 + quotation_item

报价单独立于工单存在（客户可能只询价不修）；确认后转工单。

**quotation**

| 字段 | 类型 | 说明 |
|---|---|---|
| quote_no | VARCHAR(32) | 报价单号，唯一 |
| customer_id / vehicle_id | BIGINT | |
| insurer_id | BIGINT NULL | 理赔报价：按保司协议价套价 |
| status | VARCHAR(16) | `draft` / `sent` 已发客户 / `confirmed` / `rejected` / `expired` / `converted` 已转工单 |
| valid_until | DATE | 有效期 |
| wo_id | BIGINT NULL | 转换后的工单 |
| confirm_evidence | JSON | 客户确认证据（合规：保存3年） |

**quotation_item**：结构同 `work_order_item`（去掉 actual_hours / tech_id / confirm_status），转工单时逐行复制。

### 3.5 work_order_status_log 状态流转日志

| 字段 | 类型 | 说明 |
|---|---|---|
| wo_id | BIGINT | |
| from_status / to_status | VARCHAR(32) | |
| action | VARCHAR(32) | 触发动作：接车/报价/确认/派工/领料/增项/完工/质检/结算/交车/回访 |
| operator_id | BIGINT | 操作人 |
| remark | VARCHAR(512) | |
| created_at | DATETIME | 时间即留痕 |

### 3.6 work_order_quality 三检记录

| 字段 | 类型 | 说明 |
|---|---|---|
| wo_id | BIGINT | |
| check_type | VARCHAR(16) | `self` 技师自检 / `mutual` 组长互检 / `final` 质检终检 |
| checker_id | BIGINT | 检验人 |
| result | VARCHAR(16) | `pass` / `fail` |
| fail_reason | VARCHAR(512) | 不合格原因（fail 则工单回 working） |
| photos | JSON | 检验照片（交车拍照存档） |
| road_test | TINYINT | 是否路试 |

---

## 4. 销售单域（单独买配件）

### 4.1 sales_order 销售单主表

| 字段 | 类型 | 说明 |
|---|---|---|
| so_no | VARCHAR(32) | 销售单号，唯一 |
| so_type | VARCHAR(16) | `retail` 柜台零售 / `wholesale` 同行批发 |
| customer_id | BIGINT | 零售可为散客（匿名客户档案兜底） |
| warehouse_id | BIGINT | 出库仓 |
| status | VARCHAR(16) | `draft` / `confirmed` / `shipped` 已出库 / `settled` / `closed` |
| salesman_id | BIGINT | 开单员（销售提成归属） |
| discount_amount | DECIMAL(12,2) | 整单优惠（输入值；金额合计走视图 v_sales_order_amount） |
| settlement_id | BIGINT NULL | |
| old_part_recycle | JSON | 旧件回收登记：[{品名,数量,抵扣金额}]（卖电瓶收旧件） |
| remark | VARCHAR(512) | |

### 4.2 sales_order_item

| 字段 | 类型 | 说明 |
|---|---|---|
| so_id | BIGINT | |
| part_id | BIGINT | |
| part_name / oe_no / quality_grade | | 下单快照 |
| qty | DECIMAL(12,3) | |
| unit_price | DECIMAL(12,2) | 按客户类型自动带价（零售/批发/会员/协议价） |
| discount_rate | DECIMAL(5,2) | |
| serial_nos | JSON | 序列号（轮胎/电瓶出库时录入） |

### 4.3 sales_return 销售退货

| 字段 | 类型 | 说明 |
|---|---|---|
| return_no | VARCHAR(32) | |
| so_id | BIGINT | 关联原销售单 |
| reason | VARCHAR(16) | `quality` 质量 / `wrong` 错发 / `no_need` 客户不要 |
| status | VARCHAR(16) | `pending` / `approved` / `stocked` 已入库 / `refunded` 已退款 |
| approver_id | BIGINT | 退货需审批 |

明细 `sales_return_item`：so_item_id、退货数量、退款金额。

---

## 5. 结算域（工单/销售单共用）

### 5.1 settlement 结算单

| 字段 | 类型 | 说明 |
|---|---|---|
| settle_no | VARCHAR(32) | 结算单号，唯一 |
| biz_type | VARCHAR(16) | `work_order` / `sales_order` |
| biz_id | BIGINT | 关联单据ID |
| customer_id | BIGINT | |
| amount | DECIMAL(12,2) | 应收总额（含 deductible 部分） |
| deductible_amount | DECIMAL(12,2) | 免赔额/定损差额（客户自付部分，理赔单用） |
| status | VARCHAR(16) | `unpaid` / `partial` / `paid` / `credit` 挂账 / `closed`（实收/挂账金额走视图 v_settlement_paid） |
| cashier_id | BIGINT | 收银员 |
| invoice_status | VARCHAR(16) | `none` / `issued`；发票号、类型另表或JSON |
| settled_at | DATETIME | 结算时间（日结报表口径） |

约束：实收合计（v_settlement_paid）≤ amount，由结算领域服务在事务内校验；挂账额 = amount − 实收合计，派生不落库。

### 5.2 settlement_payment 支付方式明细（混合收款）

| 字段 | 类型 | 说明 |
|---|---|---|
| settlement_id | BIGINT | |
| pay_method | VARCHAR(16) | `cash` / `wechat` / `alipay` / `bank` / `card_balance` 储值 / `card_times` 次卡核销 / `card_package` 套餐核销 / `credit` 挂账 |
| amount | DECIMAL(12,2) | 本次该方式支付金额 |
| member_card_id | BIGINT NULL | 卡支付时关联 |
| card_txn_id | BIGINT NULL | 对应卡流水（核销/扣款即时写流水） |
| paid_at | DATETIME | |

---

## 6. 会员卡域

### 6.1 card_template 卡型定义（售卖方案）

| 字段 | 类型 | 说明 |
|---|---|---|
| template_code | VARCHAR(32) | 唯一 |
| name | VARCHAR(128) | 如"洗车10次卡""充1000送200""保养套餐A" |
| card_type | VARCHAR(16) | `times` 次卡 / `stored` 储值卡 / `period` 期限卡 / `package` 套餐卡 |
| sale_price | DECIMAL(12,2) | 卡面售价 |
| valid_months | INT | 有效期（月），0=不限 |
| --- 次卡/期限卡 --- | | |
| total_times | INT | 总次数（次卡） |
| daily_limit | INT | 每日核销上限（期限卡默认1，防年卡当次卡刷） |
| car_type_surcharge | JSON | 车型补差：{suv:5, mpv:5}（元/次）；可核销项目及折算倍率统一由 card_template_item 定义 |
| --- 储值卡 --- | | |
| gift_amount | DECIMAL(12,2) | 赠送金额（与本金分开记账） |
| discount_rate | DECIMAL(5,2) | 消费折扣（100=不打折） |
| --- 通用规则 --- | | |
| refund_rule | VARCHAR(16) | `list_price` 已核销按门市原价扣回（默认） / `avg_price` 按卡面均价扣回 |
| transferable | TINYINT | 是否允许转卡 |
| multi_vehicle | TINYINT | 是否一卡多车（家庭卡） |
| max_vehicles | INT | 绑定车牌数上限，默认 3 |
| expire_remind_days | INT | 到期前提醒天数，默认 30（短信/小程序推送） |
| grace_days | INT | 到期后宽限期天数，默认 30（宽限期内可办理延期） |
| extend_fee | DECIMAL(12,2) | 延期手续费 |
| extend_limit | TINYINT | 允许延期次数，默认 1 |
| cross_store | TINYINT | 是否跨店核销（连锁） |
| sales_commission | DECIMAL(12,2) | 售卡提成金额/比例 |
| status | TINYINT | 上架/下架 |

### 6.2 card_template_item 卡项目明细（套餐项目 / 次卡折算表）

package 型：定义套餐内项目及次数；times/period 型：定义可核销项目的**扣次折算倍率**（如精洗=2次标准洗），折算表系统内置，员工不可口头改。

| 字段 | 类型 | 说明 |
|---|---|---|
| template_id | BIGINT | |
| service_item_id | BIGINT | 套餐内项目，如"小保养(5W-30全合成4L内)"、"精洗" |
| times | INT | 该项目次数（package 型用） |
| times_cost | DECIMAL(6,2) | 核销扣次倍率，默认 1（times/period 型用，精洗=2 即每次扣2次） |
| material_spec | VARCHAR(256) | 绑定物料规格说明 |

### 6.3 member_card 卡实例

| 字段 | 类型 | 说明 |
|---|---|---|
| card_no | VARCHAR(32) | 卡号，唯一 |
| template_id | BIGINT | |
| customer_id | BIGINT | 持卡人 |
| status | VARCHAR(16) | `inactive` / `active` / `frozen` 挂失 / `expired` / `used_up` / `refunded` |
| vehicle_id | BIGINT NULL | 默认绑定车辆（multi_vehicle=1 时看关联表） |
| --- 余额/次数 --- | | 本金余额、赠送余额、剩余/已核销次数均为 card_txn 派生值，不落库，走视图 v_card_balance / v_card_times |
| --- 通用 --- | | | |
| sold_at | DATETIME | 售卡时间 |
| effective_at / expire_at | DATE | 生效/到期日 |
| extended_times | TINYINT | 已延期次数（≤ card_template.extend_limit） |
| sold_by | BIGINT | 售卡人（提成） |
| sold_settle_no | VARCHAR(32) | 售卡收款单据号 |
| transferred_from | BIGINT NULL | 转卡来源卡ID（换绑不改号则记录历史） |

### 6.4 member_card_vehicle 卡-车绑定（家庭卡）

| 字段 | 类型 | 说明 |
|---|---|---|
| card_id | BIGINT | |
| vehicle_id | BIGINT | |
| bind_at / unbind_at | DATETIME | 换绑留痕 |

### 6.5 card_txn 卡流水（每笔变动一条，只增不改）

| 字段 | 类型 | 说明 |
|---|---|---|
| card_id | BIGINT | |
| txn_type | VARCHAR(16) | `sale` 售卡 / `recharge` 充值 / `consume` 核销扣款 / `refund` 退卡 / `transfer_in` / `transfer_out` / `expire_clear` 到期清零 |
| amount_principal | DECIMAL(12,2) | 本金变动（储值卡，本笔交易事实） |
| amount_gift | DECIMAL(12,2) | 赠送金变动 |
| times_change | INT | 次数变动（次卡，核销为负，按 times_cost 倍率） |
| service_item_id | BIGINT NULL | 核销的服务项目（套餐卡按项目计剩余次数的依据） |
| biz_type / biz_id | | 关联业务单据（核销时 = settlement_payment） |
| revenue_confirmed | DECIMAL(12,2) | 本次确认收入额（**售卡=0记预收，核销时确认**） |
| operator_id | BIGINT | |

### 6.6 member_card_redeem_rule 说明（不落表，落逻辑）

核销校验顺序（写核销服务时按此实现）：
1. 卡状态 = active；已过期但在宽限期内（expire_at + grace_days）→ 引导先办延期（收 extend_fee，extended_times +1，超 extend_limit 拒绝）
2. 车辆在该卡绑定范围内，且绑定车辆数 ≤ max_vehicles
3. 今日核销次数 < daily_limit
4. 服务项目在 card_template_item 范围内
5. **防误核**：同一车牌 5 分钟内重复核销 → 强制二次确认弹窗 + 操作留痕
6. 次卡/期限卡：remain_times ≥ times_cost（折算倍率），按 times_cost 扣次；按 car_type_surcharge 计算车型补差收款
7. 储值卡：principal_balance + gift_balance ≥ 消费额，**先扣赠送金再扣本金**（行业惯例，可按模板配置反转）
8. 套餐卡：对应 card_template_item 剩余次数 ≥ times_cost
9. 跨店核销（cross_store=1）：记核销门店，进店间往来分账；售卡提成只在售卡门店计提一次

### 6.7 退卡折算（refund 逻辑）

```
应退金额 = 实付本金 − 已核销次数 × 单次原价(refund_rule=list_price)
         或 = 实付本金 × (remain_times / total_times)  (refund_rule=avg_price)
应退金额 < 0 时不退不补；赠送余额一律不退。
退卡写 card_txn(refund)，卡状态 → refunded。
```

---

## 7. 洗车核销简易工单（3秒开单路径）

洗车走 `wo_type=carwash` 的简化工单，流程裁剪为：

```
输车牌/扫车牌 → 带出车辆+可用卡列表 → 入场检查(绕车查划痕凹陷,拍照备注,防纠纷)
→ 选洗车类型(普洗/精洗/内饰/打蜡,按折算倍率扣次) → 按工位排号
→ 施工(耗材按台次登记) → 核销确认 → 工单直接 completed
→ 自动生成 settlement(pay_method=card_times) + card_txn → delivered
```

- 不产生报价单、不走质检；入场检查拍照为可选步（纠纷高发店建议开启）
- 无卡客户：pay_method=cash/wechat，工单明细挂洗车服务项
- 洗车提成按台次单独核算：工单 labor 明细 tech_id 归属；与维修单合并结算时提成互不影响
- 工位排号/看板为 P1（新表 wash_bay + wash_queue）

---

## 8. 关键索引建议

| 表 | 索引 |
|---|---|
| work_order | (vehicle_id, status), (customer_id, created_at), (status, store_id), wo_no UNIQUE |
| work_order_item | (wo_id, item_type), (ref_id), (tech_id, item_type) |
| sales_order | (customer_id, created_at), so_no UNIQUE |
| settlement | (biz_type, biz_id), (customer_id, status), (settled_at) |
| member_card | (customer_id, status), card_no UNIQUE, (template_id) |
| card_txn | (card_id, created_at), (txn_type, created_at) |
| part | (pinyin_code), (barcode) UNIQUE, part_no UNIQUE |
| part_oenumber | (oe_no), (part_id) |
| vehicle | (plate_no) UNIQUE, (vin) UNIQUE, (customer_id) |

## 9. 已拍板决策（2026-12-11）

### 9.1 成本核算：移动加权平均 + 序列号件单件实际成本

- 常规配件：出库成本 = 当前移动加权平均单价（由库存流水实时计算，视图 v_part_avg_cost，不落 part 表）
- `serial_managed=1` 的配件（轮胎/电瓶/高价值件）：按单件入库实际成本出库，序列号一一对应
- 影响：库存流水表（后续库存域文档）需带 `cost_price` 出库成本字段；加权平均单价是流水的派生值，3NF 下走视图或领域服务计算

### 9.2 提成规则：技师等级默认比例 + 项目覆写

```
tech_level（技师等级）：level_code / name / labor_commission_rate 默认工时提成比例
   学徒 10% / 中级 15% / 高级 20%（可改）
commission_rule（覆写表）：tech_level_id NULL(=全等级) / service_item_id / rate
   单项目覆写优先于等级默认
```

- 工时提成 = 明细行 `actual_hours × hour_price × 适用比例`，归属 `tech_id`
- **配件销售提成归开单SA**（sales_order.salesman_id / work_order.sa_id），技师不参与配件分成——避免技师推销配件
- 洗车按台次提成：carwash 工单 labor 明细同规则，比例单独配置
- 售卡提成走 `card_template.sales_commission`，归售卡人

### 9.3 预收报表口径：本金记负债、赠送金不入负债

- 售卡收款（本金+赠送金到账）全额记现金流，**仅本金部分挂预收负债**
- **储值卡**核销时按 `本金:赠送金` 比例同步确认收入（`card_txn.revenue_confirmed` = 核销额中本金占比部分 + 赠送金部分一并确认，即核销额全额确认收入、负债按本金占比冲减）
- **次卡/期限卡/套餐卡**核销时按 `售卡实收本金 ÷ 总次数 × 扣次倍率` 摊销预收（consume 流水 `amount_principal` 记负摊销额、`revenue_confirmed` = 摊销额 + 车型补差；套餐卡总次数 = Σ项目次数）。本金随核销递减，`v_card_balance.principal_balance` 即期末未核销负债；退卡退款额 = 剩余本金余额（`refund_rule` 两种规则在摊销口径下收敛为同一值）
- 经营日报固定三行：**今日售卡收款 / 今日核销确认收入 / 期末未核销本金余额（负债）**
- 退卡只退本金余额，与负债口径一致

### 9.4 保司协议价：保司 × 车型级别 × 费用类型

```
insurer_price_item（保司协议价目表）
| insurer_id    | BIGINT      | 保险公司（customer 中 cust_type=insurer） |
| car_level     | VARCHAR(16) | luxury / mid / economy，`all` 表示不分级别 |
| fee_type      | VARCHAR(16) | `labor_price` 工时单价 / `original_discount` 原厂件折扣率 /
                |             | `brand_discount` 品牌件折扣率 / `manage_fee_cap` 管理费率上限 |
| price_value   | DECIMAL(10,4) | 单价（元/工时）或折扣率%或费率上限% |
| effective_from / effective_to | DATE | 协议有效期（历史单按下单时生效版本取价） |
```

- 理赔报价单开单时自动套价：按工单 insurer_id + 车辆 car_level 取现行有效协议
- 管理费率上限与 3.7 节的"管理费≤10%"联动：有协议取协议值，无协议默认 10%

---

## 10. 三范式约定与视图（v0.4）

### 10.1 范式执行口径

- **所有派生值不落库**：单据金额合计、余额、剩余次数、应收余额、最新里程等一律由基表实时计算（视图或领域服务），保证无更新异常
- **例外——单据行快照**（`item_name` / `unit_price` / `quality_grade` 快照）：这不是冗余，而是"交易发生时点的事实"，主数据后续改名/调价不得影响历史单据，属于单据行自身的语义，符合 3NF
- **输入值保留**：`discount_amount`（整单优惠）、`loss_assess_amount`（定损额）等是人工/外部输入，不是派生值
- 视图命名 `v_` 前缀；高频查询若出现性能问题，用缓存或读模型（CQRS 查询侧）解决，不回退到反范式落库

### 10.2 视图清单

| 视图 | 基表 | 计算内容 |
|---|---|---|
| v_work_order_amount | work_order + work_order_item | 按 item_type 分组汇总：配件费/工时费/辅料费/管理费/其他费、行金额(qty×unit_price×discount_rate)、总价(合计−discount_amount)、管理费占比 |
| v_quotation_amount | quotation + quotation_item | 同上（报价单口径） |
| v_sales_order_amount | sales_order + sales_order_item | 销售单行金额与总价 |
| v_settlement_paid | settlement + settlement_payment | 实收合计、挂账额(amount−实收)、按支付方式分组金额 |
| v_customer_ar | settlement + settlement_payment | 客户应收余额：status=credit/partial 的未收合计（含保司直赔） |
| v_vehicle_latest | vehicle + work_order | 最新里程(最近工单 intake_mileage)、上次保养日期/里程(最近 wo_type=maintain 已交车工单)——保养提醒引擎输入 |
| v_card_balance | member_card + card_txn | 储值卡本金余额、赠送金余额（Σ变动） |
| v_card_times | member_card + card_txn + card_template_item | 次卡/期限卡剩余次数(Σtimes_change)、套餐卡按项目剩余次数、今日已核销次数(daily_limit 校验用) |
| v_part_avg_cost | stock(第11节) | 移动加权平均成本 = Σcost_amount/Σqty；serial_managed 件成本按序列号单件价入 stock，均价口径一致 |

### 10.3 一致性校验点（领域服务负责，事务内执行）

| 校验 | 规则 |
|---|---|
| 结算收款 | Σ settlement_payment.amount ≤ settlement.amount |
| 次卡核销 | v_card_times.剩余 ≥ times_cost（折算倍率） |
| 储值核销 | v_card_balance.本金+赠送 ≥ 核销额 |
| 挂账 | v_customer_ar.余额 + 本单挂账额 ≤ customer.credit_limit（超出走审批） |
| 管理费 | v_work_order_amount.管理费占比 ≤ 协议上限（默认10%） |
| 理赔误差 | (报价总额 − loss_assess_amount)/loss_assess_amount > 3% 预警 |

## 11. 库存 / 采购域（v0.5，已建库并验证）

### 11.1 表清单

| 表 | 职责 | 关键字段 |
|---|---|---|
| supplier | 供应商 | settle_type(cash/monthly/per_bill)、credit_period_days |
| warehouse | 仓库（主仓/寄售仓/旧件仓） | is_default、status |
| purchase_order | 采购单 | status: draft/confirmed/partial_received/received/cancelled；金额合计派生走 v_purchase_order_amount |
| purchase_order_item | 采购明细 | qty/unit_price(采购价快照)/received_qty(执行进度状态量) |
| stock | 实时库存（仓×件唯一） | qty、locked_qty(已开单未出库)、cost_amount(库存成本总值状态量)；**均价=cost_amount/qty 为派生值不落库** |
| stock_txn | 库存流水（append-only，成本追溯唯一事实源） | txn_type(purchase_in/wo_issue/wo_return/sale_out/sale_return_in/adjust_in/adjust_out/transfer_out/transfer_in/scrap)、qty_change(+入-出)、cost_price(本笔成本：入库=进价，出库=当时加权均价或序列号单件价，事务事实)、biz_type/biz_id/ref_item_id、serial_no |
| part_serial | 序列号件台账（轮胎/电瓶） | serial_no(part内唯一)、status(in_stock/sold/installed/scrapped)、cost_price(单件实际成本)、in_txn_id/out_txn_id(保存后回填) |

### 11.2 成本核算规则（9.1 决策的落地）

- **移动加权平均**：入库 `cost_amount += qty×进价`；出库按当前均价 `avg = round(cost_amount/qty, 4)` 计价并同额扣减总值；清零时 cost_amount 归 0 防尾差。
- **序列号件单件成本**：收货逐件登记 part_serial（成本=该件进价），出库必须指定 serial_no，成本按该件 cost_price，不走均价；stock 表数量/总值同步维护，v_part_avg_cost 口径统一。
- **工单退库**：按原出库流水（stock_txn 按 ref_item_id+serial_no 定位）的 cost_price 回冲，保证工单成本口径一致；退库量 ≤ 原出库量。
- **工单成本闭环**：领料/退库流水挂 biz_type='work_order'、ref_item_id=工单明细行，v_wo_cost 实时归集材料成本；工单毛利 = v_work_order_amount.总价 − v_wo_cost.material_cost（视图联查，派生不落库）。
- 状态约束：工单 settled/delivered/closed/cancelled 不能领料；采购单只有 confirmed/partial_received 可收货，收货量不得超过订购量。

### 11.3 新增视图

| 视图 | 来源 | 输出 |
|---|---|---|
| v_part_avg_cost | stock | 配件跨仓总数量、成本总值、移动加权均价 |
| v_purchase_order_amount | purchase_order + item | 订购金额、已收货金额 |
| v_wo_cost | stock_txn | 工单材料成本 = Σ(−qty_change×cost_price)，领料与退库自动对冲 |

### 11.4 冒烟验证记录（2026-12-11）

采购 10@50 + 10@70 → 均价 60 ✓；序列号件 SN-B1@300/SN-B2@320 单件登记 ✓；领料 5 成本 300、退库 2 按原价 60 回冲、SN-B2 出库成本 320（非均价310）✓；v_wo_cost=500 ✓；库存不足拦截、settled 工单禁领料、超订购量收货拦截 ✓。

## 12. 审批流与报表域（v0.6，已建库并验证）

### 12.1 approval_log（统一审批日志）

单表演进方案：不建审批模板/审批实例多表，六类审批共用一个 append-only 日志表，审批链序列化在 chain_json 中（小店审批链短且固定，够用且改动成本低）。

| 字段 | 说明 |
|---|---|
| biz_type | quotation_price / wo_discount / settlement_amount / credit / card_refund / stock_adjust |
| biz_id / biz_no | 关联业务单据 |
| summary / reason | 审批摘要（含金额、上限等）+ 发起原因（必填） |
| amount | 审批涉及金额（优惠额/新结算额/挂账额/退款额/差异量） |
| snapshot_json | 发起时业务快照（前后值、重算依据） |
| chain_json | 审批链节点数组：`[{step, roleCode, status, approverId, decidedAt, comment}]` |
| current_step / status | 当前节点序号 / pending/approved/rejected/cancelled |
| requester_id | 发起人 |
| consumed_at | 业务动作核销时间（防一单多用；终审即执行的类型在终审时写入） |

规则：
- 审批人角色须包含当前节点 roleCode，或具备 manager（店长可代行任意节点）；驳回即终止，不可再审
- **终审即执行**：wo_discount（工单 ApplyDiscount）、settlement_amount（结算 AdjustAmount，重算收付状态）、card_refund（终审按折算重算并执行 Refund）、stock_adjust（按快照目标数量补差，写 adjust_in/adjust_out 流水）——执行与审批状态推进在同一 SaveChanges 事务内
- **通过后消费**：credit（挂账时 settlement.CreditAsync 校验并核销）、quotation_price（报价发送 SendAsync 校验底价违规并核销）
- 业务门槛：整单优惠 ≤ 应收总额 10% 直接生效，超限发起审批；报价底价 = 配件行实价（单价×折扣率/100，保留2位） < 该件采购价 即违规；同一单据不允许并存多张同类型待审单
- 退卡退款审批链两级：finance 初审 → manager 终审

### 12.2 销售单出库联动（sale_out）

- `POST /api/sales-orders/{id}/ship`：仅 confirmed 状态可出库；逐行扣减默认仓 stock——序列号件必须提供等量 serial_no，逐件 MarkOut（status=sold、回填 out_txn_id）按单件成本计价；非序列号件按移动加权均价 ApplyOutbound
- 每行写一条 `stock_txn`：txn_type=sale_out、qty_change=−qty、biz_type='sales_order'、ref_item_id=销售明细行，成本口径与领料一致，可供毛利分析

### 12.3 报表域视图

| 视图 | 粒度 | 输出（供 /api/reports/*） |
|---|---|---|
| v_daily_revenue | 日×支付方式 | amount 收款额、pay_count 笔数（settlement_payment 口径，含卡支付/挂账） |
| v_tech_performance | 技师×日 | wo_count 工单数、labor_amount 工时费（按工单明细 discount_rate 折算；未指派技师归"未指派"） |
| v_stock_slow_moving | 仓×件 | qty、cost_amount、last_out_at、idle_days=DATEDIFF(NOW, 最近出库, 无出库取建行日)（呆滞=idle_days≥阈值） |
| v_customer_consumption | 客户×结算单 | paid_amount、last_paid_at（客户排行按客户汇总） |

四个端点均挂 report:view；slow-moving 的 cost_amount 按 data:cost:view 脱敏（无权限返回 null）。

### 12.4 冒烟验证记录（2026-12-14）

六类审批各发一单 + 1 张驳回：库存调整 17→15 终审执行 ✓；整单优惠 150（>10% 上限 60）审批执行 ✓；报价底价审批后发送并核销 ✓；结算金额 60→58 终审重算 ✓；超信用挂账审批后结算单转 credit、客户应收 2208 ✓；退卡两级审批终审重算退款 200 ✓；驳回单不产生业务变更 ✓。角色节点拦截（越级 400/无码 403）、一单不可重用 ✓。销售单确认前禁出库、出库后库存 15→13、成本 900→780、SN-B1 sold ✓。报表四端点数据与 SQL 直查一致，成本/手机号脱敏生效，无身份 401 ✓。

## 13. 保险理赔域（v0.7，已建库并验证）

### 13.1 insurer_price_item（保司协议价）

按 §9.4 落地：`insurer_id + car_level(luxury/mid/economy/all) + fee_type(labor_price/original_discount/brand_discount/manage_fee_cap) + price_value + effective_from/effective_to`，软删（deleted_at）。取价规则：按今天取各费用类型生效版本中 effective_from 最新者；先取车辆 car_level 精确匹配，缺失则回退 `all`。示例种子：保司 customer id=5，mid 工时 120/原厂 90%/品牌 80%/管理费 8%；all 工时 100/原厂 95%/品牌 85%/管理费 10%。

### 13.2 理赔工单与定损登记（复用 work_order）

- 字段沿用已有模型：`wo_type=insurance`、`insurer_id`、`claim_no`、`loss_assess_amount`、`loss_variance_rate`、`loss_over_bearer(store/customer/supplement)`、`salvage`（JSON `{amount,note}`）
- 立案/定损：`POST /api/work-orders/{id}/insurance-claims`（insurance:manage）校验保司客户类型为 insurer；定损金额回填时若工单处于 quoted 则流转 loss_assessed；旧件残值 >100 元必须填写去向说明
- 误差预警：误差率 = |(维修报价−定损金额)/定损金额|×100%，>3% 时结算前强制要求登记 loss_over_bearer，否则 `CheckLossVariance` 拦截
- 理赔台账：`GET /api/insurance/claims` 按工单类型 insurance 联查客户/车辆/保司并汇总明细金额

### 13.3 报价自动套价

`POST /api/quotations` 携带 insurer_id 时，按车辆 car_level 读取保司现行协议价：labor 行单价覆写为 labor_price；part 行按 quality_grade（original/brand）覆写 discount_rate；管理费上限取 manage_fee_cap（缺省 10%），沿用 `CheckManageFeeCap` 强校验。前端新建报价单页选择保司后实时预览现行协议。

### 13.4 直赔结算口径

- 从理赔工单生成结算单：`settlement.customer_id = insurer_id`（客户记保险公司），`amount = wo.TotalAmount`，`deductible_amount = 车主自付免赔额`（0≤免赔额≤总额）
- 免赔额由车主现场以普通收款方式支付（settlement partial），余额挂账时不校验保司 credit_limit、不要求超限审批，挂账后进 v_customer_ar 记保司应收
- 生成前调用 `wo.CheckLossVariance()`；工单未登记保司或保司类型不符直接拦截

### 13.5 权限与冒烟验证记录（2026-12-14）

- 新增操作码 28 `insurance:manage`（立案/定损，sa/manager）、29 `insurance:price`（协议价维护，manager）；schema.sql v0.7 段与实时库同步（permission=29、insurer_price_item=8）
- 冒烟：协议价 CRUD/生效日期取最新/车型回退 all ✓；报价套价 工时 120、原厂 90%、品牌 80% ✓；理赔工单接车立案→定损 200（误差 +20%）登记门店承担→转入结算→免赔额 50 收款→余额 190 挂账（保司不占额度）✓；理赔台账展示保司/报案号/定损/误差/承担 ✓

## 14. 多门店底座（v0.8，已建库并验证）

### 14.1 新增表

| 表 | 关键列 | 说明 |
|---|---|---|
| `store` | store_no / name / short_name / addr / phone / status | 门店主档，独立核算主体；不归属任何门店，故无 store_id |
| `user_store` | user_id / store_id / access_level | 用户-门店授权；`write` 可写，`read` 跨店只读（C-06） |

种子：成都高新店（id=1，S001）、成都天府店（id=2，S002）；7 个演示用户均可写高新店，店长可写天府店，财务对天府店只读（演示跨店只读）。

### 14.2 store_id 的生效范围

按 C-05“档案全网共享、账务按店独立”，`store_id` 只在**计入门店账的业务单据**上做查询过滤：

- 工单域：work_order / work_order_item / work_order_status_log / work_order_quality
- 报价域：quotation / quotation_item
- 结算域：settlement / settlement_payment
- 销售域：sales_order / sales_order_item / sales_return / sales_return_item
- 会员卡：member_card / card_txn（卡模板作为链级规则暂共享）
- 采购与库存：purchase_order / stock / stock_txn / part_serial / warehouse
- 管控：approval_log

客户 / 车辆 / 配件主档 / 供应商 / 服务项目 / 保司协议价**不加门店过滤器**，全集团共用（P1 再按客户归属做行级可见性）。

### 14.3 运行时约定

- 身份：`X-Operator-Id`；门店：`X-Store-Id`（缺省取 app_user.store_id 主属门店）
- 无授权门店 → 403；有 read 授权 → GET 放行、POST/PUT/DELETE 一律 403（“跨店只读授权，不能写入”）
- 新单据写入时 EF 统一盖 `store_id = 当前门店`，同时盖 created_by/updated_by（C-07 留痕起步）
- 单据编号仍全局连续（IgnoreQueryFilters 取最大号），避免两店同日重号
- 报表视图尚未按门店切分，随阶段2“报表按角色/门店收口”一并处理

## 15. 权限矩阵对齐（v0.9，已建库并验证）

表结构无新增；变更集中在权限种子与 4 个报表视图（迁移脚本 docs/sql/20261215_rbac_phase2.sql，已并入 docs/sql/schema.sql 末尾）：

- `permission` 新增 30-47：模块查看码（intake/wo/quotation/settle/insurance/approval/card/stock/purchase/sales/master:view）、数据视角码 `data:wo:all:view` / `data:report:all:view`、报表码 `report:revenue|tech|slow-moving|customer`、`purchase:request`
- `role_permission` 按 v0.9 矩阵重建新码映射，并移除 sa 的 settle:create/settle:pay/sales:ship、qc 的 report:view
- 视图 `v_daily_revenue`、`v_tech_performance`、`v_stock_slow_moving`、`v_customer_consumption` 增加 `store_id` 列并纳入 GROUP BY（客户消费视图按 settlement.store_id 归属），供报表按门店收口
- 报表行级收口：技术员绩效在无 data:report:all:view 时按 `tech_id = 当前用户` 过滤；客户排行按 `work_order.sa_id = 当前用户` 过滤；前端页签按权限过滤并在非全店视角展示范围提示

## 16. 阶段3 基础资料（v1.0，已建库并验证）

迁移脚本 docs/sql/20261215_masterdata_phase3.sql（已并入 docs/sql/schema.sql 末尾）。覆盖需求 REQ-MD-05/07/08/09/14、REQ-QT-07。

### 16.1 新表与字段变更

**`part_price_policy` 配件价格政策**
- `part_id`：适用配件；`store_id`：0 = 全网默认政策，>0 = 指定门店政策（不纳入 StoreScopedTypes，按 store_id 显式查询/写入，跨店可读）
- 四类价格列均 DECIMAL(12,2) NULL：`retail_price` 零售价 / `wholesale_price` 批发价 / `member_price` 会员价 / `min_sale_price` 最低售价（低于触发审批）；至少填一项，均不得为负
- `effective_from` DATE 必填：生效日期（`effective_from <= 今日` 才生效）；`is_active` 1/0；`remark`；`deleted_at` 软删除
- 索引：`idx_ppp_part_store_date (part_id, store_id, effective_from)`、`idx_ppp_store (store_id)`
- 校验：同一 `(part_id, store_id, effective_from)` 不允许重复（编辑排除自身）；store_id > 0 时门店须存在且启用；删除为软删除（写 deleted_at）
- 权限上下文：门店写操作受跨店只读约束（read 门店 403）

**`service_item_store_price` 服务项目门店工时价**
- `(service_item_id, store_id)` 唯一键 `uk_svc_store`；`hour_price` DECIMAL(12,2) NOT NULL 不得为负
- 用于覆盖 `service_item.hour_price` 基础工时价（REQ-MD-07）；同店重复保存为覆盖更新，删除为物理删除（表含 deleted_at 列但仓储 Remove，删除后回退基础价，避免唯一键冲突）
- `GET /api/service-items` 返回 `HourPrice` = 当前门店生效覆盖价（无覆盖则为基础价）、`BaseHourPrice` = 基础价

**`supplier.credit_code`**
- VARCHAR(18) NULL，AFTER `name`；唯一索引 `uk_supplier_credit_code`（MySQL 唯一索引允许多个 NULL，未填不受限）
- 服务层校验：trim + 转大写；非空时必须 18 位 ASCII 大写字母/数字；排除自身后查重（REQ-MD-08）

### 16.2 价格解析与底价守卫

- `PricingResolver.ResolvePartsAsync`：当前门店最新生效政策（`effective_from <= 今日` 且 `is_active`，按 `effective_from DESC, id DESC`）→ 默认政策（store_id=0，同排序）→ 配件基础价，字段级回退；`MinSalePrice` 仅来自价格政策（无政策则为空）
- `/api/part-archive` 列表（EnrichRowsAsync）与 `/api/parts/{id}` 均以当前门店政策覆盖 Retail/Wholesale/Member/MinSalePrice（store2 配置政策后返回 520/400，store1 无政策回退基础价）
- `QuoteFloorGuard.FindAsync`（报价单明细保存/发送）：行折后价 `Round(UnitPrice * DiscountRate / 100, 2)` 低于底价即拦截，底价 = 当前门店生效最低售价，无最低售价政策时回退 `part.purchase_price`；错误文案含“底价”，前端报价详情识别后弹出「低于最低售价（底价）审批」提示（REQ-QT-07）
- 审批链：拦截后可提交审批（approval_log），经理通过后发送时消费审批放行；验证记录：store2 报价 390 < 400 拦截 → 审批通过 → 发送 sent；store1 无政策回退采购价 300：290 拦截、310 放行

### 16.3 停用占用校验（REQ-MD-14）

- 配件停用（`MasterDataAppService.EnsurePartCanDeactivateAsync`，覆盖配件档案编辑与 `PUT /api/parts/{id}` 等停用入口）：存在以下任一即拒绝并返回具体占用项——跨门店库存合计 > 0、在途采购单（Confirmed/PartialReceived 且未收齐）、未完成工单（未结算/交付/关闭/取消的工单配件行）、未关闭报价单（Draft/Sent/Confirmed 的配件行）、未完成销售单（Draft/Confirmed 的销售配件行）
- 仓库停用（`MasterDataAppService` 仓库更新时校验）：存在库存 > 0 或在途采购单（Confirmed/PartialReceived）即拒绝
- 验证：part 101（库存 2）、part 100（库存 31）、wh1（总库存 33）均被拦；wh2 无库存可停用并已还原

### 16.4 员工主属门店与兼管门店（REQ-MD-09）

- `app_user.store_id` = 主属门店；`user_store` = 兼管门店（access_level write/read），未携带 `X-Store-Id` 时回退主属门店
- 新端点：`GET /api/master/stores`（门店下拉）、`GET /api/employees`（员工列表含主属店与兼管店）、`PUT /api/employees/{id}/stores`（主属店 + 兼管门店设置，仅 master:manage）
- 验证：管理器可读写两店；修改 user6 为 store1 write / store2 read 后权限生效并已还原

### 16.5 端点与权限

| 方法+路径 | 权限 | 说明 |
|---|---|---|
| GET `/api/parts/{id}/price-policies` | master:view | 当前/指定配件的政策列表 |
| POST `/api/parts/{id}/price-policies` | master:manage | 新增政策（含生效日期、四类价格、store 0 或门店） |
| PUT/DELETE `/api/price-policies/{id}` | master:manage | 更新/软删政策 |
| GET `/api/service-items/{id}/store-prices` | master:view / quotation:view / wo:view / card:view 任一 | 服务项目门店价列表 |
| PUT `/api/service-items/{id}/store-prices/{storeId}` | master:manage | 新增/覆盖门店工时价 |
| DELETE `/api/service-item-store-prices/{id}` | master:manage | 删除门店工时价（物理删除） |
| GET `/api/master/stores` | master:view / master:manage | 门店下拉 |
| GET `/api/employees` | master:view | 员工列表（主属+兼管） |
| PUT `/api/employees/{id}/stores` | master:manage | 设置主属店与兼管权限 |
| GET `/api/part-archive`、`/api/parts/{id}` | master:view / 公共选择器场景 | 返回当前门店覆盖价与 MinSalePrice |

### 16.6 冒烟验证记录

- API：政策 CRUD/重复校验/未来生效日期/停用/回退全部通过；门店切换后 `/api/part-archive`、`/api/parts/101` 返回 store2 价 520/400；底价审批链路（拦截→审批→通过→发送放行）通过；服务项目门店价增删与当前门店价刷新通过；供应商信用代码 trim+大写、17 位报错、重复查重、排除自身通过；员工门店读写与跨店只读约束通过；配件/仓库停用占用拦截通过；测试数据全部清理还原
- 浏览器（manager，真实点击）：配件档案最低售价列、详情价格政策区块新增/编辑/删除与门店切换；报价单低于最低售价保存弹审批提示与「低于最低售价（底价）审批」文案；供应商档案信用代码列展示、17 位报错、小写自动转大写保存；服务项目门店价弹窗增删与列表当前门店价刷新；员工门店页签展示主属/兼管并可切换读写；配件停用错误提示展示；行点击打开编辑弹窗（修复四处 `@row-click` 三元表达式绑定）

## 17. 阶段4 业务硬规则（v1.1，已建库并验证）

迁移脚本 docs/sql/20261215_phase4_hardrules.sql（已并入 docs/sql/schema.sql 末尾）。覆盖环检与委托书、三级质检、作废前置、报价版本/锁货、结算税额与日结红冲、采购单据链、销售退货、库存批次/调拨/盘点、八类审批四页签、append-only 审计日志。权限码扩展至 58 个（48-58，见 permission-matrix.md 5.8）。

### 17.1 既有表加列

- `work_order`：`inspection_completed`（环检完成）、`poa_signed`（委托书已签，未签不得进入报价）、`rework_flag`（返工单，不计提成）、`void_reason`
- `quotation`：`version`（当前版本号）、`confirmed_version`（客户确认版本）、`confirmed_by`、`confirmed_at`
- `settlement`：`red_flushed_at`、`red_flush_of_id`（重开单关联原单）；唯一键 `uk_biz` 改为普通索引 `idx_biz (biz_type, biz_id)`，允许红冲后重开同业务单
- `purchase_order_item.tax_rate`（默认 13.00）；`stock_txn.batch_no`；`part.batch_managed`；`warehouse.warehouse_type`（normal/transit）、`warehouse.stocktake_frozen`
- `customer.merged_into_id`；`sales_order_item.returned_qty`；`sales_return`：`no_source`、`remark`、`refund_amount`、`approval_id`；`sales_return_item`：`part_id`、`resellable`、`cost_price`、`serial_nos`
- `stocktake.store_id`（纳入多门店隔离，schema.sql 已含）

### 17.2 新表（24 张）

- 工单/质检：`work_order_inspection`（环检四维三档 JSON + 照片 + 随车物品 + 委托书类型/签字）
- 报价/锁定：`quotation_version`（版本历史，旧版本只读）；`stock_lock`（配件锁定，报价确认锁货，工单作废前必须释放）
- 结算：`settlement_tax_line`（服务 6% / 货物 13% 分行）；`daily_close`（按支付方式汇总 + 现金盘点 + 差异说明 + 交班签字，`uk_store_date_shift`）；`settlement_redflush`（红冲记录，原单永久留痕）
- 采购链：`purchase_requisition` / `_item`（申请单）；`purchase_receipt` / `_item`（到货验收）；`purchase_inbound` / `_item`（入库含费用分摊）；`purchase_invoice`（发票）；`purchase_payable`（应付）；`purchase_payment`（付款）；`purchase_return` / `_item`（采购退货，须关联源入库，否则报废）
- 库存：`stock_batch`（批次/效期/FIFO）；`stock_transfer` / `_item`（调拨六阶段 + 在途虚拟仓 + 内部结算双签）；`internal_settlement`（内部结算）；`stocktake` / `_item`（全盘/抽盘/循环盘点，冻结仓库 + 差异原因分类 + 审批）
- 审批/审计：`approval_cc`（抄送）；`audit_log`（append-only：biz_type/biz_id/biz_no/action/summary/before_json/after_json/operator_id/created_at）；`sys_config`（`purchase_match_tolerance_pct` 默认 1%，采购三单匹配容差）

### 17.3 业务硬规则落点

- 环检与委托书：四维（外观/内饰/机舱/路试等）结构项 + ≥8 张照片 + 损伤特写；随车物品/油量（0/8~8/8）；客户陈述；电子/扫描委托书签字；环检未完成或委托书未签拦截报价
- 三级质检：自检/互检/终检；终检人 ≠ 施工技师；终检不合格自动生成返工单（rework_flag=1，不计提成）回到施工中；工单流转至结算前要求三级全部通过
- 工单作废前置：`GET /api/work-orders/{id}/void-check` 返回锁定未释放、已发料未退、已收款未冲等阻断项清单；`POST /api/work-orders/{id}/void` 释放锁货、退料、冲回收款并记录作废原因
- 报价版本/锁货：每次修改生成新版本，旧版本只读；确认记录版本号+确认人+时间；确认后按可用库存锁货，不足时给出调拨/急采/替代件回退提示
- 结算与日结：服务 6% / 货物 13% 税目行；日结按支付方式汇总 + 现金实盘 + 差异说明必填 + 交班签字；红冲保留原单并支持重开（red_flush_of_id），红冲需审批时可走 `red-flush-requests`
- 采购单据链：申请 → 采购单 → 到货验收 → 入库（费用按金额/数量/重量分摊，不含税单价+税额单列）→ 发票 → 应付 → 付款；支持部分收货；三单匹配容差可配置（sys_config），超差走审批（purchase_mismatch）；采购退货须指定源入库单，无源按报废处理
- 销售退货：有源按原单原价冲回（校验可退数量 returned_qty）；无源退货须先提交审批（no_source_approval）再建单；可再销售回库/报废；恢复序列号/批次与退款
- 库存：批次 FIFO 出库；盘点全盘/抽盘/循环，开始即冻结仓库出入库，差异需原因分类并按需审批，提交通过后解冻；调拨六阶段（草稿→提交→出库→在途→入库→完成）+ 在途虚拟仓（TRANSIT-*）+ 调拨性质 + 内部结算双签；库存查询展示在库/锁定/可用/在途
- 八类审批与四页签：低于底价/整单优惠超限/修改结算金额/超额度挂账/退卡退款/库存调整/价格调整/客户合并 + 采购三单差异（快照上下文含毛利/信用/历史价等）；四页签 pending/initiated/done/cc；驳回原因必填；抄送可增查
- 审计日志：关键操作写入 before/after JSON，仅追加；`GET /api/audit-logs` 支持业务类型/关键字/日期范围分页查询

### 17.4 端点与权限

| 方法+路径 | 权限 | 说明 |
|---|---|---|
| GET/POST `/api/work-orders/{id}/inspections` | wo:view / wo:inspect | 环检读取/保存（≥8 照片、损伤特写、随车物品油量、客户陈述） |
| POST `/api/work-orders/{id}/poa` | wo:inspect | 委托书电子/扫描签字 |
| GET/POST `/api/work-orders/{id}/qc` | wo:view / wo:qc | 三级质检读取/提交 |
| GET `/api/work-orders/{id}/void-check` | wo:view 或 wo:void | 作废前阻断项清单 |
| POST `/api/work-orders/{id}/void` | wo:void | 作废（释放锁/退料/冲收款） |
| GET `/api/quotations/{id}/versions`、`lock-check` | quotation:view | 版本历史 / 锁货检查与替代建议 |
| POST `/api/quotations/{id}/release-locks`、`confirm`、`reject`、`convert` | quotation:manage | 释放锁定 / 确认版本+确认人 / 驳回 / 转单 |
| POST `/api/settlements/{id}/red-flush` | settle:redflush | 红冲并保留原单 |
| POST `/api/settlements/{id}/red-flush-requests` | settle:redflush 或 approval:submit | 红冲审批申请 |
| GET `/api/settlement-redflush` | settle:view | 红冲记录 |
| GET `/api/daily-close/preview`、`GET/POST /api/daily-close` | settle:daily-close / settle:view | 日结预览 / 提交 / 历史 |
| GET/POST `/api/purchase-requisitions`、`GET .../{id}`、`submit`、`convert` | purchase:view / purchase:request 或 purchase:manage / purchase:manage | 采购申请与转采购单 |
| POST `/api/purchase-receipts`、`.../{id}/inbound` | purchase:receive | 到货验收 / 入库（费用分摊+税额） |
| GET `/api/purchase-receipts/{id}`、`/api/purchase-inbounds/{id}` | purchase:view | 验收/入库详情 |
| GET `/api/purchase-orders/{id}/receipts`、`inbounds`、`invoices` | purchase:view | 采购单单据链查询 |
| POST `/api/purchase-orders/{id}/invoices` | purchase:manage | 登记发票并生成应付 |
| GET `/api/purchase-payables`、`.../{id}/payments` | purchase:view | 应付与付款记录 |
| POST `/api/purchase-payables/{id}/payments` | purchase:pay | 付款 |
| POST `/api/purchase-orders/{id}/mismatch-approvals` | purchase:pay 或 purchase:manage 或 approval:submit | 三单差异审批 |
| GET `/api/purchase-returns`、`.../{id}`、POST `/api/purchase-returns` | purchase:view / purchase:return | 采购退货（须关联源入库，否则报废） |
| GET/PUT `/api/sys-config/purchase-tolerance` | purchase:view / purchase:pay 或 purchase:manage | 三单匹配容差 |
| GET `/api/sales-returns`、`.../{id}`、POST `/api/sales-returns`、`.../{id}/refund` | sales:view / sales:return | 销售退货列表/详情/原单退货/退款 |
| POST `/api/sales-returns/no-source-requests`、`no-source` | sales:return | 无单退货审批申请 / 凭审批建单 |
| GET `/api/stock-batches`、`/api/stock-transfers`、`.../{id}`、`/api/stock-transfer-warehouses` | stock:view | 批次 / 调拨 / 在途仓选项 |
| POST `/api/stock-transfers`、`.../{id}/submit`、`outbound`、`inbound` | stock:transfer | 调拨建单与阶段流转 |
| GET `/api/internal-settlements`、POST `.../{id}/sign` | stock:view 或 settle:view / stock:transfer 或 settle:create 或 settle:pay | 内部结算与双签 |
| GET `/api/stocktakes`、`.../{id}`、POST `/api/stocktakes`、PUT `.../items/{itemId}`、POST `.../submit` | stock:view / stock:stocktake | 盘点建单/录数/提交（冻结仓库） |
| GET/POST `/api/approvals/{id}/cc`、GET `/api/approvals?tab=&bizType=` | approval:view / approval:submit 或 approval:approve | 审批四页签与抄送 |
| POST `/api/price-adjustments`、`/api/customers/merge-requests` | approval:submit 或 master:manage | 价格调整 / 客户合并审批申请 |
| GET `/api/audit-logs` | audit:view | 审计日志分页查询 |

### 17.5 冒烟验证记录

- 浏览器（manager，真实点击 + 无控制台报错）：审批中心四页签、采购/挂账/整单优惠快照上下文（含申请明细与历史采购价参考表）、抄送列表与添加；价格调整申请与驳回校验（驳回原因必填）、客户合并校验；日结预览/现金差异说明必填/历史；审计日志筛选与前后 JSON 详情；采购单详情到货验收单/入库/发票应付与容差设置；销售单与退货页签、无单退货申请；库存六页签（实时库存含在途、流水、批次、调拨、盘点、内部结算）；工单详情环检与委托书/三级质检/状态记录/红冲重开及录入弹窗；报价版本历史与确认；结算税目行与红冲记录
- 清理：阶段4 冒烟数据已全部清除并还原库存/序列号/配件/客户基线，API 健康检查 73 表

## 18. 员工提成（阶段5）

### 18.1 新增表

- `commission_policy`（提成规则，按门店独立）：`rule_name`、`commission_type`（wo_labor/wo_part/wo_revenue/sales/card_sale）、`target_role`、`target_user_id`（适用对象三选一：全员/指定角色/指定员工）、`calc_mode`（percent/fixed）、`rate DECIMAL(12,4)`、`effective_from DATE`、`is_active`、`remark`；索引 `idx_commission_policy_store(store_id,is_active,commission_type)`、`idx_commission_policy_user(target_user_id)`
- `commission_record`（提成记录，按门店独立）：`source_type`（work_order/sales_order/card_sale）、`source_id/source_no/source_item_id`、`settlement_id/settlement_no`、`user_id/user_name/role_code`、`commission_type`、`rule_id/rule_name`、`base_amount DECIMAL(12,2)`、`calc_mode`、`rate DECIMAL(12,4)`、`commission_amount DECIMAL(12,2)`、`status`（pending/confirmed/paid/reversed）、`settle_date`、`confirmed_at/by`、`paid_at/by`、`reversed_at/by`、`reverse_reason`、`remark`；唯一索引 `uk_commission_record(store_id, settlement_id, source_type, source_item_id, user_id, commission_type)` 保证同一结算单幂等；另建 `(user_id, settle_date)`、`settlement_id`、`(source_type, source_id)`、`(commission_type, status)` 索引
- 既有 `commission_rule`（早期技师等级/服务项目覆写表，字段 tech_level_id/service_item_id/rate/store_id）为基线遗留结构，原样保留不写入；新提成规则另起 `commission_policy`。迁移脚本 `docs/sql/20261215_phase5_commission.sql`，`schema.sql` 同步追加；库表 75 张、操作码 62 个

### 18.2 自动计提与状态流转

- 触发：结算单进入 `paid`/`credit`（`SettlementAppService.PayAsync` / `CreditAsync`）时调用 `CommissionAppService.GenerateForSettlementAsync`；同一结算单已有记录则跳过（`ExistsForSettlementAsync` + 唯一索引双保险）
- 计提对象与基数：
  - `wo_labor`：工单有效工时明细（item.Status ≠ cancelled），对象 `item.TechId ?? wo.MainTechId`，基数 = 明细 `LineAmount`
  - `wo_part`：工单配件明细，对象 = 工单前台 `wo.SaId`，基数 = 明细 `LineAmount`
  - `wo_revenue`：工单整单产值，对象 = 工单前台，基数 = `wo.TotalAmount`（每个工单一条，source_item_id=0）
  - `sales`：销售单明细，对象 = `so.SalesmanId`，基数 = 有效数量 × 单价 × 折扣率（`(qty - returned_qty) * unit_price * discount_rate / 100`）
  - `card_sale`：售卡结算，对象 = 卡 `SoldBy`，基数 = 结算金额；若卡模板 `sales_commission > 0` 则直接按定额计提（rule_id 为空，规则名记为「卡模板销售提成（模板名）」）
  - 返工不计提成（REQ-WO-14）：`rework_flag=1`、`wo_type=rework` 或 `parent_wo_id` 非空的工单整单跳过
- 规则命中：仅启用且 `effective_from <= 计提日` 的规则；优先级「指定员工(3) > 指定角色(2) > 全员通用(1)」，同优先级取 `effective_from` 最新、再按 id 最大；比例计提四舍五入保留 2 位，定额直接取规则 rate；无命中规则不提计
- 状态机：`pending` 待确认 → `confirmed` 已确认（`POST /api/commissions/confirm`，仅 pending）→ `paid` 已发放（`POST /api/commissions/pay`，仅 confirmed）；冲回 `reversed` 仅由红冲/作废触发
- 红冲与作废冲回：结算红冲 `ReverseForSettlementAsync`（按 settlement_id），工单作废 `ReverseForSourceAsync("work_order", woId)`；已发放记录冲回时在原因后追加「（已发放，需从下期工资扣回）」；记录与主流程同一事务保存

### 18.3 规则审批

- 规则维护：`commission:rule`（manager）可直接新建/编辑/停用；停用为软停用（`is_active=0`），不影响历史记录
- 变更申请：无 `commission:rule` 但有 `commission:view` 的角色（如 finance）可提交 `POST /api/commission-rules/requests`（action=create/update、ruleId、规则内容、申请原因必填），写入 `approval_log`（biz_type=`commission_rule`，审批链 `["manager"]`，snapshot 为 camelCase 规则快照）
- 校验：同一规则已有待审批申请时拒绝重复提交（`HasPendingAsync("commission_rule", ruleId)`）；审批通过时 `HardRulesAppService.ExecuteApprovalAsync` 白名单路由到 `ApplyApprovedRuleAsync`，按快照创建/更新规则；驳回不落库
- 规则校验：名称必填 ≤64 字；类型/计算方式枚举内；rate>0，percent ≤100，fixed ≤100000；适用对象三选一且员工须为在职用户；生效日期默认当天

### 18.4 端点与权限

| 方法+路径 | 权限 | 说明 |
|---|---|---|
| GET `/api/commissions`、`/api/commissions/summary` | commission:view | 提成明细分页 / 员工汇总（按员工分组含待确认/已确认/已发放/已冲回/有效合计） |
| GET `/api/commissions/my`、`/api/commissions/my-summary` | commission:self | 仅本人提成明细/汇总（忽略传入 userId，强制 X-Operator-Id） |
| POST `/api/commissions/confirm`、`/pay` | commission:settle | 批量确认（pending→confirmed）/ 批量发放（confirmed→paid），返回更新条数与合计金额 |
| GET `/api/commission-rules` | commission:view 或 commission:rule | 规则列表（含停用可选、按提成类型筛选），返回适用员工姓名 |
| POST `/api/commission-rules`、PUT `/api/commission-rules/{id}`、DELETE `/api/commission-rules/{id}` | commission:rule | 新建 / 编辑 / 停用规则 |
| POST `/api/commission-rules/requests` | commission:view | 提交规则新建/修改审批申请（店长终审生效） |

- 角色授权（角色权限 59-62）：59 commission:view = finance、manager；60 commission:rule = manager；61 commission:settle = finance、manager；62 commission:self = 全角色（1-7）
- 前端：菜单「员工提成」按 commission:self 或 commission:view 显示；页面四页签「技师提成表 / 提成明细 / 我的提成 / 提成规则」按权限过滤；明细页签勾选批量确认/发放（can(commission:settle)，跨店只读自动隐藏）；规则页签店长见新建/编辑/停用，财务仅见申请新建/申请修改；审批中心 commission_rule 类型展示规则快照（操作/规则名称/提成类型/适用对象/计算方式/生效日期/规则状态/备注）

### 18.5 冒烟验证记录

- API（48 项断言全部 PASS）：规则 CRUD 与权限（sa/tech 403，finance 仅提交申请）；finance 提交规则变更审批 → manager 通过后规则生效、驳回不落库；销售提成 3%（160→4.8、500→15，合计 19.8）；wo_labor 15%（指定技师用户 200→30）、wo_part 5%（200→10）、wo_revenue 2%（400→8）；返工工单 0 条记录；card_sale 5%（250→12.5）；本人视角隔离（仅返回本人记录）；确认/发放状态机非法流转 400；已发放记录红冲冲回并带「需从下期工资扣回」备注；门店 2 隔离为空
- 浏览器（真实点击，manager/finance/tech/sa）：菜单与路由门禁；店长新建 3 条规则（销售 3% / 售卡 5% / 技师工时 15% 指定技师）、编辑、停用与「含已停用规则」筛选；销售单结算收款后自动生成 2 条待确认记录；技师提成表汇总（1 人 2 条 基数 660 待确认 19.80）与行点击下钻明细；勾选批量确认（19.80）→ 批量发放（19.80）；财务提交规则修改申请（原因必填、重复待审拦截、摘要「修改规则 #13：销售提成 4%（销售提成，4%）」）；店长审批中心详情展示规则快照字段并通过终审 → 规则变为销售提成 4%；技师（tech001）仅见「我的提成」且无他人数据，前台（sa001）仅见本人 2 条已发放记录及汇总 19.80；结算红冲后记录显示已冲回及扣回原因（红色提示）、汇总已冲回 19.80 有效合计 0；切店天府店数据为空；无控制台报错
- 清理：阶段5 冒烟/浏览器数据已清除（commission_policy=0、commission_record=0、结算单/审批/审计恢复基线：工单 12、结算 12、审批 10、审计 174、sales_order 2 回到 shipped），API 健康检查 75 表
