-- PartsFlow 核心库 DDL v0.4
-- 依据 docs/core-schema-design.md（严格三范式：派生值全部走视图，不落库）
-- MySQL 8.x / InnoDB / utf8mb4
SET NAMES utf8mb4;

CREATE DATABASE IF NOT EXISTS partsflow DEFAULT CHARSET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
USE partsflow;

-- ============ 支撑主数据 ============

CREATE TABLE customer (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  customer_no VARCHAR(32) NOT NULL,
  cust_type VARCHAR(16) NOT NULL COMMENT 'individual/fleet/insurer/peer',
  name VARCHAR(128) NOT NULL,
  phone VARCHAR(20) NOT NULL,
  id_card_no VARCHAR(32) NULL,
  addr VARCHAR(256) NULL,
  credit_limit DECIMAL(12,2) NOT NULL DEFAULT 0,
  member_level_id BIGINT UNSIGNED NULL,
  tags VARCHAR(256) NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_customer_no (customer_no),
  KEY idx_phone (phone)
) ENGINE=InnoDB COMMENT='客户（个人车主/车队/保险公司/同行）';

CREATE TABLE vehicle (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  customer_id BIGINT UNSIGNED NOT NULL,
  plate_no VARCHAR(16) NOT NULL,
  vin VARCHAR(17) NULL,
  brand VARCHAR(64) NULL, series VARCHAR(64) NULL, model_year VARCHAR(16) NULL,
  engine_no VARCHAR(32) NULL,
  displacement VARCHAR(16) NULL,
  car_type VARCHAR(16) NULL COMMENT 'sedan/suv/mpv...',
  car_level VARCHAR(16) NULL COMMENT 'luxury/mid/economy（保司协议价用）',
  insure_expire_date DATE NULL,
  inspect_expire_date DATE NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_plate_no (plate_no),
  UNIQUE KEY uk_vin (vin),
  KEY idx_customer (customer_id)
) ENGINE=InnoDB COMMENT='车辆档案（里程/上次保养为派生值，见 v_vehicle_latest）';

CREATE TABLE part_category (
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

CREATE TABLE part_family (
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
) ENGINE=InnoDB COMMENT='配件主档（一物一条，下挂多品牌/品质SKU）';

CREATE TABLE part (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  family_id BIGINT UNSIGNED NULL COMMENT '所属主档',
  part_no VARCHAR(32) NOT NULL,
  name VARCHAR(128) NOT NULL,
  alias VARCHAR(200) NULL COMMENT '俗称/行业叫法',
  pinyin_code VARCHAR(32) NULL,
  brand VARCHAR(64) NULL,
  quality_grade VARCHAR(16) NOT NULL DEFAULT 'brand' COMMENT 'original/brand/used',
  spec VARCHAR(128) NULL,
  origin VARCHAR(32) NULL COMMENT '产地：进口/合资/国产',
  unit VARCHAR(8) NOT NULL DEFAULT '个',
  purchase_unit VARCHAR(8) NULL COMMENT '采购单位（箱/套/条）',
  conversion_rate DECIMAL(12,3) NOT NULL DEFAULT 1 COMMENT '采购单位→库存单位换算系数',
  min_sale_unit VARCHAR(8) NULL COMMENT '最小销售单位',
  barcode VARCHAR(32) NULL,
  category_id BIGINT UNSIGNED NULL,
  purchase_price DECIMAL(12,2) NULL,
  retail_price DECIMAL(12,2) NULL,
  wholesale_price DECIMAL(12,2) NULL,
  member_price DECIMAL(12,2) NULL,
  stock_lower INT NOT NULL DEFAULT 0,
  stock_upper INT NOT NULL DEFAULT 0,
  serial_managed TINYINT NOT NULL DEFAULT 0 COMMENT '序列号管理（轮胎/电瓶）',
  shelf_life_months INT NULL COMMENT '保质期月数',
  warranty_month INT NULL COMMENT '保修月数',
  warranty_km INT NULL COMMENT '保修公里数',
  fitment_universal TINYINT NOT NULL DEFAULT 0 COMMENT '通用件（不绑定车型）',
  is_active TINYINT NOT NULL DEFAULT 1,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_part_no (part_no),
  UNIQUE KEY uk_barcode (barcode),
  KEY idx_pinyin (pinyin_code),
  KEY idx_part_family (family_id),
  KEY idx_part_category (category_id),
  KEY idx_part_brand (brand),
  KEY idx_part_quality (quality_grade)
) ENGINE=InnoDB COMMENT='配件SKU（加权成本为派生值，见 v_part_avg_cost）';

CREATE TABLE part_code (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  part_id BIGINT UNSIGNED NOT NULL,
  code VARCHAR(64) NOT NULL COMMENT '配件编码（OE/品牌号/互换号/条码/别名/供应商号）',
  code_type VARCHAR(16) NOT NULL DEFAULT 'oe'
    COMMENT 'oe/interchange/brand/alias/barcode/supplier/custom',
  note VARCHAR(128) NULL COMMENT '编码备注',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_part_code (part_id, code),
  KEY idx_part_code_value (code)
) ENGINE=InnoDB COMMENT='配件多码映射（一物多码/一码多物）';

CREATE TABLE part_fitment (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  part_id BIGINT UNSIGNED NOT NULL,
  brand VARCHAR(64) NULL, series VARCHAR(64) NULL,
  year_from SMALLINT UNSIGNED NULL, year_to SMALLINT UNSIGNED NULL,
  engine_spec VARCHAR(32) NULL,
  config VARCHAR(64) NULL COMMENT '配置',
  note VARCHAR(200) NULL COMMENT '适配备注（仅限2.0T/前轮左右通用等）',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_part (part_id),
  KEY idx_brand_series (brand, series),
  KEY idx_part_fitment_series (series)
) ENGINE=InnoDB COMMENT='配件适配车型';

CREATE TABLE part_image (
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

CREATE TABLE part_supplier (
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

-- 配件分类种子（与 20261214_part_archive.sql 保持一致）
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

CREATE TABLE service_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  item_code VARCHAR(32) NOT NULL,
  name VARCHAR(128) NOT NULL,
  std_hours DECIMAL(6,2) NOT NULL DEFAULT 1,
  hour_price DECIMAL(12,2) NOT NULL DEFAULT 0,
  category_id BIGINT UNSIGNED NULL COMMENT '机修/钣金/喷漆/美容/快保',
  need_qc TINYINT NOT NULL DEFAULT 0,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_item_code (item_code)
) ENGINE=InnoDB COMMENT='服务项目库（工时项目）';

-- ============ 工单域 ============

CREATE TABLE work_order (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  wo_no VARCHAR(32) NOT NULL,
  wo_type VARCHAR(16) NOT NULL COMMENT 'repair/maintain/carwash/insurance/rework',
  status VARCHAR(32) NOT NULL COMMENT '见状态机 3.2',
  customer_id BIGINT UNSIGNED NOT NULL,
  vehicle_id BIGINT UNSIGNED NOT NULL,
  sa_id BIGINT UNSIGNED NULL COMMENT '服务顾问',
  main_tech_id BIGINT UNSIGNED NULL COMMENT '主修技师',
  source VARCHAR(16) NOT NULL DEFAULT 'walkin' COMMENT 'walkin/appoint/tow/insurer_push',
  intake_mileage INT NULL,
  fuel_level VARCHAR(16) NULL,
  belongings JSON NULL COMMENT '随车物品',
  fault_desc VARCHAR(1024) NULL,
  intake_photos JSON NULL COMMENT '环检照片',
  diagnosis VARCHAR(1024) NULL,
  urgency VARCHAR(16) NOT NULL DEFAULT 'normal' COMMENT 'normal/urgent/safety',
  warranty_flag TINYINT NOT NULL DEFAULT 0 COMMENT '是否影响厂家保修',
  promise_deliver_at DATETIME NULL,
  actual_deliver_at DATETIME NULL,
  insurer_id BIGINT UNSIGNED NULL COMMENT '保险公司（理赔单）',
  claim_no VARCHAR(64) NULL COMMENT '报案号/赔案号',
  loss_assess_amount DECIMAL(12,2) NULL COMMENT '定损金额（外部输入）',
  loss_over_bearer VARCHAR(16) NULL COMMENT 'store/customer/supplement',
  salvage JSON NULL COMMENT '旧件残值登记',
  parent_wo_id BIGINT UNSIGNED NULL COMMENT '返修关联原工单',
  quotation_id BIGINT UNSIGNED NULL,
  discount_amount DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '整单优惠（输入值）',
  old_part_choice VARCHAR(16) NOT NULL DEFAULT 'store_recycle' COMMENT 'customer_take/store_recycle',
  settlement_id BIGINT UNSIGNED NULL,
  suspend_reason VARCHAR(256) NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_wo_no (wo_no),
  KEY idx_vehicle_status (vehicle_id, status),
  KEY idx_customer_time (customer_id, created_at),
  KEY idx_status_store (status, store_id)
) ENGINE=InnoDB COMMENT='工单主表（五型一体，金额合计为派生值见 v_work_order_amount）';

CREATE TABLE work_order_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  wo_id BIGINT UNSIGNED NOT NULL,
  item_type VARCHAR(16) NOT NULL COMMENT 'part/labor/aux_material/manage_fee/other/outsource',
  ref_id BIGINT UNSIGNED NULL COMMENT 'part_id 或 service_item_id',
  item_name VARCHAR(128) NOT NULL COMMENT '名称快照（交易事实，非冗余）',
  quality_grade VARCHAR(16) NULL COMMENT '配件品质快照',
  qty DECIMAL(12,3) NOT NULL DEFAULT 1,
  unit_price DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '单价快照',
  std_hours DECIMAL(6,2) NULL,
  actual_hours DECIMAL(6,2) NULL,
  tech_id BIGINT UNSIGNED NULL COMMENT '施工技师（提成归属）',
  discount_rate DECIMAL(5,2) NOT NULL DEFAULT 100 COMMENT '行折扣%',
  item_source VARCHAR(16) NOT NULL DEFAULT 'intake' COMMENT 'intake/add/supplement',
  confirm_status VARCHAR(16) NOT NULL DEFAULT 'pending' COMMENT 'pending/confirmed/rejected',
  confirm_evidence JSON NULL COMMENT '签字/微信确认/照片凭证',
  loss_assess_flag TINYINT NOT NULL DEFAULT 0 COMMENT '是否在定损单内',
  status VARCHAR(16) NOT NULL DEFAULT 'open' COMMENT 'open/done/cancelled',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_wo_type (wo_id, item_type),
  KEY idx_ref (ref_id),
  KEY idx_tech (tech_id, item_type)
) ENGINE=InnoDB COMMENT='工单明细（行金额=qty*unit_price*discount_rate/100，派生见视图）';

CREATE TABLE quotation (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  quote_no VARCHAR(32) NOT NULL,
  customer_id BIGINT UNSIGNED NOT NULL,
  vehicle_id BIGINT UNSIGNED NOT NULL,
  insurer_id BIGINT UNSIGNED NULL COMMENT '理赔报价按保司协议价套价',
  status VARCHAR(16) NOT NULL DEFAULT 'draft' COMMENT 'draft/sent/confirmed/rejected/expired/converted',
  valid_until DATE NULL,
  wo_id BIGINT UNSIGNED NULL COMMENT '转换后工单',
  confirm_evidence JSON NULL COMMENT '客户确认证据（合规保存3年）',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_quote_no (quote_no),
  KEY idx_customer (customer_id, created_at)
) ENGINE=InnoDB COMMENT='报价单';

CREATE TABLE quotation_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  quotation_id BIGINT UNSIGNED NOT NULL,
  item_type VARCHAR(16) NOT NULL COMMENT 'part/labor/aux_material/manage_fee/other/outsource',
  ref_id BIGINT UNSIGNED NULL,
  item_name VARCHAR(128) NOT NULL,
  quality_grade VARCHAR(16) NULL,
  qty DECIMAL(12,3) NOT NULL DEFAULT 1,
  unit_price DECIMAL(12,2) NOT NULL DEFAULT 0,
  std_hours DECIMAL(6,2) NULL,
  discount_rate DECIMAL(5,2) NOT NULL DEFAULT 100,
  loss_assess_flag TINYINT NOT NULL DEFAULT 0,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_quotation (quotation_id, item_type)
) ENGINE=InnoDB COMMENT='报价单明细（转工单时逐行复制为快照）';

CREATE TABLE work_order_status_log (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  wo_id BIGINT UNSIGNED NOT NULL,
  from_status VARCHAR(32) NULL,
  to_status VARCHAR(32) NOT NULL,
  action VARCHAR(32) NOT NULL COMMENT '接车/报价/确认/派工/领料/增项/完工/质检/结算/交车/回访',
  operator_id BIGINT UNSIGNED NOT NULL,
  attachments JSON NULL COMMENT '进度照片/旧件实拍',
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  KEY idx_wo (wo_id, created_at)
) ENGINE=InnoDB COMMENT='工单状态流转留痕（append-only）';

CREATE TABLE work_order_quality (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  wo_id BIGINT UNSIGNED NOT NULL,
  check_type VARCHAR(16) NOT NULL COMMENT 'self/mutual/final 三检制',
  checker_id BIGINT UNSIGNED NOT NULL,
  result VARCHAR(16) NOT NULL COMMENT 'pass/fail',
  fail_reason VARCHAR(512) NULL,
  photos JSON NULL,
  road_test TINYINT NOT NULL DEFAULT 0,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  KEY idx_wo (wo_id, check_type)
) ENGINE=InnoDB COMMENT='三检记录';

-- ============ 销售单域 ============

CREATE TABLE sales_order (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  so_no VARCHAR(32) NOT NULL,
  so_type VARCHAR(16) NOT NULL COMMENT 'retail/wholesale',
  customer_id BIGINT UNSIGNED NOT NULL,
  warehouse_id BIGINT UNSIGNED NOT NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'draft' COMMENT 'draft/confirmed/shipped/settled/closed',
  salesman_id BIGINT UNSIGNED NULL COMMENT '开单员（配件提成归属）',
  discount_amount DECIMAL(12,2) NOT NULL DEFAULT 0,
  old_part_recycle JSON NULL COMMENT '旧件回收 [{品名,数量,抵扣金额}]',
  settlement_id BIGINT UNSIGNED NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_so_no (so_no),
  KEY idx_customer_time (customer_id, created_at)
) ENGINE=InnoDB COMMENT='销售单（单独买配件，不走工单）';

CREATE TABLE sales_order_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  so_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  part_name VARCHAR(128) NOT NULL,
  oe_no VARCHAR(32) NULL,
  quality_grade VARCHAR(16) NULL,
  qty DECIMAL(12,3) NOT NULL,
  unit_price DECIMAL(12,2) NOT NULL,
  discount_rate DECIMAL(5,2) NOT NULL DEFAULT 100,
  serial_nos JSON NULL COMMENT '序列号出库登记',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_so (so_id),
  KEY idx_part (part_id)
) ENGINE=InnoDB COMMENT='销售单明细';

CREATE TABLE sales_return (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  return_no VARCHAR(32) NOT NULL,
  so_id BIGINT UNSIGNED NOT NULL,
  reason VARCHAR(16) NOT NULL COMMENT 'quality/wrong/no_need',
  status VARCHAR(16) NOT NULL DEFAULT 'pending' COMMENT 'pending/approved/stocked/refunded',
  approver_id BIGINT UNSIGNED NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_return_no (return_no),
  KEY idx_so (so_id)
) ENGINE=InnoDB COMMENT='销售退货单';

CREATE TABLE sales_return_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  return_id BIGINT UNSIGNED NOT NULL,
  so_item_id BIGINT UNSIGNED NOT NULL,
  qty DECIMAL(12,3) NOT NULL,
  refund_amount DECIMAL(12,2) NOT NULL DEFAULT 0,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_return (return_id)
) ENGINE=InnoDB COMMENT='销售退货明细';

-- ============ 结算域 ============

CREATE TABLE settlement (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  settle_no VARCHAR(32) NOT NULL,
  biz_type VARCHAR(16) NOT NULL COMMENT 'work_order/sales_order',
  biz_id BIGINT UNSIGNED NOT NULL,
  customer_id BIGINT UNSIGNED NOT NULL,
  amount DECIMAL(12,2) NOT NULL COMMENT '应收总额',
  deductible_amount DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '免赔额（理赔单客户自付）',
  status VARCHAR(16) NOT NULL DEFAULT 'unpaid' COMMENT 'unpaid/partial/paid/credit/closed',
  cashier_id BIGINT UNSIGNED NULL,
  invoice_status VARCHAR(16) NOT NULL DEFAULT 'none' COMMENT 'none/issued',
  invoice_info JSON NULL,
  settled_at DATETIME NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_settle_no (settle_no),
  UNIQUE KEY uk_biz (biz_type, biz_id),
  KEY idx_customer_status (customer_id, status),
  KEY idx_settled_at (settled_at)
) ENGINE=InnoDB COMMENT='结算单（多态关联工单/销售单）';

CREATE TABLE settlement_payment (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  settlement_id BIGINT UNSIGNED NOT NULL,
  pay_method VARCHAR(16) NOT NULL COMMENT 'cash/wechat/alipay/bank/card_balance/card_times/card_package/credit',
  amount DECIMAL(12,2) NOT NULL,
  member_card_id BIGINT UNSIGNED NULL,
  card_txn_id BIGINT UNSIGNED NULL,
  paid_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_settlement (settlement_id),
  KEY idx_card (member_card_id)
) ENGINE=InnoDB COMMENT='支付方式明细（混合收款）';

-- ============ 会员卡域 ============

CREATE TABLE card_template (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  template_code VARCHAR(32) NOT NULL,
  name VARCHAR(128) NOT NULL,
  card_type VARCHAR(16) NOT NULL COMMENT 'times/stored/period/package',
  sale_price DECIMAL(12,2) NOT NULL,
  valid_months INT NOT NULL DEFAULT 12 COMMENT '0=不限',
  total_times INT NULL COMMENT '次卡总次数',
  daily_limit INT NOT NULL DEFAULT 1 COMMENT '每日核销上限',
  car_type_surcharge JSON NULL COMMENT '车型补差 {suv:5,mpv:5}',
  gift_amount DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '储值卡赠送金',
  discount_rate DECIMAL(5,2) NOT NULL DEFAULT 100 COMMENT '储值卡消费折扣',
  refund_rule VARCHAR(16) NOT NULL DEFAULT 'list_price' COMMENT 'list_price/avg_price',
  transferable TINYINT NOT NULL DEFAULT 0,
  multi_vehicle TINYINT NOT NULL DEFAULT 0,
  max_vehicles INT NOT NULL DEFAULT 3,
  expire_remind_days INT NOT NULL DEFAULT 30,
  grace_days INT NOT NULL DEFAULT 30,
  extend_fee DECIMAL(12,2) NOT NULL DEFAULT 0,
  extend_limit TINYINT NOT NULL DEFAULT 1,
  cross_store TINYINT NOT NULL DEFAULT 0,
  sales_commission DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '售卡提成',
  status TINYINT NOT NULL DEFAULT 1 COMMENT '1上架 0下架',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_template_code (template_code)
) ENGINE=InnoDB COMMENT='卡型定义';

CREATE TABLE card_template_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  template_id BIGINT UNSIGNED NOT NULL,
  service_item_id BIGINT UNSIGNED NOT NULL,
  times INT NULL COMMENT 'package型：项目次数',
  times_cost DECIMAL(6,2) NOT NULL DEFAULT 1 COMMENT '扣次折算倍率（精洗=2）',
  material_spec VARCHAR(256) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_tpl_item (template_id, service_item_id)
) ENGINE=InnoDB COMMENT='卡项目明细（套餐项目/次卡折算表）';

CREATE TABLE member_card (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  card_no VARCHAR(32) NOT NULL,
  template_id BIGINT UNSIGNED NOT NULL,
  customer_id BIGINT UNSIGNED NOT NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'inactive' COMMENT 'inactive/active/frozen/expired/used_up/refunded',
  vehicle_id BIGINT UNSIGNED NULL COMMENT '默认绑定车辆',
  sold_at DATETIME NULL,
  effective_at DATE NULL,
  expire_at DATE NULL,
  extended_times TINYINT NOT NULL DEFAULT 0,
  sold_by BIGINT UNSIGNED NULL,
  sold_settle_no VARCHAR(32) NULL,
  transferred_from BIGINT UNSIGNED NULL COMMENT '转卡来源',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_card_no (card_no),
  KEY idx_customer_status (customer_id, status),
  KEY idx_template (template_id)
) ENGINE=InnoDB COMMENT='会员卡实例（余额/次数为派生值，见 v_card_balance/v_card_times）';

CREATE TABLE member_card_vehicle (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  card_id BIGINT UNSIGNED NOT NULL,
  vehicle_id BIGINT UNSIGNED NOT NULL,
  bind_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  unbind_at DATETIME NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  KEY idx_card (card_id),
  KEY idx_vehicle (vehicle_id)
) ENGINE=InnoDB COMMENT='卡-车绑定（家庭卡，上限 card_template.max_vehicles）';

CREATE TABLE card_txn (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  card_id BIGINT UNSIGNED NOT NULL,
  txn_type VARCHAR(16) NOT NULL COMMENT 'sale/recharge/consume/refund/transfer_in/transfer_out/expire_clear',
  amount_principal DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '本金变动',
  amount_gift DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '赠送金变动',
  times_change INT NOT NULL DEFAULT 0 COMMENT '次数变动（核销为负，按倍率）',
  service_item_id BIGINT UNSIGNED NULL COMMENT '核销的服务项目（套餐卡按项目计数）',
  biz_type VARCHAR(16) NULL,
  biz_id BIGINT UNSIGNED NULL,
  revenue_confirmed DECIMAL(12,2) NOT NULL DEFAULT 0 COMMENT '本次确认收入（售卡=0记预收）',
  operator_id BIGINT UNSIGNED NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '核销门店（跨店分账）',
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  KEY idx_card_time (card_id, created_at),
  KEY idx_type_time (txn_type, created_at),
  KEY idx_service (card_id, service_item_id)
) ENGINE=InnoDB COMMENT='卡流水（append-only，余额唯一事实来源）';

-- ============ 提成与保司协议（第9节已拍板决策） ============

CREATE TABLE tech_level (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  level_code VARCHAR(32) NOT NULL,
  name VARCHAR(64) NOT NULL,
  labor_commission_rate DECIMAL(5,2) NOT NULL COMMENT '默认工时提成比例%（学徒10/中级15/高级20）',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_level_code (level_code)
) ENGINE=InnoDB COMMENT='技师等级（提成默认比例）';

CREATE TABLE commission_rule (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  tech_level_id BIGINT UNSIGNED NULL COMMENT 'NULL=适用全等级',
  service_item_id BIGINT UNSIGNED NOT NULL,
  rate DECIMAL(5,2) NOT NULL COMMENT '覆写比例%，优先于等级默认',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_rule (tech_level_id, service_item_id)
) ENGINE=InnoDB COMMENT='提成项目覆写（配件提成归开单SA，不走此表）';

CREATE TABLE insurer_price_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  insurer_id BIGINT UNSIGNED NOT NULL COMMENT 'customer 中 cust_type=insurer',
  car_level VARCHAR(16) NOT NULL DEFAULT 'all' COMMENT 'luxury/mid/economy/all',
  fee_type VARCHAR(24) NOT NULL COMMENT 'labor_price/original_discount/brand_discount/manage_fee_cap',
  price_value DECIMAL(10,4) NOT NULL COMMENT '单价(元/工时)或折扣率%或费率上限%',
  effective_from DATE NOT NULL,
  effective_to DATE NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_insurer_level (insurer_id, car_level, fee_type, effective_from)
) ENGINE=InnoDB COMMENT='保司协议价目表（保司×车型级别×费用类型，历史单按下单时生效版本取价）';

-- ============ 视图（三范式派生值统一出口） ============

CREATE OR REPLACE VIEW v_work_order_amount AS
SELECT i.wo_id,
  ROUND(SUM(CASE WHEN i.item_type='part' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS parts_amount,
  ROUND(SUM(CASE WHEN i.item_type='labor' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS labor_amount,
  ROUND(SUM(CASE WHEN i.item_type='aux_material' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS aux_amount,
  ROUND(SUM(CASE WHEN i.item_type='manage_fee' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS manage_amount,
  ROUND(SUM(CASE WHEN i.item_type IN ('other','outsource') THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS other_amount,
  ROUND(SUM(i.qty*i.unit_price*i.discount_rate/100),2) AS gross_amount,
  wo.discount_amount,
  ROUND(SUM(i.qty*i.unit_price*i.discount_rate/100),2) - wo.discount_amount AS total_amount,
  CASE WHEN SUM(i.qty*i.unit_price*i.discount_rate/100) > 0
    THEN ROUND(SUM(CASE WHEN i.item_type='manage_fee' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END)
         / SUM(i.qty*i.unit_price*i.discount_rate/100) * 100, 2)
    ELSE 0 END AS manage_fee_rate
FROM work_order_item i
JOIN work_order wo ON wo.id = i.wo_id AND wo.deleted_at IS NULL
WHERE i.deleted_at IS NULL AND i.status <> 'cancelled'
GROUP BY i.wo_id, wo.discount_amount;

CREATE OR REPLACE VIEW v_quotation_amount AS
SELECT i.quotation_id,
  ROUND(SUM(CASE WHEN i.item_type='part' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS parts_amount,
  ROUND(SUM(CASE WHEN i.item_type='labor' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS labor_amount,
  ROUND(SUM(CASE WHEN i.item_type='aux_material' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS aux_amount,
  ROUND(SUM(CASE WHEN i.item_type='manage_fee' THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS manage_amount,
  ROUND(SUM(CASE WHEN i.item_type IN ('other','outsource') THEN i.qty*i.unit_price*i.discount_rate/100 ELSE 0 END),2) AS other_amount,
  ROUND(SUM(i.qty*i.unit_price*i.discount_rate/100),2) AS total_amount
FROM quotation_item i
JOIN quotation q ON q.id = i.quotation_id AND q.deleted_at IS NULL
WHERE i.deleted_at IS NULL
GROUP BY i.quotation_id;

CREATE OR REPLACE VIEW v_sales_order_amount AS
SELECT i.so_id,
  ROUND(SUM(i.qty*i.unit_price*i.discount_rate/100),2) AS gross_amount,
  so.discount_amount,
  ROUND(SUM(i.qty*i.unit_price*i.discount_rate/100),2) - so.discount_amount AS total_amount
FROM sales_order_item i
JOIN sales_order so ON so.id = i.so_id AND so.deleted_at IS NULL
WHERE i.deleted_at IS NULL
GROUP BY i.so_id, so.discount_amount;

CREATE OR REPLACE VIEW v_settlement_paid AS
SELECT s.id AS settlement_id, s.customer_id, s.amount, s.status,
  COALESCE(SUM(p.amount),0) AS paid_amount,
  s.amount - COALESCE(SUM(p.amount),0) AS credit_amount
FROM settlement s
LEFT JOIN settlement_payment p ON p.settlement_id = s.id AND p.deleted_at IS NULL AND p.pay_method <> 'credit'
WHERE s.deleted_at IS NULL
GROUP BY s.id, s.customer_id, s.amount, s.status;

CREATE OR REPLACE VIEW v_customer_ar AS
SELECT sp.customer_id, SUM(sp.credit_amount) AS ar_balance
FROM v_settlement_paid sp
WHERE sp.status IN ('unpaid','partial','credit')
GROUP BY sp.customer_id;

CREATE OR REPLACE VIEW v_vehicle_latest AS
SELECT v.id AS vehicle_id, v.plate_no,
  (SELECT w.intake_mileage FROM work_order w
    WHERE w.vehicle_id=v.id AND w.deleted_at IS NULL AND w.intake_mileage IS NOT NULL
    ORDER BY w.created_at DESC LIMIT 1) AS latest_mileage,
  (SELECT w.created_at FROM work_order w
    WHERE w.vehicle_id=v.id AND w.wo_type='maintain' AND w.status IN ('delivered','closed') AND w.deleted_at IS NULL
    ORDER BY w.created_at DESC LIMIT 1) AS last_maintain_date,
  (SELECT w.intake_mileage FROM work_order w
    WHERE w.vehicle_id=v.id AND w.wo_type='maintain' AND w.status IN ('delivered','closed') AND w.deleted_at IS NULL
    ORDER BY w.created_at DESC LIMIT 1) AS last_maintain_mileage
FROM vehicle v
WHERE v.deleted_at IS NULL;

CREATE OR REPLACE VIEW v_card_balance AS
SELECT c.id AS card_id,
  COALESCE(SUM(t.amount_principal),0) AS principal_balance,
  COALESCE(SUM(t.amount_gift),0) AS gift_balance
FROM member_card c
LEFT JOIN card_txn t ON t.card_id = c.id
WHERE c.deleted_at IS NULL
GROUP BY c.id;

CREATE OR REPLACE VIEW v_card_times AS
SELECT c.id AS card_id, ct.total_times,
  ct.total_times + COALESCE(SUM(t.times_change),0) AS remain_times,
  COALESCE(-SUM(CASE WHEN t.times_change<0 THEN t.times_change END),0) AS used_times
FROM member_card c
JOIN card_template ct ON ct.id = c.template_id
LEFT JOIN card_txn t ON t.card_id = c.id
WHERE c.deleted_at IS NULL AND ct.card_type IN ('times','period')
GROUP BY c.id, ct.total_times;

CREATE OR REPLACE VIEW v_card_package_times AS
SELECT c.id AS card_id, cti.service_item_id, cti.times AS total_times,
  cti.times + COALESCE(SUM(t.times_change),0) AS remain_times
FROM member_card c
JOIN card_template ct ON ct.id = c.template_id AND ct.card_type='package'
JOIN card_template_item cti ON cti.template_id = ct.id AND cti.deleted_at IS NULL
LEFT JOIN card_txn t ON t.card_id = c.id AND t.service_item_id = cti.service_item_id AND t.times_change < 0
WHERE c.deleted_at IS NULL
GROUP BY c.id, cti.service_item_id, cti.times;

CREATE OR REPLACE VIEW v_card_today_used AS
SELECT card_id, COUNT(*) AS today_count
FROM card_txn
WHERE txn_type='consume' AND DATE(created_at)=CURDATE()
GROUP BY card_id;

-- v_part_avg_cost / v_purchase_order_amount / v_wo_cost 已随库存/采购域建表时创建（见文件末尾）

-- ============================================================
-- 库存 / 采购域（任务②：移动加权平均 + 序列号件单件成本）
-- ============================================================

CREATE TABLE supplier (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  supplier_no VARCHAR(32) NOT NULL,
  name VARCHAR(128) NOT NULL,
  contact VARCHAR(64) NULL,
  phone VARCHAR(20) NULL,
  addr VARCHAR(256) NULL,
  settle_type VARCHAR(16) NOT NULL DEFAULT 'cash' COMMENT 'cash现结/monthly月结/per_bill单结',
  credit_period_days INT NOT NULL DEFAULT 0 COMMENT '月结账期天数',
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_supplier_no (supplier_no)
) ENGINE=InnoDB COMMENT='供应商';

CREATE TABLE warehouse (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  warehouse_code VARCHAR(32) NOT NULL,
  name VARCHAR(128) NOT NULL,
  addr VARCHAR(256) NULL,
  is_default TINYINT NOT NULL DEFAULT 0,
  status TINYINT NOT NULL DEFAULT 1 COMMENT '1启用 0停用',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_warehouse_code (warehouse_code)
) ENGINE=InnoDB COMMENT='仓库（主仓/寄售仓/旧件仓）';

CREATE TABLE purchase_order (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  po_no VARCHAR(32) NOT NULL,
  supplier_id BIGINT UNSIGNED NOT NULL,
  warehouse_id BIGINT UNSIGNED NOT NULL COMMENT '入库仓',
  buyer_id BIGINT UNSIGNED NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'draft' COMMENT 'draft/confirmed/partial_received/received/cancelled',
  order_date DATE NOT NULL,
  expected_at DATE NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_po_no (po_no),
  KEY idx_supplier (supplier_id, order_date)
) ENGINE=InnoDB COMMENT='采购单（金额合计为派生值，见 v_purchase_order_amount）';

CREATE TABLE purchase_order_item (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  po_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  qty DECIMAL(12,3) NOT NULL,
  unit_price DECIMAL(12,2) NOT NULL COMMENT '采购价快照',
  received_qty DECIMAL(12,3) NOT NULL DEFAULT 0,
  KEY idx_po (po_id),
  KEY idx_part (part_id)
) ENGINE=InnoDB COMMENT='采购明细（received_qty 为执行进度状态量，非派生冗余）';

CREATE TABLE stock (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  warehouse_id BIGINT UNSIGNED NOT NULL,
  part_id BIGINT UNSIGNED NOT NULL,
  qty DECIMAL(12,3) NOT NULL DEFAULT 0,
  locked_qty DECIMAL(12,3) NOT NULL DEFAULT 0 COMMENT '锁定（已开单未出库）',
  cost_amount DECIMAL(14,4) NOT NULL DEFAULT 0 COMMENT '库存成本总值（移动加权状态量；avg=cost_amount/qty 为派生值）',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_wh_part (warehouse_id, part_id)
) ENGINE=InnoDB COMMENT='实时库存（数量与成本总值为状态量，均价派生走 v_part_avg_cost）';

CREATE TABLE stock_txn (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  txn_type VARCHAR(24) NOT NULL COMMENT 'purchase_in/wo_issue/wo_return/sale_out/sale_return_in/adjust_in/adjust_out/transfer_out/transfer_in/scrap',
  part_id BIGINT UNSIGNED NOT NULL,
  warehouse_id BIGINT UNSIGNED NOT NULL,
  to_warehouse_id BIGINT UNSIGNED NULL COMMENT '调拨目标仓',
  qty_change DECIMAL(12,3) NOT NULL COMMENT '+入 -出',
  cost_price DECIMAL(12,4) NOT NULL COMMENT '本笔成本单价：入库=进价，出库=当时加权均价或序列号单件成本（事务事实）',
  biz_type VARCHAR(24) NULL COMMENT 'purchase_order/work_order/sales_order/...',
  biz_id BIGINT UNSIGNED NULL,
  ref_item_id BIGINT UNSIGNED NULL COMMENT '关联采购行/工单明细行',
  serial_no VARCHAR(64) NULL,
  operator_id BIGINT UNSIGNED NOT NULL,
  remark VARCHAR(512) NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  KEY idx_part (part_id, created_at),
  KEY idx_biz (biz_type, biz_id),
  KEY idx_ref_item (ref_item_id)
) ENGINE=InnoDB COMMENT='库存流水（append-only，成本追溯唯一事实源）';

CREATE TABLE part_serial (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  part_id BIGINT UNSIGNED NOT NULL,
  serial_no VARCHAR(64) NOT NULL,
  warehouse_id BIGINT UNSIGNED NULL,
  status VARCHAR(16) NOT NULL DEFAULT 'in_stock' COMMENT 'in_stock/sold/installed/scrapped',
  cost_price DECIMAL(12,4) NOT NULL COMMENT '单件实际成本',
  in_txn_id BIGINT UNSIGNED NULL,
  out_txn_id BIGINT UNSIGNED NULL,
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  UNIQUE KEY uk_part_serial (part_id, serial_no)
) ENGINE=InnoDB COMMENT='序列号件台账（轮胎/电瓶，单件实际成本法）';

CREATE OR REPLACE VIEW v_part_avg_cost AS
SELECT s.part_id,
       SUM(s.qty) AS total_qty,
       SUM(s.cost_amount) AS total_cost,
       CASE WHEN SUM(s.qty) > 0 THEN ROUND(SUM(s.cost_amount) / SUM(s.qty), 4) ELSE 0 END AS avg_cost
FROM stock s
WHERE s.deleted_at IS NULL
GROUP BY s.part_id;

CREATE OR REPLACE VIEW v_purchase_order_amount AS
SELECT po.id AS po_id,
       COALESCE(SUM(i.qty * i.unit_price), 0) AS order_amount,
       COALESCE(SUM(i.received_qty * i.unit_price), 0) AS received_amount
FROM purchase_order po
LEFT JOIN purchase_order_item i ON i.po_id = po.id
WHERE po.deleted_at IS NULL
GROUP BY po.id;

CREATE OR REPLACE VIEW v_wo_cost AS
SELECT t.biz_id AS wo_id,
       SUM(-t.qty_change * t.cost_price) AS material_cost
FROM stock_txn t
WHERE t.biz_type = 'work_order'
GROUP BY t.biz_id;

-- ============================================================
-- RBAC 鉴权域（任务③：按 docs/permission-matrix.md 落地）
-- ============================================================


CREATE TABLE app_user (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  username VARCHAR(64) NOT NULL,
  password_hash VARCHAR(128) NOT NULL COMMENT 'SHA256 hex（演示口径，生产换 PBKDF2/BCrypt）',
  real_name VARCHAR(64) NOT NULL,
  phone VARCHAR(20) NULL,
  status TINYINT NOT NULL DEFAULT 1 COMMENT '1启用 0停用',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_username (username)
) ENGINE=InnoDB COMMENT='系统用户';

CREATE TABLE role (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  role_code VARCHAR(32) NOT NULL,
  name VARCHAR(64) NOT NULL,
  is_builtin TINYINT NOT NULL DEFAULT 1 COMMENT '内置角色不可删',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_role_code (role_code)
) ENGINE=InnoDB COMMENT='角色（7内置：sa/tech/foreman/keeper/qc/finance/manager）';

CREATE TABLE permission (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  perm_code VARCHAR(64) NOT NULL COMMENT '域:对象:动作',
  name VARCHAR(128) NOT NULL,
  domain VARCHAR(32) NOT NULL COMMENT 'wo/quotation/settle/card/purchase/stock/master/system',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  UNIQUE KEY uk_perm_code (perm_code)
) ENGINE=InnoDB COMMENT='操作码';

CREATE TABLE user_role (
  user_id BIGINT UNSIGNED NOT NULL,
  role_id BIGINT UNSIGNED NOT NULL,
  PRIMARY KEY (user_id, role_id)
) ENGINE=InnoDB COMMENT='用户-角色';

CREATE TABLE role_permission (
  role_id BIGINT UNSIGNED NOT NULL,
  perm_id BIGINT UNSIGNED NOT NULL,
  PRIMARY KEY (role_id, perm_id)
) ENGINE=InnoDB COMMENT='角色-操作码';

-- 角色种子
INSERT INTO role (id, role_code, name) VALUES
 (1,'sa','前台/服务顾问'),(2,'tech','技师'),(3,'foreman','车间调度/班组长'),
 (4,'keeper','库房管理员'),(5,'qc','质检员'),(6,'finance','财务/收银'),(7,'manager','店长/管理员');

-- 操作码种子（与已开放端点一一对应）
INSERT INTO permission (id, perm_code, name, domain) VALUES
 (1,'wo:create','接车登记/创建工单','wo'),
 (2,'wo:transition','工单状态流转','wo'),
 (3,'wo:item:add','工单明细录入','wo'),
 (4,'wo:addon','发起增项','wo'),
 (5,'wo:addon:confirm','增项客户确认','wo'),
 (6,'quotation:manage','创建/发送/确认/转换报价单','quotation'),
 (7,'settle:create','生成结算单','settle'),
 (8,'settle:pay','收款/核销确认','settle'),
 (9,'settle:credit','挂账','settle'),
 (10,'card:redeem','会员卡核销','card'),
 (11,'purchase:manage','采购订单管理','purchase'),
 (12,'purchase:receive','采购收货入库','purchase'),
 (13,'stock:issue','领料出库','stock'),
 (14,'stock:return','退料入库','stock');

-- 角色-操作码（按 permission-matrix.md 2.1-2.3）
INSERT INTO role_permission (role_id, perm_id) VALUES
 -- sa: 接车/流转/明细/增项/增项确认/报价/结算生成/收款/卡核销
 (1,1),(1,2),(1,3),(1,4),(1,5),(1,6),(1,7),(1,8),(1,10),
 -- tech: 流转(报工/完工节点由状态机约束)/增项发起/领退料
 (2,2),(2,4),(2,13),(2,14),
 -- foreman: 流转/增项/领退料/采购无
 (3,2),(3,4),(3,13),(3,14),
 -- keeper: 采购/收货/发料/退料
 (4,11),(4,12),(4,13),(4,14),
 -- qc: 流转(质检节点)
 (5,2),
 -- finance: 结算生成/收款/挂账/卡核销
 (6,7),(6,8),(6,9),(6,10),
 -- manager: 全部
 (7,1),(7,2),(7,3),(7,4),(7,5),(7,6),(7,7),(7,8),(7,9),(7,10),(7,11),(7,12),(7,13),(7,14);

-- 演示用户（每角色一人，统一密码 Pf@12345）
INSERT INTO app_user (id, username, password_hash, real_name, status) VALUES
 (1,'sa001','8e32715b255fd01e82590e8ffe87294c5c1715c1556e2d7aeb96ab3bf9f4ebf1','王前台',1),
 (2,'tech001','8e32715b255fd01e82590e8ffe87294c5c1715c1556e2d7aeb96ab3bf9f4ebf1','李技师',1),
 (3,'foreman001','8e32715b255fd01e82590e8ffe87294c5c1715c1556e2d7aeb96ab3bf9f4ebf1','赵班组长',1),
 (4,'keeper001','8e32715b255fd01e82590e8ffe87294c5c1715c1556e2d7aeb96ab3bf9f4ebf1','钱库管',1),
 (5,'qc001','8e32715b255fd01e82590e8ffe87294c5c1715c1556e2d7aeb96ab3bf9f4ebf1','孙质检',1),
 (6,'finance001','8e32715b255fd01e82590e8ffe87294c5c1715c1556e2d7aeb96ab3bf9f4ebf1','周财务',1),
 (7,'manager001','8e32715b255fd01e82590e8ffe87294c5c1715c1556e2d7aeb96ab3bf9f4ebf1','吴店长',1);

INSERT INTO user_role (user_id, role_id) VALUES (1,1),(2,2),(3,3),(4,4),(5,5),(6,6),(7,7);

SELECT COUNT(*) AS users FROM app_user; SELECT COUNT(*) AS perms FROM permission; SELECT COUNT(*) AS rp FROM role_permission;



-- ============================================================
-- 审批流（permission-matrix.md 第4节 △ 项）
-- ============================================================

CREATE TABLE approval_log (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  biz_type VARCHAR(32) NOT NULL COMMENT 'quotation_price/wo_discount/settlement_amount/credit/card_refund/stock_adjust',
  biz_id BIGINT UNSIGNED NOT NULL,
  biz_no VARCHAR(64) NULL COMMENT '业务单号（可读冗余）',
  summary VARCHAR(512) NOT NULL COMMENT '审批事项摘要',
  snapshot_json JSON NULL COMMENT '申请时快照：修改前后值/折算过程/调整行',
  reason VARCHAR(512) NOT NULL COMMENT '申请原因',
  amount DECIMAL(12,2) NULL COMMENT '涉及金额',
  chain_json JSON NOT NULL COMMENT '审批链 [{step,role_code,status,approver_id,decided_at,comment}]',
  current_step TINYINT NOT NULL DEFAULT 1,
  status VARCHAR(16) NOT NULL DEFAULT 'pending' COMMENT 'pending/approved/rejected/cancelled',
  requester_id BIGINT UNSIGNED NOT NULL,
  consumed_at DATETIME NULL COMMENT '业务动作消费时间（防一单多用）',
  store_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
  created_by BIGINT UNSIGNED NULL, updated_by BIGINT UNSIGNED NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  deleted_at DATETIME NULL,
  KEY idx_biz (biz_type, biz_id),
  KEY idx_status (status)
) ENGINE=InnoDB COMMENT='通用审批日志（矩阵第4节6项△审批）';

-- 新增操作码 15-24（含后续 行级数据权限/销售单/报表 直接要用到的码）
INSERT INTO permission (id, perm_code, name, domain) VALUES
 (15,'approval:submit','发起审批','system'),
 (16,'approval:approve','审批/驳回','system'),
 (17,'data:cost:view','查看成本价/毛利','system'),
 (18,'data:phone:view','查看客户完整手机号','system'),
 (19,'report:view','报表查看','report'),
 (20,'sales:manage','销售单开单/确认','sales'),
 (21,'sales:ship','销售单出库','sales'),
 (22,'wo:discount','整单优惠/折扣','wo'),
 (23,'settle:adjust','申请修改结算金额','settle'),
 (24,'stock:adjust','库存数量调整申请','stock');

-- 角色-操作码补充
INSERT INTO role_permission (role_id, perm_id) VALUES
 -- sa: 发起审批/完整手机号/销售开单/销售出库/整单优惠
 (1,15),(1,18),(1,20),(1,21),(1,22),
 -- finance: 审批/成本/手机号/修改结算金额/销售无
 (6,15),(6,16),(6,17),(6,18),(6,23),
 -- keeper: 发起审批(库存调整申请)/成本/销售出库
 (4,15),(4,17),(4,21),(4,24),
 -- manager: 全部新码
 (7,15),(7,16),(7,17),(7,18),(7,19),(7,20),(7,21),(7,22),(7,23),(7,24),
 -- report:view 全角色
 (1,19),(2,19),(3,19),(4,19),(5,19),(6,19);

SELECT COUNT(*) AS perms FROM permission;
SELECT COUNT(*) AS rp FROM role_permission;

-- ============================================================
-- 报表域视图（任务④：日营收/技师业绩/呆滞件/客户消费排行）
-- ============================================================

CREATE OR REPLACE VIEW v_daily_revenue AS
SELECT DATE(p.paid_at) AS day,
       p.pay_method,
       SUM(p.amount) AS amount,
       COUNT(*) AS pay_count
FROM settlement_payment p
WHERE p.deleted_at IS NULL
GROUP BY DATE(p.paid_at), p.pay_method;

CREATE OR REPLACE VIEW v_tech_performance AS
SELECT i.tech_id,
       COALESCE(u.real_name, CONCAT('技师', i.tech_id), '未指派') AS tech_name,
       DATE(w.created_at) AS wo_day,
       COUNT(DISTINCT w.id) AS wo_count,
       SUM(i.qty * i.unit_price * i.discount_rate / 100) AS labor_amount
FROM work_order_item i
JOIN work_order w ON w.id = i.wo_id
LEFT JOIN app_user u ON u.id = i.tech_id
WHERE i.item_type = 'labor'
  AND i.status <> 'cancelled'
  AND i.deleted_at IS NULL
  AND w.status NOT IN ('cancelled')
  AND w.deleted_at IS NULL
GROUP BY i.tech_id, COALESCE(u.real_name, CONCAT('技师', i.tech_id), '未指派'), DATE(w.created_at);

CREATE OR REPLACE VIEW v_stock_slow_moving AS
SELECT s.part_id,
       p.part_no,
       p.name AS part_name,
       s.warehouse_id,
       w.name AS warehouse_name,
       s.qty,
       s.cost_amount,
       t.last_out_at,
       DATEDIFF(NOW(), COALESCE(t.last_out_at, s.created_at)) AS idle_days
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
       MAX(p.paid_at) AS last_paid_at
FROM settlement s
JOIN settlement_payment p ON p.settlement_id = s.id AND p.deleted_at IS NULL
JOIN customer c ON c.id = s.customer_id AND c.deleted_at IS NULL
WHERE s.deleted_at IS NULL
GROUP BY s.customer_id, c.customer_no, c.name, s.id;

-- ============================================================
-- v0.4 会员卡/库存/采购/销售/基础资料 新操作码（25-27，追加）
-- ============================================================

INSERT INTO permission (id, perm_code, name, domain) VALUES
 (25,'card:manage','售卡/充值','card'),
 (26,'master:manage','基础资料维护','master'),
 (27,'card:template','卡模板配置','card');

INSERT INTO role_permission (role_id, perm_id) VALUES
 -- sa: 售卡/充值
 (1,25),
 -- finance: 售卡/充值
 (6,25),
 -- keeper: 基础资料维护
 (4,26),
 -- manager: 全部
 (7,25),(7,26),(7,27);

SELECT COUNT(*) AS perms FROM permission;
SELECT COUNT(*) AS rp FROM role_permission;

-- ============================================================
-- v0.7 保险理赔（操作码 28-29 + 保司协议价样例，追加）
-- ============================================================

INSERT INTO permission (id, perm_code, name, domain) VALUES
 (28,'insurance:manage','理赔立案/定损登记','insurance'),
 (29,'insurance:price','保司协议价维护','insurance');

INSERT INTO role_permission (role_id, perm_id) VALUES
 -- sa: 理赔立案/定损登记
 (1,28),
 -- manager: 立案 + 协议价维护
 (7,28),(7,29);

-- 演示保司（customer id=5 测试财产保险成都分公司）协议价样例
INSERT INTO insurer_price_item (insurer_id, car_level, fee_type, price_value, effective_from) VALUES
 (5,'mid','labor_price',120.0000,'2026-01-01'),
 (5,'mid','original_discount',90.0000,'2026-01-01'),
 (5,'mid','brand_discount',80.0000,'2026-01-01'),
 (5,'mid','manage_fee_cap',8.0000,'2026-01-01'),
 (5,'all','labor_price',100.0000,'2026-01-01'),
 (5,'all','original_discount',95.0000,'2026-01-01'),
 (5,'all','brand_discount',85.0000,'2026-01-01'),
 (5,'all','manage_fee_cap',10.0000,'2026-01-01');

SELECT COUNT(*) AS perms FROM permission;
SELECT COUNT(*) AS prices FROM insurer_price_item;

-- ============================================================
-- 多门店底座（v0.8，详见 docs/sql/20261214_multistore.sql）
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

CREATE TABLE IF NOT EXISTS user_store (
  user_id BIGINT UNSIGNED NOT NULL,
  store_id BIGINT UNSIGNED NOT NULL,
  access_level VARCHAR(16) NOT NULL DEFAULT 'write' COMMENT 'write=可写 / read=跨店只读',
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (user_id, store_id),
  KEY idx_store (store_id)
) ENGINE=InnoDB COMMENT='用户-门店授权（C-06 跨店默认只读）';

INSERT IGNORE INTO store (id, store_no, name, short_name, addr, phone) VALUES
 (1,'S001','成都高新店','高新店','成都市高新区天府大道北段 1 号','028-88880001'),
 (2,'S002','成都天府店','天府店','成都市天府新区华府大道 2 号','028-88880002');

INSERT IGNORE INTO user_store (user_id, store_id, access_level) VALUES
 (1,1,'write'),(2,1,'write'),(3,1,'write'),(4,1,'write'),
 (5,1,'write'),(6,1,'write'),(7,1,'write'),
 (7,2,'write'),(6,2,'read');

UPDATE app_user SET store_id = 1 WHERE store_id = 0;

SELECT COUNT(*) AS stores FROM store;

-- ============================================================
-- 权限矩阵对齐（v0.9，详见 docs/sql/20261215_rbac_phase2.sql）
-- ============================================================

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

-- ============================================================
-- v1.1 阶段4：业务硬规则（详见 docs/sql/20261215_phase4_hardrules.sql）
-- ============================================================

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

-- ============================================================
-- v1.2 阶段5：员工提成（与 docs/sql/20261215_phase5_commission.sql 一致）
-- ============================================================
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

INSERT INTO permission (id, perm_code, name, domain) VALUES
 (59,'commission:view','提成查看','commission'),
 (60,'commission:rule','提成规则维护','commission'),
 (61,'commission:settle','提成确认发放','commission'),
 (62,'commission:self','我的提成','commission')
ON DUPLICATE KEY UPDATE perm_code = VALUES(perm_code), name = VALUES(name), domain = VALUES(domain), deleted_at = NULL;

DELETE FROM role_permission WHERE perm_id BETWEEN 59 AND 62;

INSERT INTO role_permission (role_id, perm_id) VALUES
 (1,62),
 (2,62),
 (3,62),
 (4,62),
 (5,62),
 (6,59),(6,61),(6,62),
 (7,59),(7,60),(7,61),(7,62);
