<template>
  <div class="pf-page">
    <div class="pf-card">
      <el-tabs v-model="tab" @tab-change="onTabChange">
        <el-tab-pane v-if="canMaster" label="配件档案" name="part">
          <PartsArchivePanel />
        </el-tab-pane>

        <el-tab-pane v-if="canCustomer" label="客户档案" name="customer">
          <div class="pf-toolbar">
            <el-input
              v-model="customer.kw"
              placeholder="编号 / 姓名 / 电话"
              clearable
              style="width: 220px"
              @keyup.enter="loadCustomer(1)"
              @clear="loadCustomer(1)"
            />
            <el-button type="primary" icon="Search" @click="loadCustomer(1)">查询</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canCustomer" content="需前台/店长权限" placement="top">
              <span><el-button icon="Plus" disabled>新增客户</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openCustomer()">新增客户</el-button>
          </div>
          <PfTable
            :columns="customerCols"
            :data="customer.rows"
            :loading="customer.loading"
            :total="customer.total"
            v-model:page="customer.page"
            v-model:size="customer.size"
            storage-key="master-customers"
            @refresh="loadCustomer()"
            @row-click="(row) => canCustomer && openCustomer(row)"
          >
            <template #col:custType="{ row }">
              <StatusTag kind="custType" :value="row.custType" />
            </template>
            <template #col:creditLimit="{ row }">
              <AmountText :value="row.creditLimit" />
            </template>
          </PfTable>
        </el-tab-pane>

        <el-tab-pane v-if="canCustomer" label="车辆档案" name="vehicle">
          <div class="pf-toolbar">
            <el-input
              v-model="vehicle.kw"
              placeholder="车牌 / 品牌 / VIN"
              clearable
              style="width: 220px"
              @keyup.enter="loadVehicle(1)"
              @clear="loadVehicle(1)"
            />
            <el-button type="primary" icon="Search" @click="loadVehicle(1)">查询</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canCustomer" content="需前台/店长权限" placement="top">
              <span><el-button icon="Plus" disabled>新增车辆</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openVehicle()">新增车辆</el-button>
          </div>
          <PfTable
            :columns="vehicleCols"
            :data="vehicle.rows"
            :loading="vehicle.loading"
            :total="vehicle.total"
            v-model:page="vehicle.page"
            v-model:size="vehicle.size"
            storage-key="master-vehicles"
            @refresh="loadVehicle()"
            @row-click="(row) => canCustomer && openVehicle(row)"
          />
        </el-tab-pane>

        <el-tab-pane v-if="canMaster" label="供应商" name="supplier">
          <div class="pf-toolbar">
            <el-input
              v-model="supplier.kw"
              placeholder="编号 / 名称 / 电话"
              clearable
              style="width: 220px"
              @keyup.enter="loadSupplier(1)"
              @clear="loadSupplier(1)"
            />
            <el-button type="primary" icon="Search" @click="loadSupplier(1)">查询</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canMaster" content="需库管/店长权限" placement="top">
              <span><el-button icon="Plus" disabled>新增供应商</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openSupplier()">新增供应商</el-button>
          </div>
          <PfTable
            :columns="supplierCols"
            :data="supplier.rows"
            :loading="supplier.loading"
            :total="supplier.total"
            v-model:page="supplier.page"
            v-model:size="supplier.size"
            storage-key="master-suppliers"
            @refresh="loadSupplier()"
            @row-click="(row) => canMaster && openSupplier(row)"
          >
            <template #col:settleType="{ row }">
              <StatusTag kind="settleType" :value="row.settleType" />
            </template>
          </PfTable>
        </el-tab-pane>

        <el-tab-pane v-if="canMaster" label="仓库" name="warehouse">
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadWarehouse">刷新</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canMaster" content="需库管/店长权限" placement="top">
              <span><el-button icon="Plus" disabled>新增仓库</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openWarehouse()">新增仓库</el-button>
          </div>
          <el-table :data="warehouse.rows" v-loading="warehouse.loading" border stripe size="small">
            <el-table-column type="index" width="46" align="center" />
            <el-table-column prop="warehouseCode" label="编码" width="110" />
            <el-table-column prop="name" label="仓库名称" min-width="150" />
            <el-table-column prop="addr" label="地址" min-width="180" />
            <el-table-column label="默认仓" width="90" align="center">
              <template #default="{ row }">
                <el-tag v-if="row.isDefault" size="small" type="success">默认</el-tag>
                <span v-else class="pf-muted">—</span>
              </template>
            </el-table-column>
            <el-table-column label="状态" width="90" align="center">
              <template #default="{ row }">
                <el-tag size="small" :type="row.status ? 'success' : 'info'">{{ row.status ? '启用' : '停用' }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="操作" width="90" align="center">
              <template #default="{ row }">
                <el-button link type="primary" :disabled="!canMaster" @click="openWarehouse(row)">编辑</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <el-tab-pane v-if="canMaster" label="服务项目" name="serviceItem">
          <div class="pf-toolbar">
            <el-input
              v-model="serviceItem.kw"
              placeholder="编码 / 名称"
              clearable
              style="width: 220px"
              @keyup.enter="loadServiceItem(1)"
              @clear="loadServiceItem(1)"
            />
            <el-button type="primary" icon="Search" @click="loadServiceItem(1)">查询</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canMaster" content="需库管/店长权限" placement="top">
              <span><el-button icon="Plus" disabled>新增项目</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openServiceItem()">新增项目</el-button>
          </div>
          <PfTable
            :columns="serviceItemCols"
            :data="serviceItem.rows"
            :loading="serviceItem.loading"
            :total="serviceItem.total"
            v-model:page="serviceItem.page"
            v-model:size="serviceItem.size"
            storage-key="master-service-items"
            @refresh="loadServiceItem()"
            @row-click="(row) => canMaster && openServiceItem(row)"
          >
            <template #col:needQc="{ row }">
              <el-tag v-if="row.needQc" size="small" type="warning">需质检</el-tag>
              <span v-else class="pf-muted">—</span>
            </template>
            <template #col:hourPrice="{ row }">
              <AmountText :value="row.hourPrice" />
            </template>
            <template #col:baseHourPrice="{ row }">
              <AmountText :value="row.baseHourPrice" />
            </template>
            <template #col:actions="{ row }">
              <el-button link type="primary" @click.stop="openStorePrice(row)">门店价</el-button>
            </template>
          </PfTable>
        </el-tab-pane>

        <el-tab-pane v-if="canMasterView" label="员工门店" name="employee">
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadEmployee">刷新</el-button>
            <span class="pf-muted">主属门店决定工资归属，兼管门店决定可操作范围（可写/只读）</span>
          </div>
          <el-table :data="employee.rows" v-loading="employee.loading" border stripe size="small">
            <el-table-column prop="username" label="账号" width="110" />
            <el-table-column prop="realName" label="姓名" width="100" />
            <el-table-column prop="phone" label="电话" width="130" />
            <el-table-column prop="roleNames" label="角色" min-width="120" />
            <el-table-column label="主属门店" width="130">
              <template #default="{ row }">
                <el-tag size="small" type="success">{{ row.primaryStoreName }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="兼管门店" min-width="240">
              <template #default="{ row }">
                <template v-if="row.stores.length">
                  <el-tag
                    v-for="s in row.stores"
                    :key="s.storeId"
                    size="small"
                    :type="s.isPrimary ? 'success' : 'info'"
                    effect="plain"
                    style="margin: 0 4px 4px 0"
                  >
                    {{ s.storeName }}
                    <span v-if="!s.isPrimary">（{{ s.accessLevel === 'read' ? '只读' : '可写' }}）</span>
                  </el-tag>
                </template>
                <span v-else class="pf-muted">—</span>
              </template>
            </el-table-column>
            <el-table-column label="状态" width="80" align="center">
              <template #default="{ row }">
                <el-tag size="small" :type="row.status ? 'success' : 'info'">
                  {{ row.status ? '启用' : '停用' }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column label="操作" width="100" align="center">
              <template #default="{ row }">
                <el-button link type="primary" :disabled="!canMaster" @click="openEmployee(row)">
                  编辑门店
                </el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>
      </el-tabs>
    </div>

    <!-- 客户编辑 -->
    <el-dialog v-model="customerDialog.visible" :title="customerDialog.id ? '编辑客户' : '新增客户'" width="560px">
      <el-form :model="customerForm" label-width="90px">
        <el-form-item label="姓名" required>
          <el-input v-model="customerForm.name" />
        </el-form-item>
        <el-form-item label="电话" required>
          <el-input v-model="customerForm.phone" />
        </el-form-item>
        <el-form-item label="类型">
          <el-select v-model="customerForm.custType" style="width: 100%">
            <el-option v-for="o in custTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item label="信用额度">
          <el-input-number v-model="customerForm.creditLimit" :min="0" :precision="2" style="width: 100%" />
        </el-form-item>
        <el-form-item label="地址">
          <el-input v-model="customerForm.addr" />
        </el-form-item>
        <el-form-item label="标签">
          <el-input v-model="customerForm.tags" placeholder="逗号分隔" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="customerForm.remark" type="textarea" :rows="2" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="customerDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="customerDialog.saving" @click="saveCustomer">保存</el-button>
      </template>
    </el-dialog>

    <!-- 车辆编辑 -->
    <el-dialog v-model="vehicleDialog.visible" :title="vehicleDialog.id ? '编辑车辆' : '新增车辆'" width="600px">
      <el-form :model="vehicleForm" label-width="90px">
        <el-form-item v-if="!vehicleDialog.id" label="所属客户" required>
          <CustomerPicker v-model="vehicleCustomer" />
        </el-form-item>
        <el-form-item label="车牌" required>
          <el-input v-model="vehicleForm.plateNo" />
        </el-form-item>
        <el-form-item label="品牌">
          <el-input v-model="vehicleForm.brand" />
        </el-form-item>
        <el-form-item label="车系">
          <el-input v-model="vehicleForm.series" />
        </el-form-item>
        <el-form-item label="年款">
          <el-input v-model="vehicleForm.modelYear" />
        </el-form-item>
        <el-form-item label="VIN">
          <el-input v-model="vehicleForm.vin" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="vehicleForm.remark" type="textarea" :rows="2" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="vehicleDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="vehicleDialog.saving" @click="saveVehicle">保存</el-button>
      </template>
    </el-dialog>

    <!-- 供应商编辑 -->
    <el-dialog v-model="supplierDialog.visible" :title="supplierDialog.id ? '编辑供应商' : '新增供应商'" width="560px">
      <el-form :model="supplierForm" label-width="90px">
        <el-form-item label="名称" required>
          <el-input v-model="supplierForm.name" />
        </el-form-item>
        <el-form-item label="信用代码">
          <el-input
            v-model="supplierForm.creditCode"
            maxlength="18"
            placeholder="18位统一社会信用代码（选填）"
          />
        </el-form-item>
        <el-form-item label="联系人">
          <el-input v-model="supplierForm.contact" />
        </el-form-item>
        <el-form-item label="电话">
          <el-input v-model="supplierForm.phone" />
        </el-form-item>
        <el-form-item label="地址">
          <el-input v-model="supplierForm.addr" />
        </el-form-item>
        <el-form-item label="结算方式">
          <el-select v-model="supplierForm.settleType" style="width: 100%">
            <el-option v-for="o in settleOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item label="账期(天)">
          <el-input-number v-model="supplierForm.creditPeriodDays" :min="0" style="width: 100%" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="supplierForm.remark" type="textarea" :rows="2" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="supplierDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="supplierDialog.saving" @click="saveSupplier">保存</el-button>
      </template>
    </el-dialog>

    <!-- 仓库编辑 -->
    <el-dialog v-model="warehouseDialog.visible" :title="warehouseDialog.id ? '编辑仓库' : '新增仓库'" width="480px">
      <el-form :model="warehouseForm" label-width="90px">
        <el-form-item label="编码">
          <el-input v-model="warehouseForm.warehouseCode" placeholder="留空自动生成" />
        </el-form-item>
        <el-form-item label="名称" required>
          <el-input v-model="warehouseForm.name" />
        </el-form-item>
        <el-form-item label="地址">
          <el-input v-model="warehouseForm.addr" />
        </el-form-item>
        <el-form-item label="设为默认">
          <el-switch v-model="warehouseForm.isDefault" />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="warehouseForm.status" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="warehouseDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="warehouseDialog.saving" @click="saveWarehouse">保存</el-button>
      </template>
    </el-dialog>

    <!-- 服务项目编辑 -->
    <el-dialog v-model="serviceDialog.visible" :title="serviceDialog.id ? '编辑服务项目' : '新增服务项目'" width="480px">
      <el-form :model="serviceForm" label-width="90px">
        <el-form-item label="项目编码">
          <el-input v-model="serviceForm.itemCode" placeholder="留空自动生成" />
        </el-form-item>
        <el-form-item label="名称" required>
          <el-input v-model="serviceForm.name" />
        </el-form-item>
        <el-form-item label="标准工时">
          <el-input-number v-model="serviceForm.stdHours" :min="0" :precision="2" style="width: 100%" />
        </el-form-item>
        <el-form-item label="工时单价">
          <el-input-number v-model="serviceForm.hourPrice" :min="0" :precision="2" style="width: 100%" />
        </el-form-item>
        <el-form-item label="需质检">
          <el-switch v-model="serviceForm.needQc" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="serviceDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="serviceDialog.saving" @click="saveServiceItem">保存</el-button>
      </template>
    </el-dialog>

    <!-- 服务项目门店工时价 -->
    <el-dialog
      v-model="storePriceDialog.visible"
      :title="`服务项目门店工时价 · ${storePriceDialog.serviceItemName}`"
      width="620px"
    >
      <el-table
        v-loading="storePriceDialog.loading"
        :data="storePriceDialog.rows"
        border
        size="small"
        empty-text="暂无门店专属工时价（默认使用基础工时价）"
      >
        <el-table-column prop="storeName" label="门店" min-width="150" />
        <el-table-column label="工时单价" width="120" align="right">
          <template #default="{ row }">
            <AmountText :value="row.hourPrice" />
          </template>
        </el-table-column>
        <el-table-column label="操作" width="90" align="center">
          <template #default="{ row }">
            <el-button
              link
              type="danger"
              :disabled="!canMaster"
              @click="removeServiceStorePrice(row)"
            >
              删除
            </el-button>
          </template>
        </el-table-column>
      </el-table>
      <el-form v-if="canMaster" :model="storePriceForm" label-width="90px" class="store-price-form">
        <el-row :gutter="10">
          <el-col :span="12">
            <el-form-item label="门店" required>
              <el-select v-model="storePriceForm.storeId" filterable placeholder="选择门店" style="width: 100%">
                <el-option v-for="s in activeStores" :key="s.id" :label="s.name" :value="s.id" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="工时单价" required>
              <el-input-number
                v-model="storePriceForm.hourPrice"
                :min="0"
                :precision="2"
                :controls="false"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
        </el-row>
        <div class="dialog-actions">
          <el-button
            size="small"
            type="primary"
            :loading="storePriceDialog.saving"
            @click="saveServiceStorePrice"
          >
            保存门店价
          </el-button>
        </div>
      </el-form>
      <template #footer>
        <el-button @click="storePriceDialog.visible = false">关闭</el-button>
      </template>
    </el-dialog>

    <!-- 员工主属门店 / 兼管门店 -->
    <el-dialog
      v-model="employeeDialog.visible"
      :title="`编辑员工门店 · ${employeeDialog.realName}`"
      width="680px"
    >
      <el-form label-width="100px">
        <el-form-item label="主属门店" required>
          <el-select v-model="employeeForm.primaryStoreId" placeholder="选择主属门店" style="width: 240px">
            <el-option v-for="s in activeStores" :key="s.id" :label="s.name" :value="s.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="门店授权">
          <el-table :data="employeeForm.stores" border size="small" style="width: 100%">
            <el-table-column label="门店" min-width="150">
              <template #default="{ row }">
                {{ row.name }}
                <el-tag
                  v-if="row.storeId === employeeForm.primaryStoreId"
                  size="small"
                  type="success"
                  style="margin-left: 6px"
                >
                  主属
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column label="可访问" width="90" align="center">
              <template #default="{ row }">
                <el-checkbox
                  :model-value="row.storeId === employeeForm.primaryStoreId ? true : row.checked"
                  :disabled="row.storeId === employeeForm.primaryStoreId"
                  @change="(v: boolean) => (row.checked = v)"
                />
              </template>
            </el-table-column>
            <el-table-column label="权限" width="130" align="center">
              <template #default="{ row }">
                <el-select
                  v-model="row.accessLevel"
                  size="small"
                  :disabled="row.storeId === employeeForm.primaryStoreId"
                >
                  <el-option label="可写" value="write" />
                  <el-option label="只读" value="read" />
                </el-select>
              </template>
            </el-table-column>
          </el-table>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="employeeDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="employeeDialog.saving" @click="saveEmployee">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import CustomerPicker from '@/components/CustomerPicker.vue'
import PartsArchivePanel from './PartsArchivePanel.vue'
import { usePerm } from '@/utils/perm'
import { dictOptions } from '@/utils/dict'
import {
  createCustomer,
  createServiceItem,
  createSupplier,
  createWarehouse,
  createVehicle,
  deleteServiceItemStorePrice,
  getCustomer,
  getVehicle,
  listEmployees,
  listMasterStores,
  listServiceItems,
  listServiceItemStorePrices,
  listSuppliers,
  listWarehouses,
  searchCustomers,
  searchVehicles,
  setServiceItemStorePrice,
  updateCustomer,
  updateEmployeeStores,
  updateServiceItem,
  updateSupplier,
  updateWarehouse,
  updateVehicle,
} from '@/api/master'
import type {
  CustomerRow,
  EmployeeStoreRow,
  MasterStoreOptionRow,
  ServiceItemRow,
  ServiceItemStorePriceRow,
  SupplierRow,
  VehicleRow,
  WarehouseRow,
} from '@/api/types'

const { can, has } = usePerm()
const canMaster = computed(() => can('master:manage'))
const canCustomer = computed(() => can('wo:create'))
const canMasterView = computed(() => has('master:view') || has('master:manage'))

const tab = ref(
  canMaster.value
    ? 'part'
    : canCustomer.value
      ? 'customer'
      : canMasterView.value
        ? 'employee'
        : 'customer',
)
const custTypeOptions = dictOptions('custType')
const settleOptions = dictOptions('settleType')

function blankTable() {
  return { kw: '', rows: [] as unknown[], total: 0, page: 1, size: 20, loading: false }
}

const customer = reactive({ ...blankTable(), rows: [] as CustomerRow[] })
const vehicle = reactive({ ...blankTable(), rows: [] as VehicleRow[] })
const supplier = reactive({ ...blankTable(), rows: [] as SupplierRow[] })
const serviceItem = reactive({ ...blankTable(), rows: [] as ServiceItemRow[] })
const warehouse = reactive({ rows: [] as WarehouseRow[], loading: false })
const employee = reactive({ rows: [] as EmployeeStoreRow[], loading: false })
const masterStores = ref<MasterStoreOptionRow[]>([])
const activeStores = computed(() => masterStores.value.filter((s) => s.status))

const customerCols: PfColumn[] = [
  { prop: 'customerNo', label: '编号', width: 120, fixed: 'left' },
  { prop: 'name', label: '姓名', minWidth: 130 },
  { prop: 'phone', label: '电话', width: 130 },
  { prop: 'custType', label: '类型', width: 110 },
  { prop: 'creditLimit', label: '信用额度', width: 110, align: 'right' },
]

const vehicleCols: PfColumn[] = [
  { prop: 'plateNo', label: '车牌', width: 120, fixed: 'left' },
  { prop: 'customerName', label: '客户', minWidth: 120 },
  { prop: 'brand', label: '品牌', width: 100 },
  { prop: 'series', label: '车系', width: 120 },
  { prop: 'modelYear', label: '年款', width: 90 },
  { prop: 'vin', label: 'VIN', minWidth: 170 },
]

const supplierCols: PfColumn[] = [
  { prop: 'supplierNo', label: '编号', width: 110, fixed: 'left' },
  { prop: 'name', label: '名称', minWidth: 160 },
  { prop: 'creditCode', label: '统一社会信用代码', width: 190 },
  { prop: 'contact', label: '联系人', width: 100 },
  { prop: 'phone', label: '电话', width: 130 },
  { prop: 'settleType', label: '结算方式', width: 100 },
  { prop: 'creditPeriodDays', label: '账期(天)', width: 90, align: 'right' },
  { prop: 'addr', label: '地址', minWidth: 170 },
]

const serviceItemCols: PfColumn[] = [
  { prop: 'itemCode', label: '编码', width: 110, fixed: 'left' },
  { prop: 'name', label: '名称', minWidth: 180 },
  { prop: 'stdHours', label: '标准工时', width: 100, align: 'right' },
  { prop: 'baseHourPrice', label: '基础工时价', width: 110, align: 'right' },
  { prop: 'hourPrice', label: '当前门店价', width: 110, align: 'right' },
  { prop: 'needQc', label: '质检', width: 90, align: 'center' },
  { prop: 'actions', label: '操作', width: 90, align: 'center', required: true },
]

async function loadCustomer(reset?: number) {
  if (reset) customer.page = reset
  customer.loading = true
  try {
    const r = await searchCustomers(customer.kw || undefined, customer.page, customer.size)
    customer.rows = r.rows
    customer.total = r.total
  } finally {
    customer.loading = false
  }
}

async function loadVehicle(reset?: number) {
  if (reset) vehicle.page = reset
  vehicle.loading = true
  try {
    const r = await searchVehicles({
      keyword: vehicle.kw || undefined,
      page: vehicle.page,
      size: vehicle.size,
    })
    vehicle.rows = r.rows
    vehicle.total = r.total
  } finally {
    vehicle.loading = false
  }
}

async function loadSupplier(reset?: number) {
  if (reset) supplier.page = reset
  supplier.loading = true
  try {
    const r = await listSuppliers({
      keyword: supplier.kw || undefined,
      page: supplier.page,
      size: supplier.size,
    })
    supplier.rows = r.rows
    supplier.total = r.total
  } finally {
    supplier.loading = false
  }
}

async function loadServiceItem(reset?: number) {
  if (reset) serviceItem.page = reset
  serviceItem.loading = true
  try {
    const r = await listServiceItems({
      keyword: serviceItem.kw || undefined,
      page: serviceItem.page,
      size: serviceItem.size,
    })
    serviceItem.rows = r.rows
    serviceItem.total = r.total
  } finally {
    serviceItem.loading = false
  }
}

async function loadWarehouse() {
  warehouse.loading = true
  try {
    warehouse.rows = await listWarehouses()
  } finally {
    warehouse.loading = false
  }
}

async function loadEmployee() {
  employee.loading = true
  try {
    employee.rows = await listEmployees()
  } finally {
    employee.loading = false
  }
}

async function loadStores() {
  if (!masterStores.value.length) masterStores.value = await listMasterStores()
}

const loaded = new Set<string>()
function onTabChange(name: string) {
  if (loaded.has(name)) return
  loaded.add(name)
  if (name === 'customer') loadCustomer()
  if (name === 'vehicle') loadVehicle()
  if (name === 'supplier') loadSupplier()
  if (name === 'warehouse') loadWarehouse()
  if (name === 'serviceItem') loadServiceItem()
  if (name === 'employee') loadEmployee()
}

// ===== 客户 =====
const customerDialog = reactive({ visible: false, id: 0, saving: false })
const customerForm = reactive({
  name: '',
  phone: '',
  custType: 'individual',
  creditLimit: 0,
  addr: '',
  tags: '',
  remark: '',
})

async function openCustomer(row?: CustomerRow) {
  customerDialog.id = row?.id ?? 0
  Object.assign(customerForm, {
    name: row?.name ?? '',
    phone: row?.phone ?? '',
    custType: row?.custType ?? 'individual',
    creditLimit: row?.creditLimit ?? 0,
    addr: '',
    tags: '',
    remark: '',
  })
  if (row) {
    const detail = await getCustomer(row.id)
    Object.assign(customerForm, {
      addr: detail.addr ?? '',
      tags: detail.tags ?? '',
      remark: detail.remark ?? '',
    })
  }
  customerDialog.visible = true
}

async function saveCustomer() {
  if (!customerForm.name.trim() || !customerForm.phone.trim()) {
    ElMessage.warning('姓名和电话必填')
    return
  }
  customerDialog.saving = true
  try {
    if (customerDialog.id) await updateCustomer(customerDialog.id, customerForm)
    else await createCustomer({ ...customerForm })
    ElMessage.success('客户已保存')
    customerDialog.visible = false
    loadCustomer()
  } finally {
    customerDialog.saving = false
  }
}

// ===== 车辆 =====
const vehicleDialog = reactive({ visible: false, id: 0, saving: false })
const vehicleCustomer = ref<CustomerRow | null>(null)
const vehicleForm = reactive({
  plateNo: '',
  brand: '',
  series: '',
  modelYear: '',
  vin: '',
  remark: '',
})

async function openVehicle(row?: VehicleRow) {
  vehicleDialog.id = row?.id ?? 0
  vehicleCustomer.value = row
    ? ({ id: row.customerId, name: row.customerName } as CustomerRow)
    : null
  Object.assign(vehicleForm, {
    plateNo: row?.plateNo ?? '',
    brand: row?.brand ?? '',
    series: row?.series ?? '',
    modelYear: row?.modelYear ?? '',
    vin: row?.vin ?? '',
    remark: '',
  })
  if (row) {
    const detail = await getVehicle(row.id)
    Object.assign(vehicleForm, {
      plateNo: detail.plateNo,
      brand: detail.brand ?? '',
      series: detail.series ?? '',
      modelYear: detail.modelYear ?? '',
      vin: detail.vin ?? '',
    })
  }
  vehicleDialog.visible = true
}

async function saveVehicle() {
  if (!vehicleForm.plateNo.trim()) {
    ElMessage.warning('车牌必填')
    return
  }
  if (!vehicleDialog.id && !vehicleCustomer.value) {
    ElMessage.warning('请选择所属客户')
    return
  }
  vehicleDialog.saving = true
  try {
    if (vehicleDialog.id) await updateVehicle(vehicleDialog.id, vehicleForm)
    else await createVehicle({ ...vehicleForm, customerId: vehicleCustomer.value!.id })
    ElMessage.success('车辆已保存')
    vehicleDialog.visible = false
    loadVehicle()
  } finally {
    vehicleDialog.saving = false
  }
}

// ===== 供应商 =====
const supplierDialog = reactive({ visible: false, id: 0, saving: false })
const supplierForm = reactive({
  name: '',
  creditCode: '',
  contact: '',
  phone: '',
  addr: '',
  settleType: 'cash',
  creditPeriodDays: 0,
  remark: '',
})

function openSupplier(row?: SupplierRow) {
  supplierDialog.id = row?.id ?? 0
  Object.assign(supplierForm, {
    name: row?.name ?? '',
    creditCode: row?.creditCode ?? '',
    contact: row?.contact ?? '',
    phone: row?.phone ?? '',
    addr: row?.addr ?? '',
    settleType: row?.settleType ?? 'cash',
    creditPeriodDays: row?.creditPeriodDays ?? 0,
    remark: row?.remark ?? '',
  })
  supplierDialog.visible = true
}

async function saveSupplier() {
  if (!supplierForm.name.trim()) {
    ElMessage.warning('名称必填')
    return
  }
  supplierForm.creditCode = supplierForm.creditCode.trim().toUpperCase()
  supplierDialog.saving = true
  try {
    if (supplierDialog.id) await updateSupplier(supplierDialog.id, supplierForm)
    else await createSupplier(supplierForm)
    ElMessage.success('供应商已保存')
    supplierDialog.visible = false
    loadSupplier()
  } finally {
    supplierDialog.saving = false
  }
}

// ===== 仓库 =====
const warehouseDialog = reactive({ visible: false, id: 0, saving: false })
const warehouseForm = reactive({
  warehouseCode: '',
  name: '',
  addr: '',
  isDefault: false,
  status: true,
})

function openWarehouse(row?: WarehouseRow) {
  warehouseDialog.id = row?.id ?? 0
  Object.assign(warehouseForm, {
    warehouseCode: row?.warehouseCode ?? '',
    name: row?.name ?? '',
    addr: row?.addr ?? '',
    isDefault: row?.isDefault ?? false,
    status: row?.status ?? true,
  })
  warehouseDialog.visible = true
}

async function saveWarehouse() {
  if (!warehouseForm.name.trim()) {
    ElMessage.warning('名称必填')
    return
  }
  warehouseDialog.saving = true
  try {
    if (warehouseDialog.id) await updateWarehouse(warehouseDialog.id, warehouseForm)
    else await createWarehouse(warehouseForm)
    ElMessage.success('仓库已保存')
    warehouseDialog.visible = false
    loadWarehouse()
  } finally {
    warehouseDialog.saving = false
  }
}

// ===== 服务项目 =====
const serviceDialog = reactive({ visible: false, id: 0, saving: false })
const serviceForm = reactive({
  itemCode: '',
  name: '',
  stdHours: 1,
  hourPrice: 0,
  needQc: false,
})

function openServiceItem(row?: ServiceItemRow) {
  serviceDialog.id = row?.id ?? 0
  Object.assign(serviceForm, {
    itemCode: row?.itemCode ?? '',
    name: row?.name ?? '',
    stdHours: row?.stdHours ?? 1,
    hourPrice: row?.baseHourPrice ?? row?.hourPrice ?? 0,
    needQc: row?.needQc ?? false,
  })
  serviceDialog.visible = true
}

async function saveServiceItem() {
  if (!serviceForm.name.trim()) {
    ElMessage.warning('名称必填')
    return
  }
  serviceDialog.saving = true
  try {
    if (serviceDialog.id) await updateServiceItem(serviceDialog.id, serviceForm)
    else await createServiceItem(serviceForm)
    ElMessage.success('服务项目已保存')
    serviceDialog.visible = false
    loadServiceItem()
  } finally {
    serviceDialog.saving = false
  }
}

// ===== 服务项目门店工时价 =====
const storePriceDialog = reactive({
  visible: false,
  serviceItemId: 0,
  serviceItemName: '',
  loading: false,
  saving: false,
  rows: [] as ServiceItemStorePriceRow[],
})
const storePriceForm = reactive({
  storeId: null as number | null,
  hourPrice: 0,
})

async function openStorePrice(row: ServiceItemRow) {
  storePriceDialog.serviceItemId = row.id
  storePriceDialog.serviceItemName = `${row.itemCode} ${row.name}`
  storePriceForm.storeId = null
  storePriceForm.hourPrice = row.baseHourPrice ?? row.hourPrice ?? 0
  storePriceDialog.visible = true
  storePriceDialog.loading = true
  try {
    const [stores, prices] = await Promise.all([
      listMasterStores(),
      listServiceItemStorePrices(row.id),
    ])
    masterStores.value = stores
    storePriceDialog.rows = prices
  } finally {
    storePriceDialog.loading = false
  }
}

async function saveServiceStorePrice() {
  if (!storePriceForm.storeId) {
    ElMessage.warning('请选择门店')
    return
  }
  storePriceDialog.saving = true
  try {
    await setServiceItemStorePrice(
      storePriceDialog.serviceItemId,
      storePriceForm.storeId,
      storePriceForm.hourPrice,
    )
    ElMessage.success('门店工时价已保存')
    storePriceForm.storeId = null
    storePriceDialog.rows = await listServiceItemStorePrices(storePriceDialog.serviceItemId)
    await loadServiceItem()
  } finally {
    storePriceDialog.saving = false
  }
}

async function removeServiceStorePrice(row: ServiceItemStorePriceRow) {
  await ElMessageBox.confirm(`确认删除「${row.storeName}」的专属工时价？`, '提示', {
    type: 'warning',
  })
  await deleteServiceItemStorePrice(row.id)
  ElMessage.success('门店工时价已删除')
  storePriceDialog.rows = await listServiceItemStorePrices(storePriceDialog.serviceItemId)
  await loadServiceItem()
}

// ===== 员工主属门店 / 兼管门店 =====
const employeeDialog = reactive({
  visible: false,
  id: 0,
  realName: '',
  saving: false,
})
const employeeForm = reactive({
  primaryStoreId: null as number | null,
  stores: [] as { storeId: number; name: string; checked: boolean; accessLevel: string }[],
})

async function openEmployee(row: EmployeeStoreRow) {
  await loadStores()
  employeeDialog.id = row.id
  employeeDialog.realName = `${row.realName}（${row.username}）`
  employeeForm.primaryStoreId = row.primaryStoreId || null
  employeeForm.stores = activeStores.value.map((s) => {
    const managed = row.stores.find((m) => m.storeId === s.id)
    return {
      storeId: s.id,
      name: s.name,
      checked: s.id === row.primaryStoreId || !!managed,
      accessLevel: managed?.accessLevel ?? 'write',
    }
  })
  employeeDialog.visible = true
}

async function saveEmployee() {
  if (!employeeForm.primaryStoreId) {
    ElMessage.warning('请选择主属门店')
    return
  }
  const primaryId = employeeForm.primaryStoreId
  const stores = employeeForm.stores
    .filter((s) => s.checked || s.storeId === primaryId)
    .map((s) => ({
      storeId: s.storeId,
      accessLevel: s.storeId === primaryId ? 'write' : s.accessLevel,
    }))
  employeeDialog.saving = true
  try {
    await updateEmployeeStores(employeeDialog.id, { primaryStoreId: primaryId, stores })
    ElMessage.success('员工门店已保存')
    employeeDialog.visible = false
    await loadEmployee()
  } finally {
    employeeDialog.saving = false
  }
}

watch([() => customer.page, () => customer.size], () => loadCustomer())
watch([() => vehicle.page, () => vehicle.size], () => loadVehicle())
watch([() => supplier.page, () => supplier.size], () => loadSupplier())
watch([() => serviceItem.page, () => serviceItem.size], () => loadServiceItem())

onMounted(() => {
  loaded.add('part')
})
</script>

<style scoped>
.zero {
  color: #f56c6c;
}

.store-price-form {
  margin-top: 14px;
  border-top: 1px dashed #ebeef5;
  padding-top: 12px;
}

.dialog-actions {
  text-align: right;
}
</style>
