import http from './http'
import type {
  InspectionDto,
  InspectionInput,
  PoaInput,
  QcAddResultDto,
  QcRecordDto,
  Paged,
  SubmitResult,
  VoidCheckDto,
  VoidResultDto,
  WorkOrderDetail,
  WorkOrderListRow,
} from './types'

export const listWorkOrders = (params: {
  status?: string
  keyword?: string
  page?: number
  size?: number
}) => http.get<never, Paged<WorkOrderListRow>>('/work-orders', { params })

export const getWorkOrder = (id: number) =>
  http.get<never, WorkOrderDetail>(`/work-orders/${id}`)

export const createIntake = (data: {
  customerId: number
  vehicleId: number
  intakeMileage: number
  faultDesc?: string
  woType?: string
  source?: string
  operatorId: number
}) => http.post<never, { id: number }>('/work-orders', data)

export const transition = (
  id: number,
  data: { to: string; action: string; operatorId: number; remark?: string },
) => http.post(`/work-orders/${id}/transition`, data)

export const addItem = (
  id: number,
  data: {
    itemType: string
    refId?: number | null
    itemName: string
    qty: number
    unitPrice: number
    operatorId: number
    qualityGrade?: string
    discountRate?: number
    techId?: number | null
  },
) => http.post(`/work-orders/${id}/items`, data)

export const addOnItem = (
  id: number,
  data: {
    itemType: string
    refId?: number | null
    itemName: string
    qty: number
    unitPrice: number
    operatorId: number
    qualityGrade?: string
  },
) => http.post(`/work-orders/${id}/add-on-items`, data)

export const confirmAddOn = (
  id: number,
  itemId: number,
  data: { evidence: string; operatorId: number },
) => http.post(`/work-orders/${id}/items/${itemId}/confirm`, data)

export const issueMaterials = (
  id: number,
  data: { itemId: number; qty: number; operatorId: number; serialNo?: string },
) => http.post(`/work-orders/${id}/issue-materials`, data)

export const returnMaterials = (
  id: number,
  data: { itemId: number; qty: number; operatorId: number; serialNo?: string },
) => http.post(`/work-orders/${id}/return-materials`, data)

export const submitDiscount = (
  id: number,
  data: { discountAmount: number; reason: string; operatorId: number },
) => http.post<never, SubmitResult>(`/work-orders/${id}/discounts`, data)

// ===== 阶段4：环检 / 委托书 / 三级质检 / 作废 =====

export const getInspection = (id: number) =>
  http.get<never, InspectionDto | null>(`/work-orders/${id}/inspections`)

export const saveInspection = (id: number, data: InspectionInput) =>
  http.post<never, InspectionDto>(`/work-orders/${id}/inspections`, data)

export const signPoa = (id: number, data: PoaInput) =>
  http.post<never, InspectionDto>(`/work-orders/${id}/poa`, data)

export const listQc = (id: number) =>
  http.get<never, QcRecordDto[]>(`/work-orders/${id}/qc`)

export const addQc = (
  id: number,
  data: {
    checkType: string
    checkerId: number
    result: string
    failReason?: string
    photos?: string
    roadTest?: boolean
  },
) => http.post<never, QcAddResultDto>(`/work-orders/${id}/qc`, data)

export const getVoidCheck = (id: number) =>
  http.get<never, VoidCheckDto>(`/work-orders/${id}/void-check`)

export const voidWorkOrder = (id: number, data: { reason: string; operatorId?: number }) =>
  http.post<never, VoidResultDto>(`/work-orders/${id}/void`, data)
