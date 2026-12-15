import http from './http'
import type {
  ApprovalDto,
  CardDetail,
  CardListRow,
  CardSellResult,
  CardTemplateRow,
  Paged,
  SubmitResult,
} from './types'

export const listCardTemplates = (includeInactive = false) =>
  http.get<never, CardTemplateRow[]>('/card-templates', { params: { includeInactive } })

export interface SaveCardTemplateItem {
  serviceItemId: number
  times?: number | null
  timesCost?: number
  materialSpec?: string
}

export interface SaveCardTemplateInput {
  templateCode: string
  name: string
  cardType: string
  salePrice: number
  validMonths?: number
  totalTimes?: number | null
  dailyLimit?: number
  giftAmount?: number
  discountRate?: number
  refundRule?: string
  transferable?: boolean
  multiVehicle?: boolean
  maxVehicles?: number
  expireRemindDays?: number
  graceDays?: number
  extendFee?: number
  extendLimit?: number
  crossStore?: boolean
  salesCommission?: number
  status?: boolean
  items?: SaveCardTemplateItem[]
}

export const createCardTemplate = (data: SaveCardTemplateInput) =>
  http.post<never, CardTemplateRow>('/card-templates', data)

export const updateCardTemplate = (id: number, data: SaveCardTemplateInput) =>
  http.put<never, CardTemplateRow>(`/card-templates/${id}`, data)

export const listCards = (params: {
  status?: string
  keyword?: string
  page?: number
  size?: number
}) => http.get<never, Paged<CardListRow>>('/cards', { params })

export const getCard = (cardNo: string) => http.get<never, CardDetail>(`/cards/${cardNo}`)

export const sellCard = (data: {
  templateId: number
  customerId: number
  vehicleId?: number | null
  operatorId: number
}) => http.post<never, CardSellResult>('/cards/sell', data)

export const rechargeCard = (
  cardNo: string,
  data: { amount: number; gift?: number; operatorId: number },
) => http.post<never, CardSellResult>(`/cards/${cardNo}/recharge`, data)

export const submitCardRefund = (
  cardNo: string,
  data: { reason: string; operatorId: number },
) => http.post<never, ApprovalDto>(`/cards/${cardNo}/refund-requests`, data)

export const submitStockAdjust = (data: {
  partId: number
  warehouseId?: number | null
  newQty: number
  reason: string
  operatorId: number
}) => http.post<never, ApprovalDto>('/stock-adjustments', data)

export type { SubmitResult }
