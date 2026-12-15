<template>
  <div class="pf-page">
    <div class="pf-card">
      <el-tabs v-model="tab">
        <el-tab-pane label="会员卡" name="card">
          <div class="pf-toolbar">
            <el-select v-model="status" placeholder="全部状态" clearable style="width: 130px" @change="loadCard(1)">
              <el-option v-for="o in statusOptions" :key="o.value" :label="o.label" :value="o.value" />
            </el-select>
            <el-input
              v-model="keyword"
              placeholder="卡号 / 客户 / 手机号"
              clearable
              style="width: 220px"
              @keyup.enter="loadCard(1)"
              @clear="loadCard(1)"
            />
            <el-button type="primary" icon="Search" @click="loadCard(1)">查询</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canManage" content="需前台/财务/店长权限" placement="top">
              <span><el-button type="primary" icon="Plus" disabled>售卡</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openSell">售卡开卡</el-button>
          </div>
          <PfTable
            :columns="cardCols"
            :data="card.rows"
            :loading="card.loading"
            :total="card.total"
            v-model:page="card.page"
            v-model:size="card.size"
            storage-key="card-list"
            @refresh="loadCard()"
            @row-click="openDetail"
          >
            <template #col:cardNo="{ row }">
              <span class="pf-link">{{ row.cardNo }}</span>
            </template>
            <template #col:cardType="{ row }">
              <StatusTag kind="cardType" :value="row.cardType" />
            </template>
            <template #col:status="{ row }">
              <StatusTag kind="cardStatus" :value="row.status" />
            </template>
            <template #col:principalBalance="{ row }">
              <AmountText :value="row.principalBalance" />
            </template>
            <template #col:giftBalance="{ row }">
              <AmountText :value="row.giftBalance" />
            </template>
            <template #col:remainTimes="{ row }">
              {{ row.remainTimes ?? '—' }}
            </template>
            <template #col:expireAt="{ row }">
              {{ row.expireAt || '—' }}
            </template>
          </PfTable>
        </el-tab-pane>

        <el-tab-pane label="卡模板" name="template" lazy>
          <div class="pf-toolbar">
            <span class="pf-muted">模板决定卡类型、售价、有效期与套餐项目；套餐卡必须配置项目明细</span>
            <div class="spacer" />
            <el-tooltip v-if="!canTemplate" content="需店长权限" placement="top">
              <span><el-button type="primary" icon="Plus" disabled>新增模板</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openTemplate()">新增模板</el-button>
          </div>
          <el-table :data="templates" v-loading="templateLoading" border stripe size="small">
            <el-table-column prop="templateCode" label="编码" width="110" />
            <el-table-column prop="name" label="名称" min-width="150" />
            <el-table-column label="类型" width="100">
              <template #default="{ row }">
                <StatusTag kind="cardType" :value="row.cardType" />
              </template>
            </el-table-column>
            <el-table-column label="售价" width="100" align="right">
              <template #default="{ row }"><AmountText :value="row.salePrice" /></template>
            </el-table-column>
            <el-table-column prop="validMonths" label="有效月数" width="90" align="right" />
            <el-table-column label="总次数" width="80" align="right">
              <template #default="{ row }">{{ row.totalTimes ?? '—' }}</template>
            </el-table-column>
            <el-table-column label="赠送" width="90" align="right">
              <template #default="{ row }"><AmountText :value="row.giftAmount" /></template>
            </el-table-column>
            <el-table-column label="项目" min-width="220">
              <template #default="{ row }">
                <span v-if="row.items.length" class="pf-muted">
                  {{ row.items.map((i: any) => `${i.serviceItemName}×${i.times ?? '-'}`).join('、') }}
                </span>
                <span v-else class="pf-muted">—</span>
              </template>
            </el-table-column>
            <el-table-column label="状态" width="80" align="center">
              <template #default="{ row }">
                <el-tag size="small" :type="row.status ? 'success' : 'info'">{{ row.status ? '上架' : '下架' }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="操作" width="80" align="center">
              <template #default="{ row }">
                <el-button link type="primary" :disabled="!canTemplate" @click="openTemplate(row)">编辑</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>
      </el-tabs>
    </div>

    <!-- 售卡 -->
    <el-dialog v-model="sell.visible" title="售卡开卡" width="520px">
      <el-form label-width="90px">
        <el-form-item label="卡模板" required>
          <el-select v-model="sell.templateId" placeholder="选择模板" style="width: 100%">
            <el-option
              v-for="t in activeTemplates"
              :key="t.id"
              :label="`${t.name}（${dictLookup('cardType', t.cardType).label} ¥${t.salePrice}）`"
              :value="t.id"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="客户" required>
          <CustomerPicker v-model="sell.customer" @change="sell.vehicle = null" />
        </el-form-item>
        <el-form-item label="绑定车辆">
          <VehiclePicker v-model="sell.vehicle" :customer-id="sell.customer?.id" />
        </el-form-item>
        <el-alert
          v-if="selectedTemplate"
          type="info"
          :closable="false"
          show-icon
          :title="`售价 ¥${selectedTemplate.salePrice}；有效期 ${selectedTemplate.validMonths} 个月`"
        />
      </el-form>
      <template #footer>
        <el-button @click="sell.visible = false">取消</el-button>
        <el-button type="primary" :loading="sell.saving" @click="submitSell">确认售卡</el-button>
      </template>
    </el-dialog>

    <!-- 充值 -->
    <el-dialog v-model="recharge.visible" :title="`充值 · ${recharge.cardNo}`" width="420px">
      <el-form label-width="80px">
        <el-form-item label="充值金额" required>
          <el-input-number v-model="recharge.amount" :min="0.01" :precision="2" style="width: 100%" />
        </el-form-item>
        <el-form-item label="赠送金额">
          <el-input-number v-model="recharge.gift" :min="0" :precision="2" style="width: 100%" />
        </el-form-item>
        <div class="pf-muted">本金计入卡余额，赠送金额单独记账；充值生成收款结算单。</div>
      </el-form>
      <template #footer>
        <el-button @click="recharge.visible = false">取消</el-button>
        <el-button type="primary" :loading="recharge.saving" @click="submitRecharge">确认充值</el-button>
      </template>
    </el-dialog>

    <!-- 卡详情 -->
    <el-drawer v-model="detail.visible" :title="`会员卡 ${detail.data?.cardNo ?? ''}`" size="640px">
      <template v-if="detail.data">
        <el-descriptions :column="2" border size="small">
          <el-descriptions-item label="卡号">{{ detail.data.cardNo }}</el-descriptions-item>
          <el-descriptions-item label="状态">
            <StatusTag kind="cardStatus" :value="detail.data.status" />
          </el-descriptions-item>
          <el-descriptions-item label="模板">{{ detail.data.templateName }}</el-descriptions-item>
          <el-descriptions-item label="类型">
            <StatusTag kind="cardType" :value="detail.data.cardType" />
          </el-descriptions-item>
          <el-descriptions-item label="客户">{{ detail.data.customerName }}</el-descriptions-item>
          <el-descriptions-item label="电话">{{ detail.data.customerPhone || '—' }}</el-descriptions-item>
          <el-descriptions-item label="绑定车辆">{{ detail.data.plateNo || '—' }}</el-descriptions-item>
          <el-descriptions-item label="有效期">
            {{ detail.data.effectiveAt || '—' }} ~ {{ detail.data.expireAt || '长期' }}
          </el-descriptions-item>
          <el-descriptions-item label="本金余额">
            <AmountText :value="detail.data.principalBalance" />
          </el-descriptions-item>
          <el-descriptions-item label="赠送余额">
            <AmountText :value="detail.data.giftBalance" />
          </el-descriptions-item>
          <el-descriptions-item label="剩余次数">{{ detail.data.remainTimes ?? '—' }}</el-descriptions-item>
          <el-descriptions-item label="售卡结算单">{{ detail.data.soldSettleNo || '—' }}</el-descriptions-item>
        </el-descriptions>

        <div class="detail-actions">
          <el-button
            v-if="canManage && detail.data.cardType === 'stored'"
            type="primary"
            size="small"
            @click="openRecharge(detail.data.cardNo)"
          >充值</el-button>
          <el-button
            v-if="canManage && detail.data.status !== 'refunded'"
            type="warning"
            size="small"
            @click="openRefund(detail.data.cardNo)"
          >退卡申请</el-button>
        </div>

        <template v-if="detail.data.packageItems.length">
          <div class="section-title">套餐项目余次</div>
          <el-table :data="detail.data.packageItems" border size="small">
            <el-table-column prop="serviceItemName" label="服务项目" min-width="160" />
            <el-table-column prop="totalTimes" label="总次数" width="90" align="right" />
            <el-table-column prop="remainTimes" label="剩余" width="90" align="right" />
          </el-table>
        </template>

        <div class="section-title">卡流水</div>
        <el-table :data="detail.data.txns" border size="small">
          <el-table-column label="类型" width="90">
            <template #default="{ row }"><StatusTag kind="cardTxnType" :value="row.txnType" /></template>
          </el-table-column>
          <el-table-column label="本金" width="90" align="right">
            <template #default="{ row }"><AmountText :value="row.amountPrincipal" /></template>
          </el-table-column>
          <el-table-column label="赠送" width="90" align="right">
            <template #default="{ row }"><AmountText :value="row.amountGift" /></template>
          </el-table-column>
          <el-table-column prop="timesChange" label="次数" width="70" align="right" />
          <el-table-column prop="serviceItemName" label="项目" width="120" />
          <el-table-column prop="operatorName" label="操作人" width="90" />
          <el-table-column label="时间" width="140">
            <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
          </el-table-column>
        </el-table>
      </template>
    </el-drawer>

    <!-- 卡模板编辑 -->
    <el-dialog v-model="tpl.visible" :title="tpl.id ? '编辑卡模板' : '新增卡模板'" width="760px">
      <el-form :model="tplForm" label-width="96px">
        <el-row :gutter="12">
          <el-col :span="8">
            <el-form-item label="模板编码" required>
              <el-input v-model="tplForm.templateCode" placeholder="如 CARD001" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="名称" required>
              <el-input v-model="tplForm.name" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="卡类型" required>
              <el-select v-model="tplForm.cardType" style="width: 100%">
                <el-option v-for="o in cardTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="售价">
              <el-input-number v-model="tplForm.salePrice" :min="0" :precision="2" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="有效月数">
              <el-input-number v-model="tplForm.validMonths" :min="0" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col v-if="needsTimes" :span="8">
            <el-form-item label="总次数" required>
              <el-input-number v-model="tplForm.totalTimes" :min="1" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col v-if="tplForm.cardType === 'stored'" :span="8">
            <el-form-item label="赠送金额">
              <el-input-number v-model="tplForm.giftAmount" :min="0" :precision="2" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="折扣率(%)">
              <el-input-number v-model="tplForm.discountRate" :min="1" :max="100" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="每日上限">
              <el-input-number v-model="tplForm.dailyLimit" :min="1" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="状态">
              <el-switch v-model="tplForm.status" active-text="上架" inactive-text="下架" />
            </el-form-item>
          </el-col>
        </el-row>

        <div class="section-title">
          套餐项目
          <el-button link type="primary" icon="Plus" @click="addTplItem">添加项目</el-button>
        </div>
        <el-table :data="tplForm.items" border size="small">
          <el-table-column label="服务项目" min-width="200">
            <template #default="{ row }">
              <el-select v-model="row.serviceItemId" filterable placeholder="选择服务项目" style="width: 100%">
                <el-option v-for="s in serviceOptions" :key="s.id" :label="s.name" :value="s.id" />
              </el-select>
            </template>
          </el-table-column>
          <el-table-column label="可用次数" width="120">
            <template #default="{ row }">
              <el-input-number v-model="row.times" :min="1" style="width: 100%" />
            </template>
          </el-table-column>
          <el-table-column label="扣次倍率" width="110">
            <template #default="{ row }">
              <el-input-number v-model="row.timesCost" :min="0.1" :precision="2" style="width: 100%" />
            </template>
          </el-table-column>
          <el-table-column label="物料说明" min-width="140">
            <template #default="{ row }">
              <el-input v-model="row.materialSpec" />
            </template>
          </el-table-column>
          <el-table-column label="操作" width="70" align="center">
            <template #default="{ $index }">
              <el-button link type="danger" @click="tplForm.items.splice($index, 1)">删除</el-button>
            </template>
          </el-table-column>
        </el-table>
      </el-form>
      <template #footer>
        <el-button @click="tpl.visible = false">取消</el-button>
        <el-button type="primary" :loading="tpl.saving" @click="submitTemplate">保存</el-button>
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
import VehiclePicker from '@/components/VehiclePicker.vue'
import { useUserStore } from '@/stores/user'
import { usePerm } from '@/utils/perm'
import { dictOptions, dictLookup } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import {
  createCardTemplate,
  getCard,
  listCardTemplates,
  listCards,
  rechargeCard,
  sellCard,
  submitCardRefund,
  updateCardTemplate,
} from '@/api/card'
import { listServiceItems } from '@/api/master'
import type {
  CardDetail,
  CardListRow,
  CardTemplateRow,
  CustomerRow,
  ServiceItemRow,
  VehicleRow,
} from '@/api/types'

const user = useUserStore()
const { can } = usePerm()
const canManage = computed(() => can('card:manage'))
const canTemplate = computed(() => can('card:template'))

const tab = ref('card')
const statusOptions = dictOptions('cardStatus')
const cardTypeOptions = dictOptions('cardType')

const status = ref('')
const keyword = ref('')
const card = reactive({ rows: [] as CardListRow[], total: 0, page: 1, size: 20, loading: false })

const cardCols: PfColumn[] = [
  { prop: 'cardNo', label: '卡号', width: 130, fixed: 'left' },
  { prop: 'templateName', label: '卡模板', minWidth: 140 },
  { prop: 'cardType', label: '类型', width: 90 },
  { prop: 'customerName', label: '客户', minWidth: 100 },
  { prop: 'status', label: '状态', width: 100 },
  { prop: 'principalBalance', label: '本金余额', width: 110, align: 'right' },
  { prop: 'giftBalance', label: '赠送余额', width: 110, align: 'right' },
  { prop: 'remainTimes', label: '剩余次数', width: 90, align: 'right' },
  { prop: 'expireAt', label: '有效期至', width: 110 },
]

async function loadCard(reset?: number) {
  if (reset) card.page = reset
  card.loading = true
  try {
    const r = await listCards({
      status: status.value || undefined,
      keyword: keyword.value || undefined,
      page: card.page,
      size: card.size,
    })
    card.rows = r.rows
    card.total = r.total
  } finally {
    card.loading = false
  }
}

// ===== 卡模板 =====
const templates = ref<CardTemplateRow[]>([])
const templateLoading = ref(false)
const serviceOptions = ref<ServiceItemRow[]>([])

async function loadTemplates() {
  templateLoading.value = true
  try {
    templates.value = await listCardTemplates(true)
  } finally {
    templateLoading.value = false
  }
}

const activeTemplates = computed(() => templates.value.filter((t) => t.status))

async function loadServiceOptions() {
  const r = await listServiceItems({ page: 1, size: 100 })
  serviceOptions.value = r.rows
}

// ===== 售卡 =====
const sell = reactive({
  visible: false,
  saving: false,
  templateId: null as number | null,
  customer: null as CustomerRow | null,
  vehicle: null as VehicleRow | null,
})
const selectedTemplate = computed(() =>
  templates.value.find((t) => t.id === sell.templateId) ?? null,
)

async function openSell() {
  if (!templates.value.length) await loadTemplates()
  sell.templateId = null
  sell.customer = null
  sell.vehicle = null
  sell.visible = true
}

async function submitSell() {
  if (!sell.templateId || !sell.customer) {
    ElMessage.warning('请选择卡模板和客户')
    return
  }
  sell.saving = true
  try {
    const r = await sellCard({
      templateId: sell.templateId,
      customerId: sell.customer.id,
      vehicleId: sell.vehicle?.id ?? null,
      operatorId: user.currentId,
    })
    sell.visible = false
    ElMessage.success(`售卡成功：${r.cardNo}${r.settleNo ? `，结算单 ${r.settleNo}` : ''}`)
    loadCard(1)
    loadTemplates()
  } finally {
    sell.saving = false
  }
}

// ===== 充值 =====
const recharge = reactive({
  visible: false,
  saving: false,
  cardNo: '',
  amount: 0,
  gift: 0,
})

function openRecharge(cardNo: string) {
  recharge.amount = 0
  recharge.gift = 0
  recharge.cardNo = cardNo
  recharge.visible = true
}

async function submitRecharge() {
  if (recharge.amount <= 0) {
    ElMessage.warning('充值金额必须大于 0')
    return
  }
  recharge.saving = true
  try {
    const r = await rechargeCard(recharge.cardNo, {
      amount: recharge.amount,
      gift: recharge.gift,
      operatorId: user.currentId,
    })
    recharge.visible = false
    ElMessage.success(`充值成功，结算单 ${r.settleNo}`)
    loadCard()
    if (detail.data?.cardNo === recharge.cardNo) openDetailByNo(recharge.cardNo)
  } finally {
    recharge.saving = false
  }
}

// ===== 退卡申请 =====
async function openRefund(cardNo: string) {
  try {
    const { value } = await ElMessageBox.prompt('请输入退卡原因（终端按退卡规则折算应退金额）', '退卡申请', {
      confirmButtonText: '提交审批',
      cancelButtonText: '取消',
      inputType: 'textarea',
    })
    if (!value?.trim()) return
    const result = await submitCardRefund(cardNo, {
      reason: value.trim(),
      operatorId: user.currentId,
    })
    ElMessage.success(`退卡申请已提交审批（${result.summary}）`)
  } catch {
    /* 用户取消 */
  }
}

// ===== 详情 =====
const detail = reactive({ visible: false, data: null as CardDetail | null })

async function openDetail(row: CardListRow) {
  await openDetailByNo(row.cardNo)
}

async function openDetailByNo(cardNo: string) {
  detail.data = await getCard(cardNo)
  detail.visible = true
}

// ===== 模板编辑 =====
const tpl = reactive({ visible: false, id: 0, saving: false })
const tplForm = reactive({
  templateCode: '',
  name: '',
  cardType: 'stored',
  salePrice: 0,
  validMonths: 12,
  totalTimes: 10 as number | null,
  giftAmount: 0,
  discountRate: 100,
  dailyLimit: 1,
  status: true,
  items: [] as { serviceItemId: number | null; times: number | null; timesCost: number; materialSpec: string }[],
})

const needsTimes = computed(() => ['times', 'period'].includes(tplForm.cardType))

function openTemplate(row?: CardTemplateRow) {
  tpl.id = row?.id ?? 0
  Object.assign(tplForm, {
    templateCode: row?.templateCode ?? '',
    name: row?.name ?? '',
    cardType: row?.cardType ?? 'stored',
    salePrice: row?.salePrice ?? 0,
    validMonths: row?.validMonths ?? 12,
    totalTimes: row?.totalTimes ?? 10,
    giftAmount: row?.giftAmount ?? 0,
    discountRate: row?.discountRate ?? 100,
    dailyLimit: row?.dailyLimit ?? 1,
    status: row?.status ?? true,
    items: (row?.items ?? []).map((i) => ({
      serviceItemId: i.serviceItemId,
      times: i.times ?? 1,
      timesCost: i.timesCost,
      materialSpec: i.materialSpec ?? '',
    })),
  })
  tpl.visible = true
}

function addTplItem() {
  tplForm.items.push({ serviceItemId: null, times: 1, timesCost: 1, materialSpec: '' })
}

async function submitTemplate() {
  if (!tplForm.templateCode.trim() || !tplForm.name.trim()) {
    ElMessage.warning('编码和名称必填')
    return
  }
  if (needsTimes.value && !tplForm.totalTimes) {
    ElMessage.warning('次卡/期限卡必须配置总次数')
    return
  }
  if (tplForm.cardType === 'package' && !tplForm.items.length) {
    ElMessage.warning('套餐卡必须配置项目明细')
    return
  }
  if (tplForm.items.some((i) => !i.serviceItemId)) {
    ElMessage.warning('项目明细未选择服务项目')
    return
  }
  tpl.saving = true
  try {
    const payload = {
      ...tplForm,
      templateCode: tplForm.templateCode.trim(),
      name: tplForm.name.trim(),
      items: tplForm.items.map((i) => ({
        serviceItemId: i.serviceItemId!,
        times: i.times,
        timesCost: i.timesCost,
        materialSpec: i.materialSpec || undefined,
      })),
    }
    if (tpl.id) await updateCardTemplate(tpl.id, payload)
    else await createCardTemplate(payload)
    ElMessage.success('卡模板已保存')
    tpl.visible = false
    loadTemplates()
  } finally {
    tpl.saving = false
  }
}

watch([() => card.page, () => card.size], () => loadCard())
watch(tab, (v) => {
  if (v === 'template' && !templates.value.length) loadTemplates()
})

onMounted(async () => {
  loadCard()
  await Promise.all([loadTemplates(), loadServiceOptions()])
})
</script>

<style scoped>
.detail-actions {
  display: flex;
  gap: 8px;
  margin: 12px 0 4px;
}

.section-title {
  font-size: 13px;
  font-weight: 600;
  margin: 16px 0 8px;
  display: flex;
  align-items: center;
  gap: 8px;
}
</style>
