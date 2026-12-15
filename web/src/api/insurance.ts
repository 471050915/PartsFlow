import http from './http'
import type {
  InsurerAgreement,
  InsurerOption,
  InsurerPriceRow,
  InsuranceClaimRow,
  Paged,
} from './types'

export const listInsurers = () => http.get<never, InsurerOption[]>('/insurers')

export const listClaims = (params: {
  status?: string
  keyword?: string
  page?: number
  size?: number
}) => http.get<never, Paged<InsuranceClaimRow>>('/insurance/claims', { params })

export const registerClaim = (
  woId: number,
  data: {
    insurerId: number
    claimNo: string
    lossAssessAmount?: number | null
    lossOverBearer?: string | null
    salvageAmount?: number | null
    salvageNote?: string | null
    operatorId: number
  },
) =>
  http.post<never, {
    woId: number
    woNo: string
    status: string
    lossAssessAmount?: number | null
    lossVarianceRate?: number | null
    lossOverBearer?: string | null
  }>(`/work-orders/${woId}/insurance-claims`, data)

export const getAgreement = (insurerId: number, carLevel?: string) =>
  http.get<never, InsurerAgreement>(`/insurers/${insurerId}/agreement`, {
    params: { carLevel },
  })

export const listInsurerPrices = (insurerId?: number) =>
  http.get<never, InsurerPriceRow[]>('/insurer-prices', {
    params: insurerId ? { insurerId } : undefined,
  })

export interface SaveInsurerPriceInput {
  insurerId: number
  carLevel: string
  feeType: string
  priceValue: number
  effectiveFrom: string
  effectiveTo?: string | null
}

export const createInsurerPrice = (data: SaveInsurerPriceInput) =>
  http.post('/insurer-prices', data)

export const updateInsurerPrice = (id: number, data: SaveInsurerPriceInput) =>
  http.put(`/insurer-prices/${id}`, data)

export const deleteInsurerPrice = (id: number) =>
  http.delete(`/insurer-prices/${id}`)
