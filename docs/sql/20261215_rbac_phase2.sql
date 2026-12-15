-- ============================================================
-- v0.9 阶段2：权限矩阵对齐（模块可见性 / 技师只看本人单 / 前台结算只读 /
--               报表按角色门店收口）
-- 幂等：可重复执行；MySQL 8.4
-- ============================================================

SET NAMES utf8mb4;

-- 1) 新增操作码 30-47
INSERT INTO permission (id, perm_code, name, domain) VALUES
 (30,'intake:view','接车开单查看','wo'),
 (31,'wo:view','工单查看','wo'),
 (32,'quotation:view','报价单查看','quotation'),
 (33,'settle:view','结算单查看','settlement'),
 (34,'insurance:view','理赔中心查看','insurance'),
 (35,'approval:view','审批中心查看','approval'),
 (36,'card:view','会员卡查看','card'),
 (37,'stock:view','库存查看','stock'),
 (38,'purchase:view','采购查看','purchase'),
 (39,'sales:view','销售单查看','sales'),
 (40,'master:view','基础资料查看','master'),
 (41,'data:wo:all:view','查看全店工单','data'),
 (42,'report:revenue','收款日报表','report'),
 (43,'report:tech','技师绩效报表','report'),
 (44,'report:slow-moving','库存呆滞报表','report'),
 (45,'report:customer','客户消费报表','report'),
 (46,'data:report:all:view','报表全店数据视角','data'),
 (47,'purchase:request','采购申请','purchase')
ON DUPLICATE KEY UPDATE perm_code = VALUES(perm_code), name = VALUES(name), domain = VALUES(domain), deleted_at = NULL;

-- 2) 角色权限调整（先清后插，保持幂等）
DELETE FROM role_permission WHERE perm_id BETWEEN 30 AND 47;

-- 收口：前台不再创建/收款结算、不再出库；质检不参与经营报表
DELETE FROM role_permission WHERE
   (role_id = 1 AND perm_id IN (7,8,21))
OR (role_id = 5 AND perm_id = 19);

-- sa 前台：各模块可见 + 工单全店 + 采购申请；结算只读；报表仅本人开单客户
INSERT INTO role_permission (role_id, perm_id) VALUES
 (1,30),(1,31),(1,32),(1,33),(1,34),(1,35),(1,36),(1,37),(1,38),(1,39),(1,40),(1,41),(1,45),(1,47);

-- tech 技师：工单/库存/审批/报表可见；报表仅本人工时
INSERT INTO role_permission (role_id, perm_id) VALUES
 (2,15),(2,31),(2,35),(2,37),(2,43);

-- foreman 调度：全店工单 + 技师绩效全店视角
INSERT INTO role_permission (role_id, perm_id) VALUES
 (3,15),(3,31),(3,35),(3,37),(3,41),(3,43),(3,46);

-- keeper 库管：工单/报价/理赔/采购/销售/基础资料/库存，全店工单只读，库存类报表
INSERT INTO role_permission (role_id, perm_id) VALUES
 (4,31),(4,32),(4,34),(4,35),(4,37),(4,38),(4,39),(4,40),(4,41),(4,44);

-- qc 质检：全店工单查看 + 审批中心
INSERT INTO role_permission (role_id, perm_id) VALUES
 (5,15),(5,31),(5,35),(5,41);

-- finance 财务：接车/工单/报价/结算/理赔/会员卡/销售单，收款类报表全店视角
INSERT INTO role_permission (role_id, perm_id) VALUES
 (6,30),(6,31),(6,32),(6,33),(6,34),(6,35),(6,36),(6,39),(6,41),(6,42),(6,45),(6,46);

-- manager 店长：全部新码
INSERT INTO role_permission (role_id, perm_id) VALUES
 (7,30),(7,31),(7,32),(7,33),(7,34),(7,35),(7,36),(7,37),(7,38),(7,39),(7,40),(7,41),
 (7,42),(7,43),(7,44),(7,45),(7,46),(7,47);

-- 3) 报表视图补充 store_id（门店维度收口）
CREATE OR REPLACE VIEW v_daily_revenue AS
SELECT DATE(p.paid_at) AS day,
       p.pay_method,
       SUM(p.amount) AS amount,
       COUNT(*) AS pay_count,
       p.store_id
FROM settlement_payment p
WHERE p.deleted_at IS NULL
GROUP BY DATE(p.paid_at), p.pay_method, p.store_id;

CREATE OR REPLACE VIEW v_tech_performance AS
SELECT i.tech_id,
       COALESCE(u.real_name, CONCAT('技师', i.tech_id), '未指派') AS tech_name,
       DATE(w.created_at) AS wo_day,
       COUNT(DISTINCT w.id) AS wo_count,
       SUM(i.qty * i.unit_price * i.discount_rate / 100) AS labor_amount,
       w.store_id
FROM work_order_item i
JOIN work_order w ON w.id = i.wo_id
LEFT JOIN app_user u ON u.id = i.tech_id
WHERE i.item_type = 'labor'
  AND i.status <> 'cancelled'
  AND i.deleted_at IS NULL
  AND w.status NOT IN ('cancelled')
  AND w.deleted_at IS NULL
GROUP BY i.tech_id, COALESCE(u.real_name, CONCAT('技师', i.tech_id), '未指派'), DATE(w.created_at), w.store_id;

CREATE OR REPLACE VIEW v_stock_slow_moving AS
SELECT s.part_id,
       p.part_no,
       p.name AS part_name,
       s.warehouse_id,
       w.name AS warehouse_name,
       s.qty,
       s.cost_amount,
       t.last_out_at,
       DATEDIFF(NOW(), COALESCE(t.last_out_at, s.created_at)) AS idle_days,
       s.store_id
FROM stock s
JOIN part p ON p.id = s.part_id AND p.deleted_at IS NULL
JOIN warehouse w ON w.id = s.warehouse_id
LEFT JOIN (
  SELECT part_id, warehouse_id, MAX(created_at) AS last_out_at
  FROM stock_txn
  WHERE qty_change < 0
  GROUP BY part_id, warehouse_id
) t ON t.part_id = s.part_id AND t.warehouse_id = s.warehouse_id
WHERE s.deleted_at IS NULL AND s.qty > 0;

CREATE OR REPLACE VIEW v_customer_consumption AS
SELECT s.customer_id,
       c.customer_no,
       c.name AS customer_name,
       s.id AS settlement_id,
       SUM(p.amount) AS paid_amount,
       MAX(p.paid_at) AS last_paid_at,
       s.store_id
FROM settlement s
JOIN settlement_payment p ON p.settlement_id = s.id AND p.deleted_at IS NULL
JOIN customer c ON c.id = s.customer_id AND c.deleted_at IS NULL
WHERE s.deleted_at IS NULL
GROUP BY s.customer_id, c.customer_no, c.name, s.id, s.store_id;
