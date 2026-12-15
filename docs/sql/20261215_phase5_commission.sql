-- ============================================================
-- v1.2 阶段5：员工提成
--   提成规则（按门店独立，C-05） / 提成记录（结算自动计提，
--   确认/发放流转，红冲作废自动冲回，返工不计提成 REQ-WO-14）
-- 幂等：可重复执行；MySQL 8.4
-- ============================================================

SET NAMES utf8mb4;

-- ---------- 1) 提成规则 ----------
CREATE TABLE IF NOT EXISTS commission_policy (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  rule_name VARCHAR(100) NOT NULL COMMENT '规则名称',
  commission_type VARCHAR(32) NOT NULL COMMENT '提成类型：wo_labor/wo_part/wo_revenue/sales/card_sale',
  target_role VARCHAR(32) NULL COMMENT '适用角色（为空表示不限）',
  target_user_id BIGINT UNSIGNED NULL COMMENT '适用员工（与角色互斥）',
  calc_mode VARCHAR(16) NOT NULL DEFAULT 'percent' COMMENT '计算方式：percent/fixed',
  rate DECIMAL(12,4) NOT NULL DEFAULT 0 COMMENT '比例(%)或固定金额(元)',
  effective_from DATE NOT NULL COMMENT '生效日期',
  is_active TINYINT(1) NOT NULL DEFAULT 1 COMMENT '是否启用',
  remark VARCHAR(255) NULL COMMENT '备注',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '所属门店（C-05 提成按门店独立）',
  created_by BIGINT UNSIGNED NULL,
  updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_commission_policy_store (store_id, is_active, commission_type),
  KEY idx_commission_policy_user (target_user_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='提成规则';

-- ---------- 2) 提成记录 ----------
CREATE TABLE IF NOT EXISTS commission_record (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  source_type VARCHAR(32) NOT NULL COMMENT '来源单据类型：work_order/sales_order/card_sale',
  source_id BIGINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '来源单据ID',
  source_no VARCHAR(64) NOT NULL DEFAULT '' COMMENT '来源单号',
  source_item_id BIGINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '来源明细ID（整单/售卡为0）',
  settlement_id BIGINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '结算单ID',
  settlement_no VARCHAR(64) NOT NULL DEFAULT '' COMMENT '结算单号',
  user_id BIGINT UNSIGNED NOT NULL COMMENT '提成归属员工',
  user_name VARCHAR(64) NOT NULL DEFAULT '' COMMENT '员工姓名快照',
  role_code VARCHAR(32) NULL COMMENT '角色快照',
  commission_type VARCHAR(32) NOT NULL COMMENT '提成类型',
  rule_id BIGINT UNSIGNED NULL COMMENT '命中的提成规则ID（模板固定提成为空）',
  rule_name VARCHAR(128) NOT NULL DEFAULT '' COMMENT '规则名称快照',
  base_amount DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '计提基数',
  calc_mode VARCHAR(16) NOT NULL DEFAULT 'percent' COMMENT '计算方式快照',
  rate DECIMAL(12,4) NOT NULL DEFAULT 0 COMMENT '比例/固定金额快照',
  commission_amount DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '提成金额',
  status VARCHAR(16) NOT NULL DEFAULT 'pending' COMMENT 'pending/confirmed/paid/reversed',
  settle_date DATE NOT NULL COMMENT '计提日期',
  confirmed_at DATETIME NULL,
  confirmed_by BIGINT UNSIGNED NULL,
  paid_at DATETIME NULL,
  paid_by BIGINT UNSIGNED NULL,
  reversed_at DATETIME NULL,
  reversed_by BIGINT UNSIGNED NULL,
  reverse_reason VARCHAR(512) NULL COMMENT '冲回原因',
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '所属门店',
  created_by BIGINT UNSIGNED NULL,
  updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_commission_record (store_id, settlement_id, source_type, source_item_id, user_id, commission_type),
  KEY idx_commission_record_user (user_id, settle_date),
  KEY idx_commission_record_settlement (settlement_id),
  KEY idx_commission_record_source (source_type, source_id),
  KEY idx_commission_record_status (commission_type, status)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='提成记录';

-- ---------- 3) 操作码与角色授权 ----------
-- 59 commission:view 提成查看；60 commission:rule 提成规则维护；
-- 61 commission:settle 提成确认发放；62 commission:self 我的提成
INSERT INTO permission (id, perm_code, name, domain) VALUES
 (59,'commission:view','提成查看','commission'),
 (60,'commission:rule','提成规则维护','commission'),
 (61,'commission:settle','提成确认发放','commission'),
 (62,'commission:self','我的提成','commission')
ON DUPLICATE KEY UPDATE perm_code = VALUES(perm_code), name = VALUES(name), domain = VALUES(domain), deleted_at = NULL;

DELETE FROM role_permission WHERE perm_id BETWEEN 59 AND 62;

INSERT INTO role_permission (role_id, perm_id) VALUES
 -- sa 前台：仅本人提成
 (1,62),
 -- tech 技师：仅本人提成
 (2,62),
 -- foreman 调度：仅本人提成
 (3,62),
 -- keeper 库管：仅本人提成
 (4,62),
 -- qc 质检：仅本人提成
 (5,62),
 -- finance 财务：提成查看/确认发放（规则维护走审批申请，矩阵 △）
 (6,59),(6,61),(6,62),
 -- manager 店长：全部
 (7,59),(7,60),(7,61),(7,62);

SELECT COUNT(*) AS perms_after_phase5 FROM permission;
