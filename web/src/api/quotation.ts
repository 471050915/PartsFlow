import http from './http'
import type {
  ApprovalDto,
  LockCheckDto,
  Paged,
  QuotationDetail,
  QuotationListRow,
  QuotationVersionDto,
} from './types'

export interface QuotationItemInput {
  itemType: string
  refId?: number | null
  itemName: string
  qty: number
  unitPrice: number
  qualityGrade?: string
  stdHours?: number | null
  discountRate?: number
  lossAssessFlag?: boolean
}

export const listQuotations = (params: {
  status?: string
  keyword?: string
  page?: number
  size?: number
}) => http.get<never, Paged<QuotationListRow>>('/quotations', { params })

export const getQuotation = (id: number) =>
  http.get<never, QuotationDetail>(`/quotations/${id}`)

export const createQuotation = (data: {
  customerId: number
  vehicleId: number
  insurerId?: number | null
  validUntil?: string
  items: QuotationItemInput[]
  woId?: number | null
}) => http.post<never, QuotationDetail>('/quotations', data)

export const updateQuotation = (id: number, items: QuotationItemInput[]) =>
  http.put<never, QuotationDetail>(`/quotations/${id}`, { items })

export const getQuotationVersions = (id: number) =>
  http.get<never, QuotationVersionDto[]>(`/quotations/${id}/versions`)

export const lockCheck = (id: number) =>
  http.get<never, LockCheckDto>(`/quotations/${id}/lock-check`)

export const releaseLocks = (id: number) =>
  http.post<never, QuotationDetail>(`/quotations/${id}/release-locks`)

export const sendQuotation = (id: number) => http.post(`/quotations/${id}/send`)

export const confirmQuotation = (id: number, evidence: string, operatorId?: number) =>
  http.post(`/quotations/${id}/confirm`, { evidence, operatorId })

export const rejectQuotation = (id: number, evidence: string) =>
  http.post(`/quotations/${id}/reject`, { evidence })

export const convertQuotation = (
  id: number,
  data: { intakeMileage: number; operatorId: number; woType?: string },
) => http.post<never, { id: number }>(`/quotations/${id}/convert`, data)

export const submitPriceApproval = (
  id: number,
  data: { reason: string; operatorId: number },
) => http.post<never, ApprovalDto>(`/quotations/${id}/price-approvals`, data)
