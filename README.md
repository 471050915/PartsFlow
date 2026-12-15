# PartsFlow 汽配汽修门店管理系统

面向汽修门店（含汽配销售）的一体化管理系统，覆盖从接车开单、报价、施工质检、结算收款到库存采购、会员卡、保险理赔、多门店与员工提成的完整业务闭环。

- 后端：.NET 10 + ASP.NET Core Minimal API + EF Core（Pomelo MySQL）
- 前端：Vue 3 + TypeScript + Vite + Element Plus + Pinia
- 数据库：MySQL 8.x（InnoDB / utf8mb4），共 75 张表、17 个视图、62 个操作权限码

## 功能模块

| 模块 | 说明 |
|---|---|
| 接车与工单 | 五类工单一体（维修/保养/洗车核销/理赔/返修）、状态机流转、增项客户确认、环检与委托书、三级质检、作废前置校验 |
| 报价单 | 多版本、底价校验与审批、锁货/释放、客户确认/拒绝、转工单 |
| 结算与收银 | 工单与销售单共用结算、混合支付、会员卡核销、挂账/信用额度、红冲、每日日结 |
| 会员卡 | 卡模板（储值/次卡/混合）、售卡、充值、核销防误、绑定车牌 |
| 销售单 | 零售/批发、销售出库、销售退货 |
| 库存与采购 | 库存批次、多仓、调拨、盘点、采购申请 → 订单 → 收货 → 入库 → 发票 → 应付 → 退货 |
| 基础资料 | 客户、车辆、配件档案（一物多码/车型适配/价格政策）、服务项目、供应商、仓库、员工主属与兼管门店 |
| 保险理赔 | 理赔中心、定损、协议价、追加定损确认 |
| 审批中心 | 八类审批统一入 `approval_log`，支持转交、加签、抄送 |
| 报表与审计 | 营收/技师绩效/滞销/客户等报表，全量审计日志 |
| 员工提成 | 提成规则（按门店独立）、结算自动计提、确认/发放/红冲冲回 |
| 多门店与权限 | 门店隔离、跨店只读拦截；7 类角色 RBAC + 字段脱敏 + 行级数据权限 |

## 目录结构

```
PartsFlow/
├─ PartsFlow.slnx                 # 解决方案
├─ src/
│  ├─ PartsFlow.Domain/           # 领域模型、状态机、领域异常
│  ├─ PartsFlow.Application/      # 应用服务、契约接口、硬规则
│  ├─ PartsFlow.Infrastructure/   # EF Core 持久化、仓储、鉴权、价格解析
│  └─ PartsFlow.Api/              # Minimal API 端点、鉴权过滤器、静态托管
├─ web/                           # Vue 3 前端工程（Vite）
├─ docs/
│  ├─ core-schema-design.md       # 核心表结构与业务决策
│  ├─ permission-matrix.md        # 角色权限矩阵（62 个操作码）
│  └─ sql/                        # 建库 DDL 与各阶段迁移脚本
└─ .gitignore
```

## 快速开始

### 环境要求

- .NET SDK 10.0+
- Node.js 20+
- MySQL 8.x（建议 8.4）

### 1. 初始化数据库

依次执行建库脚本与迁移脚本（迁移脚本除 `20261214_part_archive.sql` 外均幂等可重复执行）：

```bash
mysql -u root -p < docs/sql/schema.sql
mysql -u root -p partsflow < docs/sql/20261214_multistore.sql
mysql -u root -p partsflow < docs/sql/20261214_part_archive.sql
mysql -u root -p partsflow < docs/sql/20261215_rbac_phase2.sql
mysql -u root -p partsflow < docs/sql/20261215_masterdata_phase3.sql
mysql -u root -p partsflow < docs/sql/20261215_phase4_hardrules.sql
mysql -u root -p partsflow < docs/sql/20261215_phase5_commission.sql
```

脚本会创建数据库 `partsflow`、种子权限与 7 个演示账号，以及默认门店「成都高新店」。

### 2. 配置后端

复制示例配置并填写本机 MySQL 连接串：

```bash
cp src/PartsFlow.Api/appsettings.Development.example.json src/PartsFlow.Api/appsettings.Development.json
```

修改其中的 `ConnectionStrings:Default`（数据库地址、账号、密码）。该文件已加入 `.gitignore`，不会提交到仓库。

### 3. 启动后端

```bash
dotnet run --project src/PartsFlow.Api
```

服务固定监听 `http://127.0.0.1:5080`，健康检查：`GET /api/health`。

### 4. 启动前端（开发模式）

```bash
cd web
npm install
npm run dev
```

访问 `http://localhost:5173`，`/api` 请求由 Vite 代理到 `http://127.0.0.1:5080`。

### 5. 构建前端并单端口部署

后端会托管 `src/PartsFlow.Api/wwwroot` 下的前端静态资源，并带 SPA 回退：

```bash
cd web
npm run build
```

将 `web/dist` 下的全部内容复制到 `src/PartsFlow.Api/wwwroot/`，然后启动后端，直接访问 `http://127.0.0.1:5080` 即可使用完整系统。`web/dist` 与 `wwwroot` 均为构建产物，已从 Git 排除。

## 演示身份

系统当前使用请求头传递身份（演示口径），页面左上角可切换「演示身份」与「门店」：

| 用户 ID | 账号 | 角色 |
|---|---|---|
| 1 | sa001 | 前台 / 服务顾问 |
| 2 | tech001 | 技师 |
| 3 | foreman001 | 车间调度 / 班组长 |
| 4 | keeper001 | 库房管理员 |
| 5 | qc001 | 质检员 |
| 6 | finance001 | 财务 / 收银 |
| 7 | manager001 | 店长 / 管理员 |

前端在每个请求上携带：

- `X-Operator-Id`：当前演示用户 ID（决定权限与敏感字段脱敏）
- `X-Store-Id`：当前门店 ID（业务单据按门店隔离，主数据全网共享；跨店默认只读）

> 说明：演示身份仅用于开发与验收，生产环境应将网关层替换为登录态或 JWT。

## API 约定

- 基础路径：`/api`，返回 JSON；失败统一返回 `{ "error": "..." }`
- 权限：按操作码（如 `wo:view`、`settle:view`、`commission:self`）做接口级校验，详见 `docs/permission-matrix.md`
- 行级数据权限：成本价、进价、手机号等敏感字段按身份权限脱敏
- 门禁：无权限返回 `403`，缺少身份头返回 `401`

## 相关文档

- [核心表结构与业务决策](docs/core-schema-design.md)
- [角色权限矩阵](docs/permission-matrix.md)
- [建库与迁移脚本](docs/sql/)
