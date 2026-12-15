-- ============================================================
-- v1.1 阶段4：业务硬规则
--   环检与委托书 / 三级质检 / 作废前置 / 报价版本与锁货 /
--   结算税额与日结红冲 / 采购单据链 / 销售退货 /
--   库存批次调拨盘点 / 八类审批四页签 / 审计日志
-- 幂等：可重复执行；MySQL 8.4
-- ============================================================

SET NAMES utf8mb4;

-- ---------- 1) 既有表加列 ----------
SET @db := DATABASE();

-- work_order: 环检完成 / 委托书已签 / 返工标记 / 作废原因
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE work_order ADD COLUMN inspection_completed TINYINT NOT NULL DEFAULT 0 COMMENT ''环检已完成''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='work_order' AND column_name='inspection_completed');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE work_order ADD COLUMN poa_signed TINYINT NOT NULL DEFAULT 0 COMMENT ''委托书已签署（未签不得进入报价）''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='work_order' AND column_name='poa_signed');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE work_order ADD COLUMN rework_flag TINYINT NOT NULL DEFAULT 0 COMMENT ''返工单（不计提成）''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='work_order' AND column_name='rework_flag');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE work_order ADD COLUMN void_reason VARCHAR(512) NULL COMMENT ''作废原因''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='work_order' AND column_name='void_reason');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- quotation: 版本号 / 确认版本 / 确认人 / 确认时间
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE quotation ADD COLUMN version INT NOT NULL DEFAULT 1 COMMENT ''当前版本号''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='quotation' AND column_name='version');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE quotation ADD COLUMN confirmed_version INT NULL COMMENT ''客户确认的版本号''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='quotation' AND column_name='confirmed_version');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE quotation ADD COLUMN confirmed_by BIGINT UNSIGNED NULL COMMENT ''确认人''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='quotation' AND column_name='confirmed_by');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE quotation ADD COLUMN confirmed_at DATETIME NULL COMMENT ''确认时间''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='quotation' AND column_name='confirmed_at');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- settlement: 红冲留痕（原单永久保留）
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE settlement ADD COLUMN red_flushed_at DATETIME NULL COMMENT ''红冲时间''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='settlement' AND column_name='red_flushed_at');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE settlement ADD COLUMN red_flush_of_id BIGINT UNSIGNED NULL COMMENT ''重开单关联的原结算单''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='settlement' AND column_name='red_flush_of_id');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- 红冲重开同一业务单会产生多张结算单，取消 uk_biz 改为普通索引（应用层校验唯一活跃单）
SET @sql := (SELECT IF(COUNT(*)>0,
  'ALTER TABLE settlement DROP INDEX uk_biz',
  'SELECT 1') FROM information_schema.statistics
 WHERE table_schema=@db AND table_name='settlement' AND index_name='uk_biz');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE settlement ADD INDEX idx_biz (biz_type, biz_id)',
  'SELECT 1') FROM information_schema.statistics
 WHERE table_schema=@db AND table_name='settlement' AND index_name='idx_biz');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- purchase_order_item: 税率（单价按不含税存储，税额单列）
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE purchase_order_item ADD COLUMN tax_rate DECIMAL(5,2) NOT NULL DEFAULT 13.00 COMMENT ''税率%''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='purchase_order_item' AND column_name='tax_rate');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- stock_txn: 批次号
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE stock_txn ADD COLUMN batch_no VARCHAR(64) NULL COMMENT ''批次号''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='stock_txn' AND column_name='batch_no');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- part: 批次管理标记
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE part ADD COLUMN batch_managed TINYINT NOT NULL DEFAULT 0 COMMENT ''批次管理（出库需指定批次/FIFO）''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='part' AND column_name='batch_managed');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- warehouse: 仓库类型（normal/transit）与盘点冻结
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE warehouse ADD COLUMN warehouse_type VARCHAR(16) NOT NULL DEFAULT ''normal'' COMMENT ''normal/transit''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='warehouse' AND column_name='warehouse_type');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE warehouse ADD COLUMN stocktake_frozen TINYINT NOT NULL DEFAULT 0 COMMENT ''盘点冻结''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='warehouse' AND column_name='stocktake_frozen');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- customer: 合并目标
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE customer ADD COLUMN merged_into_id BIGINT UNSIGNED NULL COMMENT ''已并入的目标客户''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='customer' AND column_name='merged_into_id');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- sales_order_item: 已退数量（累计退货控制）
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_order_item ADD COLUMN returned_qty DECIMAL(12,3) NOT NULL DEFAULT 0 COMMENT ''已退货数量''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_order_item' AND column_name='returned_qty');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- sales_return: 无单退货 / 备注 / 退款金额 / 审批单
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_return ADD COLUMN no_source TINYINT NOT NULL DEFAULT 0 COMMENT ''无单退货''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_return' AND column_name='no_source');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_return ADD COLUMN remark VARCHAR(512) NULL',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_return' AND column_name='remark');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_return ADD COLUMN refund_amount DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT ''应退金额（原价冲回）''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_return' AND column_name='refund_amount');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_return ADD COLUMN approval_id BIGINT UNSIGNED NULL',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_return' AND column_name='approval_id');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- sales_return_item: 配件 / 可再销售 / 成本 / 序列号
SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_return_item ADD COLUMN part_id BIGINT UNSIGNED NULL',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_return_item' AND column_name='part_id');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_return_item ADD COLUMN resellable TINYINT NOT NULL DEFAULT 1 COMMENT ''1可再销售 0报废''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_return_item' AND column_name='resellable');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_return_item ADD COLUMN cost_price DECIMAL(12,4) NULL COMMENT ''原出库成本''',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_return_item' AND column_name='cost_price');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

SET @sql := (SELECT IF(COUNT(*)=0,
  'ALTER TABLE sales_return_item ADD COLUMN serial_nos JSON NULL',
  'SELECT 1') FROM information_schema.columns
 WHERE table_schema=@db AND table_name='sales_return_item' AND column_name='serial_nos');
PREPARE s FROM @sql; EXECUTE s; DEALLOCATE PREPARE s;

-- ---------- 2) 新表 ----------

CREATE TABLE IF NOT EXISTS work_order_inspection (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  wo_id BIGINT UNSIGNED NOT NULL,
  exterior_json JSON NULL COMMENT '外观检查项 [{area,status,note,photos}]',
  interior_json JSON NULL COMMENT '内饰检查项',
  function_json JSON NULL COMMENT '功能检查项',
  safety_json JSON NULL COMMENT '安全检查项',
  photo_count INT NOT NULL DEFAULT 0 COMMENT '环检照片数（四角+四侧≥8）',
  damage_closeup_count INT NOT NULL DEFAULT 0 COMMENT '损伤特写照片数',
  belongings_json JSON NULL COMMENT '随车物品 [{name,has,photo}]',
  fuel_level VARCHAR(16) NULL COMMENT '油量八分之一刻度 0/8~8/8',
  customer_statement TEXT NULL COMMENT '客户诉求原话（不做术语转译）',
  completed TINYINT NOT NULL DEFAULT 0,
  poa_sign_type VARCHAR(16) NULL COMMENT 'electronic/scan',
  poa_signer VARCHAR(64) NULL COMMENT '签署人',
  poa_signature MEDIUMTEXT NULL COMMENT '电子签字数据',
  poa_scan_url VARCHAR(255) NULL COMMENT '纸质扫描件地址',
  poa_signed_at DATETIME NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_inspection_wo (wo_id)
) ENGINE=InnoDB COMMENT='环检结构记录（四维三档 + 照片 + 随车物品 + 委托书）';

CREATE TABLE IF NOT EXISTS quotation_version (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  quotation_id BIGINT UNSIGNED NOT NULL,
  version_no INT NOT NULL,
  snapshot_json JSON NOT NULL COMMENT '该版本完整快照（只读保留）',
  status VARCHAR(16) NOT NULL DEFAULT 'draft' COMMENT '该版本状态（旧版本只读）',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_quote_version (quotation_id, version_no)
) ENGINE=InnoDB COMMENT='报价单版本历史（每次修改生成新版本，旧版本只读）';

CREATE TABLE IF NOT EXISTS stock_lock (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  biz_type VARCHAR(16) NOT NULL DEFAULT 'quotation',
  biz_id BIGINT UNSIGNED NOT NULL,
  quotation_id BIGINT UNSIGNED NULL,
  wo_id BIGINT UNSIGNED NULL,
  warehouse_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  qty DECIMAL(12,3) NOT NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'locked' COMMENT 'locked/released/consumed',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  released_at DATETIME NULL,
  KEY idx_biz (biz_type, biz_id),
  KEY idx_part (warehouse_id, part_id),
  KEY idx_wo (wo_id)
) ENGINE=InnoDB COMMENT='配件锁定（报价确认锁货 / 工单作废前必须释放）';

CREATE TABLE IF NOT EXISTS settlement_tax_line (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  settlement_id BIGINT UNSIGNED NOT NULL,
  tax_category VARCHAR(16) NOT NULL COMMENT 'service/goods',
  tax_name VARCHAR(64) NOT NULL,
  tax_rate DECIMAL(5,2) NOT NULL,
  amount_excl_tax DECIMAL(12,2) NOT NULL,
  tax_amount DECIMAL(12,2) NOT NULL,
  total_amount DECIMAL(12,2) NOT NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_settlement (settlement_id)
) ENGINE=InnoDB COMMENT='结算单税额拆分（服务/货物分行）';

CREATE TABLE IF NOT EXISTS daily_close (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  close_no VARCHAR(32) NOT NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  close_date DATE NOT NULL,
  shift_name VARCHAR(32) NOT NULL DEFAULT '白班',
  cashier_id BIGINT UNSIGNED NOT NULL,
  summary_json JSON NOT NULL COMMENT '按支付方式汇总',
  receivable_total DECIMAL(12,2) NOT NULL DEFAULT 0,
  cash_expected DECIMAL(12,2) NOT NULL DEFAULT 0,
  cash_counted DECIMAL(12,2) NOT NULL DEFAULT 0,
  cash_diff DECIMAL(12,2) NOT NULL DEFAULT 0,
  diff_reason VARCHAR(512) NULL,
  signer_name VARCHAR(64) NULL,
  signature_data MEDIUMTEXT NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'closed',
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_close_no (close_no),
  UNIQUE KEY uk_store_date_shift (store_id, close_date, shift_name)
) ENGINE=InnoDB COMMENT='日结交班（按支付方式汇总+现金盘点+差异说明+交班签字）';

CREATE TABLE IF NOT EXISTS settlement_redflush (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  red_no VARCHAR(32) NOT NULL,
  settlement_id BIGINT UNSIGNED NOT NULL,
  reason VARCHAR(512) NOT NULL,
  amount DECIMAL(12,2) NOT NULL,
  operator_id BIGINT UNSIGNED NOT NULL,
  approver_id BIGINT UNSIGNED NULL,
  approval_id BIGINT UNSIGNED NULL,
  snapshot_json JSON NULL COMMENT '原结算单与收款快照（永久留痕）',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_red_no (red_no),
  KEY idx_settlement (settlement_id)
) ENGINE=InnoDB COMMENT='结算红冲记录（原单永久留痕）';

CREATE TABLE IF NOT EXISTS purchase_requisition (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  req_no VARCHAR(32) NOT NULL,
  requester_id BIGINT UNSIGNED NOT NULL,
  source VARCHAR(16) NOT NULL DEFAULT 'replenish' COMMENT 'replenish/wo_shortage/central/spot',
  wo_id BIGINT UNSIGNED NULL,
  reason VARCHAR(512) NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'draft' COMMENT 'draft/submitted/approved/rejected/converted/cancelled',
  approval_id BIGINT UNSIGNED NULL,
  po_id BIGINT UNSIGNED NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_req_no (req_no)
) ENGINE=InnoDB COMMENT='采购申请单';

CREATE TABLE IF NOT EXISTS purchase_requisition_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  req_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  qty DECIMAL(12,3) NOT NULL,
  remark VARCHAR(255) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_req (req_id)
) ENGINE=InnoDB COMMENT='采购申请明细';

CREATE TABLE IF NOT EXISTS purchase_receipt (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  receipt_no VARCHAR(32) NOT NULL,
  po_id BIGINT UNSIGNED NOT NULL,
  warehouse_id BIGINT UNSIGNED NOT NULL,
  inspector_id BIGINT UNSIGNED NOT NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'inspected' COMMENT 'inspected/stocked',
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_receipt_no (receipt_no),
  KEY idx_po (po_id)
) ENGINE=InnoDB COMMENT='采购到货验收单';

CREATE TABLE IF NOT EXISTS purchase_receipt_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  receipt_id BIGINT UNSIGNED NOT NULL,
  po_item_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  qty DECIMAL(12,3) NOT NULL,
  unit_price DECIMAL(12,2) NOT NULL,
  tax_rate DECIMAL(5,2) NOT NULL DEFAULT 13.00,
  batch_no VARCHAR(64) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_receipt (receipt_id)
) ENGINE=InnoDB COMMENT='到货验收明细';

CREATE TABLE IF NOT EXISTS purchase_inbound (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  inbound_no VARCHAR(32) NOT NULL,
  receipt_id BIGINT UNSIGNED NOT NULL,
  po_id BIGINT UNSIGNED NOT NULL,
  warehouse_id BIGINT UNSIGNED NOT NULL,
  freight_cost DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '运费',
  other_cost DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '其他直接费用',
  allocation_method VARCHAR(16) NOT NULL DEFAULT 'amount' COMMENT 'amount/qty/weight',
  total_cost DECIMAL(14,4) NOT NULL DEFAULT 0 COMMENT '入库总成本（含税价+运费+其他）',
  operator_id BIGINT UNSIGNED NOT NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_inbound_no (inbound_no),
  KEY idx_receipt (receipt_id)
) ENGINE=InnoDB COMMENT='采购入库单（含费用分摊）';

CREATE TABLE IF NOT EXISTS purchase_inbound_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  inbound_id BIGINT UNSIGNED NOT NULL,
  receipt_item_id BIGINT UNSIGNED NOT NULL,
  po_item_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  qty DECIMAL(12,3) NOT NULL,
  unit_price_ex_tax DECIMAL(12,2) NOT NULL COMMENT '不含税单价',
  tax_rate DECIMAL(5,2) NOT NULL DEFAULT 13.00,
  tax_amount DECIMAL(12,2) NOT NULL DEFAULT 0,
  amount_ex_tax DECIMAL(12,2) NOT NULL DEFAULT 0,
  freight_alloc DECIMAL(12,2) NOT NULL DEFAULT 0,
  other_alloc DECIMAL(12,2) NOT NULL DEFAULT 0,
  unit_cost DECIMAL(12,4) NOT NULL DEFAULT 0 COMMENT '入库单位成本（含费用）',
  total_cost DECIMAL(14,4) NOT NULL DEFAULT 0,
  batch_no VARCHAR(64) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_inbound (inbound_id)
) ENGINE=InnoDB COMMENT='采购入库明细（不含税价+税额+费用分摊）';

CREATE TABLE IF NOT EXISTS purchase_invoice (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  invoice_no VARCHAR(64) NOT NULL,
  po_id BIGINT UNSIGNED NOT NULL,
  supplier_id BIGINT UNSIGNED NOT NULL,
  invoice_date DATE NOT NULL,
  amount_ex_tax DECIMAL(12,2) NOT NULL,
  tax_amount DECIMAL(12,2) NOT NULL DEFAULT 0,
  total_amount DECIMAL(12,2) NOT NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_po (po_id)
) ENGINE=InnoDB COMMENT='采购发票';

CREATE TABLE IF NOT EXISTS purchase_payable (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  payable_no VARCHAR(32) NOT NULL,
  po_id BIGINT UNSIGNED NOT NULL,
  supplier_id BIGINT UNSIGNED NOT NULL,
  invoice_id BIGINT UNSIGNED NULL,
  invoice_no VARCHAR(64) NULL,
  amount DECIMAL(12,2) NOT NULL,
  paid_amount DECIMAL(12,2) NOT NULL DEFAULT 0,
  status VARCHAR(16) NOT NULL DEFAULT 'open' COMMENT 'open/partial/paid',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_payable_no (payable_no),
  KEY idx_po (po_id)
) ENGINE=InnoDB COMMENT='采购应付';

CREATE TABLE IF NOT EXISTS purchase_payment (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  payment_no VARCHAR(32) NOT NULL,
  payable_id BIGINT UNSIGNED NOT NULL,
  po_id BIGINT UNSIGNED NOT NULL,
  amount DECIMAL(12,2) NOT NULL,
  pay_method VARCHAR(16) NOT NULL DEFAULT 'bank',
  paid_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  operator_id BIGINT UNSIGNED NOT NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_payment_no (payment_no),
  KEY idx_payable (payable_id)
) ENGINE=InnoDB COMMENT='采购付款';

CREATE TABLE IF NOT EXISTS purchase_return (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  return_no VARCHAR(32) NOT NULL,
  po_id BIGINT UNSIGNED NULL,
  inbound_id BIGINT UNSIGNED NOT NULL COMMENT '必须关联原入库单',
  receipt_id BIGINT UNSIGNED NULL,
  supplier_id BIGINT UNSIGNED NOT NULL,
  warehouse_id BIGINT UNSIGNED NOT NULL,
  reason VARCHAR(512) NOT NULL,
  total_amount DECIMAL(12,2) NOT NULL DEFAULT 0,
  operator_id BIGINT UNSIGNED NOT NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_pr_no (return_no),
  KEY idx_inbound (inbound_id)
) ENGINE=InnoDB COMMENT='采购退货单（关联原入库单）';

CREATE TABLE IF NOT EXISTS purchase_return_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  return_id BIGINT UNSIGNED NOT NULL,
  inbound_item_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  qty DECIMAL(12,3) NOT NULL,
  unit_cost DECIMAL(12,4) NOT NULL,
  amount DECIMAL(12,2) NOT NULL,
  batch_no VARCHAR(64) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_return (return_id)
) ENGINE=InnoDB COMMENT='采购退货明细';

CREATE TABLE IF NOT EXISTS stock_batch (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  warehouse_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  batch_no VARCHAR(64) NOT NULL,
  qty DECIMAL(12,3) NOT NULL DEFAULT 0,
  cost_price DECIMAL(12,4) NOT NULL DEFAULT 0,
  production_date DATE NULL,
  expire_date DATE NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_batch (warehouse_id, part_id, batch_no),
  KEY idx_part (part_id)
) ENGINE=InnoDB COMMENT='库存批次（FIFO）';

CREATE TABLE IF NOT EXISTS stock_transfer (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  transfer_no VARCHAR(32) NOT NULL,
  from_warehouse_id BIGINT UNSIGNED NOT NULL,
  to_warehouse_id BIGINT UNSIGNED NOT NULL,
  from_store_id BIGINT UNSIGNED NOT NULL,
  to_store_id BIGINT UNSIGNED NOT NULL,
  nature VARCHAR(16) NOT NULL DEFAULT 'internal' COMMENT 'internal同法人内部调拨/cross_legal跨法人调拨/franchise加盟店购销',
  status VARCHAR(16) NOT NULL DEFAULT 'draft' COMMENT 'draft/pending_approval/approved/outbound/in_transit/inbound/cancelled',
  applicant_id BIGINT UNSIGNED NOT NULL,
  approver_id BIGINT UNSIGNED NULL,
  approval_id BIGINT UNSIGNED NULL,
  in_transit_at DATETIME NULL,
  inbound_at DATETIME NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_transfer_no (transfer_no),
  KEY idx_status (status)
) ENGINE=InnoDB COMMENT='库存调拨单（申请/审批/出库/在途/入库/内部结算六段）';

CREATE TABLE IF NOT EXISTS stock_transfer_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  transfer_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  batch_no VARCHAR(64) NULL,
  qty DECIMAL(12,3) NOT NULL,
  cost_price DECIMAL(12,4) NOT NULL DEFAULT 0,
  amount DECIMAL(12,2) NOT NULL DEFAULT 0,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_transfer (transfer_id)
) ENGINE=InnoDB COMMENT='调拨明细';

CREATE TABLE IF NOT EXISTS internal_settlement (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  settle_no VARCHAR(32) NOT NULL,
  transfer_id BIGINT UNSIGNED NOT NULL,
  from_store_id BIGINT UNSIGNED NOT NULL,
  to_store_id BIGINT UNSIGNED NOT NULL,
  period VARCHAR(16) NOT NULL COMMENT '对账期间 YYYY-MM',
  amount DECIMAL(12,2) NOT NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'pending_sign' COMMENT 'pending_sign/signed',
  from_signed_by BIGINT UNSIGNED NULL,
  from_signed_at DATETIME NULL,
  to_signed_by BIGINT UNSIGNED NULL,
  to_signed_at DATETIME NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_is_no (settle_no),
  UNIQUE KEY uk_is_transfer (transfer_id)
) ENGINE=InnoDB COMMENT='内部结算单（双签生效，双签前冻结修改）';

CREATE TABLE IF NOT EXISTS stocktake (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  stocktake_no VARCHAR(32) NOT NULL,
  stocktake_type VARCHAR(16) NOT NULL DEFAULT 'full' COMMENT 'full全盘/sample抽盘/cycle循环盘点',
  warehouse_id BIGINT UNSIGNED NOT NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'counting' COMMENT 'counting/pending_approval/approved/cancelled',
  frozen TINYINT NOT NULL DEFAULT 1,
  remark VARCHAR(512) NULL,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  approval_id BIGINT UNSIGNED NULL,
  finished_at DATETIME NULL,
  UNIQUE KEY uk_stocktake_no (stocktake_no),
  KEY idx_wh_status (warehouse_id, status)
) ENGINE=InnoDB COMMENT='盘点单（全盘/抽盘/循环；盘点期冻结库存）';

CREATE TABLE IF NOT EXISTS stocktake_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  stocktake_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  batch_no VARCHAR(64) NULL,
  book_qty DECIMAL(12,3) NOT NULL DEFAULT 0 COMMENT '账面数量',
  actual_qty DECIMAL(12,3) NULL COMMENT '实盘数量',
  diff_qty DECIMAL(12,3) NOT NULL DEFAULT 0 COMMENT '差异',
  reason_category VARCHAR(16) NULL COMMENT 'loss/leak/damage/error/other',
  reason VARCHAR(255) NULL,
  cost_price DECIMAL(12,4) NOT NULL DEFAULT 0,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_stocktake (stocktake_id)
) ENGINE=InnoDB COMMENT='盘点明细（差异按原因分类）';

CREATE TABLE IF NOT EXISTS approval_cc (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  approval_id BIGINT UNSIGNED NOT NULL,
  user_id BIGINT UNSIGNED NOT NULL,
  read_at DATETIME NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_approval_user (approval_id, user_id),
  KEY idx_user (user_id)
) ENGINE=InnoDB COMMENT='审批抄送（抄送我的页签）';

CREATE TABLE IF NOT EXISTS audit_log (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  biz_type VARCHAR(64) NOT NULL,
  biz_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  biz_no VARCHAR(64) NULL,
  action VARCHAR(32) NOT NULL COMMENT 'added/modified/void/qc_submit/...',
  summary VARCHAR(512) NOT NULL,
  before_json JSON NULL,
  after_json JSON NULL,
  operator_id BIGINT UNSIGNED NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_biz (biz_type, biz_id),
  KEY idx_operator (operator_id, created_at),
  KEY idx_created (created_at)
) ENGINE=InnoDB COMMENT='审计日志（append-only，关键操作操作人/时间/前后值）';

CREATE TABLE IF NOT EXISTS sys_config (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  config_key VARCHAR(64) NOT NULL,
  config_value VARCHAR(255) NOT NULL,
  remark VARCHAR(255) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_config_key (config_key)
) ENGINE=InnoDB COMMENT='系统配置（如采购三单匹配容差）';

INSERT INTO sys_config (config_key, config_value, remark) VALUES
 ('purchase_match_tolerance_pct', '1', '采购三单匹配容差百分比（订单/入库/发票金额偏差超过该值需审批）')
ON DUPLICATE KEY UPDATE remark = VALUES(remark);

-- 每个门店的在途虚拟仓（正常仓 = normal，在途仓 = transit）
INSERT INTO warehouse (warehouse_code, name, is_default, status, store_id, warehouse_type)
SELECT CONCAT('TRANSIT-', s.store_no), CONCAT(s.name, '在途仓'), 0, 1, s.id, 'transit'
FROM store s
WHERE NOT EXISTS (SELECT 1 FROM warehouse w WHERE w.warehouse_code = CONCAT('TRANSIT-', s.store_no));

-- ---------- 3) 权限码 48-58 ----------
INSERT INTO permission (id, perm_code, name, domain) VALUES
 (48,'audit:view','审计日志查看','data'),
 (49,'wo:inspect','环检与委托书','wo'),
 (50,'wo:qc','三级质检','wo'),
 (51,'wo:void','工单作废','wo'),
 (52,'stock:transfer','库存调拨','stock'),
 (53,'stock:stocktake','库存盘点','stock'),
 (54,'purchase:pay','采购付款','purchase'),
 (55,'purchase:return','采购退货','purchase'),
 (56,'sales:return','销售退货','sales'),
 (57,'settle:redflush','结算红冲','settle'),
 (58,'settle:daily-close','日结交班','settle')
ON DUPLICATE KEY UPDATE perm_code = VALUES(perm_code), name = VALUES(name), domain = VALUES(domain), deleted_at = NULL;

DELETE FROM role_permission WHERE perm_id BETWEEN 48 AND 58;

INSERT INTO role_permission (role_id, perm_id) VALUES
 -- sa 前台：环检/委托书、作废、销售退货
 (1,49),(1,51),(1,56),
 -- tech 技师：质检（自检）
 (2,50),
 -- foreman 调度：环检、质检
 (3,49),(3,50),
 -- keeper 库管：调拨、盘点、采购退货、销售退货
 (4,52),(4,53),(4,55),(4,56),
 -- qc 质检：质检
 (5,50),
 -- finance 财务：审计、采购付款、销售退货、红冲、日结
 (6,48),(6,54),(6,56),(6,57),(6,58),
 -- manager 店长：全部新码
 (7,48),(7,49),(7,50),(7,51),(7,52),(7,53),(7,54),(7,55),(7,56),(7,57),(7,58);

SELECT COUNT(*) AS perms_after_phase4 FROM permission;
