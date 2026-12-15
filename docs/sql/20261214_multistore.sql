-- ============================================================
-- 多门店底座（需求文档 C-01/C-05/C-06）：门店表、用户-门店授权、存量数据归属
-- 适用：已有 partsflow 库（在 schema.sql 之后执行，可重复执行）
-- ============================================================

CREATE TABLE IF NOT EXISTS store (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  store_no VARCHAR(20) NOT NULL,
  name VARCHAR(64) NOT NULL,
  short_name VARCHAR(32) NULL,
  addr VARCHAR(200) NULL,
  phone VARCHAR(30) NULL,
  status TINYINT NOT NULL DEFAULT 1 COMMENT '1启用 0停用',
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_store_no (store_no)
) ENGINE=InnoDB COMMENT='门店（独立核算主体）';

INSERT IGNORE INTO store (id, store_no, name, short_name, addr, phone) VALUES
 (1,'S001','成都高新店','高新店','成都市高新区天府大道北段 1 号','028-88880001'),
 (2,'S002','成都天府店','天府店','成都市天府新区华府大道 2 号','028-88880002');

CREATE TABLE IF NOT EXISTS user_store (
  user_id BIGINT UNSIGNED NOT NULL,
  store_id BIGINT UNSIGNED NOT NULL,
  access_level VARCHAR(16) NOT NULL DEFAULT 'write' COMMENT 'write=可写 / read=跨店只读',
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (user_id, store_id),
  KEY idx_store (store_id)
) ENGINE=InnoDB COMMENT='用户-门店授权（C-06 跨店默认只读）';

INSERT IGNORE INTO user_store (user_id, store_id, access_level) VALUES
 (1,1,'write'),(2,1,'write'),(3,1,'write'),(4,1,'write'),
 (5,1,'write'),(6,1,'write'),(7,1,'write'),
 (7,2,'write'),
 (6,2,'read');

-- 存量数据归属：所有历史单据/档案默认划到高新店（store_id=0 → 1）
UPDATE customer SET store_id = 1 WHERE store_id = 0;
UPDATE vehicle SET store_id = 1 WHERE store_id = 0;
UPDATE part SET store_id = 1 WHERE store_id = 0;
UPDATE part_category SET store_id = 1 WHERE store_id = 0;
UPDATE part_family SET store_id = 1 WHERE store_id = 0;
UPDATE part_code SET store_id = 1 WHERE store_id = 0;
UPDATE part_fitment SET store_id = 1 WHERE store_id = 0;
UPDATE part_image SET store_id = 1 WHERE store_id = 0;
UPDATE part_supplier SET store_id = 1 WHERE store_id = 0;
UPDATE service_item SET store_id = 1 WHERE store_id = 0;
UPDATE work_order SET store_id = 1 WHERE store_id = 0;
UPDATE work_order_item SET store_id = 1 WHERE store_id = 0;
UPDATE work_order_status_log SET store_id = 1 WHERE store_id = 0;
UPDATE work_order_quality SET store_id = 1 WHERE store_id = 0;
UPDATE quotation SET store_id = 1 WHERE store_id = 0;
UPDATE quotation_item SET store_id = 1 WHERE store_id = 0;
UPDATE settlement SET store_id = 1 WHERE store_id = 0;
UPDATE settlement_payment SET store_id = 1 WHERE store_id = 0;
UPDATE sales_order SET store_id = 1 WHERE store_id = 0;
UPDATE sales_order_item SET store_id = 1 WHERE store_id = 0;
UPDATE sales_return SET store_id = 1 WHERE store_id = 0;
UPDATE sales_return_item SET store_id = 1 WHERE store_id = 0;
UPDATE card_template SET store_id = 1 WHERE store_id = 0;
UPDATE card_template_item SET store_id = 1 WHERE store_id = 0;
UPDATE member_card SET store_id = 1 WHERE store_id = 0;
UPDATE member_card_vehicle SET store_id = 1 WHERE store_id = 0;
UPDATE card_txn SET store_id = 1 WHERE store_id = 0;
UPDATE tech_level SET store_id = 1 WHERE store_id = 0;
UPDATE commission_rule SET store_id = 1 WHERE store_id = 0;
UPDATE insurer_price_item SET store_id = 1 WHERE store_id = 0;
UPDATE supplier SET store_id = 1 WHERE store_id = 0;
UPDATE warehouse SET store_id = 1 WHERE store_id = 0;
UPDATE purchase_order SET store_id = 1 WHERE store_id = 0;
UPDATE stock SET store_id = 1 WHERE store_id = 0;
UPDATE stock_txn SET store_id = 1 WHERE store_id = 0;
UPDATE part_serial SET store_id = 1 WHERE store_id = 0;
UPDATE approval_log SET store_id = 1 WHERE store_id = 0;
UPDATE app_user SET store_id = 1 WHERE store_id = 0;
UPDATE role SET store_id = 1 WHERE store_id = 0;
UPDATE permission SET store_id = 1 WHERE store_id = 0;

-- 二店默认仓（天府店演示用）
INSERT IGNORE INTO warehouse (id, warehouse_code, name, is_default, status, store_id) VALUES
 (2,'WH02','天府总仓',1,1,2);

SELECT COUNT(*) AS stores FROM store;
SELECT COUNT(*) AS user_store_grants FROM user_store;
