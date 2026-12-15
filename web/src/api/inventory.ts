import http from './http'
import type {
  BatchDto,
  InternalSettlementDto,
  Paged,
  SerialOptionRow,
  StockListRow,
  StockTransferDto,
  StockTxnRow,
  StocktakeDto,
  WarehouseStoreOption,
} from './types'

export const listStocks = (params: {
  warehouseId?: number
  keyword?: string
  onlyInStock?: boolean
  page?: number
  size?: number
}) => http.get<never, Paged<StockListRow>>('/stocks', { params })

export const listStockTxns = (params: {
  warehouseId?: number
  txnType?: string
  keyword?: string
  from?: string
  to?: string
  page?: number
  size?: number
}) => http.get<never, Paged<StockTxnRow>>('/stock-txns', { params })

export const listStockSerials = (partId: number, warehouseId?: number) =>
  http.get<never, SerialOptionRow[]>('/stock-serials', { params: { partId, warehouseId } })

// ===== 阶段4：批次 / 调拨 / 盘点 / 内部结算 =====

export const listBatches = (params: { warehouseId?: number; partId?: number }) =>
  http.get<never, BatchDto[]>('/stock-batches', { params })

export const listTransfers = () =>
  http.get<never, StockTransferDto[]>('/stock-transfers')

export const getTransfer = (id: number) =>
  http.get<never, StockTransferDto>(`/stock-transfers/${id}`)

export const listTransferWarehouses = () =>
  http.get<never, WarehouseStoreOption[]>('/stock-transfer-warehouses')

export const createTransfer = (data: {
  fromWarehouseId: number
  toWarehouseId: number
  nature: string
  remark?: string | null
  operatorId: number
  items: { partId: number; qty: number; batchNo?: string | null }[]
}) => http.post<never, StockTransferDto>('/stock-transfers', data)

export const submitTransfer = (
  id: number,
  data: { operatorId: number; reason?: string },
) => http.post<never, StockTransferDto>(`/stock-transfers/${id}/submit`, data)

export const outboundTransfer = (id: number, data: { operatorId: number }) =>
  http.post<never, StockTransferDto>(`/stock-transfers/${id}/outbound`, data)

export const inboundTransfer = (id: number, data: { operatorId: number }) =>
  http.post<never, StockTransferDto>(`/stock-transfers/${id}/inbound`, data)

export const listInternalSettlements = () =>
  http.get<never, InternalSettlementDto[]>('/internal-settlements')

export const signInternalSettlement = (id: number) =>
  http.post<never, InternalSettlementDto>(`/internal-settlements/${id}/sign`)

export const listStocktakes = () =>
  http.get<never, StocktakeDto[]>('/stocktakes')

export const getStocktake = (id: number) =>
  http.get<never, StocktakeDto>(`/stocktakes/${id}`)

export const createStocktake = (data: {
  type: string
  warehouseId: number
  remark?: string | null
  partIds?: number[] | null
  operatorId: number
}) => http.post<never, StocktakeDto>('/stocktakes', data)

export const updateStocktakeItem = (
  id: number,
  itemId: number,
  data: { actualQty: number; reasonCategory?: string | null; reason?: string | null },
) => http.put<never, StocktakeDto>(`/stocktakes/${id}/items/${itemId}`, data)

export const submitStocktake = (id: number, data: { operatorId: number }) =>
  http.post<never, StocktakeDto>(`/stocktakes/${id}/submit`, data)
