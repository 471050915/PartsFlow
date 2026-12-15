import http from './http'
import type { Paged, PartPricePolicyRow } from './types'

export interface PartArchiveQuery {
  keyword?: string
  categoryId?: number | null
  brand?: string
  qualityGrade?: string
  fitmentBrand?: string
  fitmentSeries?: string
  fitmentYear?: number | null
  engineSpec?: string
  supplierId?: number | null
  stockScope?: string
  includeInactive?: boolean
  page?: number
  size?: number
}

export interface PartArchiveRow {
  id: number
  partNo: string
  name: string
  alias?: string | null
  familyId?: number | null
  familyName?: string | null
  categoryId?: number | null
  categoryName?: string | null
  categoryPath?: string | null
  pinyinCode?: string | null
  brand?: string | null
  qualityGrade: string
  spec?: string | null
  origin?: string | null
  unit: string
  purchaseUnit?: string | null
  conversionRate: number
  minSaleUnit?: string | null
  barcode?: string | null
  purchasePrice?: number | null
  retailPrice?: number | null
  wholesalePrice?: number | null
  memberPrice?: number | null
  minSalePrice?: number | null
  stockLower: number
  stockUpper: number
  stockQty: number
  serialManaged: boolean
  batchManaged?: boolean
  shelfLifeMonths?: number | null
  warrantyMonth?: number | null
  warrantyKm?: number | null
  fitmentUniversal: boolean
  isActive: boolean
  remark?: string | null
  mainImageUrl?: string | null
  imageCount: number
  codeCount: number
  codeSummary?: string | null
  fitmentSummary?: string | null
  supplierCount: number
}

export interface PartCodeRow {
  id: number
  code: string
  codeType: string
  note?: string | null
}

export interface PartFitmentRow {
  id: number
  brand?: string | null
  series?: string | null
  yearFrom?: number | null
  yearTo?: number | null
  engineSpec?: string | null
  config?: string | null
  note?: string | null
}

export interface PartSupplierRow {
  id: number
  supplierId: number
  supplierName: string
  supplierPartNo?: string | null
  supplyPrice?: number | null
  taxIncluded: boolean
  leadDays?: number | null
  moq?: number | null
  isPrimary: boolean
  remark?: string | null
}

export interface PartImageRow {
  id: number
  url: string
  fileName?: string | null
  isMain: boolean
  sortOrder: number
}

export interface PartStockRow {
  warehouseId: number
  warehouseName: string
  qty: number
  lockedQty: number
  available: number
  costAmount?: number | null
  avgCost?: number | null
}

export interface PartArchiveDetail {
  part: PartArchiveRow
  codes: PartCodeRow[]
  fitments: PartFitmentRow[]
  suppliers: PartSupplierRow[]
  images: PartImageRow[]
  stocks: PartStockRow[]
  pricePolicies: PartPricePolicyRow[]
}

export interface SavePartPricePolicyInput {
  storeId: number
  effectiveFrom: string
  retailPrice?: number | null
  wholesalePrice?: number | null
  memberPrice?: number | null
  minSalePrice?: number | null
  isActive?: boolean
  remark?: string
}

export const listPartPricePolicies = (partId: number) =>
  http.get<never, PartPricePolicyRow[]>(`/parts/${partId}/price-policies`)

export const createPartPricePolicy = (partId: number, data: SavePartPricePolicyInput) =>
  http.post<never, PartPricePolicyRow>(`/parts/${partId}/price-policies`, data)

export const updatePartPricePolicy = (id: number, data: SavePartPricePolicyInput) =>
  http.put<never, PartPricePolicyRow>(`/price-policies/${id}`, data)

export const deletePartPricePolicy = (id: number) =>
  http.delete<never, { deleted: boolean }>(`/price-policies/${id}`)

export interface PartCategoryRow {
  id: number
  parentId?: number | null
  code: string
  name: string
  level: number
  sort: number
  isActive: boolean
}

export interface SupplierOption {
  id: number
  name: string
}

export interface SavePartCodeInput {
  code: string
  codeType?: string
  note?: string
}

export interface SavePartFitmentInput {
  brand?: string
  series?: string
  yearFrom?: number | null
  yearTo?: number | null
  engineSpec?: string
  config?: string
  note?: string
}

export interface SavePartSupplierInput {
  supplierId: number | null
  supplierPartNo?: string
  supplyPrice?: number | null
  taxIncluded?: boolean
  leadDays?: number | null
  moq?: number | null
  isPrimary?: boolean
  remark?: string
}

export interface SavePartArchiveInput {
  partNo?: string
  name: string
  alias?: string
  familyName?: string
  categoryId?: number | null
  pinyinCode?: string
  brand?: string
  qualityGrade?: string
  spec?: string
  origin?: string
  unit?: string
  purchaseUnit?: string
  conversionRate?: number
  minSaleUnit?: string
  barcode?: string
  purchasePrice?: number | null
  retailPrice?: number | null
  wholesalePrice?: number | null
  memberPrice?: number | null
  stockLower?: number
  stockUpper?: number
  serialManaged?: boolean
  batchManaged?: boolean
  shelfLifeMonths?: number | null
  warrantyMonth?: number | null
  warrantyKm?: number | null
  fitmentUniversal?: boolean
  isActive?: boolean
  remark?: string
  codes?: SavePartCodeInput[]
  fitments?: SavePartFitmentInput[]
  suppliers?: SavePartSupplierInput[]
}

export interface PartImportErrorRow {
  row: number
  partNo?: string | null
  message: string
}

export interface PartImportResult {
  total: number
  success: number
  failed: number
  errors: PartImportErrorRow[]
}

export const queryPartArchive = (params: PartArchiveQuery) =>
  http.get<never, Paged<PartArchiveRow>>('/part-archive', { params })

export const getPartArchive = (id: number) =>
  http.get<never, PartArchiveDetail>(`/parts/${id}`)

export const createPartArchive = (data: SavePartArchiveInput) =>
  http.post<never, PartArchiveDetail>('/parts', data)

export const updatePartArchive = (id: number, data: SavePartArchiveInput) =>
  http.put<never, PartArchiveDetail>(`/parts/${id}`, data)

export const listPartBrands = () => http.get<never, string[]>('/part-brands')

export const listPartSupplierOptions = () =>
  http.get<never, SupplierOption[]>('/part-supplier-options')

export const listPartCategories = (includeInactive = true) =>
  http.get<never, PartCategoryRow[]>('/part-categories', { params: { includeInactive } })

export interface SavePartCategoryInput {
  code?: string
  name: string
  parentId?: number | null
  sort?: number
  isActive?: boolean
}

export const createPartCategory = (data: SavePartCategoryInput) =>
  http.post<never, PartCategoryRow>('/part-categories', data)

export const updatePartCategory = (id: number, data: SavePartCategoryInput) =>
  http.put<never, PartCategoryRow>(`/part-categories/${id}`, data)

export const uploadPartImage = (partId: number, file: File, setMain: boolean) => {
  const form = new FormData()
  form.append('file', file)
  return http.post<never, PartImageRow>(`/parts/${partId}/images`, form, {
    params: { setMain },
  })
}

export const setPartMainImage = (partId: number, imageId: number) =>
  http.post<never, { ok: boolean }>(`/parts/${partId}/images/${imageId}/main`)

export const deletePartImage = (partId: number, imageId: number) =>
  http.delete<never, { deleted: boolean }>(`/parts/${partId}/images/${imageId}`)

export const exportPartArchive = (params: PartArchiveQuery) =>
  http.get<never, Blob>('/part-archive/export', { params, responseType: 'blob' })

export const downloadImportTemplate = () =>
  http.get<never, Blob>('/part-archive/import-template', { responseType: 'blob' })

export const importPartArchive = (file: File) => {
  const form = new FormData()
  form.append('file', file)
  return http.post<never, PartImportResult>('/part-archive/import', form)
}

export function saveBlob(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = filename
  link.click()
  URL.revokeObjectURL(url)
}
