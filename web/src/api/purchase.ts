import http from './http'
import type {
  ApprovalDto,
  InboundDto,
  InvoiceDto,
  Paged,
  PayableDto,
  PaymentDto,
  PurchaseOrderDto,
  PurchaseOrderListRow,
  PurchaseReturnDto,
  ReceiptDto,
  RequisitionDto,
} from './types'

export interface CreatePoItemInput {
  partId: number
  qty: number
  unitPrice: number
}

export interface CreatePoInput {
  supplierId: number
  warehouseId?: number | null
  buyerId?: number | null
  orderDate?: string | null
  expectedAt?: string | null
  remark?: string
  items: CreatePoItemInput[]
}

export const listPurchaseOrders = (params: {
  status?: string
  keyword?: string
  page?: number
  size?: number
}) => http.get<never, Paged<PurchaseOrderListRow>>('/purchase-orders', { params })

export const getPurchaseOrder = (id: number) =>
  http.get<never, PurchaseOrderDto>(`/purchase-orders/${id}`)

export const createPurchaseOrder = (data: CreatePoInput) =>
  http.post<never, PurchaseOrderDto>('/purchase-orders', data)

export const confirmPurchaseOrder = (id: number) =>
  http.post<never, PurchaseOrderDto>(`/purchase-orders/${id}/confirm`)

export const cancelPurchaseOrder = (id: number) =>
  http.post<never, PurchaseOrderDto>(`/purchase-orders/${id}/cancel`)

export const receivePurchaseOrder = (
  id: number,
  data: { operatorId: number; receives: { itemId: number; qty: number; serialNos?: string[] }[] },
) => http.post<never, PurchaseOrderDto>(`/purchase-orders/${id}/receive`, data)

// ===== 阶段4：采购单据链 =====

export const listRequisitions = () =>
  http.get<never, RequisitionDto[]>('/purchase-requisitions')

export const getRequisition = (id: number) =>
  http.get<never, RequisitionDto>(`/purchase-requisitions/${id}`)

export const createRequisition = (data: {
  source: string
  woId?: number | null
  reason?: string | null
  operatorId: number
  items: { partId: number; qty: number; remark?: string | null }[]
}) => http.post<never, RequisitionDto>('/purchase-requisitions', data)

export const submitRequisition = (
  id: number,
  data: { operatorId: number; reason: string },
) => http.post<never, RequisitionDto>(`/purchase-requisitions/${id}/submit`, data)

export const convertRequisition = (
  id: number,
  data: {
    supplierId: number
    operatorId: number
    warehouseId?: number | null
    orderDate?: string | null
    expectedAt?: string | null
  },
) => http.post<never, PurchaseOrderDto>(`/purchase-requisitions/${id}/convert`, data)

export const createReceipt = (data: {
  poId: number
  warehouseId?: number | null
  remark?: string | null
  operatorId: number
  items: { poItemId: number; qty: number; batchNo?: string | null }[]
}) => http.post<never, ReceiptDto>('/purchase-receipts', data)

export const getReceipt = (id: number) =>
  http.get<never, ReceiptDto>(`/purchase-receipts/${id}`)

export const inboundReceipt = (
  id: number,
  data: {
    freightCost: number
    otherCost: number
    allocationMethod: string
    serials?: { receiptItemId: number; serialNos: string[] }[]
    operatorId: number
  },
) => http.post<never, InboundDto>(`/purchase-receipts/${id}/inbound`, data)

export const getInbound = (id: number) =>
  http.get<never, InboundDto>(`/purchase-inbounds/${id}`)

export const listPoReceipts = (poId: number) =>
  http.get<never, ReceiptDto[]>(`/purchase-orders/${poId}/receipts`)

export const listPoInbounds = (poId: number) =>
  http.get<never, InboundDto[]>(`/purchase-orders/${poId}/inbounds`)

export const listPoInvoices = (poId: number) =>
  http.get<never, InvoiceDto[]>(`/purchase-orders/${poId}/invoices`)

export const createInvoice = (
  poId: number,
  data: {
    invoiceNo: string
    invoiceDate: string
    amountExTax: number
    taxAmount: number
    remark?: string
    operatorId: number
  },
) => http.post<never, InvoiceDto>(`/purchase-orders/${poId}/invoices`, data)

export const listPayables = (poId?: number) =>
  http.get<never, PayableDto[]>('/purchase-payables', { params: { poId } })

export const listPayablePayments = (payableId: number) =>
  http.get<never, PaymentDto[]>(`/purchase-payables/${payableId}/payments`)

export const payPayable = (
  payableId: number,
  data: {
    payMethod: string
    amount: number
    remark?: string
    approvalId?: number | null
    operatorId: number
  },
) => http.post<never, PayableDto>(`/purchase-payables/${payableId}/payments`, data)

export const submitMismatchApproval = (
  poId: number,
  data: { reason: string; operatorId: number },
) => http.post<never, ApprovalDto>(`/purchase-orders/${poId}/mismatch-approvals`, data)

export const listPurchaseReturns = () =>
  http.get<never, PurchaseReturnDto[]>('/purchase-returns')

export const getPurchaseReturn = (id: number) =>
  http.get<never, PurchaseReturnDto>(`/purchase-returns/${id}`)

export const createPurchaseReturn = (data: {
  inboundId: number
  reason: string
  operatorId: number
  items: {
    inboundItemId: number
    qty: number
    batchNo?: string | null
    serialNos?: string[] | null
  }[]
}) => http.post<never, PurchaseReturnDto>('/purchase-returns', data)

export const getPurchaseTolerance = () =>
  http.get<never, { tolerancePct: number }>('/sys-config/purchase-tolerance')

export const setPurchaseTolerance = (pct: number) =>
  http.put<never, { tolerancePct: number }>('/sys-config/purchase-tolerance', { pct })
