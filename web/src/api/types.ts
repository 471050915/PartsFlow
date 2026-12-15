export interface Paged<T> {
  total: number
  rows: T[]
}

export interface PartRow {
  id: number
  partNo: string
  name: string
  pinyinCode?: string | null
  brand?: string | null
  spec?: string | null
  unit: string
  qualityGrade: string
  serialManaged: boolean
  retailPrice?: number | null
  memberPrice?: number | null
  wholesalePrice?: number | null
  purchasePrice?: number | null
  minSalePrice?: number | null
  stockQty: number
}

export interface CustomerRow {
  id: number
  customerNo: string
  name: string
  phone: string
  custType: string
  creditLimit: number
}

export interface CustomerDetail extends CustomerRow {
  idCardNo?: string | null
  addr?: string | null
  tags?: string | null
  remark?: string | null
}

export interface VehicleRow {
  id: number
  customerId: number
  customerName: string
  plateNo: string
  brand?: string | null
  series?: string | null
  modelYear?: string | null
  vin?: string | null
  carType?: string | null
  carLevel?: string | null
}

export interface UserOption {
  id: number
  username: string
  realName: string
}

export interface WorkOrderListRow {
  id: number
  woNo: string
  woType: string
  status: string
  customerName: string
  plateNo: string
  brand?: string | null
  series?: string | null
  intakeMileage?: number | null
  grossAmount: number
  totalAmount: number
  settlementId?: number | null
  createdAt: string
}

export interface WorkOrderItemDto {
  id: number
  itemType: string
  refId?: number | null
  itemName: string
  qualityGrade?: string | null
  qty: number
  unitPrice: number
  stdHours?: number | null
  actualHours?: number | null
  techId?: number | null
  discountRate: number
  lineAmount: number
  itemSource: string
  confirmStatus: string
  status: string
}

export interface WorkOrderLogDto {
  fromStatus?: string | null
  toStatus: string
  action: string
  operatorId: number
  remark?: string | null
  createdAt: string
}

export interface WorkOrderDetail {
  id: number
  woNo: string
  woType: string
  status: string
  customerId: number
  customerName: string
  customerPhone: string
  vehicleId: number
  plateNo: string
  brand?: string | null
  series?: string | null
  vin?: string | null
  intakeMileage?: number | null
  faultDesc?: string | null
  source: string
  settlementId?: number | null
  createdAt: string
  suspendReason?: string | null
  partsAmount: number
  laborAmount: number
  auxAmount: number
  manageAmount: number
  otherAmount: number
  grossAmount: number
  discountAmount: number
  totalAmount: number
  manageFeeRate: number
  items: WorkOrderItemDto[]
  logs: WorkOrderLogDto[]
  insurerId?: number | null
  insurerName?: string | null
  claimNo?: string | null
  lossAssessAmount?: number | null
  lossOverBearer?: string | null
  lossVarianceRate?: number | null
  salvageAmount?: number | null
  salvageNote?: string | null
  mainTechId?: number | null
  inspectionCompleted?: boolean
  poaSigned?: boolean
  reworkFlag?: boolean
  parentWoId?: number | null
  quotationId?: number | null
  voidReason?: string | null
  inspection?: InspectionDto | null
  qcRecords?: QcRecordDto[] | null
}

export interface QuotationListRow {
  id: number
  quoteNo: string
  status: string
  customerName: string
  plateNo: string
  totalAmount: number
  validUntil?: string | null
  woId?: number | null
  createdAt: string
}

export interface QuotationItemDto {
  itemType: string
  refId?: number | null
  itemName: string
  qualityGrade?: string | null
  qty: number
  unitPrice: number
  discountRate: number
  lineAmount: number
  lossAssessFlag: boolean
}

export interface QuotationDetail {
  id: number
  quoteNo: string
  status: string
  customerId: number
  vehicleId: number
  insurerId?: number | null
  woId?: number | null
  validUntil?: string | null
  partsAmount: number
  laborAmount: number
  auxAmount: number
  manageAmount: number
  otherAmount: number
  totalAmount: number
  manageFeeRate: number
  items: QuotationItemDto[]
  version?: number
  confirmedVersion?: number | null
  confirmedBy?: number | null
  confirmedAt?: string | null
  sourceWoId?: number | null
}

export interface SettlementListRow {
  id: number
  settleNo: string
  status: string
  bizType: string
  bizId: number
  customerName: string
  amount: number
  paidAmount: number
  createdAt: string
}

export interface SettlementPaymentDto {
  payMethod: string
  amount: number
  memberCardId?: number | null
  cardTxnId?: number | null
  paidAt: string
}

export interface SettlementDetail {
  id: number
  settleNo: string
  bizType: string
  bizId: number
  customerId: number
  amount: number
  deductibleAmount: number
  paidAmount: number
  creditAmount: number
  status: string
  payments: SettlementPaymentDto[]
  taxLines?: SettlementTaxLineDto[]
  redFlushedAt?: string | null
  redFlushOfId?: number | null
}

export interface InsurerOption {
  id: number
  customerNo: string
  name: string
  phone: string
}

export interface InsuranceClaimRow {
  woId: number
  woNo: string
  status: string
  customerName: string
  plateNo: string
  carLevel?: string | null
  insurerId?: number | null
  insurerName?: string | null
  claimNo?: string | null
  lossAssessAmount?: number | null
  totalAmount: number
  lossVarianceRate?: number | null
  lossOverBearer?: string | null
  createdAt: string
}

export interface InsurerPriceRow {
  id: number
  insurerId: number
  insurerName: string
  carLevel: string
  feeType: string
  priceValue: number
  effectiveFrom: string
  effectiveTo?: string | null
}

export interface InsurerAgreement {
  insurerId: number
  carLevel: string
  laborPrice?: number | null
  originalDiscount?: number | null
  brandDiscount?: number | null
  manageFeeCap?: number | null
}

export interface ApprovalStep {
  step: number
  roleCode: string
  status: string
  approverId?: number | null
  decidedAt?: string | null
  comment?: string | null
}

export interface ApprovalDto {
  id: number
  bizType: string
  bizId: number
  bizNo?: string | null
  summary: string
  reason: string
  snapshotJson?: string | null
  amount?: number | null
  status: string
  currentStep: number
  stepCount: number
  currentRole: string
  requesterId: number
  consumedAt?: string | null
  chainJson: string
  createdAt: string
}

export interface SubmitResult {
  result: string
  approvalId?: number | null
  message?: string | null
}

export interface DailyRevenueRow {
  day: string
  payMethod: string
  amount: number
  payCount: number
}

export interface TechPerfRow {
  techId?: number | null
  techName: string
  woCount: number
  laborAmount: number
}

export interface SlowMovingRow {
  partId: number
  partNo: string
  partName: string
  warehouseId: number
  warehouseName: string
  qty: number
  costAmount?: number | null
  lastOutAt?: string | null
  idleDays: number
}

export interface CustomerRankRow {
  customerId: number
  customerNo: string
  customerName: string
  settleCount: number
  paidTotal: number
  lastPaidAt?: string | null
}

export interface SupplierRow {
  id: number
  supplierNo: string
  name: string
  creditCode?: string | null
  contact?: string | null
  phone?: string | null
  addr?: string | null
  settleType: string
  creditPeriodDays: number
  remark?: string | null
}

export interface WarehouseRow {
  id: number
  warehouseCode: string
  name: string
  addr?: string | null
  isDefault: boolean
  status: boolean
}

export interface ServiceItemRow {
  id: number
  itemCode: string
  name: string
  stdHours: number
  /** 当前门店生效工时价（有门店覆盖价时取覆盖价，否则为基础价） */
  hourPrice: number
  /** 基础工时价（不限门店） */
  baseHourPrice: number
  needQc: boolean
}

export interface ServiceItemStorePriceRow {
  id: number
  serviceItemId: number
  storeId: number
  storeName: string
  hourPrice: number
}

export interface PartPricePolicyRow {
  id: number
  partId: number
  storeId: number
  storeName: string
  retailPrice?: number | null
  wholesalePrice?: number | null
  memberPrice?: number | null
  minSalePrice?: number | null
  effectiveFrom: string
  isActive: boolean
  remark?: string | null
}

export interface EmployeeManagedStoreRow {
  storeId: number
  storeName: string
  accessLevel: string
  isPrimary: boolean
}

export interface EmployeeStoreRow {
  id: number
  username: string
  realName: string
  phone?: string | null
  status: boolean
  roleCodes: string
  roleNames: string
  primaryStoreId: number
  primaryStoreName: string
  stores: EmployeeManagedStoreRow[]
}

export interface MasterStoreOptionRow {
  id: number
  storeNo: string
  name: string
  status: boolean
}

export interface StockListRow {
  partId: number
  partNo: string
  name: string
  brand?: string | null
  spec?: string | null
  unit: string
  warehouseId: number
  warehouseName: string
  qty: number
  lockedQty: number
  available: number
  inTransitQty?: number
  costAmount?: number | null
  avgCost?: number | null
}

export interface StockTxnRow {
  id: number
  txnType: string
  partId: number
  partNo: string
  partName: string
  warehouseName: string
  qtyChange: number
  costPrice?: number | null
  costAmount?: number | null
  bizType?: string | null
  bizId?: number | null
  serialNo?: string | null
  operatorName: string
  remark?: string | null
  createdAt: string
}

export interface SerialOptionRow {
  id: number
  serialNo: string
  costPrice?: number | null
  createdAt: string
}

export interface CardTemplateItemRow {
  serviceItemId: number
  serviceItemName: string
  times?: number | null
  timesCost: number
  materialSpec?: string | null
}

export interface CardTemplateRow {
  id: number
  templateCode: string
  name: string
  cardType: string
  salePrice: number
  validMonths: number
  totalTimes?: number | null
  dailyLimit: number
  giftAmount: number
  discountRate: number
  status: boolean
  items: CardTemplateItemRow[]
}

export interface CardListRow {
  id: number
  cardNo: string
  templateId: number
  templateName: string
  cardType: string
  customerId: number
  customerName: string
  status: string
  principalBalance: number
  giftBalance: number
  remainTimes?: number | null
  expireAt?: string | null
  soldAt?: string | null
}

export interface CardSellResult {
  cardId: number
  cardNo: string
  status: string
  principalBalance: number
  giftBalance: number
  remainTimes?: number | null
  settleId?: number | null
  settleNo?: string | null
  amount: number
}

export interface CardTxnDto {
  id: number
  txnType: string
  amountPrincipal: number
  amountGift: number
  timesChange: number
  serviceItemId?: number | null
  serviceItemName?: string | null
  bizType?: string | null
  bizId?: number | null
  revenueConfirmed: number
  operatorId?: number | null
  operatorName?: string | null
  createdAt: string
}

export interface CardPackageItem {
  serviceItemId: number
  serviceItemName: string
  totalTimes: number
  remainTimes: number
}

export interface CardDetail {
  id: number
  cardNo: string
  status: string
  cardType: string
  templateId: number
  templateName: string
  customerId: number
  customerName: string
  customerPhone: string
  vehicleId?: number | null
  plateNo?: string | null
  soldSettleNo?: string | null
  soldAt?: string | null
  effectiveAt?: string | null
  expireAt?: string | null
  extendedTimes: number
  principalBalance: number
  giftBalance: number
  remainTimes?: number | null
  packageItems: CardPackageItem[]
  txns: CardTxnDto[]
}

export interface PurchaseOrderListRow {
  id: number
  poNo: string
  supplierId: number
  supplierName: string
  warehouseId: number
  warehouseName: string
  status: string
  orderDate: string
  expectedAt?: string | null
  orderAmount: number
  receivedAmount: number
  createdAt: string
}

export interface PoItemDto {
  id: number
  tempKey: number
  partId: number
  partName: string
  unit: string
  serialManaged: boolean
  qty: number
  unitPrice: number
  receivedQty: number
}

export interface PurchaseOrderDto {
  id: number
  poNo: string
  status: string
  supplierId: number
  supplierName: string
  warehouseId: number
  warehouseName: string
  orderDate: string
  expectedAt?: string | null
  orderAmount: number
  receivedAmount: number
  remark?: string | null
  createdAt: string
  items: PoItemDto[]
}

export interface SalesOrderListRow {
  id: number
  soNo: string
  soType: string
  customerId: number
  customerName: string
  warehouseId: number
  warehouseName: string
  status: string
  totalAmount: number
  itemCount: number
  settlementId?: number | null
  createdAt: string
}

export interface SoItemDto {
  id: number
  partId: number
  partName: string
  oeNo?: string | null
  qualityGrade?: string | null
  qty: number
  unitPrice: number
  discountRate: number
  lineAmount: number
  serialNos?: string | null
}

export interface SalesOrderDto {
  id: number
  soNo: string
  soType: string
  customerId: number
  warehouseId: number
  status: string
  salesmanId?: number | null
  grossAmount: number
  discountAmount: number
  totalAmount: number
  remark?: string | null
  settlementId?: number | null
  items: SoItemDto[]
}

// ===== 阶段4：硬规则 =====

export interface InspectionDimensionItem {
  name: string
  status: 'normal' | 'damaged' | 'pending'
  note?: string
}

export interface InspectionDto {
  id?: number | null
  woId: number
  exteriorJson?: string | null
  interiorJson?: string | null
  functionJson?: string | null
  safetyJson?: string | null
  photoCount: number
  damageCloseupCount: number
  belongingsJson?: string | null
  fuelLevel?: string | null
  customerStatement?: string | null
  completed: boolean
  poaSigned: boolean
  poaSignType?: string | null
  poaSigner?: string | null
  poaSignature?: string | null
  poaScanUrl?: string | null
  poaSignedAt?: string | null
}

export interface InspectionInput {
  exteriorJson: string
  interiorJson: string
  functionJson: string
  safetyJson: string
  photos: string[]
  damageCloseupCount: number
  belongingsJson?: string | null
  fuelLevel: string
  customerStatement: string
}

export interface PoaInput {
  signType: string
  signer: string
  signature?: string | null
  scanUrl?: string | null
}

export interface QcRecordDto {
  id: number
  woId: number
  checkType: string
  checkerId: number
  result: string
  failReason?: string | null
  photos?: string | null
  roadTest: boolean
  createdAt: string
}

export interface QcAddResultDto {
  record: QcRecordDto
  reworkWoId?: number | null
  reworkWoNo?: string | null
}

export interface VoidCheckDto {
  woId: number
  canVoid: boolean
  blockers: string[]
}

export interface VoidResultDto {
  woId: number
  status: string
  voidReason?: string | null
}

export interface QuotationVersionDto {
  id: number
  quotationId: number
  versionNo: number
  status: string
  snapshotJson: string
  createdAt: string
}

export interface WarehouseStockOption {
  warehouseId: number
  warehouseName: string
  available: number
}

export interface PartOptionRow {
  id: number
  partNo: string
  name: string
  brand?: string | null
  spec?: string | null
  unit: string
  qualityGrade: string
  retailPrice?: number | null
  stockQty: number
}

export interface LockCheckLineDto {
  partId?: number | null
  itemName: string
  qty: number
  available: number
  ok: boolean
  transferOptions: WarehouseStockOption[]
  substitutes: PartOptionRow[]
  urgentPurchaseHint?: string | null
}

export interface LockCheckDto {
  quotationId: number
  allOk: boolean
  lines: LockCheckLineDto[]
  summary: string
}

export interface SettlementTaxLineDto {
  id: number
  settlementId: number
  taxCategory: string
  taxName: string
  taxRate: number
  amountExclTax: number
  taxAmount: number
  totalAmount: number
}

export interface RedflushDto {
  id: number
  redNo: string
  settlementId: number
  reason: string
  amount: number
  operatorId: number
  approverId?: number | null
  approvalId?: number | null
  createdAt: string
}

export interface PaySummaryRow {
  payMethod: string
  amount: number
  count: number
}

export interface DailyClosePreviewDto {
  closeDate: string
  shiftName: string
  summary: PaySummaryRow[]
  receivableTotal: number
  cashExpected: number
  alreadyClosed: boolean
}

export interface DailyCloseDto {
  id: number
  closeNo: string
  closeDate: string
  shiftName: string
  cashierId: number
  summary: PaySummaryRow[]
  receivableTotal: number
  cashExpected: number
  cashCounted: number
  cashDiff: number
  diffReason?: string | null
  signerName?: string | null
  signatureData?: string | null
  status: string
  createdAt: string
}

export interface RequisitionItemDto {
  id: number
  partId: number
  partNo?: string | null
  partName?: string | null
  unit?: string | null
  qty: number
  remark?: string | null
}

export interface PartPriceHistoryRow {
  partId: number
  partName: string
  lastPrice?: number | null
  minPrice?: number | null
  maxPrice?: number | null
  orderCount: number
}

export interface RequisitionDto {
  id: number
  reqNo: string
  requesterId: number
  source: string
  woId?: number | null
  reason?: string | null
  status: string
  approvalId?: number | null
  poId?: number | null
  poNo?: string | null
  createdAt: string
  items: RequisitionItemDto[]
  priceHistory?: PartPriceHistoryRow[] | null
}

export interface ReceiptItemDto {
  id: number
  poItemId: number
  partId: number
  partName?: string | null
  qty: number
  unitPrice: number
  taxRate: number
  batchNo?: string | null
}

export interface ReceiptDto {
  id: number
  receiptNo: string
  poId: number
  poNo?: string | null
  warehouseId: number
  warehouseName?: string | null
  inspectorId: number
  status: string
  remark?: string | null
  createdAt: string
  items: ReceiptItemDto[]
}

export interface InboundItemDto {
  id: number
  receiptItemId: number
  poItemId: number
  partId: number
  partName?: string | null
  qty: number
  unitPriceExTax: number
  taxRate: number
  amountExTax: number
  taxAmount: number
  freightAlloc: number
  otherAlloc: number
  unitCost: number
  totalCost: number
  batchNo?: string | null
}

export interface InboundDto {
  id: number
  inboundNo: string
  receiptId: number
  poId: number
  warehouseId: number
  warehouseName?: string | null
  freightCost: number
  otherCost: number
  allocationMethod: string
  totalCost: number
  createdAt: string
  items: InboundItemDto[]
}

export interface InvoiceDto {
  id: number
  invoiceNo: string
  poId: number
  supplierId: number
  invoiceDate: string
  amountExTax: number
  taxAmount: number
  totalAmount: number
  remark?: string | null
  createdAt: string
  payableId?: number | null
  payableNo?: string | null
}

export interface PayableDto {
  id: number
  payableNo: string
  poId: number
  supplierId: number
  invoiceId?: number | null
  invoiceNo?: string | null
  amount: number
  paidAmount: number
  status: string
  createdAt: string
  poNo?: string | null
  supplierName?: string | null
}

export interface PaymentDto {
  id: number
  paymentNo: string
  payableId: number
  poId: number
  amount: number
  payMethod: string
  paidAt: string
  operatorId?: number | null
  remark?: string | null
  createdAt: string
}

export interface PurchaseReturnItemDto {
  id: number
  inboundItemId: number
  partId: number
  partName?: string | null
  qty: number
  unitCost: number
  amount: number
  batchNo?: string | null
}

export interface PurchaseReturnDto {
  id: number
  returnNo: string
  poId?: number | null
  inboundId: number
  receiptId?: number | null
  supplierId: number
  warehouseId: number
  warehouseName?: string | null
  reason: string
  totalAmount: number
  operatorId?: number | null
  createdAt: string
  items: PurchaseReturnItemDto[]
}

export interface SalesReturnItemDto {
  id: number
  soItemId?: number | null
  partId?: number | null
  partName?: string | null
  qty: number
  refundAmount: number
  resellable: boolean
  costPrice: number
  serialNos?: string | null
}

export interface SalesReturnDto {
  id: number
  returnNo: string
  soId?: number | null
  soNo?: string | null
  reason: string
  status: string
  approverId?: number | null
  noSource: boolean
  remark?: string | null
  refundAmount: number
  approvalId?: number | null
  createdAt: string
  items: SalesReturnItemDto[]
}

export interface BatchDto {
  id: number
  warehouseId: number
  warehouseName?: string | null
  partId: number
  partNo: string
  partName: string
  batchNo: string
  qty: number
  costPrice: number
  productionDate?: string | null
  expireDate?: string | null
}

export interface StockTransferItemDto {
  id: number
  partId: number
  partNo: string
  partName: string
  batchNo?: string | null
  qty: number
  costPrice: number
  amount: number
}

export interface StockTransferDto {
  id: number
  transferNo: string
  fromWarehouseId: number
  fromWarehouseName?: string | null
  toWarehouseId: number
  toWarehouseName?: string | null
  fromStoreId: number
  toStoreId: number
  nature: string
  status: string
  applicantId: number
  approverId?: number | null
  approvalId?: number | null
  inTransitAt?: string | null
  inboundAt?: string | null
  remark?: string | null
  createdAt: string
  items: StockTransferItemDto[]
}

export interface InternalSettlementDto {
  id: number
  settleNo: string
  transferId: number
  fromStoreId: number
  toStoreId: number
  period: string
  amount: number
  status: string
  fromSignedBy?: number | null
  fromSignedAt?: string | null
  toSignedBy?: number | null
  toSignedAt?: string | null
  remark?: string | null
  createdAt: string
}

export interface WarehouseStoreOption {
  id: number
  name: string
  warehouseCode: string
  storeId: number
  storeName?: string | null
  isDefault: boolean
}

export interface StocktakeItemDto {
  id: number
  partId: number
  partNo: string
  partName: string
  batchNo?: string | null
  bookQty: number
  actualQty?: number | null
  diffQty: number
  reasonCategory?: string | null
  reason?: string | null
  costPrice: number
}

export interface StocktakeDto {
  id: number
  stocktakeNo: string
  stocktakeType: string
  warehouseId: number
  warehouseName: string
  status: string
  frozen: boolean
  remark?: string | null
  approvalId?: number | null
  finishedAt?: string | null
  createdAt: string
  items: StocktakeItemDto[]
}

export interface ApprovalCcDto {
  id: number
  approvalId: number
  userId: number
  userName?: string | null
  readAt?: string | null
}

export interface AuditLogRow {
  id: number
  bizType: string
  bizId: number
  bizNo?: string | null
  action: string
  summary: string
  beforeJson?: string | null
  afterJson?: string | null
  operatorId?: number | null
  operatorName?: string | null
  createdAt: string
}

export interface CommissionRecordRow {
  id: number
  settlementId: number
  settlementNo: string
  sourceType: string
  sourceId: number
  sourceNo: string
  sourceItemId: number
  userId: number
  userName: string
  roleCode?: string | null
  commissionType: string
  ruleId?: number | null
  ruleName: string
  baseAmount: number
  calcMode: string
  rate: number
  commissionAmount: number
  status: string
  settleDate: string
  confirmedAt?: string | null
  confirmedBy?: number | null
  paidAt?: string | null
  paidBy?: number | null
  reversedAt?: string | null
  reversedBy?: number | null
  reverseReason?: string | null
  remark?: string | null
  createdAt: string
}

export interface CommissionSummaryRow {
  userId: number
  userName: string
  recordCount: number
  baseTotal: number
  pendingAmount: number
  confirmedAmount: number
  paidAmount: number
  reversedAmount: number
  activeAmount: number
}

export interface CommissionRuleRow {
  id: number
  ruleName: string
  commissionType: string
  targetRole?: string | null
  targetUserId?: number | null
  targetUserName?: string | null
  calcMode: string
  rate: number
  effectiveFrom: string
  isActive: boolean
  remark?: string | null
  createdAt: string
  updatedAt: string
}

export interface CommissionRuleInput {
  ruleName: string
  commissionType: string
  targetRole?: string | null
  targetUserId?: number | null
  calcMode: string
  rate: number
  effectiveFrom?: string | null
  isActive?: boolean
  remark?: string | null
}
