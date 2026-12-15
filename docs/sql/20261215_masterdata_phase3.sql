-- ============================================================
-- v1.0 阶段3：基础资料补齐
--   REQ-MD-05 价格政策（零售/批发/会员/最低售价，按门店 + 生效日期）
--   REQ-MD-07 服务项目门店工时价覆盖
--   REQ-MD-08 供应商统一社会信用代码查重
--   REQ-MD-09 员工主属门店 / 兼管门店（app_user.store_id + user_store）
--   REQ-MD-14 停用校验（应用层校验库存/在途/未结算单据）
-- 幂等：可重复执行；MySQL 8.4
-- ============================================================

SET NAMES utf8mb4;

-- 1) 配件价格政策（store_id = 0 为全网默认政策，>0 为指定门店覆盖价格）
CREATE TABLE IF NOT EXISTS part_price_policy (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  part_id BIGINT UNSIGNED NOT NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '0=全网默认政策；>0=指定门店',
  retail_price DECIMAL(12,2) NULL COMMENT '零售价',
  wholesale_price DECIMAL(12,2) NULL COMMENT '批发价',
  member_price DECIMAL(12,2) NULL COMMENT '会员价',
  min_sale_price DECIMAL(12,2) NULL COMMENT '最低售价（低于触发审批）',
  effective_from DATE NOT NULL COMMENT '生效日期',
  is_active TINYINT NOT NULL DEFAULT 1 COMMENT '1生效 0停用',
  remark VARCHAR(255) NULL,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_ppp_part_store_date (part_id, store_id, effective_from),
  KEY idx_ppp_store (store_id)
) ENGINE=InnoDB COMMENT='配件价格政策（门店价/生效日期/最低售价）';

-- 2) 服务项目门店工时价（覆盖 service_item.hour_price）
CREATE TABLE IF NOT EXISTS service_item_store_price (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  service_item_id BIGINT UNSIGNED NOT NULL,
  store_id BIGINT UNSIGNED NOT NULL,
  hour_price DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '门店工时单价',
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_svc_store (service_item_id, store_id)
) ENGINE=InnoDB COMMENT='服务项目门店工时价';

-- 3) 供应商统一社会信用代码（18 位，查重）
SET @col_exists := (
  SELECT COUNT(*) FROM information_schema.columns
  WHERE table_schema = DATABASE() AND table_name = 'supplier' AND column_name = 'credit_code');
SET @sql := IF(@col_exists = 0,
  'ALTER TABLE supplier ADD COLUMN credit_code VARCHAR(18) NULL COMMENT ''统一社会信用代码'' AFTER name',
  'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

SET @idx_exists := (
  SELECT COUNT(*) FROM information_schema.statistics
  WHERE table_schema = DATABASE() AND table_name = 'supplier' AND index_name = 'uk_supplier_credit_code');
SET @sql := IF(@idx_exists = 0,
  'CREATE UNIQUE INDEX uk_supplier_credit_code ON supplier (credit_code)',
  'SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;
