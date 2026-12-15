-- PartsFlow 配件档案增强 v1.0（2026-12-14）
-- 目标：在不动库存/工单/采购现有外键的前提下，把 part 定位为 SKU，
--       补齐主档、分类树、一物多码、图片、车型适配、供货关系。
-- 适用：已按 schema.sql(v0.4) 建库的实例；执行一次。
SET NAMES utf8mb4;
USE partsflow;

-- 1) 配件分类树（三级，分类码参与检索与报表下钻）
CREATE TABLE IF NOT EXISTS part_category (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  parent_id BIGINT UNSIGNED NULL,
  code VARCHAR(16) NOT NULL,
  name VARCHAR(64) NOT NULL,
  level TINYINT NOT NULL DEFAULT 1,
  sort INT NOT NULL DEFAULT 0,
  is_active TINYINT NOT NULL DEFAULT 1,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_part_category_code (code),
  KEY idx_part_category_parent (parent_id)
) ENGINE=InnoDB COMMENT='配件分类树（一级大类/二级中类/三级明细）';

INSERT IGNORE INTO part_category (parent_id, code, name, level, sort) VALUES
  (NULL, '01', '发动机系统', 1, 1),
  (NULL, '02', '底盘系统', 1, 2),
  (NULL, '03', '电器系统', 1, 3),
  (NULL, '04', '车身附件', 1, 4),
  (NULL, '05', '油品化工', 1, 5),
  (NULL, '06', '耗材辅料', 1, 6),
  (NULL, '99', '未分类', 1, 99);

INSERT IGNORE INTO part_category (parent_id, code, name, level, sort)
SELECT p.id, x.code, x.name, 2, x.sort
FROM (
  SELECT '01' AS parent_code, '0101' AS code, '润滑' AS name, 1 AS sort UNION ALL
  SELECT '01', '0102', '点火', 2 UNION ALL
  SELECT '01', '0103', '燃油', 3 UNION ALL
  SELECT '01', '0104', '冷却', 4 UNION ALL
  SELECT '01', '0105', '进排气', 5 UNION ALL
  SELECT '01', '0106', '正时', 6 UNION ALL
  SELECT '02', '0201', '制动', 1 UNION ALL
  SELECT '02', '0202', '悬挂', 2 UNION ALL
  SELECT '02', '0203', '转向', 3 UNION ALL
  SELECT '02', '0204', '传动', 4 UNION ALL
  SELECT '02', '0205', '轮胎轮毂', 5 UNION ALL
  SELECT '03', '0301', '蓄电池', 1 UNION ALL
  SELECT '03', '0302', '灯光', 2 UNION ALL
  SELECT '03', '0303', '雨刮', 3 UNION ALL
  SELECT '03', '0304', '传感器', 4 UNION ALL
  SELECT '03', '0305', '空调', 5 UNION ALL
  SELECT '04', '0401', '钣金件', 1 UNION ALL
  SELECT '04', '0402', '灯具', 2 UNION ALL
  SELECT '04', '0403', '玻璃', 3 UNION ALL
  SELECT '04', '0404', '后视镜', 4 UNION ALL
  SELECT '04', '0405', '内饰', 5 UNION ALL
  SELECT '05', '0501', '机油', 1 UNION ALL
  SELECT '05', '0502', '变速箱油', 2 UNION ALL
  SELECT '05', '0503', '防冻液', 3 UNION ALL
  SELECT '05', '0504', '制动液', 4 UNION ALL
  SELECT '05', '0505', '清洗剂', 5 UNION ALL
  SELECT '06', '0601', '螺栓', 1 UNION ALL
  SELECT '06', '0602', '卡扣', 2 UNION ALL
  SELECT '06', '0603', '密封胶', 3 UNION ALL
  SELECT '06', '0604', '砂纸', 4 UNION ALL
  SELECT '06', '0605', '擦拭用品', 5
) x
JOIN part_category p ON p.code = x.parent_code;

-- 2) 配件主档：一物一条，下挂品牌×品质×规格的 SKU（即现有 part 行）
CREATE TABLE IF NOT EXISTS part_family (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  family_no VARCHAR(32) NOT NULL,
  name VARCHAR(128) NOT NULL COMMENT '通用名称',
  alias VARCHAR(200) NULL COMMENT '俗称/行业叫法',
  category_id BIGINT UNSIGNED NULL,
  base_unit VARCHAR(8) NULL COMMENT '基本单位',
  spec VARCHAR(128) NULL COMMENT '通用规格',
  remark VARCHAR(512) NULL,
  status TINYINT NOT NULL DEFAULT 1 COMMENT '1启用 0停用',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_part_family_no (family_no),
  KEY idx_part_family_name (name),
  KEY idx_part_family_category (category_id)
) ENGINE=InnoDB COMMENT='配件主档（一物一条，防止同货多档）';

-- 3) part 扩展：SKU 标识、产地、包装换算、保修、通用件、备注
ALTER TABLE part
  ADD COLUMN family_id BIGINT UNSIGNED NULL COMMENT '所属主档' AFTER id,
  ADD COLUMN alias VARCHAR(200) NULL COMMENT '俗称/行业叫法' AFTER name,
  ADD COLUMN origin VARCHAR(32) NULL COMMENT '产地：进口/合资/国产' AFTER spec,
  ADD COLUMN purchase_unit VARCHAR(8) NULL COMMENT '采购单位（箱/套/条）' AFTER unit,
  ADD COLUMN conversion_rate DECIMAL(12,3) NOT NULL DEFAULT 1 COMMENT '采购单位→库存单位换算系数' AFTER purchase_unit,
  ADD COLUMN min_sale_unit VARCHAR(8) NULL COMMENT '最小销售单位' AFTER conversion_rate,
  ADD COLUMN warranty_month INT NULL COMMENT '保修月数' AFTER shelf_life_months,
  ADD COLUMN warranty_km INT NULL COMMENT '保修公里数' AFTER warranty_month,
  ADD COLUMN fitment_universal TINYINT NOT NULL DEFAULT 0 COMMENT '通用件（机油/灯泡/螺栓等不绑定车型）' AFTER warranty_km,
  ADD COLUMN remark VARCHAR(512) NULL AFTER is_active,
  ADD KEY idx_part_family (family_id),
  ADD KEY idx_part_category (category_id),
  ADD KEY idx_part_brand (brand),
  ADD KEY idx_part_quality (quality_grade);

-- 4) 一物多码：part_oenumber → part_code（保留原数据，扩充编码类型与备注）
RENAME TABLE part_oenumber TO part_code;
ALTER TABLE part_code
  CHANGE COLUMN oe_no code VARCHAR(64) NOT NULL COMMENT '配件编码（OE/品牌号/互换号/条码/别名/供应商号）',
  CHANGE COLUMN oe_type code_type VARCHAR(16) NOT NULL DEFAULT 'oe'
    COMMENT 'oe/interchange/brand/alias/barcode/supplier/custom',
  ADD COLUMN note VARCHAR(128) NULL COMMENT '编码备注' AFTER code_type,
  DROP INDEX uk_part_oe,
  DROP INDEX idx_oe_no,
  ADD UNIQUE KEY uk_part_code (part_id, code),
  ADD KEY idx_part_code_value (code);

-- 5) 适配车型：补配置与经验备注
ALTER TABLE part_fitment
  ADD COLUMN config VARCHAR(64) NULL COMMENT '配置' AFTER engine_spec,
  ADD COLUMN note VARCHAR(200) NULL COMMENT '适配备注（仅限2.0T/前轮左右通用等）' AFTER config,
  ADD KEY idx_part_fitment_series (series),
  MODIFY year_from SMALLINT UNSIGNED NULL,
  MODIFY year_to SMALLINT UNSIGNED NULL;

-- 6) 配件图片
CREATE TABLE IF NOT EXISTS part_image (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  part_id BIGINT UNSIGNED NOT NULL,
  url VARCHAR(512) NOT NULL COMMENT '相对地址 /uploads/parts/...',
  file_name VARCHAR(128) NULL,
  is_main TINYINT NOT NULL DEFAULT 0,
  sort_order INT NOT NULL DEFAULT 0,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_part_image_part (part_id, sort_order),
  KEY idx_part_image_main (part_id, is_main)
) ENGINE=InnoDB COMMENT='配件图片（一配件多图，一张主图）';

-- 7) 供货关系：供应商与 SKU 多对多
CREATE TABLE IF NOT EXISTS part_supplier (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  part_id BIGINT UNSIGNED NOT NULL,
  supplier_id BIGINT UNSIGNED NOT NULL,
  supplier_part_no VARCHAR(64) NULL COMMENT '供应商件号',
  supply_price DECIMAL(12,2) NULL COMMENT '供货价',
  tax_included TINYINT NOT NULL DEFAULT 1 COMMENT '是否含税',
  lead_days INT NULL COMMENT '货期（天）',
  moq DECIMAL(12,3) NULL COMMENT '最小起订量',
  is_primary TINYINT NOT NULL DEFAULT 0 COMMENT '是否主供（每件唯一）',
  remark VARCHAR(256) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_part_supplier (part_id, supplier_id),
  KEY idx_part_supplier_supplier (supplier_id)
) ENGINE=InnoDB COMMENT='配件供货关系（供货价/货期/起订量/主供）';

-- 8) 存量数据：补默认分类、生成 1:1 主档并回填 family_id
UPDATE part
SET category_id = (SELECT id FROM part_category WHERE code = '99')
WHERE category_id IS NULL;

INSERT INTO part_family (family_no, name, category_id, base_unit, spec, status)
SELECT CONCAT('F', LPAD(p.id, 6, '0')), p.name, p.category_id, p.unit, p.spec,
       CASE WHEN p.is_active = 1 THEN 1 ELSE 0 END
FROM part p
WHERE NOT EXISTS (
  SELECT 1 FROM part_family f WHERE f.family_no = CONCAT('F', LPAD(p.id, 6, '0'))
);

UPDATE part p
JOIN part_family f ON f.family_no = CONCAT('F', LPAD(p.id, 6, '0'))
SET p.family_id = f.id
WHERE p.family_id IS NULL;
