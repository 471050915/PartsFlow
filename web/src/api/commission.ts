import http from './http'
import type {
  CommissionRecordRow,
  CommissionRuleInput,
  CommissionRuleRow,
  CommissionSummaryRow,
  Paged,
} from './types'

export interface CommissionQuery {
  from?: string
  to?: string
  userId?: number
  status?: string
  sourceType?: string
  commissionType?: string
  keyword?: string
  page?: number
  size?: number
}

export interface CommissionBatchResult {
  updated: number
  totalAmount: number
  ids: number[]
}

export const listCommissions = (params: CommissionQuery) =>
  http.get<never, Paged<CommissionRecordRow>>('/commissions', { params })

export const listMyCommissions = (params: CommissionQuery) =>
  http.get<never, Paged<CommissionRecordRow>>('/commissions/my', { params })

export const commissionSummary = (
  params: Omit<CommissionQuery, 'page' | 'size' | 'status'>,
) => http.get<never, CommissionSummaryRow[]>('/commissions/summary', { params })

export const myCommissionSummary = (
  params: Omit<CommissionQuery, 'page' | 'size' | 'status' | 'userId'>,
) => http.get<never, CommissionSummaryRow[]>('/commissions/my-summary', { params })

export const confirmCommissions = (ids: number[]) =>
  http.post<never, CommissionBatchResult>('/commissions/confirm', { ids })

export const payCommissions = (ids: number[]) =>
  http.post<never, CommissionBatchResult>('/commissions/pay', { ids })

export const listCommissionRules = (
  params: { includeInactive?: boolean; commissionType?: string } = {},
) => http.get<never, CommissionRuleRow[]>('/commission-rules', { params })

export const createCommissionRule = (data: CommissionRuleInput) =>
  http.post<never, CommissionRuleRow>('/commission-rules', data)

export const updateCommissionRule = (id: number, data: CommissionRuleInput) =>
  http.put<never, CommissionRuleRow>(`/commission-rules/${id}`, data)

export const disableCommissionRule = (id: number) =>
  http.delete<never, { id: number; isActive: boolean }>(`/commission-rules/${id}`)

export const submitCommissionRuleRequest = (data: {
  action: 'create' | 'update'
  ruleId?: number | null
  rule: CommissionRuleInput
  reason: string
}) =>
  http.post<never, { approvalId: number; summary: string; status: string }>(
    '/commission-rules/requests',
    data,
  )
