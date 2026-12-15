import http from './http'
import type { CustomerDetail, CustomerRow, EmployeeStoreRow, MasterStoreOptionRow, PartRow, Paged, ServiceItemRow, ServiceItemStorePriceRow, SupplierRow, UserOption, VehicleRow, WarehouseRow } from './types'

export const searchParts = (keyword?: string, page = 1, size = 15) =>
  http.get<never, Paged<PartRow>>('/parts', { params: { keyword, page, size } })

export const searchCustomers = (keyword?: string, page = 1, size = 15) =>
  http.get<never, Paged<CustomerRow>>('/customers', { params: { keyword, page, size } })

export const getCustomer = (id: number) => http.get<never, CustomerDetail>(`/customers/${id}`)

export const createCustomer = (data: {
  name: string
  phone: string
  custType?: string
  creditLimit?: number
}) => http.post<never, CustomerRow>('/customers', data)

export const searchVehicles = (params: {
  customerId?: number
  keyword?: string
  page?: number
  size?: number
}) => http.get<never, Paged<VehicleRow>>('/vehicles', { params })

export const getVehicle = (id: number) => http.get<never, VehicleRow>(`/vehicles/${id}`)

export const createVehicle = (data: {
  customerId: number
  plateNo: string
  brand?: string
  series?: string
  modelYear?: string
  vin?: string
  carType?: string
  carLevel?: string
}) => http.post<never, VehicleRow>('/vehicles', data)

export const listUsers = (role?: string) =>
  http.get<never, UserOption[]>('/users', { params: { role } })

// ===== 基础资料维护 =====

export interface SaveSupplierInput {
  name: string
  creditCode?: string
  contact?: string
  phone?: string
  addr?: string
  settleType?: string
  creditPeriodDays?: number
  remark?: string
}

export const listSuppliers = (params: { keyword?: string; page?: number; size?: number }) =>
  http.get<never, Paged<SupplierRow>>('/suppliers', { params })

export const createSupplier = (data: SaveSupplierInput) =>
  http.post<never, SupplierRow>('/suppliers', data)

export const updateSupplier = (id: number, data: SaveSupplierInput) =>
  http.put<never, SupplierRow>(`/suppliers/${id}`, data)

export interface SaveWarehouseInput {
  warehouseCode?: string
  name: string
  addr?: string
  isDefault?: boolean
  status?: boolean
}

export const listWarehouses = () => http.get<never, WarehouseRow[]>('/warehouses')

export const createWarehouse = (data: SaveWarehouseInput) =>
  http.post<never, WarehouseRow>('/warehouses', data)

export const updateWarehouse = (id: number, data: SaveWarehouseInput) =>
  http.put<never, WarehouseRow>(`/warehouses/${id}`, data)

export interface SaveServiceItemInput {
  itemCode?: string
  name: string
  stdHours?: number
  hourPrice?: number
  needQc?: boolean
}

export const listServiceItems = (params: { keyword?: string; page?: number; size?: number }) =>
  http.get<never, Paged<ServiceItemRow>>('/service-items', { params })

export const createServiceItem = (data: SaveServiceItemInput) =>
  http.post<never, ServiceItemRow>('/service-items', data)

export const updateServiceItem = (id: number, data: SaveServiceItemInput) =>
  http.put<never, ServiceItemRow>(`/service-items/${id}`, data)

// ===== 服务项目门店工时价 =====

export const listServiceItemStorePrices = (serviceItemId: number) =>
  http.get<never, ServiceItemStorePriceRow[]>(`/service-items/${serviceItemId}/store-prices`)

export const setServiceItemStorePrice = (serviceItemId: number, storeId: number, hourPrice: number) =>
  http.put<never, ServiceItemStorePriceRow>(
    `/service-items/${serviceItemId}/store-prices/${storeId}`,
    { hourPrice },
  )

export const deleteServiceItemStorePrice = (id: number) =>
  http.delete<never, { deleted: boolean }>(`/service-item-store-prices/${id}`)

// ===== 门店选项 / 员工主属门店 =====

export const listMasterStores = () => http.get<never, MasterStoreOptionRow[]>('/master/stores')

export const listEmployees = () => http.get<never, EmployeeStoreRow[]>('/employees')

export const updateEmployeeStores = (
  userId: number,
  data: { primaryStoreId: number; stores: { storeId: number; accessLevel?: string }[] },
) => http.put<never, EmployeeStoreRow>(`/employees/${userId}/stores`, data)

export interface SavePartInput {
  partNo: string
  name: string
  pinyinCode?: string
  brand?: string
  qualityGrade?: string
  spec?: string
  unit?: string
  barcode?: string
  purchasePrice?: number | null
  retailPrice?: number | null
  wholesalePrice?: number | null
  memberPrice?: number | null
  stockLower?: number | null
  stockUpper?: number | null
  serialManaged?: boolean
  isActive?: boolean
}

export const createPart = (data: SavePartInput) => http.post<never, PartRow>('/parts', data)

export const updatePart = (id: number, data: SavePartInput) =>
  http.put<never, PartRow>(`/parts/${id}`, data)

export const updateCustomer = (id: number, data: {
  name: string
  phone: string
  custType?: string
  idCardNo?: string
  addr?: string
  creditLimit?: number
  tags?: string
  remark?: string
}) => http.put<never, CustomerRow>(`/customers/${id}`, data)

export const updateVehicle = (id: number, data: {
  plateNo: string
  brand?: string
  series?: string
  modelYear?: string
  vin?: string
  engineNo?: string
  displacement?: string
  carType?: string
  carLevel?: string
  remark?: string
}) => http.put<never, VehicleRow>(`/vehicles/${id}`, data)
