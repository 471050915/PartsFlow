<template>
  <div class="pf-page">
    <div class="pf-card" style="max-width: 1080px">
      <h3 class="pf-page-title">新建报价单</h3>

      <el-form inline label-width="80px" class="head-form">
        <el-form-item label="来源工单" required>
          <el-select
            v-model="sourceWoId"
            filterable
            placeholder="选择已环检并签委托书的工单"
            style="width: 320px"
            @change="onSourceWoChange"
          >
            <el-option
              v-for="w in workOrders"
              :key="w.id"
              :label="`${w.woNo} · ${w.customerName} · ${w.plateNo}`"
              :value="w.id"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="客户">
          <span v-if="customer">{{ customer.name }}（{{ customer.customerNo }}）</span>
          <span v-else class="pf-muted">选择来源工单后带出</span>
        </el-form-item>
        <el-form-item label="车辆">
          <span v-if="vehicle">{{ vehicle.plateNo }} {{ vehicle.brand ?? '' }} {{ vehicle.series ?? '' }}</span>
          <span v-else class="pf-muted">—</span>
        </el-form-item>
        <el-form-item label="保险公司">
          <el-select
            v-model="insurerId"
            placeholder="理赔报价选择保司"
            clearable
            filterable
            style="width: 200px"
            @change="loadAgreement"
          >
            <el-option v-for="o in insurers" :key="o.id" :label="o.name" :value="o.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="有效期至">
          <el-date-picker v-model="validUntil" type="date" value-format="YYYY-MM-DD" placeholder="可选" style="width: 150px" />
        </el-form-item>
      </el-form>

      <el-alert
        v-if="sourceGateMessage"
        type="error"
        :closable="false"
        show-icon
        class="agreement-tip"
        :title="sourceGateMessage"
      />

      <el-alert
        v-if="insurerId"
        type="warning"
        :closable="false"
        show-icon
        class="agreement-tip"
        :title="agreementText"
      />

      <div class="pf-toolbar">
        <PartPicker v-model="pendingPart" placeholder="选择配件加入明细" style="width: 280px" @change="onPartPicked" />
        <el-button icon="Plus" @click="openRowDialog('labor')">添加工时</el-button>
        <el-button icon="Plus" @click="openRowDialog('other')">添加其他费用</el-button>
        <div class="spacer" />
        <span class="pf-muted">管理费不得超过总价 10%（后端强制）</span>
      </div>

      <el-table :data="items" border stripe size="small" empty-text="尚未添加明细">
        <el-table-column type="index" label="#" width="46" align="center" />
        <el-table-column label="类型" width="90">
          <template #default="{ row }"><StatusTag kind="itemType" :value="row.itemType" /></template>
        </el-table-column>
        <el-table-column prop="itemName" label="项目 / 配件" min-width="160" />
        <el-table-column label="数量" width="120">
          <template #default="{ row }">
            <el-input-number v-model="row.qty" :min="0.01" :precision="2" size="small" style="width: 100px" />
          </template>
        </el-table-column>
        <el-table-column label="单价" width="140">
          <template #default="{ row }">
            <el-input-number v-model="row.unitPrice" :min="0" :precision="2" size="small" style="width: 120px" />
          </template>
        </el-table-column>
        <el-table-column label="折扣率%" width="120">
          <template #default="{ row }">
            <el-input-number v-model="row.discountRate" :min="1" :max="100" size="small" style="width: 100px" />
          </template>
        </el-table-column>
        <el-table-column label="小计" width="110" align="right">
          <template #default="{ row }"><AmountText :value="lineAmount(row)" /></template>
        </el-table-column>
        <el-table-column label="操作" width="80" fixed="right">
          <template #default="{ $index }">
            <el-button link type="danger" @click="items.splice($index, 1)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>

      <div class="totals">
        <span>配件 <AmountText :value="totals.parts" /></span>
        <span>工时 <AmountText :value="totals.labor" /></span>
        <span>辅料 <AmountText :value="totals.aux" /></span>
        <span>管理费 <AmountText :value="totals.manage" /></span>
        <span>其他 <AmountText :value="totals.other" /></span>
        <span class="grand">合计 <AmountText :value="totals.total" /></span>
      </div>

      <div class="footer-actions">
        <el-button @click="$router.push('/quotations')">取消</el-button>
        <el-button type="primary" :loading="submitting" :disabled="!items.length" @click="submit">
          保存报价单
        </el-button>
      </div>
    </div>

    <el-dialog v-model="rowDialog.visible" :title="rowDialog.form.itemType === 'labor' ? '添加工时' : '添加费用'" width="460px">
      <el-form label-width="80px">
        <el-form-item v-if="rowDialog.form.itemType === 'other'" label="费用类型">
          <el-select v-model="rowDialog.form.itemType" style="width: 160px">
            <el-option label="辅料" value="aux_material" />
            <el-option label="管理费" value="manage_fee" />
            <el-option label="其他" value="other" />
            <el-option label="外委" value="outsource" />
          </el-select>
        </el-form-item>
        <el-form-item label="名称" required>
          <el-input v-model="rowDialog.form.itemName" :placeholder="rowDialog.form.itemType === 'labor' ? '如：更换机油工时' : '费用名称'" />
        </el-form-item>
        <el-form-item label="数量" required>
          <el-input-number v-model="rowDialog.form.qty" :min="0.01" :precision="2" style="width: 140px" />
        </el-form-item>
        <el-form-item label="单价" required>
          <el-input-number v-model="rowDialog.form.unitPrice" :min="0" :precision="2" style="width: 140px" />
        </el-form-item>
        <el-form-item v-if="rowDialog.form.itemType === 'labor'" label="标准工时">
          <el-input-number v-model="rowDialog.form.stdHours" :min="0" :precision="1" style="width: 140px" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="rowDialog.visible = false">取消</el-button>
        <el-button type="primary" @click="addRow">加入明细</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { createQuotation, type QuotationItemInput } from '@/api/quotation'
import { getAgreement, listInsurers } from '@/api/insurance'
import { getCustomer, getVehicle } from '@/api/master'
import { getWorkOrder, listWorkOrders } from '@/api/wo'
import type {
  CustomerRow,
  InsurerAgreement,
  InsurerOption,
  PartRow,
  VehicleRow,
  WorkOrderListRow,
} from '@/api/types'
import PartPicker from '@/components/PartPicker.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'

const router = useRouter()

const workOrders = ref<WorkOrderListRow[]>([])
const sourceWoId = ref<number | undefined>(undefined)
const sourceGateMessage = ref('')
const customer = ref<CustomerRow | null>(null)
const vehicle = ref<VehicleRow | null>(null)
const insurers = ref<InsurerOption[]>([])
const insurerId = ref<number | undefined>(undefined)
const agreement = ref<InsurerAgreement | null>(null)
const validUntil = ref<string | null>(null)
const pendingPart = ref<PartRow | null>(null)
const submitting = ref(false)

interface EditRow extends QuotationItemInput {
  qty: number
  unitPrice: number
  discountRate: number
}

const items = ref<EditRow[]>([])

async function onSourceWoChange() {
  sourceGateMessage.value = ''
  customer.value = null
  vehicle.value = null
  insurerId.value = undefined
  agreement.value = null
  if (!sourceWoId.value) return
  const wo = await getWorkOrder(sourceWoId.value)
  if (!wo.inspectionCompleted || !wo.poaSigned) {
    sourceGateMessage.value = `工单 ${wo.woNo} 尚未完成环检并签署委托书，不得进入报价`
  }
  const [c, v] = await Promise.allSettled([getCustomer(wo.customerId), getVehicle(wo.vehicleId)])
  customer.value = c.status === 'fulfilled' ? c.value : null
  vehicle.value = v.status === 'fulfilled' ? v.value : null
  if (wo.insurerId) {
    insurerId.value = wo.insurerId
    await loadAgreement()
  }
}

const agreementText = computed(() => {
  const a = agreement.value
  if (!a) return '该保司暂无现行协议价，报价不自动套价'
  const parts: string[] = []
  if (a.laborPrice != null) parts.push(`工时单价 ¥${a.laborPrice}`)
  if (a.originalDiscount != null) parts.push(`原厂件 ${a.originalDiscount}%`)
  if (a.brandDiscount != null) parts.push(`品牌件 ${a.brandDiscount}%`)
  parts.push(`管理费上限 ${a.manageFeeCap ?? 10}%`)
  return `已匹配${a.carLevel === 'all' ? '通用' : a.carLevel === 'mid' ? '中端车' : a.carLevel === 'luxury' ? '豪华车' : '经济车'}协议价：${parts.join('，')}；保存时自动覆盖对应单价与折扣`
})

async function loadAgreement() {
  agreement.value = null
  if (!insurerId.value) return
  try {
    agreement.value = await getAgreement(insurerId.value, vehicle.value?.carLevel ?? undefined)
  } catch {
    agreement.value = null
  }
}

watch(vehicle, () => {
  if (insurerId.value) loadAgreement()
})

onMounted(async () => {
  try {
    insurers.value = await listInsurers()
  } catch {
    insurers.value = []
  }
  try {
    const paged = await listWorkOrders({ page: 1, size: 100 })
    workOrders.value = paged.rows
  } catch {
    workOrders.value = []
  }
})

function onPartPicked(part: PartRow | PartRow[] | null) {
  const p = part as PartRow | null
  if (!p) return
  items.value.push({
    itemType: 'part',
    refId: p.id,
    itemName: p.name,
    qualityGrade: p.qualityGrade,
    qty: 1,
    unitPrice: Number(p.retailPrice ?? 0),
    discountRate: 100,
  })
  pendingPart.value = null
}

function lineAmount(row: EditRow): number {
  return Math.round(row.qty * row.unitPrice * (row.discountRate / 100) * 100) / 100
}

const totals = computed(() => {
  const sums: Record<string, number> = { parts: 0, labor: 0, aux: 0, manage: 0, other: 0 }
  for (const row of items.value) {
    const amount = lineAmount(row)
    if (row.itemType === 'part') sums.parts += amount
    else if (row.itemType === 'labor') sums.labor += amount
    else if (row.itemType === 'aux_material') sums.aux += amount
    else if (row.itemType === 'manage_fee') sums.manage += amount
    else sums.other += amount
  }
  const total = Object.values(sums).reduce((a, b) => a + b, 0)
  return {
    parts: Math.round(sums.parts * 100) / 100,
    labor: Math.round(sums.labor * 100) / 100,
    aux: Math.round(sums.aux * 100) / 100,
    manage: Math.round(sums.manage * 100) / 100,
    other: Math.round(sums.other * 100) / 100,
    total: Math.round(total * 100) / 100,
  }
})

const rowDialog = reactive({
  visible: false,
  form: {
    itemType: 'labor',
    itemName: '',
    qty: 1,
    unitPrice: 0,
    stdHours: null as number | null,
  },
})

function openRowDialog(kind: 'labor' | 'other') {
  rowDialog.form = {
    itemType: kind === 'labor' ? 'labor' : 'aux_material',
    itemName: '',
    qty: 1,
    unitPrice: 0,
    stdHours: null,
  }
  rowDialog.visible = true
}

function addRow() {
  const f = rowDialog.form
  if (!f.itemName.trim()) return ElMessage.warning('请填写名称')
  if (f.unitPrice <= 0) return ElMessage.warning('单价必须大于 0')
  items.value.push({
    itemType: f.itemType,
    itemName: f.itemName.trim(),
    qty: f.qty,
    unitPrice: f.unitPrice,
    stdHours: f.stdHours,
    discountRate: 100,
  })
  rowDialog.visible = false
}

async function submit() {
  if (!sourceWoId.value) return ElMessage.warning('必须选择来源工单')
  if (sourceGateMessage.value) return ElMessage.warning(sourceGateMessage.value)
  if (!customer.value || !vehicle.value) return ElMessage.warning('来源工单客户/车辆信息缺失')
  if (!items.value.length) return ElMessage.warning('请添加明细')
  submitting.value = true
  try {
    const quote = await createQuotation({
      woId: sourceWoId.value,
      customerId: customer.value.id,
      vehicleId: vehicle.value.id,
      insurerId: insurerId.value ?? null,
      validUntil: validUntil.value ?? undefined,
      items: items.value.map((row) => ({
        itemType: row.itemType,
        refId: row.refId ?? null,
        itemName: row.itemName,
        qualityGrade: row.qualityGrade,
        qty: row.qty,
        unitPrice: row.unitPrice,
        stdHours: row.stdHours,
        discountRate: row.discountRate,
      })),
    })
    ElMessage.success('报价单已保存')
    router.push(`/quotations/${quote.id}`)
  } finally {
    submitting.value = false
  }
}
</script>

<style scoped>
.head-form {
  margin-bottom: 6px;
}

.agreement-tip {
  margin-bottom: 10px;
}

.totals {
  display: flex;
  justify-content: flex-end;
  gap: 22px;
  padding: 14px 10px 4px;
  font-size: 13px;
}

.totals .grand {
  color: #f56c6c;
  font-weight: 700;
  font-size: 15px;
}

.footer-actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  padding-top: 14px;
}
</style>
