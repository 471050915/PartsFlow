<template>
  <div v-loading="loading" class="pf-page">
    <template v-if="detail">
      <div class="pf-card head">
        <div class="head-left">
          <span class="quote-no">{{ detail.quoteNo }}</span>
          <StatusTag kind="quotation" :value="detail.status" />
          <el-tag type="info" size="small" effect="plain">v{{ detail.version ?? 1 }}</el-tag>
          <span v-if="detail.validUntil" class="pf-muted">有效期至 {{ detail.validUntil }}</span>
          <span
            v-if="detail.sourceWoId || detail.woId"
            class="pf-link"
            @click="$router.push(`/work-orders/${detail.sourceWoId ?? detail.woId}`)"
          >
            来源工单 #{{ detail.sourceWoId ?? detail.woId }}
          </span>
          <span v-if="detail.woId" class="pf-link" @click="$router.push(`/work-orders/${detail.woId}`)">
            已转工单 #{{ detail.woId }}
          </span>
        </div>
        <div class="head-actions">
          <el-button icon="Back" @click="$router.push('/quotations')">返回列表</el-button>
          <el-button icon="History" @click="openVersions">版本历史</el-button>
          <el-button icon="Search" @click="openLockCheck">锁货检查</el-button>
          <el-button
            v-if="detail.status === 'draft' && can('quotation:manage')"
            icon="Edit"
            @click="openEdit"
          >
            编辑明细
          </el-button>
          <el-button
            v-if="detail.status === 'draft' && can('quotation:manage')"
            type="primary"
            icon="Promotion"
            :loading="acting"
            @click="onSend"
          >
            发送报价
          </el-button>
          <el-button v-if="canPriceApproval" icon="Stamp" @click="openPriceApproval">
            最低售价审批
          </el-button>
          <template v-if="detail.status === 'sent' && can('quotation:manage')">
            <el-button type="success" icon="CircleCheck" @click="openConfirm">客户确认</el-button>
            <el-button type="danger" plain icon="CircleClose" @click="openReject">客户驳回</el-button>
          </template>
          <el-button
            v-if="detail.status === 'confirmed' && can('quotation:manage')"
            type="primary"
            icon="Van"
            @click="openConvert"
          >
            转工单
          </el-button>
        </div>
      </div>

      <div class="pf-card">
        <el-descriptions :column="4" border size="small">
          <el-descriptions-item label="客户">
            {{ customer?.name ?? `#${detail.customerId}` }}
            <span v-if="customer" class="pf-muted">（{{ customer.customerNo }} · {{ customer.phone }}）</span>
          </el-descriptions-item>
          <el-descriptions-item label="车辆">
            {{ vehicle ? `${vehicle.plateNo} ${vehicle.brand ?? ''} ${vehicle.series ?? ''}` : `#${detail.vehicleId}` }}
          </el-descriptions-item>
          <el-descriptions-item label="VIN">{{ vehicle?.vin ?? '—' }}</el-descriptions-item>
          <el-descriptions-item label="管理费率">{{ detail.manageFeeRate }}%</el-descriptions-item>
          <el-descriptions-item label="当前版本">v{{ detail.version ?? 1 }}</el-descriptions-item>
          <el-descriptions-item label="确认版本">
            {{ detail.confirmedVersion != null ? `v${detail.confirmedVersion}` : '未确认' }}
          </el-descriptions-item>
          <el-descriptions-item label="确认人">
            {{ detail.confirmedBy != null ? `#${detail.confirmedBy}` : '—' }}
          </el-descriptions-item>
          <el-descriptions-item label="确认时间">
            {{ fmtDateTime(detail.confirmedAt) }}
          </el-descriptions-item>
        </el-descriptions>
      </div>

      <div class="pf-card">
        <h4 class="section-title">报价明细</h4>
        <el-table :data="detail.items" border stripe size="small" empty-text="无明细">
          <el-table-column type="index" label="#" width="46" align="center" />
          <el-table-column label="类型" width="90">
            <template #default="{ row }">
              <StatusTag kind="itemType" :value="row.itemType" />
            </template>
          </el-table-column>
          <el-table-column prop="itemName" label="名称" min-width="180" show-overflow-tooltip />
          <el-table-column prop="qualityGrade" label="质级" width="80" align="center">
            <template #default="{ row }">{{ row.qualityGrade ?? '—' }}</template>
          </el-table-column>
          <el-table-column prop="qty" label="数量" width="80" align="right" />
          <el-table-column label="单价" width="110" align="right">
            <template #default="{ row }"><AmountText :value="row.unitPrice" /></template>
          </el-table-column>
          <el-table-column label="折扣率" width="80" align="right">
            <template #default="{ row }">{{ row.discountRate }}%</template>
          </el-table-column>
          <el-table-column label="小计" width="110" align="right">
            <template #default="{ row }"><AmountText :value="row.lineAmount" /></template>
          </el-table-column>
          <el-table-column label="定损" width="70" align="center">
            <template #default="{ row }">
              <el-tag v-if="row.lossAssessFlag" type="warning" size="small" effect="plain">定损</el-tag>
              <span v-else class="pf-muted">—</span>
            </template>
          </el-table-column>
        </el-table>

        <div class="totals">
          <span>配件 <AmountText :value="detail.partsAmount" /></span>
          <span>工时 <AmountText :value="detail.laborAmount" /></span>
          <span>辅料 <AmountText :value="detail.auxAmount" /></span>
          <span>管理费 <AmountText :value="detail.manageAmount" /></span>
          <span>其他 <AmountText :value="detail.otherAmount" /></span>
          <span class="grand">合计 <AmountText :value="detail.totalAmount" /></span>
        </div>
      </div>
    </template>

    <el-dialog v-model="confirmDialog.visible" title="客户确认报价" width="480px">
      <el-alert
        type="info"
        :closable="false"
        show-icon
        title="请录入客户确认证据（微信截图描述、电话录音说明、签字单据编号等，必填）"
        style="margin-bottom: 12px"
      />
      <el-alert
        type="warning"
        :closable="false"
        show-icon
        title="确认后将立即锁定报价单内全部配件库存，锁定失败需按调拨/急采/替代件处理"
        style="margin-bottom: 12px"
      />
      <el-input
        v-model="confirmDialog.evidence"
        type="textarea"
        :rows="3"
        placeholder="如：客户微信确认截图 2026-12-14-001"
      />
      <template #footer>
        <el-button @click="confirmDialog.visible = false">取消</el-button>
        <el-button type="success" :loading="acting" @click="doConfirm">确认成交</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="rejectDialog.visible" title="客户驳回报价" width="480px">
      <el-input
        v-model="rejectDialog.reason"
        type="textarea"
        :rows="3"
        placeholder="驳回原因（如：价格过高，要求让价 200 元）"
      />
      <template #footer>
        <el-button @click="rejectDialog.visible = false">取消</el-button>
        <el-button type="danger" :loading="acting" @click="doReject">确认驳回</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="convertDialog.visible" title="转工单" width="460px">
      <el-form label-width="90px">
        <el-form-item label="工单类型">
          <el-select v-model="convertDialog.woType" style="width: 160px">
            <el-option v-for="o in dictOptions('woType').filter(x => x.value !== 'rework')" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item label="进场里程" required>
          <el-input-number v-model="convertDialog.intakeMileage" :min="0" :precision="0" style="width: 160px" />
          <span class="pf-muted" style="margin-left: 8px">km</span>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="convertDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="acting" @click="doConvert">生成工单</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="priceDialog.visible" title="低于最低售价（底价）审批" width="520px">
      <el-alert
        type="warning"
        :closable="false"
        show-icon
        title="报价单存在低于最低售价（底价）的配件明细，需店长审批通过后才能发送。"
        style="margin-bottom: 12px"
      />
      <el-input
        v-model="priceDialog.reason"
        type="textarea"
        :rows="3"
        placeholder="低价原因（必填，如：老客户让利 / 保险定损价压价）"
      />
      <template #footer>
        <el-button @click="priceDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="acting" @click="doPriceApproval">提交审批</el-button>
      </template>
    </el-dialog>

    <!-- 编辑草稿明细（生成新版本） -->
    <el-dialog v-model="editDialog.visible" title="编辑报价明细（保存后生成新版本）" width="860px">
      <div class="pf-toolbar">
        <PartPicker v-model="editDialog.pendingPart" placeholder="选择配件加入明细" style="width: 280px" @change="onEditPartPicked" />
        <span class="pf-muted">旧版本只读保留，可随时在“版本历史”中查看</span>
      </div>
      <el-table :data="editDialog.items" border stripe size="small" empty-text="无明细">
        <el-table-column type="index" label="#" width="46" align="center" />
        <el-table-column label="类型" width="86">
          <template #default="{ row }"><StatusTag kind="itemType" :value="row.itemType" /></template>
        </el-table-column>
        <el-table-column prop="itemName" label="名称" min-width="150" />
        <el-table-column label="数量" width="120">
          <template #default="{ row }">
            <el-input-number v-model="row.qty" :min="0.01" :precision="2" size="small" style="width: 100px" />
          </template>
        </el-table-column>
        <el-table-column label="单价" width="130">
          <template #default="{ row }">
            <el-input-number v-model="row.unitPrice" :min="0" :precision="2" size="small" style="width: 110px" />
          </template>
        </el-table-column>
        <el-table-column label="折扣率%" width="120">
          <template #default="{ row }">
            <el-input-number v-model="row.discountRate" :min="1" :max="100" size="small" style="width: 100px" />
          </template>
        </el-table-column>
        <el-table-column label="操作" width="70">
          <template #default="{ $index }">
            <el-button link type="danger" @click="editDialog.items.splice($index, 1)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="editDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="acting" @click="saveEdit">保存并生成新版本</el-button>
      </template>
    </el-dialog>

    <!-- 锁货检查 -->
    <el-dialog v-model="lockDialog.visible" title="锁货检查" width="900px">
      <el-alert
        v-if="lockCheck"
        :type="lockCheck.allOk ? 'success' : 'warning'"
        :closable="false"
        show-icon
        :title="lockCheck.summary"
        style="margin-bottom: 10px"
      />
      <el-table :data="lockCheck?.lines ?? []" border stripe size="small" empty-text="无配件锁货需求">
        <el-table-column prop="itemName" label="配件 / 项目" min-width="150" />
        <el-table-column prop="qty" label="需求" width="70" align="right" />
        <el-table-column prop="available" label="可用" width="70" align="right" />
        <el-table-column label="结果" width="80">
          <template #default="{ row }">
            <el-tag :type="row.ok ? 'success' : 'danger'" size="small">{{ row.ok ? '可锁定' : '不足' }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="缺货出路（调拨 / 急采 / 替代件）" min-width="360">
          <template #default="{ row }">
            <template v-if="!row.ok">
              <div v-if="row.transferOptions?.length" class="exit-line">
                <b>调拨：</b>
                <span v-for="(o, i) in row.transferOptions" :key="i" class="exit-item">
                  {{ o.warehouseName }}（可用 {{ o.available }}）
                </span>
              </div>
              <div v-if="row.urgentPurchaseHint" class="exit-line">
                <b>急采：</b>{{ row.urgentPurchaseHint }}
              </div>
              <div v-if="row.substitutes?.length" class="exit-line">
                <b>替代件：</b>
                <span v-for="s in row.substitutes" :key="s.id" class="exit-item">
                  {{ s.partNo }} {{ s.name }}（¥{{ s.retailPrice ?? '—' }}，库存 {{ s.stockQty }}）
                </span>
              </div>
              <span v-if="!row.transferOptions?.length && !row.urgentPurchaseHint && !row.substitutes?.length" class="pf-muted">
                暂无可用出路
              </span>
            </template>
            <span v-else class="pf-muted">无需处理</span>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button v-if="can('quotation:manage')" type="warning" plain :loading="acting" @click="doReleaseLocks">
          释放已锁库存
        </el-button>
        <el-button @click="loadLockCheck">刷新检查</el-button>
        <el-button @click="lockDialog.visible = false">关闭</el-button>
      </template>
    </el-dialog>

    <!-- 版本历史 -->
    <el-dialog v-model="versionDialog.visible" title="报价版本历史" width="820px">
      <el-table :data="versions" border stripe size="small" empty-text="暂无版本记录">
        <el-table-column prop="versionNo" label="版本" width="80" align="center">
          <template #default="{ row }">v{{ row.versionNo }}</template>
        </el-table-column>
        <el-table-column prop="status" label="状态" width="120" />
        <el-table-column label="创建时间" width="170">
          <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
        </el-table-column>
        <el-table-column label="操作" width="110">
          <template #default="{ row }">
            <el-button link type="primary" @click="viewVersion(row)">查看快照</el-button>
          </template>
        </el-table-column>
      </el-table>
      <div v-if="viewingVersion" class="snapshot-box">
        <div class="snapshot-title">
          v{{ viewingVersion.versionNo }} 快照（{{ viewingVersion.status }}）· 合计 ¥{{ viewingSnapshot?.totalAmount ?? '—' }}
        </div>
        <el-table :data="viewingSnapshot?.items ?? []" border size="small">
          <el-table-column prop="itemType" label="类型" width="90" />
          <el-table-column prop="itemName" label="名称" min-width="160" />
          <el-table-column prop="qty" label="数量" width="70" align="right" />
          <el-table-column prop="unitPrice" label="单价" width="90" align="right" />
          <el-table-column prop="discountRate" label="折扣率%" width="80" align="right" />
          <el-table-column prop="lineAmount" label="小计" width="100" align="right" />
        </el-table>
      </div>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import {
  confirmQuotation,
  convertQuotation,
  getQuotation,
  getQuotationVersions,
  lockCheck as fetchLockCheck,
  rejectQuotation,
  releaseLocks,
  sendQuotation,
  submitPriceApproval,
  updateQuotation,
  type QuotationItemInput,
} from '@/api/quotation'
import { getCustomer, getVehicle } from '@/api/master'
import type {
  CustomerRow,
  LockCheckDto,
  PartRow,
  QuotationDetail,
  QuotationVersionDto,
  VehicleRow,
} from '@/api/types'
import { dictOptions } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import { useUserStore } from '@/stores/user'
import { usePerm } from '@/utils/perm'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import PartPicker from '@/components/PartPicker.vue'

const route = useRoute()
const router = useRouter()
const user = useUserStore()
const { can } = usePerm()
const quoteId = Number(route.params.id)

const loading = ref(false)
const acting = ref(false)
const detail = ref<QuotationDetail | null>(null)
const customer = ref<CustomerRow | null>(null)
const vehicle = ref<VehicleRow | null>(null)

const canPriceApproval = computed(
  () =>
    !!detail.value &&
    ['draft', 'sent'].includes(detail.value.status) &&
    can('quotation:manage'),
)

const confirmDialog = reactive({ visible: false, evidence: '' })
const rejectDialog = reactive({ visible: false, reason: '' })
const convertDialog = reactive({ visible: false, woType: 'repair', intakeMileage: 0 })
const priceDialog = reactive({ visible: false, reason: '' })

async function load() {
  loading.value = true
  try {
    detail.value = await getQuotation(quoteId)
    const d = detail.value
    const [c, v] = await Promise.allSettled([getCustomer(d.customerId), getVehicle(d.vehicleId)])
    customer.value = c.status === 'fulfilled' ? c.value : null
    vehicle.value = v.status === 'fulfilled' ? v.value : null
  } finally {
    loading.value = false
  }
}

async function onSend() {
  acting.value = true
  try {
    await sendQuotation(quoteId)
    ElMessage.success('报价单已发送')
    await load()
  } catch (e: any) {
    const msg: string = e?.response?.data?.error ?? ''
    if (msg.includes('底价')) priceDialog.visible = true
  } finally {
    acting.value = false
  }
}

function openPriceApproval() {
  priceDialog.reason = ''
  priceDialog.visible = true
}

async function doPriceApproval() {
  if (!priceDialog.reason.trim()) return ElMessage.warning('低价原因必填')
  acting.value = true
  try {
    const log = await submitPriceApproval(quoteId, {
      reason: priceDialog.reason.trim(),
      operatorId: user.currentId,
    })
    ElMessage.success(`已提交审批 #${log.id}，店长通过后即可发送报价`)
    priceDialog.visible = false
  } finally {
    acting.value = false
  }
}

function openConfirm() {
  confirmDialog.evidence = ''
  confirmDialog.visible = true
}

function openReject() {
  rejectDialog.reason = ''
  rejectDialog.visible = true
}

async function doConfirm() {
  if (!confirmDialog.evidence.trim()) return ElMessage.warning('请录入客户确认证据')
  acting.value = true
  try {
    await confirmQuotation(quoteId, confirmDialog.evidence.trim(), user.currentId)
    ElMessage.success('已记录客户确认并锁定配件库存')
    confirmDialog.visible = false
    await load()
  } finally {
    acting.value = false
  }
}

async function doReject() {
  if (!rejectDialog.reason.trim()) return ElMessage.warning('驳回原因必填')
  acting.value = true
  try {
    await rejectQuotation(quoteId, rejectDialog.reason.trim())
    ElMessage.success('已记录驳回')
    rejectDialog.visible = false
    await load()
  } finally {
    acting.value = false
  }
}

function openConvert() {
  convertDialog.intakeMileage = 0
  convertDialog.visible = true
}

async function doConvert() {
  if (!convertDialog.intakeMileage || convertDialog.intakeMileage <= 0)
    return ElMessage.warning('请填写进场里程')
  acting.value = true
  try {
    const wo = await convertQuotation(quoteId, {
      intakeMileage: convertDialog.intakeMileage,
      operatorId: user.currentId,
      woType: convertDialog.woType,
    })
    ElMessage.success('已生成工单')
    convertDialog.visible = false
    router.push(`/work-orders/${wo.id}`)
  } finally {
    acting.value = false
  }
}

onMounted(load)

// ===== 编辑草稿明细 =====
interface EditRow extends QuotationItemInput {
  qty: number
  unitPrice: number
  discountRate: number
}

const editDialog = reactive({
  visible: false,
  pendingPart: null as PartRow | null,
  items: [] as EditRow[],
})

function openEdit() {
  editDialog.pendingPart = null
  editDialog.items = (detail.value?.items ?? []).map((it) => ({
    itemType: it.itemType,
    refId: it.refId ?? null,
    itemName: it.itemName,
    qualityGrade: it.qualityGrade ?? undefined,
    qty: it.qty,
    unitPrice: it.unitPrice,
    discountRate: it.discountRate,
    lossAssessFlag: it.lossAssessFlag,
  }))
  editDialog.visible = true
}

function onEditPartPicked(part: PartRow | PartRow[] | null) {
  const p = part as PartRow | null
  if (!p) return
  editDialog.items.push({
    itemType: 'part',
    refId: p.id,
    itemName: p.name,
    qualityGrade: p.qualityGrade,
    qty: 1,
    unitPrice: Number(p.retailPrice ?? 0),
    discountRate: 100,
  })
  editDialog.pendingPart = null
}

async function saveEdit() {
  if (!editDialog.items.length) return ElMessage.warning('明细不能为空')
  acting.value = true
  try {
    await updateQuotation(
      quoteId,
      editDialog.items.map((row) => ({
        itemType: row.itemType,
        refId: row.refId ?? null,
        itemName: row.itemName,
        qualityGrade: row.qualityGrade,
        qty: row.qty,
        unitPrice: row.unitPrice,
        discountRate: row.discountRate,
        lossAssessFlag: row.lossAssessFlag,
      })),
    )
    ElMessage.success('已保存并生成新版本')
    editDialog.visible = false
    await load()
  } finally {
    acting.value = false
  }
}

// ===== 锁货检查 =====
const lockDialog = reactive({ visible: false })
const lockCheck = ref<LockCheckDto | null>(null)

async function loadLockCheck() {
  lockCheck.value = await fetchLockCheck(quoteId)
}

async function openLockCheck() {
  lockCheck.value = null
  lockDialog.visible = true
  try {
    lockCheck.value = await fetchLockCheck(quoteId)
  } catch {
    lockDialog.visible = false
  }
}

async function doReleaseLocks() {
  acting.value = true
  try {
    await releaseLocks(quoteId)
    ElMessage.success('已释放报价单锁定库存')
    await loadLockCheck()
    await load()
  } finally {
    acting.value = false
  }
}

// ===== 版本历史 =====
const versionDialog = reactive({ visible: false })
const versions = ref<QuotationVersionDto[]>([])
const viewingVersion = ref<QuotationVersionDto | null>(null)
const viewingSnapshot = ref<{
  totalAmount?: number
  items?: { itemType: string; itemName: string; qty: number; unitPrice: number; discountRate: number; lineAmount: number }[]
} | null>(null)

async function openVersions() {
  versions.value = await getQuotationVersions(quoteId)
  viewingVersion.value = null
  viewingSnapshot.value = null
  versionDialog.visible = true
}

function viewVersion(v: QuotationVersionDto) {
  viewingVersion.value = v
  try {
    viewingSnapshot.value = JSON.parse(v.snapshotJson)
  } catch {
    viewingSnapshot.value = null
  }
}
</script>

<style scoped>
.head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
}

.head-left {
  display: flex;
  align-items: center;
  gap: 12px;
}

.quote-no {
  font-size: 17px;
  font-weight: 700;
}

.head-actions {
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
}

.head-actions .el-button {
  margin-left: 0;
}

.section-title {
  margin: 0 0 10px;
  font-size: 14px;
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

.exit-line {
  font-size: 12px;
  line-height: 1.6;
}

.exit-item {
  margin-right: 8px;
  color: #606266;
}

.snapshot-box {
  margin-top: 12px;
}

.snapshot-title {
  font-weight: 600;
  margin-bottom: 6px;
}
</style>
