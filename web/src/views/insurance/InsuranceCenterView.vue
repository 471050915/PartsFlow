<template>
  <div class="pf-page">
    <div class="pf-card">
      <el-tabs v-model="tab" @tab-change="onTabChange">
        <el-tab-pane label="理赔台账" name="claims">
          <div class="pf-toolbar">
            <el-select v-model="claimStatus" placeholder="全部状态" clearable style="width: 140px" @change="loadClaims(1)">
              <el-option v-for="o in woStatusOptions" :key="o.value" :label="o.label" :value="o.value" />
            </el-select>
            <el-input
              v-model="claimKeyword"
              placeholder="工单号 / 报案号 / 客户 / 车牌 / 保司"
              clearable
              style="width: 260px"
              @keyup.enter="loadClaims(1)"
              @clear="loadClaims(1)"
            />
            <el-button type="primary" icon="Search" @click="loadClaims(1)">查询</el-button>
            <el-button icon="RefreshLeft" @click="resetClaims">重置</el-button>
            <div class="spacer" />
            <span class="pf-muted">理赔工单在「接车开单」创建，立案与定损在工单详情登记</span>
          </div>

          <PfTable
            :columns="claimColumns"
            :data="claims"
            :loading="claimLoading"
            :total="claimTotal"
            v-model:page="claimPage"
            v-model:size="claimSize"
            storage-key="insurance-claims"
            @refresh="loadClaims()"
            @row-click="goWorkOrder"
          >
            <template #col:woNo="{ row }">
              <span class="pf-link">{{ row.woNo }}</span>
            </template>
            <template #col:status="{ row }">
              <StatusTag kind="wo" :value="row.status" />
            </template>
            <template #col:carLevel="{ row }">
              <StatusTag v-if="row.carLevel" kind="carLevel" :value="row.carLevel" />
              <span v-else class="pf-muted">—</span>
            </template>
            <template #col:insurerName="{ row }">{{ row.insurerName || '未立案' }}</template>
            <template #col:claimNo="{ row }">{{ row.claimNo || '—' }}</template>
            <template #col:lossAssessAmount="{ row }">
              <AmountText v-if="row.lossAssessAmount != null" :value="row.lossAssessAmount" />
              <span v-else class="pf-muted">未定损</span>
            </template>
            <template #col:totalAmount="{ row }"><AmountText :value="row.totalAmount" /></template>
            <template #col:variance="{ row }">
              <span v-if="row.lossVarianceRate == null" class="pf-muted">—</span>
              <el-tag v-else :type="Math.abs(row.lossVarianceRate) > 3 ? 'danger' : 'success'" size="small" effect="plain">
                {{ Number(row.lossVarianceRate) > 0 ? '+' : '' }}{{ row.lossVarianceRate }}%
              </el-tag>
            </template>
            <template #col:lossOverBearer="{ row }">
              <StatusTag v-if="row.lossOverBearer" kind="lossOverBearer" :value="row.lossOverBearer" />
              <span v-else class="pf-muted">—</span>
            </template>
            <template #col:createdAt="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
          </PfTable>
        </el-tab-pane>

        <el-tab-pane label="保司协议价" name="prices" lazy>
          <div class="pf-toolbar">
            <el-select v-model="priceInsurerId" placeholder="全部保险公司" clearable filterable style="width: 220px" @change="onPriceFilter">
              <el-option v-for="o in insurers" :key="o.id" :label="o.name" :value="o.id" />
            </el-select>
            <el-select v-model="agreementLevel" style="width: 130px" @change="loadAgreement">
              <el-option v-for="o in carLevelOptions" :key="o.value" :label="o.label" :value="o.value" />
            </el-select>
            <el-button icon="Refresh" @click="reloadPrices">刷新</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canPrice" content="需店长权限（insurance:price）" placement="top">
              <span><el-button type="primary" icon="Plus" disabled>新增协议价</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openPriceDialog()">新增协议价</el-button>
          </div>

          <el-descriptions v-if="agreement" :column="5" border size="small" class="agreement-strip">
            <el-descriptions-item label="车型级别">
              <StatusTag kind="carLevel" :value="agreement.carLevel" />
            </el-descriptions-item>
            <el-descriptions-item label="工时单价">
              <AmountText v-if="agreement.laborPrice != null" :value="agreement.laborPrice" />
              <span v-else class="pf-muted">未配置</span>
            </el-descriptions-item>
            <el-descriptions-item label="原厂件折扣">
              <span v-if="agreement.originalDiscount != null">{{ agreement.originalDiscount }}%</span>
              <span v-else class="pf-muted">未配置</span>
            </el-descriptions-item>
            <el-descriptions-item label="品牌件折扣">
              <span v-if="agreement.brandDiscount != null">{{ agreement.brandDiscount }}%</span>
              <span v-else class="pf-muted">未配置</span>
            </el-descriptions-item>
            <el-descriptions-item label="管理费上限">
              <span v-if="agreement.manageFeeCap != null">{{ agreement.manageFeeCap }}%</span>
              <span v-else class="pf-muted">默认 10%</span>
            </el-descriptions-item>
          </el-descriptions>
          <div v-else class="pf-muted" style="padding: 4px 2px 10px">
            选择保险公司后可预览其现行协议价；报价开单时会按车辆级别自动套用
          </div>

          <el-table :data="prices" v-loading="priceLoading" border stripe size="small" empty-text="暂无协议价">
            <el-table-column prop="insurerName" label="保险公司" min-width="180" />
            <el-table-column label="车型级别" width="110">
              <template #default="{ row }"><StatusTag kind="carLevel" :value="row.carLevel" /></template>
            </el-table-column>
            <el-table-column label="费用类型" width="130">
              <template #default="{ row }"><StatusTag kind="insurerFeeType" :value="row.feeType" /></template>
            </el-table-column>
            <el-table-column label="协议值" width="110" align="right">
              <template #default="{ row }">{{ row.priceValue }}</template>
            </el-table-column>
            <el-table-column prop="effectiveFrom" label="生效日期" width="120" />
            <el-table-column label="失效日期" width="120">
              <template #default="{ row }">{{ row.effectiveTo || '长期' }}</template>
            </el-table-column>
            <el-table-column v-if="canPrice" label="操作" width="130" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" @click="openPriceDialog(row)">编辑</el-button>
                <el-button link type="danger" @click="removePrice(row)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>
      </el-tabs>
    </div>

    <el-dialog v-model="priceDialog.visible" :title="priceDialog.form.id ? '编辑协议价' : '新增协议价'" width="520px">
      <el-form label-width="96px">
        <el-form-item label="保险公司" required>
          <el-select v-model="priceDialog.form.insurerId" filterable style="width: 100%" :disabled="!!priceDialog.form.id">
            <el-option v-for="o in insurers" :key="o.id" :label="o.name" :value="o.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="车型级别" required>
          <el-select v-model="priceDialog.form.carLevel" style="width: 180px">
            <el-option v-for="o in carLevelOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item label="费用类型" required>
          <el-select v-model="priceDialog.form.feeType" style="width: 200px">
            <el-option v-for="o in feeTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item label="协议值" required>
          <el-input-number v-model="priceDialog.form.priceValue" :min="0.01" :precision="2" style="width: 180px" />
          <span class="pf-muted" style="margin-left: 8px">
            {{ priceDialog.form.feeType === 'labor_price' ? '元/工时' : '%' }}
          </span>
        </el-form-item>
        <el-form-item label="生效日期" required>
          <el-date-picker v-model="priceDialog.form.effectiveFrom" type="date" value-format="YYYY-MM-DD" style="width: 180px" />
        </el-form-item>
        <el-form-item label="失效日期">
          <el-date-picker v-model="priceDialog.form.effectiveTo" type="date" value-format="YYYY-MM-DD" placeholder="留空为长期" style="width: 180px" />
        </el-form-item>
        <el-alert type="info" :closable="false" show-icon title="同一保司+车型+费用类型按生效日期取最新版本；车型无专属价时回退「通用」" />
      </el-form>
      <template #footer>
        <el-button @click="priceDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="priceDialog.submitting" @click="submitPrice">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  createInsurerPrice,
  deleteInsurerPrice,
  getAgreement,
  listClaims,
  listInsurerPrices,
  listInsurers,
  updateInsurerPrice,
} from '@/api/insurance'
import type { InsurerAgreement, InsurerOption, InsurerPriceRow, InsuranceClaimRow } from '@/api/types'
import { dictOptions } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import { useUserStore } from '@/stores/user'
import { usePerm } from '@/utils/perm'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'

const router = useRouter()
const user = useUserStore()
const { can } = usePerm()
const canPrice = computed(() => can('insurance:price'))

const tab = ref('claims')
const woStatusOptions = dictOptions('wo')
const carLevelOptions = dictOptions('carLevel')
const feeTypeOptions = dictOptions('insurerFeeType')

// ===== 理赔台账 =====
const claimStatus = ref('')
const claimKeyword = ref('')
const claims = ref<InsuranceClaimRow[]>([])
const claimTotal = ref(0)
const claimPage = ref(1)
const claimSize = ref(20)
const claimLoading = ref(false)

const claimColumns: PfColumn[] = [
  { prop: 'woNo', label: '工单号', width: 150, fixed: 'left' },
  { prop: 'status', label: '工单状态', width: 110 },
  { prop: 'customerName', label: '送修客户', minWidth: 110 },
  { prop: 'plateNo', label: '车牌', width: 110 },
  { prop: 'carLevel', label: '车型级别', width: 100 },
  { prop: 'insurerName', label: '保险公司', minWidth: 160 },
  { prop: 'claimNo', label: '报案号', width: 140 },
  { prop: 'lossAssessAmount', label: '定损金额', width: 110, align: 'right' },
  { prop: 'totalAmount', label: '维修报价', width: 110, align: 'right' },
  { prop: 'variance', label: '误差率', width: 100, align: 'center' },
  { prop: 'lossOverBearer', label: '差异承担', width: 130 },
  { prop: 'createdAt', label: '接车时间', width: 150 },
]

async function loadClaims(resetPage?: number) {
  if (resetPage) claimPage.value = resetPage
  claimLoading.value = true
  try {
    const result = await listClaims({
      status: claimStatus.value || undefined,
      keyword: claimKeyword.value || undefined,
      page: claimPage.value,
      size: claimSize.value,
    })
    claims.value = result.rows
    claimTotal.value = result.total
  } finally {
    claimLoading.value = false
  }
}

function resetClaims() {
  claimStatus.value = ''
  claimKeyword.value = ''
  claimPage.value = 1
  loadClaims()
}

function goWorkOrder(row: InsuranceClaimRow) {
  router.push(`/work-orders/${row.woId}`)
}

// ===== 协议价 =====
const insurers = ref<InsurerOption[]>([])
const prices = ref<InsurerPriceRow[]>([])
const priceLoading = ref(false)
const priceInsurerId = ref<number | undefined>(undefined)
const agreementLevel = ref('all')
const agreement = ref<InsurerAgreement | null>(null)

async function loadPrices() {
  priceLoading.value = true
  try {
    prices.value = await listInsurerPrices(priceInsurerId.value)
  } finally {
    priceLoading.value = false
  }
}

async function loadAgreement() {
  agreement.value = null
  if (!priceInsurerId.value) return
  try {
    agreement.value = await getAgreement(priceInsurerId.value, agreementLevel.value)
  } catch {
    agreement.value = null
  }
}

function onPriceFilter() {
  loadPrices()
  loadAgreement()
}

function reloadPrices() {
  loadPrices()
  loadAgreement()
}

const priceDialog = reactive({
  visible: false,
  submitting: false,
  form: {
    id: 0,
    insurerId: undefined as number | undefined,
    carLevel: 'all',
    feeType: 'labor_price',
    priceValue: 0,
    effectiveFrom: '',
    effectiveTo: null as string | null,
  },
})

function today(): string {
  const d = new Date()
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${d.getFullYear()}-${m}-${day}`
}

function openPriceDialog(row?: InsurerPriceRow) {
  priceDialog.form = row
    ? {
        id: row.id,
        insurerId: row.insurerId,
        carLevel: row.carLevel,
        feeType: row.feeType,
        priceValue: Number(row.priceValue),
        effectiveFrom: row.effectiveFrom,
        effectiveTo: row.effectiveTo ?? null,
      }
    : {
        id: 0,
        insurerId: priceInsurerId.value,
        carLevel: agreementLevel.value,
        feeType: 'labor_price',
        priceValue: 0,
        effectiveFrom: today(),
        effectiveTo: null,
      }
  priceDialog.visible = true
}

async function submitPrice() {
  const f = priceDialog.form
  if (!f.insurerId) return ElMessage.warning('请选择保险公司')
  if (!f.priceValue || f.priceValue <= 0) return ElMessage.warning('协议值必须大于 0')
  if (!f.effectiveFrom) return ElMessage.warning('请选择生效日期')
  if (f.feeType !== 'labor_price' && f.priceValue > 100)
    return ElMessage.warning('折扣/费率不能超过 100%')
  priceDialog.submitting = true
  try {
    const payload = {
      insurerId: f.insurerId,
      carLevel: f.carLevel,
      feeType: f.feeType,
      priceValue: f.priceValue,
      effectiveFrom: f.effectiveFrom,
      effectiveTo: f.effectiveTo || null,
    }
    if (f.id) await updateInsurerPrice(f.id, payload)
    else await createInsurerPrice(payload)
    ElMessage.success('协议价已保存')
    priceDialog.visible = false
    await reloadPrices()
  } finally {
    priceDialog.submitting = false
  }
}

async function removePrice(row: InsurerPriceRow) {
  await ElMessageBox.confirm(
    `确定删除「${row.insurerName}」的这条协议价？历史报价不受影响。`,
    '删除协议价',
    { type: 'warning' },
  )
  await deleteInsurerPrice(row.id)
  ElMessage.success('已删除')
  await reloadPrices()
}

async function onTabChange(name: string) {
  if (name === 'prices') await reloadPrices()
}

watch([claimPage, claimSize], () => loadClaims())

onMounted(async () => {
  await loadClaims()
  try {
    insurers.value = await listInsurers()
  } catch {
    insurers.value = []
  }
})
</script>

<style scoped>
.agreement-strip {
  margin-bottom: 12px;
}
</style>
