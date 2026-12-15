import http from './http'
import type {
  ApprovalDto,
  Paged,
  SalesOrderDto,
  SalesOrderListRow,
  SalesReturnDto,
  SettlementDetail,
} from './types'

export interface CreateSoItemInput {
  partId: number
  qty: number
  unitPrice: number
  oeNo?: string
  qualityGrade?: string
  discountRate?: number
  serialNos?: string[]
}

export interface CreateSoInput {
  soType: string
  customerId: number
  warehouseId: number
  salesmanId?: number | null
  discountAmount?: number
  remark?: string
  items: CreateSoItemInput[]
}

export const listSalesOrders = (params: {
  status?: string
  keyword?: string
  page?: number
  size?: number
}) => http.get<never, Paged<SalesOrderListRow>>('/sales-orders', { params })

export const getSalesOrder = (id: number) =>
  http.get<never, SalesOrderDto>(`/sales-orders/${id}`)

export const createSalesOrder = (data: CreateSoInput) =>
  http.post<never, SalesOrderDto>('/sales-orders', data)

export const confirmSalesOrder = (id: number) =>
  http.post<never, SalesOrderDto>(`/sales-orders/${id}/confirm`)

export const shipSalesOrder = (id: number, data: { operatorId: number }) =>
  http.post<never, { soNo: string; status: string; moves: unknown[] }>(
    `/sales-orders/${id}/ship`,
    data,
  )

export const createSettlementFromSo = (id: number, data: { operatorId: number }) =>
  http.post<never, SettlementDetail>(`/sales-orders/${id}/settlement`, data)

// ===== 阶段4：销售退货 =====

export const listSalesReturns = () =>
  http.get<never, SalesReturnDto[]>('/sales-returns')

export const getSalesReturn = (id: number) =>
  http.get<never, SalesReturnDto>(`/sales-returns/${id}`)

export const createSalesReturn = (data: {
  soId: number
  reason: string
  remark?: string | null
  operatorId: number
  items: {
    soItemId: number
    qty: number
    resellable: boolean
    serialNos?: string[] | null
    batchNo?: string | null
  }[]
}) => http.post<never, SalesReturnDto>('/sales-returns', data)

export const requestNoSourceReturn = (data: {
  reason: string
  remark?: string | null
  warehouseId?: number | null
  operatorId: number
  items: {
    partId: number
    qty: number
    unitPrice: number
    resellable: boolean
    batchNo?: string | null
    serialNos?: string[] | null
  }[]
}) => http.post<never, ApprovalDto>('/sales-returns/no-source-requests', data)

export const createNoSourceReturn = (
  approvalId: number,
  data: {
    reason: string
    remark?: string | null
    warehouseId?: number | null
    operatorId: number
    items: {
      partId: number
      qty: number
      unitPrice: number
      resellable: boolean
      batchNo?: string | null
      serialNos?: string[] | null
    }[]
  },
) => http.post<never, SalesReturnDto>(`/sales-returns/no-source`, data, { params: { approvalId } })

export const refundSalesReturn = (id: number, data: { operatorId: number }) =>
  http.post<never, SalesReturnDto>(`/sales-returns/${id}/refund`, data)
