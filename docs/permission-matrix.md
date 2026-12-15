# PartsFlow 角色权限矩阵

版本：v1.0（2026-12-15）
依据：竞品流程分析的角色边界（前台不能改库存、技师不能改结算金额等），作为起步基线，后续按客户反馈迭代。
配套：表结构见 docs/core-schema-design.md

v1.1 变更：阶段5 员工提成落地（5.9节）——操作码扩展到 62 个，新增 59 commission:view、60 commission:rule、61 commission:settle、62 commission:self；提成金额仅本人（commission:self）、财务与店长（commission:view）可见，规则维护归店长，财务可提交规则变更申请走店长审批。

v1.0 变更：阶段3 基础资料落地（5.7节）——配件价格政策/服务项目门店价/员工主属与兼管门店新端点权限映射，无新增操作码；基础资料管理仍归 master:manage（keeper、manager），选单场景只读开放 master:view。

v0.9 变更：权限矩阵对齐落地（5.6节）——操作码扩展到 47 个，模块级可见性（菜单/路由/接口）、技师只看本人被派工单、前台结算转只读、报表按角色与门店收口、按钮门禁随权限码与门店只读联动。

v0.8 变更：多门店底座落地（5.5节）——门店切换与跨店只读；身份之外新增 X-Store-Id 门店上下文，业务单据按门店隔离，主数据共享。

v0.3 变更：审批流、行级数据权限、销售出库、报表域落地（第4、5.2节）——操作码扩展到 24 个、△项接入 approval_log 审批链、成本价/手机号按权限码脱敏、销售单 sale_out 出库流水、四个报表端点上线。

v0.2 变更：RBAC 已落地（第5节实现记录）——五表建库+种子、全部写操作端点挂操作码、接口级校验通过 9 项冒烟。

## 1. 角色定义

| 角色 | 代码 | 职责概述 |
|---|---|---|
| 前台/服务顾问 | `sa` | 接车、开单、报价、结算、客户沟通、卡业务 |
| 技师 | `tech` | 诊断、施工、填维修记录、报领料 |
| 车间调度/班组长 | `foreman` | 派工、互检、进度协调（小店可由店长兼任） |
| 库房管理员 | `keeper` | 出入库、盘点、库存预警、发料 |
| 质检员 | `qc` | 验收放行、路试 |
| 财务/收银 | `finance` | 收款、开票、对账、退卡退款审批 |
| 店长/管理员 | `manager` | 全店运营、价格维护、审批、报表、权限管理 |

## 2. 操作权限矩阵

✓ = 允许　✗ = 禁止　△ = 需上级审批（店长）

### 2.1 工单域

| 操作 | sa | tech | foreman | keeper | qc | finance | manager |
|---|---|---|---|---|---|---|---|
| 接车登记/创建工单 | ✓ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 填写预检/诊断结论 | ✗ | ✓ | ✓ | ✗ | ✗ | ✗ | ✓ |
| 创建/修改报价单 | ✓ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 修改报价单价（低于底价） | △ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 整单优惠/折扣 | △ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 派工 | ✗ | ✗ | ✓ | ✗ | ✗ | ✗ | ✓ |
| 报工/填实际工时 | ✗ | ✓(本人) | ✓ | ✗ | ✗ | ✗ | ✓ |
| 发起增项 | ✓ | ✓(仅发起) | ✓ | ✗ | ✗ | ✗ | ✓ |
| 增项客户确认 | ✓ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 领料申请 | ✗ | ✓ | ✓ | ✗ | ✗ | ✗ | ✓ |
| 完工提交 | ✗ | ✓ | ✓ | ✗ | ✗ | ✗ | ✓ |
| 质检/返工驳回 | ✗ | ✗ | ✓(互检) | ✗ | ✓(终检) | ✗ | ✓ |
| 状态回退（任意节点） | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 取消工单 | △ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |

### 2.2 结算与卡域

| 操作 | sa | tech | foreman | keeper | qc | finance | manager |
|---|---|---|---|---|---|---|---|
| 生成结算单 | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ | ✓ |
| **修改结算金额** | ✗ | ✗ | ✗ | ✗ | ✗ | △ | ✓ |
| 收款/核销确认 | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ | ✓ |
| 挂账（超信用额度） | ✗ | ✗ | ✗ | ✗ | ✗ | △ | ✓ |
| 开发票 | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ | ✓ |
| 售卡/充值 | ✓ | ✗ | ✗ | ✗ | ✗ | ✓ | ✓ |
| 会员卡核销 | ✓ | ✗ | ✗ | ✗ | ✗ | ✓ | ✓ |
| 退卡/退款 | ✗ | ✗ | ✗ | ✗ | ✗ | △ | ✓ |
| 卡转/换绑车辆 | ✓ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 卡延期（收手续费） | ✓ | ✗ | ✗ | ✗ | ✗ | ✓ | ✓ |

### 2.3 库存与采购域

| 操作 | sa | tech | foreman | keeper | qc | finance | manager |
|---|---|---|---|---|---|---|---|
| 查询库存 | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| **修改库存数量**（入库/出库/调整） | ✗ | ✗ | ✗ | ✓ | ✗ | ✗ | △ |
| 发料（按领料单） | ✗ | ✗ | ✗ | ✓ | ✗ | ✗ | ✓ |
| 退料入库 | ✗ | ✓(发起) | ✓ | ✓(执行) | ✗ | ✗ | ✓ |
| 盘点 | ✗ | ✗ | ✗ | ✓ | ✗ | ✓(监盘) | ✓ |
| 采购订单 | ✗ | ✗ | ✗ | ✓(建议) | ✗ | ✗ | ✓ |
| 采购价格维护 | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |

### 2.4 主数据与系统

| 操作 | sa | tech | foreman | keeper | qc | finance | manager |
|---|---|---|---|---|---|---|---|
| 客户/车辆档案维护 | ✓ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 配件档案维护 | ✗ | ✗ | ✗ | △ | ✗ | ✗ | ✓ |
| 售价/工时价维护 | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 卡模板（卡型规则）维护 | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 提成规则维护 | ✗ | ✗ | ✗ | ✗ | ✗ | △ | ✓ |
| 报表查看（v0.9 收口） | 仅客户排行（本人开单客户） | 仅技师业绩（本人工时） | 仅技师业绩（全店） | 仅库存呆滞 | 无 | 日营收 + 客户排行（全店） | 全部四类（全店） |
| 模块查看范围（v0.9） | 各业务模块可查看；基础资料仅客户/车辆 | 工单（仅本人被派工）/库存/审批 | 工单（全店）/库存/审批 | 工单/报价/理赔/采购/销售/库存/基础资料 | 工单（全店）/审批 | 接车/工单/报价/结算/理赔/会员卡/销售/审批 | 全部模块 |
| 权限/角色管理 | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |
| 操作日志查看 | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✓ |

## 3. 数据权限（行级）

| 角色 | 可见数据范围 |
|---|---|
| tech | 仅本人被派工的工单（main_tech_id 或明细 tech_id 命中），列表与详情/写操作均强制校验；看不到配件成本价、客户手机号（脱敏） |
| sa | 本店全部工单/客户；结算单只读（不能生成/收款/挂账/改价/出库）；客户消费排行仅本人开单客户；看不到库存调整记录、提成规则 |
| keeper | 库存与领料单；看不到结算金额、客户档案详情 |
| finance | 全部结算/收付款/卡流水；不能改施工项目与工时 |
| manager | 本店全部数据 |
| 总部（连锁，P1） | 跨店汇总报表、集中采购、店间调拨审批 |

敏感字段级控制：
- 成本价/毛利：仅 keeper(进价)、finance、manager 可见；sa 只见售价
- 客户手机号：tech/keeper 视图脱敏（138****0000）
- 提成金额：仅本人+finance+manager 可见

## 4. 审批流汇总（△ 项）

| 事项 | 发起人 | 审批人 | 留痕 |
|---|---|---|---|
| 低于底价报价 | sa | manager | 报价单审批记录 |
| 整单优惠超限 | sa | manager | 结算单优惠原因必填 |
| 修改结算金额 | finance | manager | 修改前后值快照 |
| 超信用额度挂账 | finance | manager | 挂账原因+预计回款日 |
| 退卡退款 | sa/finance | finance初审+manager终审 | 折算过程明细 |
| 库存数量调整 | keeper | manager | 调整原因+盘点单关联 |

所有审批动作写入统一审批日志表 approval_log（v0.3 已落表，含 biz_type/biz_id/审批链/快照，见 core-schema-design.md 第12节）。

## 5. 落地实现约定

- RBAC 四表：`user`、`role`、`permission`（操作码，如 `wo:settle:amount:edit`）、`role_permission`；用户-角色 `user_role`
- 权限校验在服务层做（接口级），前端菜单/按钮隐藏只是体验优化，不是安全边界
- 操作码命名：`域:对象:动作`，矩阵中每行一个操作码，新增功能先登记操作码再开发
- 默认角色模板随系统初始化写入，门店可在 manager 权限内微调（不可删除内置校验项，如"技师不能改结算金额"为系统级红线，仅 manager 可显式放开并留痕）

### 5.1 实现记录（v0.2，已建库并验证）

- 实际表名：`app_user`（避开 MySQL 保留习惯）、`role`、`permission`、`user_role`、`role_permission`，DDL+种子已并入 docs/sql/schema.sql
- 种子：7 内置角色（id 1-7 = sa/tech/foreman/keeper/qc/finance/manager）、14 操作码、40 条角色-操作码映射、每角色一个演示用户（sa001…manager001，uid 1-7，演示密码统一 Pf@12345，SHA256 存储；生产换 PBKDF2/BCrypt）
- 操作码与端点映射：wo:create（建工单）、wo:transition（状态流转）、wo:item:add（明细录入）、wo:addon（增项）、quotation:manage（报价单全部写操作）、settle:create/settle:pay/settle:credit、card:redeem、purchase:manage/purchase:receive、stock:issue/stock:return；GET 只读端点暂不拦（行级数据权限为 P1）
- 校验机制：Minimal API EndpointFilter（Program.cs PermissionFilter）+ 端点元数据 `.RequirePermission(code)`；身份演示口径取 `X-Operator-Id` 请求头（生产替换为登录态/JWT）；无头 401、无权限 403、用户停用一律 403
- IAuthService 权限码集合按用户缓存 60 秒（IMemoryCache），改权限后最长 1 分钟生效
- 冒烟 9 项通过：无头 401 / 技师建工单 403 / 前台建工单 200 / 前台下采购单 403 / 库管下采购单 200 / 技师挂账 403 / GET 不拦 / 店长全权限 200 / 停用用户 403
- 矩阵中 △（需审批）项：v0.2 时按"有码即放行"处理；v0.3 起接入审批流（见 5.2），△项端点要求审批单或走审批门槛

### 5.2 实现记录（v0.3，已建库并验证）

- 操作码扩展到 24 个，新增 id 15-24：`approval:submit`、`approval:approve`、`data:cost:view`、`data:phone:view`、`report:view`、`sales:manage`、`sales:ship`、`wo:discount`、`settle:adjust`、`stock:adjust`；role_permission 共 69 条（种子已含 sa 销售出库）
- 新增端点操作码映射：
  - 审批：`GET /api/approvals/pending`、`GET /api/approvals/{id}` 不拦（只读）；`approve`/`reject` = approval:approve；六类发起端点 = approval:submit：`POST /api/quotations/{id}/price-approvals`、`/api/work-orders/{id}/discounts`、`/api/settlements/{id}/amount-adjustments`、`/api/settlements/{id}/credit-approvals`、`/api/cards/{cardNo}/refund-requests`、`/api/stock-adjustments`
  - 销售单：`POST /api/sales-orders`、`.../confirm` = sales:manage；`.../ship` = sales:ship
  - 报表：`GET /api/reports/daily-revenue|tech-performance|slow-moving|customer-ranking` = report:view
- 行级数据权限（字段级脱敏，v0.3 落地）：
  - 成本价：`GET /api/parts/{id}/stock` 的 costAmount/avgCost、`GET /api/reports/slow-moving` 的 costAmount 仅 `data:cost:view`（keeper/finance/manager）返回，否则 null
  - 客户手机号/证件号：`GET /api/customers/{id}` 的 phone/idCardNo 仅 `data:phone:view` 返回，否则脱敏（138****0000 样式）
  - 口径：脱敏端点带 X-Operator-Id 但无对应权限码 → 返回脱敏数据（不报 401/403，保证列表可用）；完全无身份头 → 401
- 审批链规则（approval_log 落地）：
  - 单表 + `chain_json` 审批链，发起时固化节点序列（节点=role_code）；审批人角色须包含当前节点角色码，或具备 manager（店长可代行任意节点）
  - 终审通过后 `consumed_at` 防一单多用；执行时机两类——wo_discount/settlement_amount/card_refund/stock_adjust 终审即执行；credit/quotation_price 通过后由业务动作消费（挂账时校验、报价发送时校验并核销）
  - 整单优惠：≤应收总额 10% 直接生效，超限须店长审批；报价底价 = 该配件行实价 < 该件采购价即触发底价审批
  - 驳回（rejected）的审批单不可再审，须重新发起
- 冒烟（v0.3）：7 张审批单全链路通过（6 类各 1 + 1 驳回），角色节点拦截（技师无 approval:approve → 403；finance 越级审 manager 节点 → 400）、驳回不可重审、审批消费防复用均验证通过；脱敏（技师看成本 null/库管看全值）、销售出库（确认前禁出库、sale_out 流水、序列号件 sold）、四个报表端点均通过

### 5.3 实现记录（v0.4，五模块前端+业务补齐）

- 操作码扩展到 27 个，新增 id 25-27：`card:manage`（售卡/充值）、`master:manage`（基础资料维护）、`card:template`（卡模板配置）；role_permission 共 76 条
  - sa→card:manage、finance→card:manage、keeper→master:manage、manager→全部三个新码
- 新增端点操作码映射：
  - 卡模板：`POST/PUT /api/card-templates` = card:template；`GET /api/card-templates` 只读不拦
  - 会员卡：`POST /api/cards/sell`、`POST /api/cards/{cardNo}/recharge` = card:manage；`GET /api/cards`、`GET /api/cards/{cardNo}` 只读，详情手机号按 data:phone:view 脱敏
  - 基础资料：供应商/仓库/服务项目/配件的 POST/PUT = master:manage；客户/车辆 PUT 沿用 wo:create
  - 库存查询：`GET /api/stocks`、`GET /api/stock-txns` 的 costAmount/avgCost/costPrice 与 `GET /api/stock-serials` 的 costPrice 仅 data:cost:view 返回，否则 null
  - 采购/销售列表：`GET /api/purchase-orders`、`GET /api/sales-orders` 只读不拦
  - 销售转结算：`POST /api/sales-orders/{id}/settlement` = settle:create（状态需已出库，防重复）

### 5.4 实现记录（v0.7，保险理赔）

- 操作码扩展到 29 个，新增 id 28-29：`insurance:manage`（理赔立案/定损登记）、`insurance:price`（保司协议价维护）
  - 角色映射：sa→insurance:manage、manager→insurance:manage + insurance:price（finance 无写权限，前端按钮禁用且后端 403）
- 新增端点操作码映射：
  - 理赔立案/定损：`POST /api/work-orders/{id}/insurance-claims` = insurance:manage
  - 保司协议价：`POST/PUT/DELETE /api/insurer-prices`、`.../{id}` = insurance:price
  - 只读不拦：`GET /api/insurers`、`GET /api/insurance/claims`、`GET /api/insurers/{id}/agreement`、`GET /api/insurer-prices`
  - 直赔结算沿用 `POST /api/settlements/from-work-order/{id}`（settle:create），挂账/收款沿用 settle:credit、settle:pay；保司客户挂账豁免信用额度校验
- 冒烟（v0.7）：manager 协议价新增/编辑/删除 200、agreement 按 car_level 回退 all ✓；finance 协议价写端点无码（前端按钮 disabled）✓；sa 立案定损 200；直赔免赔额 50 收款 + 余额 190 挂账成功 ✓

### 5.5 实现记录（v0.8，多门店底座，已浏览器实测）

- 新表：`store`（门店主档）、`user_store`（用户-门店授权，write/read）；迁移脚本 docs/sql/20261214_multistore.sql，存量 store_id=0 数据统一划归高新店
- 请求头：`X-Operator-Id` 之外新增 `X-Store-Id`；未携带时取 app_user.store_id 主属门店；接口 `GET /api/stores` 返回当前身份可访问门店与当前门店（顶部门店切换器数据源）
- 数据隔离：EF 全局查询过滤器对业务单据加 `store_id = 当前门店`（清单见 core-schema-design.md 14.2）；客户/车辆/配件/供应商/服务项目等主数据不加过滤（C-05）
- 写入归属：新增业务单据由 SaveChanges 统一盖 store_id，并补 created_by/updated_by
- 跨店只读（C-06）：read 授权门店 GET 放行，任何写方法直接 403「跨店只读授权，不能写入」；无授权门店 403「无权访问该门店」
- 前端：顶部常驻门店切换器（REQ-WB-06），切换二次确认后刷新；只读门店显示「跨店只读」标签；切换演示身份自动清空门店选择回主属门店
- 冒烟（浏览器实测）：店长可切高新/天府两店且工单 12→0 隔离正确；无授权门店 403；财务切天府店显示跨店只读、POST 采购单 403；切回高新店恢复 12 条

### 5.6 实现记录（v0.9，权限矩阵对齐，API+浏览器实测）

- 操作码扩展到 47 个（迁移脚本 docs/sql/20261215_rbac_phase2.sql）：新增 30-47 = 7 个模块查看码（intake:view / wo:view / quotation:view / settle:view / insurance:view / approval:view / card:view / stock:view / purchase:view / sales:view / master:view 中按模块登记）+ 数据视角码 data:wo:all:view、data:report:all:view + 报表码 report:revenue / report:tech / report:slow-moving / report:customer + purchase:request
- 角色矩阵调整：
  - sa 删除 settle:create、settle:pay、sales:ship，新增模块查看码（30-41）、report:customer、purchase:request → 结算单只读；可新建采购申请单，但确认/收货/取消仍需库管/店长；报表仅本人开单客户
  - qc 删除 report:view（不再查看经营报表）；tech 仅保留 report:tech（本人工时）；foreman 保留 report:tech + data:report:all:view（全店技师绩效）；keeper 仅 report:slow-moving；finance 仅 report:revenue + report:customer 且 data:report:all:view 全店视角；manager 全部 47 码
- 权限读取与前端门禁：
  - 新端点 GET /api/me 返回 `{ userId, storeId, canWrite, permissions }`；前端 Pinia user store 缓存权限集合，路由 meta.perm 支持单码或多码任一满足，未授权跳回工作台并提示；左侧菜单逐项按查看码 v-if 渲染；按钮统一 `usePerm().can(code)`（= 有权限码且当前门店可写，跨店只读自动禁用）
- 模块读端点门禁（PermissionFilter 支持多码 any-of）：
  - 工单 wo:view；报价 quotation:view；结算 settle:view；理赔 insurance:view；审批 approval:view；会员卡 card:view；库存 stock:view；采购 purchase:view；销售 sales:view；基础资料 master:view；配件档案管理端点（part-archive GET/export、part-brands、part-supplier-options、part-categories GET）收紧为 master:manage
  - 公共选择器数据源按场景放行：客户/车辆 GET 接受 intake:view、wo:view、quotation:view、settle:view、card:view、insurance:view、sales:view、master:view 任一；供应商 GET 接受 master:view、purchase:view；仓库 GET 接受 stock:view、purchase:view、sales:view、master:view；服务项目 GET 接受 master:view、quotation:view、wo:view、card:view；配件 GET 接受 master:view、wo:view、quotation:view、purchase:view、sales:view、stock:view
  - 基础资料页面签：配件档案/供应商/仓库/服务项目按 master:manage，客户档案/车辆档案按 wo:create；前台仅见客户/车辆
- 技师只看本人单：
  - GET /api/work-orders 无 data:wo:all:view 时强制 `techId = 当前用户`（匹配 main_tech_id 或明细项 tech_id）；GET /api/work-orders/{id} 以及状态流转、增项、增项确认、领料、退料前统一校验被派工归属，不匹配返回 403「只能查看/访问本人被派工的工单」
- 前台结算转只读：sa 无 settle:create / settle:pay / settle:credit / settle:adjust，相关写端点 403；GET 结算单列表/详情保留；前端结算详情按 can('settle:pay'/'settle:credit'/'settle:adjust') 分别显示收款/挂账/改价申请（财务、店长可见，前台隐藏）
- 报表按角色/门店收口：
  - 视图 v_daily_revenue / v_tech_performance / v_stock_slow_moving / v_customer_consumption 增加 store_id 并纳入分组；ReportRepository 四个查询均按当前门店过滤
  - 端点权限码：daily-revenue = report:revenue；tech-performance = report:tech；slow-moving = report:slow-moving；customer-ranking = report:customer
  - 无 data:report:all:view 时：tech-performance 强制 tech_id = 当前用户；customer-ranking 强制 sa_id = 当前用户（经 work_order.sa_id 子查询关联）；前端报表页签按权限过滤，非全店视角显示「仅本人数据」提示
- 冒烟（API）：7 身份 /api/me 权限集合与矩阵一致；tech 工单列表仅返回本人被派工单（1/12），访问他人单详情、状态流转、增项、领料均 403；各模块 GET 403/200 符合矩阵（tech 结算单 403、keeper 会员卡 403、finance 库存/采购 403、sa 配件档案 403）；sa 结算 5 个写端点（生成/收款/挂账/改价/挂账审批）全 403、GET 结算单 200；sa 新建采购单 200（purchase:request）；报表范围：sa 客户排行仅本人开单客户（4 笔 1000 元 vs 财务/店长全店 5 笔 1121 元）、tech 技师业绩仅本人（李技师 1 单）、foreman 全店多行、keeper 仅呆滞件、finance 日营收+客户排行全店；跨店只读口径不变
- 冒烟（浏览器）：manager 全菜单/全卡片；sa 结算详情无收款/挂账/改价按钮、报表仅「客户排行」并显示本人范围提示、基础资料仅客户/车辆页签、采购单草稿确认/取消禁用；tech 菜单仅 工作台/工单管理/审批中心/报表分析/库存管理、工单列表仅 1 条本人单、访问他人单提示「只能查看本人被派工的工单」、报表仅「技师业绩」且仅本人一行、工单详情无添加明细/整单优惠；keeper 报表仅「呆滞件」、基础资料仅配件档案/供应商/仓库/服务项目；finance 结算详情有收款/挂账/改价申请、报表为日营收+客户排行且无范围提示、审批有通过/驳回、访问基础资料被路由守卫拦截并提示无权访问；qc 菜单仅 工作台/工单管理/审批中心、审批仅详情无通过/驳回；foreman 报表仅技师绩效且全店多行

### 5.7 实现记录（v1.0，阶段3基础资料，API+浏览器实测）

- 操作码无新增（仍为 47 个）；权限矩阵不变，阶段3 新端点按既有码映射：
  - 配件价格政策：`GET /api/parts/{id}/price-policies` = master:view；`POST /api/parts/{id}/price-policies`、`PUT/DELETE /api/price-policies/{id}` = master:manage
  - 服务项目门店价：`GET /api/service-items/{id}/store-prices` = master:view / quotation:view / wo:view / card:view 任一；`PUT /api/service-items/{id}/store-prices/{storeId}`、`DELETE /api/service-item-store-prices/{id}` = master:manage
  - 门店下拉与员工：`GET /api/master/stores` = master:view / master:manage；`GET /api/employees` = master:view；`PUT /api/employees/{id}/stores` = master:manage
- 门店与价格上下文：当前门店决定价格解析结果（当前门店最新生效政策 → 全网默认政策 → 基础价）；跨店只读门店沿用既有拦截（写方法 403）；普通主数据仍全网共享（C-05）
- 底价审批权限沿用：报价明细/发送底价守卫（最低售价回退采购价）触发后走 approval_log 审批，审批通过/驳回沿用阶段2 权限（manager 可通过，qc 只读）
- 冒烟（API）：manager/keeper 价格政策 CRUD 200、sa/tech 写端点无码 403；服务项目选项场景 GET 门店价按角色放行符合映射；员工店铺设置仅 manager/keeper 可写，7 身份 /api/me 权限集合不变；报价 store2 底价 400 拦截 390 → 提交审批 → manager 通过 → 发送 sent；store1 回退采购价 300：290 拦截、310 放行
- 冒烟（浏览器，manager）：配件档案最低售价列与详情价格政策区块（新增/编辑/删除/门店切换后 530/400 生效）；报价单低于最低售价弹「低于最低售价（底价）审批」提示；供应商信用代码 17 位报错、小写转大写保存；服务项目门店价弹窗增删与列表当前门店价刷新；员工门店页签展示主属/兼管并可切换读写；配件停用占用错误提示；匹配门店的按钮与编辑弹窗均在权限码与当前门店可写下可用

### 5.8 实现记录（v1.1，阶段4业务硬规则，API+浏览器实测）

- 操作码扩展到 58 个（迁移脚本 docs/sql/20261215_phase4_hardrules.sql），新增 48-58：
  - 48 audit:view 审计日志查看；49 wo:inspect 环检与委托书；50 wo:qc 三级质检；51 wo:void 工单作废；52 stock:transfer 库存调拨；53 stock:stocktake 库存盘点；54 purchase:pay 采购付款；55 purchase:return 采购退货；56 sales:return 销售退货；57 settle:redflush 结算红冲；58 settle:daily-close 日结交班
- 角色矩阵增量：
  - sa：+49 环检/委托书、+51 工单作废、+56 销售退货
  - tech：+50 质检（自检）
  - foreman：+49、+50
  - keeper：+52 调拨、+53 盘点、+55 采购退货、+56 销售退货
  - qc：+50 质检
  - finance：+48 审计、+54 采购付款、+56 销售退货、+57 红冲、+58 日结
  - manager：48-58 全部
- 新端点按码映射（任一满足时用“或”）：
  - 工单：环检 GET wo:view / POST wo:inspect；委托书 POST /api/work-orders/{id}/poa = wo:inspect；质检 GET wo:view / POST wo:qc（终检人不得为施工技师）；作废预检 GET /void-check = wo:view 或 wo:void，作废 POST /void = wo:void
  - 报价：版本 GET /versions、锁货检查 GET /lock-check = quotation:view；释放锁定 release-locks、确认 confirm、驳回 reject、转单 convert = quotation:manage
  - 结算：red-flush = settle:redflush；red-flush-requests = settle:redflush 或 approval:submit；settlement-redflush GET = settle:view；daily-close preview/POST = settle:daily-close，GET 历史 = settle:view
  - 采购链：请购 GET/详情 purchase:view，建单/提交 purchase:request 或 purchase:manage，转单 convert = purchase:manage；到货验收/入库 purchase:receive；发票登记 purchase:manage；应付/发票/验收/入库/Payments 查询 purchase:view；付款 POST purchase:pay；三单差异审批 purchase:pay 或 purchase:manage 或 approval:submit；采购退货 GET purchase:view / POST purchase:return（须关联源入库，否则报废）；容差 GET purchase:view，PUT purchase:pay 或 purchase:manage
  - 销售退货：列表/详情 GET sales:view；原单退货、无单退货审批申请 no-source-requests、凭审批建单 no-source、退款 refund = sales:return
  - 库存：批次/调拨/盘点/内部结算查询 stock:view（内部结算 GET 亦允许 settle:view）；调拨建单与 submit/outbound/inbound = stock:transfer；盘点建单/录数/提交 = stock:stocktake；内部结算双签 sign = stock:transfer 或 settle:create 或 settle:pay
  - 审批：GET /api/approvals?tab=pending|initiated|done|cc、GET/POST /api/approvals/{id}/cc = approval:view（CC 写入需 approval:submit 或 approval:approve 任一）；通过/驳回 approval:approve，驳回原因必填；价格调整申请、客户合并申请 = approval:submit 或 master:manage
  - 审计：GET /api/audit-logs = audit:view（append-only，仅查询）
- 数据视角与多门店：审计日志按当前门店过滤；工单作废/环检读取沿用技师只看本人单（被派工归属校验/403）；跨店只读沿用写方法 403；采购三单容差为全局 sys_config 配置
- 冒烟（API+浏览器，7 身份按码 403/200 验证；manager 真实点击覆盖审批四页签与抄送、价格调整/客户合并/驳回校验、日结、审计日志、采购单链、销售退货、库存六页签、工单环检/三级质检/作废预检、报价版本/锁货确认、结算税目行与红冲）；冒烟数据已清理还原

### 5.9 实现记录（v1.1，阶段5员工提成，API+浏览器实测）

- 操作码扩展到 62 个（迁移脚本 docs/sql/20261215_phase5_commission.sql），新增 59-62：59 commission:view 提成查看（全店明细/汇总）；60 commission:rule 提成规则维护；61 commission:settle 提成确认/发放；62 commission:self 本人提成查看
- 角色矩阵增量：
  - finance：+59 提成查看、+61 提成结算（确认/发放）、+62 本人提成；无 60，规则页签仅可「申请新建/申请修改」（提交审批，店长终审生效）
  - manager：+59、+60、+61、+62（规则新建/编辑/停用，确认/发放，全店查看）
  - sa、tech、foreman、keeper、qc：+62（仅本人提成；菜单「员工提成」可见，页面仅「我的提成」页签）
- 敏感字段口径（「提成金额：仅本人+finance+manager 可见」）：
  - /api/commissions、/api/commissions/summary、/api/commission-rules 需 commission:view（仅 finance、manager）；
  - /api/commissions/my、/api/commissions/my-summary 需 commission:self，服务端强制按 X-Operator-Id 过滤，忽略传入 userId，其他角色无法读取他人提成明细/金额
- 新端点按码映射：
  - GET /api/commissions、/api/commissions/summary = commission:view；GET /api/commissions/my、/api/commissions/my-summary = commission:self
  - POST /api/commissions/confirm、/api/commissions/pay = commission:settle
  - GET /api/commission-rules = commission:view 或 commission:rule；POST/PUT/DELETE /api/commission-rules(/{id}) = commission:rule
  - POST /api/commission-rules/requests = commission:view（写 approval_log，biz_type=commission_rule，审批链 manager；同一规则重复待审拦截）
- 审批接入：commission_rule 纳入审批执行白名单，店长终审通过按快照落规则（create/update），驳回不落库；审批中心详情展示规则快照上下文字段
- 数据隔离：commission_policy、commission_record 纳入门店查询过滤器（按当前门店独立，跨店不可见）；计提/确认/发放/冲回均为写操作，跨店只读 403
- 前端：菜单「员工提成」（Coin 图标）按 commission:self 或 commission:view 显示；路由 /commissions 权限任一；四页签按码过滤（技师提成表/提成明细/提成规则需 commission:view，我的提成需 commission:self）；批量确认/发放按钮按 can('commission:settle') 显示（跨店只读隐藏）；规则页签按 can('commission:rule') 区分店长直接维护与财务申请审批
- 冒烟（API）：48 项断言 PASS——7 身份规则/记录端点权限（sa/tech 403，finance 规则写 403、申请 200，manager 全通）；销售/工时/配件/整单产值/售卡五类提成金额与基数计算；指定员工规则优先于全员规则；返工工单 0 记录；本人视角隔离；非法状态流转（pending 直接发放、重复确认）400；红冲破收并冲回已发放记录；门店 2 隔离为空
- 冒烟（浏览器，manager/finance/tech/sa 真实点击）：店长新建/编辑/停用规则与含停用筛选；结算收款自动生成 2 条待确认记录；技师提成表汇总与下钻明细；勾选批量确认→批量发放（19.80）；财务申请修改规则（原因必填、重复待审拦截、提交审批 #29）；店长审批中心查看提成规则快照并通过终审后规则由 3% 更新为 4%；tech001 仅见「我的提成」空数据、sa001 仅见本人已发放记录；结算红冲后记录显示已冲回与扣回原因；切店天府店无数据；无控制台报错；验证数据已清理还原基线
