export type TagType = 'primary' | 'success' | 'warning' | 'danger' | 'info'

interface DictItem {
  label: string
  type: TagType
}

type Dict = Record<string, DictItem>

export const woStatus: Dict = {
  created: { label: '已接车', type: 'info' },
  inspecting: { label: '检查中', type: 'primary' },
  quoted: { label: '已报价', type: 'primary' },
  loss_assessed: { label: '已定损', type: 'primary' },
  confirming: { label: '待客户确认', type: 'warning' },
  waiting_parts: { label: '待配件', type: 'warning' },
  working: { label: '施工中', type: 'success' },
  adding: { label: '增项待确认', type: 'warning' },
  waiting_supplement: { label: '待补款', type: 'warning' },
  completed: { label: '已完工', type: 'success' },
  qc: { label: '质检中', type: 'primary' },
  settling: { label: '待结算', type: 'warning' },
  settled: { label: '已结算', type: 'success' },
  delivered: { label: '已交车', type: 'success' },
  closed: { label: '已关闭', type: 'info' },
  cancelled: { label: '已取消', type: 'danger' },
}

export const woType: Dict = {
  repair: { label: '维修', type: 'primary' },
  maintain: { label: '保养', type: 'success' },
  carwash: { label: '洗车', type: 'info' },
  insurance: { label: '理赔', type: 'warning' },
  rework: { label: '返修', type: 'danger' },
}

export const itemType: Dict = {
  part: { label: '配件', type: 'primary' },
  labor: { label: '工时', type: 'success' },
  aux_material: { label: '辅料', type: 'info' },
  manage_fee: { label: '管理费', type: 'info' },
  other: { label: '其他', type: 'info' },
  outsource: { label: '外委', type: 'warning' },
}

export const itemSource: Dict = {
  intake: { label: '开单', type: 'info' },
  add: { label: '增项', type: 'warning' },
  supplement: { label: '追加', type: 'warning' },
}

export const confirmStatus: Dict = {
  pending: { label: '待确认', type: 'warning' },
  confirmed: { label: '已确认', type: 'success' },
  rejected: { label: '已拒绝', type: 'danger' },
}

export const quotationStatus: Dict = {
  draft: { label: '草稿', type: 'info' },
  sent: { label: '已发送', type: 'primary' },
  confirmed: { label: '客户已确认', type: 'success' },
  rejected: { label: '已驳回', type: 'danger' },
  expired: { label: '已过期', type: 'warning' },
  converted: { label: '已转工单', type: 'success' },
}

export const settlementStatus: Dict = {
  unpaid: { label: '未收款', type: 'warning' },
  partial: { label: '部分收款', type: 'warning' },
  paid: { label: '已收款', type: 'success' },
  credit: { label: '已挂账', type: 'danger' },
  closed: { label: '已关闭', type: 'info' },
}

export const payMethod: Dict = {
  cash: { label: '现金', type: 'info' },
  wechat: { label: '微信', type: 'success' },
  alipay: { label: '支付宝', type: 'primary' },
  bank: { label: '银行转账', type: 'info' },
  card_balance: { label: '储值卡', type: 'warning' },
  card_times: { label: '次卡', type: 'warning' },
  card_package: { label: '套餐卡', type: 'warning' },
  credit: { label: '挂账', type: 'danger' },
}

export const approvalStatus: Dict = {
  pending: { label: '待审批', type: 'warning' },
  approved: { label: '已通过', type: 'success' },
  rejected: { label: '已驳回', type: 'danger' },
  cancelled: { label: '已取消', type: 'info' },
}

export const approvalBizType: Dict = {
  quotation_price: { label: '报价底价', type: 'warning' },
  wo_discount: { label: '整单优惠', type: 'warning' },
  settlement_amount: { label: '结算改价', type: 'warning' },
  credit: { label: '超额度挂账', type: 'danger' },
  card_refund: { label: '退卡退款', type: 'danger' },
  stock_adjust: { label: '库存调整', type: 'info' },
  purchase: { label: '采购申请', type: 'primary' },
  purchase_mismatch: { label: '采购三单差异', type: 'warning' },
  transfer: { label: '库存调拨', type: 'primary' },
  void_redflush: { label: '作废红冲', type: 'danger' },
  refund: { label: '销售退货', type: 'warning' },
  price_adjust: { label: '价格调整', type: 'warning' },
  customer_merge: { label: '客户合并', type: 'info' },
  commission_rule: { label: '提成规则', type: 'primary' },
}

export const commissionType: Dict = {
  wo_labor: { label: '工时提成', type: 'success' },
  wo_part: { label: '配件提成', type: 'primary' },
  wo_revenue: { label: '整单产值提成', type: 'primary' },
  sales: { label: '销售提成', type: 'warning' },
  card_sale: { label: '售卡提成', type: 'warning' },
}

export const commissionStatus: Dict = {
  pending: { label: '待确认', type: 'warning' },
  confirmed: { label: '已确认', type: 'primary' },
  paid: { label: '已发放', type: 'success' },
  reversed: { label: '已冲回', type: 'danger' },
}

export const commissionCalcMode: Dict = {
  percent: { label: '按比例 %', type: 'primary' },
  fixed: { label: '固定金额', type: 'warning' },
}

export const commissionSourceType: Dict = {
  work_order: { label: '工单', type: 'primary' },
  sales_order: { label: '销售单', type: 'success' },
  card_sale: { label: '售卡', type: 'warning' },
}

export const roleCode: Dict = {
  sa: { label: '服务顾问', type: 'primary' },
  tech: { label: '技师', type: 'success' },
  foreman: { label: '班组长', type: 'warning' },
  keeper: { label: '库管', type: 'info' },
  qc: { label: '质检', type: 'primary' },
  finance: { label: '财务', type: 'warning' },
  manager: { label: '店长', type: 'danger' },
}

export const inspectionItemStatus: Dict = {
  normal: { label: '正常', type: 'success' },
  damaged: { label: '损伤', type: 'danger' },
  pending: { label: '待确认', type: 'warning' },
}

export const qcType: Dict = {
  self: { label: '自检', type: 'info' },
  mutual: { label: '互检', type: 'primary' },
  final: { label: '终检', type: 'success' },
}

export const qcResult: Dict = {
  pass: { label: '合格', type: 'success' },
  fail: { label: '不合格', type: 'danger' },
}

export const poaSignType: Dict = {
  electronic: { label: '电子签字', type: 'success' },
  scan: { label: '纸质扫描', type: 'primary' },
}

export const transferNature: Dict = {
  internal: { label: '同法人内部', type: 'primary' },
  cross_legal: { label: '跨法人调拨', type: 'warning' },
  franchise: { label: '加盟店购销', type: 'info' },
}

export const transferStatus: Dict = {
  draft: { label: '草稿', type: 'info' },
  pending_approval: { label: '待审批', type: 'warning' },
  approved: { label: '已审批', type: 'primary' },
  outbound: { label: '已出库', type: 'primary' },
  in_transit: { label: '在途', type: 'warning' },
  inbound: { label: '已入库', type: 'success' },
  cancelled: { label: '已取消', type: 'danger' },
}

export const internalSettleStatus: Dict = {
  pending_sign: { label: '待双签', type: 'warning' },
  signed: { label: '已双签生效', type: 'success' },
}

export const stocktakeType: Dict = {
  full: { label: '全盘', type: 'primary' },
  sample: { label: '抽盘', type: 'warning' },
  cycle: { label: '循环盘点', type: 'info' },
}

export const stocktakeStatus: Dict = {
  counting: { label: '盘点中', type: 'primary' },
  pending_approval: { label: '待审批', type: 'warning' },
  approved: { label: '已审批', type: 'success' },
  cancelled: { label: '已取消', type: 'danger' },
}

export const stocktakeReason: Dict = {
  loss: { label: '丢失', type: 'danger' },
  leak: { label: '漏记', type: 'warning' },
  damage: { label: '损坏', type: 'danger' },
  error: { label: '录入错误', type: 'info' },
  other: { label: '其他', type: 'info' },
}

export const salesReturnReason: Dict = {
  quality: { label: '质量问题', type: 'danger' },
  wrong: { label: '错发/发错', type: 'warning' },
  no_need: { label: '客户不需要', type: 'info' },
  no_order: { label: '无单退货', type: 'warning' },
}

export const salesReturnStatus: Dict = {
  pending: { label: '待处理', type: 'warning' },
  approved: { label: '已审批', type: 'primary' },
  stocked: { label: '已退库', type: 'success' },
  refunded: { label: '已退款', type: 'success' },
}

export const requisitionStatus: Dict = {
  draft: { label: '草稿', type: 'info' },
  submitted: { label: '待审批', type: 'warning' },
  approved: { label: '已通过', type: 'primary' },
  rejected: { label: '已驳回', type: 'danger' },
  converted: { label: '已转订单', type: 'success' },
  cancelled: { label: '已取消', type: 'info' },
}

export const requisitionSource: Dict = {
  replenish: { label: '补货', type: 'primary' },
  wo_shortage: { label: '工单缺料', type: 'warning' },
  central: { label: '总仓统一采购', type: 'info' },
  spot: { label: '临时急采', type: 'danger' },
}

export const receiptStatus: Dict = {
  inspected: { label: '待入库', type: 'warning' },
  stocked: { label: '已入库', type: 'success' },
}

export const payableStatus: Dict = {
  open: { label: '未付款', type: 'warning' },
  partial: { label: '部分付款', type: 'warning' },
  paid: { label: '已付清', type: 'success' },
}

export const allocationMethod: Dict = {
  amount: { label: '按金额分摊', type: 'primary' },
  qty: { label: '按数量分摊', type: 'info' },
  weight: { label: '按重量分摊', type: 'warning' },
}

export const custType: Dict = {
  individual: { label: '个人', type: 'info' },
  fleet: { label: '单位车队', type: 'primary' },
  insurer: { label: '保险公司', type: 'warning' },
  peer: { label: '同行', type: 'info' },
}

export const cardType: Dict = {
  stored: { label: '储值卡', type: 'primary' },
  times: { label: '次卡', type: 'success' },
  period: { label: '期限卡', type: 'warning' },
  package: { label: '套餐卡', type: 'info' },
}

export const cardStatus: Dict = {
  inactive: { label: '未激活', type: 'info' },
  active: { label: '正常', type: 'success' },
  frozen: { label: '冻结', type: 'warning' },
  expired: { label: '已过期', type: 'warning' },
  used_up: { label: '已用完', type: 'info' },
  refunded: { label: '已退卡', type: 'danger' },
}

export const cardTxnType: Dict = {
  sale: { label: '售卡', type: 'success' },
  recharge: { label: '充值', type: 'primary' },
  consume: { label: '核销', type: 'warning' },
  refund: { label: '退卡', type: 'danger' },
  transfer_in: { label: '转入', type: 'info' },
  transfer_out: { label: '转出', type: 'info' },
  expire_clear: { label: '过期清零', type: 'info' },
}

export const poStatus: Dict = {
  draft: { label: '草稿', type: 'info' },
  confirmed: { label: '已确认', type: 'primary' },
  partial_received: { label: '部分收货', type: 'warning' },
  received: { label: '已收货', type: 'success' },
  cancelled: { label: '已取消', type: 'danger' },
}

export const soStatus: Dict = {
  draft: { label: '草稿', type: 'info' },
  confirmed: { label: '已确认', type: 'primary' },
  shipped: { label: '已出库', type: 'success' },
  settled: { label: '已结算', type: 'success' },
  closed: { label: '已关闭', type: 'info' },
}

export const soType: Dict = {
  retail: { label: '零售', type: 'primary' },
  wholesale: { label: '批发', type: 'warning' },
}

export const stockTxnType: Dict = {
  purchase_in: { label: '采购入库', type: 'success' },
  wo_issue: { label: '领料出库', type: 'warning' },
  wo_return: { label: '退料入库', type: 'primary' },
  sale_out: { label: '销售出库', type: 'danger' },
  sale_return_in: { label: '销售退货', type: 'primary' },
  adjust_in: { label: '盘盈', type: 'success' },
  adjust_out: { label: '盘亏', type: 'warning' },
  transfer_out: { label: '调拨出', type: 'info' },
  transfer_in: { label: '调拨入', type: 'info' },
  scrap: { label: '报废', type: 'danger' },
}

export const settleType: Dict = {
  cash: { label: '现结', type: 'success' },
  monthly: { label: '月结', type: 'warning' },
  per_bill: { label: '单结', type: 'primary' },
}

export const qualityGrade: Dict = {
  original: { label: '原厂件', type: 'success' },
  brand: { label: '品牌件', type: 'primary' },
  aftermarket: { label: '副厂件', type: 'info' },
  used: { label: '拆车件', type: 'warning' },
  reman: { label: '再制造件', type: 'danger' },
}

export const carLevel: Dict = {
  luxury: { label: '豪华车', type: 'warning' },
  mid: { label: '中端车', type: 'primary' },
  economy: { label: '经济车', type: 'info' },
  all: { label: '通用', type: 'success' },
}

export const insurerFeeType: Dict = {
  labor_price: { label: '工时单价', type: 'primary' },
  original_discount: { label: '原厂件折扣%', type: 'success' },
  brand_discount: { label: '品牌件折扣%', type: 'warning' },
  manage_fee_cap: { label: '管理费上限%', type: 'info' },
}

export const lossOverBearer: Dict = {
  store: { label: '门店承担', type: 'danger' },
  customer: { label: '客户承担', type: 'warning' },
  supplement: { label: '向保司补充定损', type: 'primary' },
}

export const woTransitions: Record<string, string> = {
  inspecting: '开始检查',
  quoted: '完成报价',
  loss_assessed: '定损完成',
  confirming: '客户确认中',
  waiting_parts: '等待配件',
  working: '开始施工',
  adding: '增项',
  waiting_supplement: '待补款',
  completed: '施工完成',
  qc: '送质检',
  settling: '转入结算',
  settled: '标记已结算',
  delivered: '交车',
  closed: '关闭工单',
  cancelled: '取消工单',
}

export const woActionLabel: Record<string, string> = {
  intake: '接车开单',
  add_on: '发起增项',
  add_on_confirmed: '增项确认',
  settle: '结算完成',
  suspend: '挂起',
  web: '页面操作',
}

const ALL: Record<string, Dict> = {
  wo: woStatus,
  woType,
  itemType,
  itemSource,
  confirmStatus,
  quotation: quotationStatus,
  settlement: settlementStatus,
  payMethod,
  approval: approvalStatus,
  approvalBizType,
  custType,
  cardType,
  cardStatus,
  cardTxnType,
  poStatus,
  soStatus,
  soType,
  stockTxnType,
  settleType,
  qualityGrade,
  carLevel,
  insurerFeeType,
  lossOverBearer,
  inspectionItemStatus,
  qcType,
  qcResult,
  poaSignType,
  transferNature,
  transferStatus,
  internalSettleStatus,
  stocktakeType,
  stocktakeStatus,
  stocktakeReason,
  salesReturnReason,
  salesReturnStatus,
  requisitionStatus,
  requisitionSource,
  receiptStatus,
  payableStatus,
  allocationMethod,
  commissionType,
  commissionStatus,
  commissionCalcMode,
  commissionSourceType,
  roleCode,
}

export function dictLookup(kind: string, value?: string | null): DictItem {
  if (!value) return { label: '—', type: 'info' }
  return ALL[kind]?.[value] ?? { label: value, type: 'info' }
}

export function dictOptions(kind: string): { value: string; label: string }[] {
  return Object.entries(ALL[kind] ?? {}).map(([value, item]) => ({
    value,
    label: item.label,
  }))
}
