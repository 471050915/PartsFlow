import http from './http'
import type {
  ApprovalCcDto,
  ApprovalDto,
  AuditLogRow,
  Paged,
} from './types'

export const listPending = (bizType?: string) =>
  http.get<never, ApprovalDto[]>('/approvals/pending', { params: { bizType } })

export const listApprovals = (tab: string, bizType?: string) =>
  http.get<never, ApprovalDto[]>('/approvals', { params: { tab, bizType } })

export const getApproval = (id: number) => http.get<never, ApprovalDto>(`/approvals/${id}`)

export const listCc = (id: number) =>
  http.get<never, ApprovalCcDto[]>(`/approvals/${id}/cc`)

export const addCc = (id: number, userIds: number[], operatorId?: number) =>
  http.post<never, ApprovalCcDto[]>(`/approvals/${id}/cc`, { userIds, operatorId })

export const approve = (id: number, data: { approverId: number; comment?: string }) =>
  http.post<never, ApprovalDto>(`/approvals/${id}/approve`, data)

export const reject = (id: number, data: { approverId: number; comment: string }) =>
  http.post<never, ApprovalDto>(`/approvals/${id}/reject`, data)

export const submitPriceAdjust = (data: {
  partId: number
  retailPrice?: number | null
  minSalePrice?: number | null
  effectiveFrom?: string | null
  reason: string
  operatorId?: number
}) => http.post<never, ApprovalDto>('/price-adjustments', data)

export const submitCustomerMerge = (data: {
  sourceId: number
  targetId: number
  reason: string
  operatorId?: number
}) => http.post<never, ApprovalDto>('/customers/merge-requests', data)

export const listAuditLogs = (params: {
  bizType?: string
  keyword?: string
  from?: string
  to?: string
  page?: number
  size?: number
}) => http.get<never, Paged<AuditLogRow>>('/audit-logs', { params })
