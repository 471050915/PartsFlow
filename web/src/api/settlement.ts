import http from './http'
import type {
  ApprovalDto,
  DailyCloseDto,
  DailyClosePreviewDto,
  Paged,
  RedflushDto,
  SettlementDetail,
  SettlementListRow,
} from './types'

export const listSettlements = (params: {
  status?: string
  keyword?: string
  page?: number
  size?: number
}) => http.get<never, Paged<SettlementListRow>>('/settlements', { params })

export const getSettlement = (id: number) =>
  http.get<never, SettlementDetail>(`/settlements/${id}`)

export const createSettlementFromWo = (
  woId: number,
  data: { operatorId: number; deductibleAmount?: number },
) => http.post<never, SettlementDetail>(`/settlements/from-work-order/${woId}`, data)

export const pay = (
  id: number,
  data: {
    method: string
    amount: number
    cashierId: number
    cardNo?: string
    serviceItemId?: number
    forceConfirm?: boolean
  },
) => http.post<never, SettlementDetail>(`/settlements/${id}/payments`, data)

export const credit = (id: number, data: { cashierId: number; approvalId?: number }) =>
  http.post<never, SettlementDetail>(`/settlements/${id}/credit`, data)

export const submitAmountAdjust = (
  id: number,
  data: { newAmount: number; reason: string; operatorId: number },
) => http.post<never, ApprovalDto>(`/settlements/${id}/amount-adjustments`, data)

export const submitCreditApproval = (
  id: number,
  data: { reason: string; operatorId: number },
) => http.post<never, ApprovalDto>(`/settlements/${id}/credit-approvals`, data)

// ===== 阶段4：红冲 / 日结 =====

export const redFlush = (
  id: number,
  data: { reason: string; operatorId: number; approvalId?: number | null },
) => http.post<never, SettlementDetail>(`/settlements/${id}/red-flush`, data)

export const requestRedFlush = (
  id: number,
  data: { reason: string; operatorId: number },
) => http.post<never, ApprovalDto>(`/settlements/${id}/red-flush-requests`, data)

export const listRedFlushes = (settlementId?: number) =>
  http.get<never, RedflushDto[]>('/settlement-redflush', { params: { settlementId } })

export const previewDailyClose = (date: string, shift: string) =>
  http.get<never, DailyClosePreviewDto>('/daily-close/preview', { params: { date, shift } })

export const createDailyClose = (data: {
  closeDate: string
  shiftName: string
  cashCounted: number
  diffReason?: string
  signerName: string
  signatureData: string
}) => http.post<never, DailyCloseDto>('/daily-close', data)

export const listDailyCloses = () => http.get<never, DailyCloseDto[]>('/daily-close')
