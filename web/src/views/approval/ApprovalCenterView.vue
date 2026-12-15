<template>
  <div class="pf-page">
    <div class="pf-card">
      <el-tabs v-model="tab" @tab-change="onTabChange">
        <el-tab-pane label="待我审批" name="pending" />
        <el-tab-pane label="我发起的" name="initiated" />
        <el-tab-pane label="已办" name="done" />
        <el-tab-pane label="抄送我的" name="cc" />
      </el-tabs>

      <div class="pf-toolbar">
        <el-select v-model="bizType" placeholder="全部审批类型" clearable style="width: 170px" @change="load">
          <el-option v-for="o in bizTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
        </el-select>
        <el-button type="primary" icon="Refresh" @click="load">刷新</el-button>
        <div class="spacer" />
        <el-button v-if="canSubmit" icon="PriceTag" @click="openPriceAdjust">价格调整申请</el-button>
        <el-button v-if="canSubmit" icon="Connection" @click="openMerge">客户合并申请</el-button>
        <el-alert
          style="padding: 3px 10px; width: auto"
          type="info"
          :closable="false"
          show-icon
          title="审批按当前节点角色校验；演示请切换右上角身份"
        />
      </div>

      <el-table v-loading="loading" :data="rows" border stripe size="small" :empty-text="emptyText">
        <el-table-column prop="id" label="审批单号" width="90" align="center" />
        <el-table-column label="类型" width="130">
          <template #default="{ row }">
            <StatusTag kind="approvalBizType" :value="row.bizType" />
          </template>
        </el-table-column>
        <el-table-column label="业务单号" width="150">
          <template #default="{ row }">{{ row.bizNo || (row.bizId ? `#${row.bizId}` : '-') }}</template>
        </el-table-column>
        <el-table-column prop="summary" label="摘要" min-width="230" show-overflow-tooltip />
        <el-table-column label="金额" width="110" align="right">
          <template #default="{ row }"><AmountText :value="row.amount" /></template>
        </el-table-column>
        <el-table-column prop="reason" label="申请原因" min-width="150" show-overflow-tooltip />
        <el-table-column label="状态" width="90" align="center">
          <template #default="{ row }">
            <StatusTag kind="approval" :value="row.status" />
          </template>
        </el-table-column>
        <el-table-column label="流程" width="130" align="center">
          <template #default="{ row }">
            <el-tag type="warning" size="small">{{ row.currentStep }}/{{ row.stepCount }}</el-tag>
            <span class="pf-muted"> {{ roleLabel(row.currentRole) }}</span>
          </template>
        </el-table-column>
        <el-table-column prop="requesterId" label="申请人" width="80" align="center">
          <template #default="{ row }">#{{ row.requesterId }}</template>
        </el-table-column>
        <el-table-column label="提交时间" width="140">
          <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
        </el-table-column>
        <el-table-column label="操作" width="190" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" @click="openDetail(row)">详情</el-button>
            <template v-if="tab === 'pending' && row.status === 'pending' && can('approval:approve')">
              <el-button link type="success" @click="openApprove(row)">通过</el-button>
              <el-button link type="danger" @click="openReject(row)">驳回</el-button>
            </template>
          </template>
        </el-table-column>
      </el-table>
    </div>

    <el-drawer v-model="detail.visible" title="审批详情" size="560px">
      <template v-if="detail.row">
        <el-descriptions :column="1" border size="small">
          <el-descriptions-item label="审批单号">#{{ detail.row.id }}</el-descriptions-item>
          <el-descriptions-item label="状态">
            <StatusTag kind="approval" :value="detail.row.status" />
            <span v-if="detail.row.consumedAt" class="pf-muted" style="margin-left: 8px">
              业务动作已执行（{{ fmtDateTime(detail.row.consumedAt) }}）
            </span>
          </el-descriptions-item>
          <el-descriptions-item label="类型">
            <StatusTag kind="approvalBizType" :value="detail.row.bizType" />
          </el-descriptions-item>
          <el-descriptions-item label="业务单据">
            {{ detail.row.bizNo || (detail.row.bizId ? `#${detail.row.bizId}` : '-') }}
          </el-descriptions-item>
          <el-descriptions-item label="摘要">{{ detail.row.summary }}</el-descriptions-item>
          <el-descriptions-item label="申请原因">{{ detail.row.reason }}</el-descriptions-item>
          <el-descriptions-item label="涉及金额">
            <AmountText :value="detail.row.amount" />
          </el-descriptions-item>
          <el-descriptions-item label="申请人">#{{ detail.row.requesterId }}</el-descriptions-item>
          <el-descriptions-item label="提交时间">{{ fmtDateTime(detail.row.createdAt) }}</el-descriptions-item>
        </el-descriptions>

        <template v-if="ctxFields.length || ctxTables.length">
          <h4 class="section-title">审批上下文</h4>
          <el-descriptions v-if="ctxFields.length" :column="1" border size="small">
            <el-descriptions-item v-for="f in ctxFields" :key="f.label" :label="f.label">
              <AmountText v-if="f.kind === 'money'" :value="f.value" />
              <template v-else>{{ f.value ?? '-' }}</template>
            </el-descriptions-item>
          </el-descriptions>
          <div v-for="t in ctxTables" :key="t.title" class="ctx-table">
            <div class="ctx-table-title">{{ t.title }}</div>
            <el-table :data="t.rows" border stripe size="small">
              <el-table-column
                v-for="c in t.cols"
                :key="c.prop"
                :label="c.label"
                :width="c.width"
                align="left"
              >
                <template #default="{ row }">
                  <AmountText v-if="c.kind === 'money'" :value="row[c.prop]" />
                  <el-tag
                    v-else-if="c.kind === 'bool'"
                    size="small"
                    :type="row[c.prop] ? 'success' : 'danger'"
                  >
                    {{ row[c.prop] ? c.trueText ?? '是' : c.falseText ?? '否' }}
                  </el-tag>
                  <template v-else>{{ row[c.prop] ?? '-' }}</template>
                </template>
              </el-table-column>
            </el-table>
          </div>
        </template>

        <template v-if="showRawSnapshot">
          <h4 class="section-title">快照数据</h4>
          <pre class="snapshot">{{ prettySnapshot }}</pre>
        </template>

        <h4 class="section-title">审批链</h4>
        <el-timeline class="timeline">
          <el-timeline-item
            v-for="step in chain"
            :key="step.step"
            :timestamp="step.decidedAt ? fmtDateTime(step.decidedAt) : '待处理'"
            :type="stepType(step.status)"
            :hollow="step.status === 'pending'"
          >
            <b>第 {{ step.step }} 步 · {{ roleLabel(step.roleCode) }}</b>
            <span class="pf-muted">
              （{{ stepStatusLabel(step.status) }}<template v-if="step.approverId"> · 审批人 #{{ step.approverId }}</template>）
            </span>
            <div v-if="step.comment" class="pf-muted">{{ step.comment }}</div>
          </el-timeline-item>
        </el-timeline>

        <h4 class="section-title">抄送</h4>
        <div v-if="ccList.length" class="cc-list">
          <el-tag v-for="c in ccList" :key="c.id" size="small" type="info">
            {{ c.userName || `用户 #${c.userId}` }}{{ c.readAt ? '（已读）' : '（未读）' }}
          </el-tag>
        </div>
        <div v-else class="pf-muted" style="margin-bottom: 8px">暂无抄送人</div>
        <div v-if="canSubmit || can('approval:approve')" class="cc-add">
          <el-select
            v-model="ccUserIds"
            multiple
            filterable
            placeholder="选择抄送人"
            style="flex: 1"
            :loading="usersLoading"
          >
            <el-option
              v-for="u in userOptions"
              :key="u.id"
              :label="`${u.realName || u.username}（#${u.id}）`"
              :value="u.id"
            />
          </el-select>
          <el-button type="primary" :loading="ccAdding" :disabled="!ccUserIds.length" @click="doAddCc">
            添加抄送
          </el-button>
        </div>
      </template>
    </el-drawer>

    <el-dialog v-model="approveDialog.visible" title="审批通过" width="460px">
      <el-alert
        v-if="approveDialog.row && approveDialog.row.currentStep >= approveDialog.row.stepCount"
        type="warning"
        :closable="false"
        show-icon
        title="这是终审节点，通过后业务动作立即执行"
        style="margin-bottom: 12px"
      />
      <p class="pf-muted">{{ approveDialog.row?.summary }}</p>
      <el-input v-model="approveDialog.comment" type="textarea" :rows="2" placeholder="审批意见（可选）" />
      <template #footer>
        <el-button @click="approveDialog.visible = false">取消</el-button>
        <el-button type="success" :loading="acting" @click="doApprove">确认通过</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="rejectDialog.visible" title="审批驳回" width="460px">
      <p class="pf-muted">{{ rejectDialog.row?.summary }}</p>
      <el-input v-model="rejectDialog.comment" type="textarea" :rows="3" placeholder="驳回原因（必填）" />
      <template #footer>
        <el-button @click="rejectDialog.visible = false">取消</el-button>
        <el-button type="danger" :loading="acting" @click="doReject">确认驳回</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="priceDlg.visible" title="价格调整申请" width="500px">
      <el-form label-width="96px">
        <el-form-item label="配件" required>
          <PartPicker v-model="priceDlg.part" @change="onPricePartChange" />
        </el-form-item>
        <el-form-item label="当前零售价">
          <AmountText :value="priceDlg.part?.retailPrice" />
        </el-form-item>
        <el-form-item label="新零售价">
          <el-input-number v-model="priceDlg.retailPrice" :min="0" :precision="2" :value-on-clear="null" placeholder="不调整留空" style="width: 100%" />
        </el-form-item>
        <el-form-item label="最低售价">
          <el-input-number v-model="priceDlg.minSalePrice" :min="0" :precision="2" :value-on-clear="null" placeholder="不调整留空" style="width: 100%" />
        </el-form-item>
        <el-form-item label="生效日期">
          <el-date-picker v-model="priceDlg.effectiveFrom" type="date" value-format="YYYY-MM-DD" placeholder="默认今天" style="width: 100%" />
        </el-form-item>
        <el-form-item label="调整原因" required>
          <el-input v-model="priceDlg.reason" type="textarea" :rows="3" placeholder="调价原因（必填）" />
        </el-form-item>
        <div class="pf-muted">提交后由店长审批，通过后自动更新配件零售价及生效的最低售价策略。</div>
      </el-form>
      <template #footer>
        <el-button @click="priceDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="priceDlg.saving" @click="doPriceAdjust">提交申请</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="mergeDlg.visible" title="客户合并申请" width="520px">
      <el-form label-width="96px">
        <el-form-item label="源客户" required>
          <CustomerPicker v-model="mergeDlg.source" />
        </el-form-item>
        <el-form-item label="目标客户" required>
          <CustomerPicker v-model="mergeDlg.target" />
        </el-form-item>
        <el-form-item label="合并原因" required>
          <el-input v-model="mergeDlg.reason" type="textarea" :rows="3" placeholder="合并原因（必填）" />
        </el-form-item>
        <div class="pf-muted">源客户的历史单据、挂账与车辆将合并至目标客户；源客户被停用，审批通过后执行。</div>
      </el-form>
      <template #footer>
        <el-button @click="mergeDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="mergeDlg.saving" @click="doMerge">提交申请</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import {
  addCc,
  approve,
  getApproval,
  listApprovals,
  listCc,
  reject,
  submitCustomerMerge,
  submitPriceAdjust,
} from '@/api/approval'
import { listUsers } from '@/api/master'
import type {
  ApprovalCcDto,
  ApprovalDto,
  ApprovalStep,
  CustomerRow,
  PartRow,
  UserOption,
} from '@/api/types'
import { dictLookup, dictOptions } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import { useUserStore } from '@/stores/user'
import { useStoreStore } from '@/stores/store'
import { usePerm } from '@/utils/perm'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import PartPicker from '@/components/PartPicker.vue'
import CustomerPicker from '@/components/CustomerPicker.vue'

const user = useUserStore()
const storeStore = useStoreStore()
const { can } = usePerm()
const canSubmit = computed(() => can('approval:submit') || can('master:manage'))

const tab = ref('pending')
const bizType = ref('')
const bizTypeOptions = dictOptions('approvalBizType')
const rows = ref<ApprovalDto[]>([])
const loading = ref(false)
const acting = ref(false)

const emptyText = computed(() => {
  if (tab.value === 'pending') return '暂无待审批单'
  if (tab.value === 'initiated') return '暂无我发起的审批'
  if (tab.value === 'done') return '暂无已办审批'
  return '暂无抄送给我的审批'
})

const roleLabels: Record<string, string> = {
  manager: '店长',
  finance: '财务',
  sa: '前台',
  tech: '技师',
  keeper: '库管',
  foreman: '班组长',
  qc: '质检',
}

const stepStatusLabels: Record<string, string> = {
  pending: '待处理',
  approved: '已通过',
  rejected: '已驳回',
}

const detail = reactive({ visible: false, row: null as ApprovalDto | null })
const ccList = ref<ApprovalCcDto[]>([])
const ccUserIds = ref<number[]>([])
const userOptions = ref<UserOption[]>([])
const usersLoading = ref(false)
const ccAdding = ref(false)

const approveDialog = reactive({
  visible: false,
  row: null as ApprovalDto | null,
  comment: '',
})

const rejectDialog = reactive({
  visible: false,
  row: null as ApprovalDto | null,
  comment: '',
})

const priceDlg = reactive({
  visible: false,
  saving: false,
  part: null as PartRow | null,
  retailPrice: null as number | null,
  minSalePrice: null as number | null,
  effectiveFrom: '',
  reason: '',
})

const mergeDlg = reactive({
  visible: false,
  saving: false,
  source: null as CustomerRow | null,
  target: null as CustomerRow | null,
  reason: '',
})

function roleLabel(code: string) {
  return roleLabels[code] ?? code
}

function stepStatusLabel(status: string) {
  return stepStatusLabels[status] ?? status
}

function stepType(status: string): 'success' | 'danger' | 'primary' {
  if (status === 'approved') return 'success'
  if (status === 'rejected') return 'danger'
  return 'primary'
}

function storeLabel(id?: number | null) {
  if (id == null) return '-'
  return storeStore.list.find((s) => s.id === id)?.name ?? `门店${id}`
}

const chain = computed<ApprovalStep[]>(() => {
  if (!detail.row?.chainJson) return []
  try {
    return JSON.parse(detail.row.chainJson) as ApprovalStep[]
  } catch {
    return []
  }
})

const snapshot = computed<Record<string, any> | null>(() => {
  const raw = detail.row?.snapshotJson
  if (!raw) return null
  try {
    const obj = JSON.parse(raw)
    return obj && typeof obj === 'object' ? (obj as Record<string, any>) : null
  } catch {
    return null
  }
})

const prettySnapshot = computed(() => {
  const raw = detail.row?.snapshotJson
  if (!raw) return ''
  try {
    return JSON.stringify(JSON.parse(raw), null, 2)
  } catch {
    return raw
  }
})

interface CtxField {
  label: string
  value: any
  kind?: 'money' | 'text'
}

interface CtxCol {
  prop: string
  label: string
  kind?: 'money' | 'bool'
  width?: number
  trueText?: string
  falseText?: string
}

interface CtxTable {
  title: string
  rows: Record<string, any>[]
  cols: CtxCol[]
}

const ctxFields = computed<CtxField[]>(() => {
  const s = snapshot.value
  if (!s || !detail.row) return []
  const type = detail.row.bizType
  const num = (v: any) => (typeof v === 'number' ? v : v == null ? null : Number(v))
  if (type === 'wo_discount') {
    return [
      { label: '整单金额', value: num(s.gross), kind: 'money' },
      { label: '优惠金额', value: num(s.discount), kind: 'money' },
      { label: '优惠上限', value: num(s.cap), kind: 'money' },
      { label: '预估成本', value: num(s.estimatedCost), kind: 'money' },
      { label: '优惠前毛利', value: num(s.grossProfit), kind: 'money' },
      { label: '毛利率', value: s.grossMarginRate != null ? `${s.grossMarginRate}%` : '-' },
      { label: '优惠后毛利', value: num(s.afterDiscountProfit), kind: 'money' },
    ]
  }
  if (type === 'credit') {
    return [
      { label: '客户', value: s.customerName },
      { label: '信用额度', value: num(s.creditLimit), kind: 'money' },
      { label: '当前未结挂账', value: num(s.openAr), kind: 'money' },
      { label: '本单挂账金额', value: num(s.creditAmount), kind: 'money' },
      { label: '最长账龄', value: s.oldestCreditDays != null ? `${s.oldestCreditDays} 天` : '-' },
      { label: '超额金额', value: num(s.overLimit), kind: 'money' },
    ]
  }
  if (type === 'settlement_amount') {
    return [
      { label: '原结算金额', value: num(s.oldAmount), kind: 'money' },
      { label: '新结算金额', value: num(s.newAmount), kind: 'money' },
      { label: '已收金额', value: num(s.paid), kind: 'money' },
    ]
  }
  if (type === 'transfer') {
    return [
      { label: '调拨单号', value: s.transferNo },
      { label: '调出仓', value: s.fromWarehouseId != null ? `仓 #${s.fromWarehouseId}` : '-' },
      { label: '调入仓', value: s.toWarehouseId != null ? `仓 #${s.toWarehouseId}` : '-' },
      { label: '调出方', value: storeLabel(s.fromStoreId) },
      { label: '调入方', value: storeLabel(s.toStoreId) },
      { label: '调拨性质', value: s.nature ? dictLookup('transferNature', s.nature).label : '-' },
    ]
  }
  if (type === 'price_adjust') {
    const oldR = num(s.oldRetailPrice)
    const newR = num(s.newRetailPrice)
    return [
      { label: '配件', value: `${s.partNo ?? ''} ${s.partName ?? ''}`.trim() || '-' },
      { label: '原零售价', value: oldR, kind: 'money' },
      {
        label: '新零售价',
        value: newR,
        kind: 'money',
      },
      { label: '调整幅度', value: oldR != null && newR != null ? `${newR >= oldR ? '+' : ''}${(newR - oldR).toFixed(2)}` : '-' },
      { label: '最低售价', value: num(s.minSalePrice), kind: 'money' },
      { label: '生效日期', value: s.effectiveFrom ?? '-' },
    ]
  }
  if (type === 'customer_merge') {
    return [
      { label: '源客户', value: `${s.sourceNo ?? ''} ${s.sourceName ?? ''}`.trim() || `#${s.sourceId}` },
      { label: '目标客户', value: `${s.targetNo ?? ''} ${s.targetName ?? ''}`.trim() || `#${s.targetId}` },
    ]
  }
  if (type === 'commission_rule') {
    const target = s.targetUserId
      ? `员工 #${s.targetUserId}`
      : s.targetRole
        ? `角色：${dictLookup('roleCode', s.targetRole).label}`
        : '不限对象'
    const valueText =
      s.calcMode === 'fixed' ? `固定 ${num(s.rate)} 元/条` : `按计提基数 ${num(s.rate)}%`
    return [
      { label: '操作', value: s.action === 'update' ? '修改规则' : '新建规则' },
      { label: '规则名称', value: s.ruleName ?? '-' },
      { label: '提成类型', value: dictLookup('commissionType', s.commissionType).label },
      { label: '适用对象', value: target },
      { label: '计算方式', value: valueText },
      { label: '生效日期', value: s.effectiveFrom ?? '-' },
      { label: '规则状态', value: s.isActive ? '启用' : '停用' },
      { label: '备注', value: s.remark || '-' },
    ]
  }
  if (type === 'purchase_mismatch') {
    const po = num(s.poAmount) ?? 0
    const inb = num(s.inboundAmount) ?? 0
    const inv = num(s.invoiceAmount) ?? 0
    return [
      { label: '采购单号', value: s.poNo ?? '-' },
      { label: '订单不含税金额', value: po, kind: 'money' },
      { label: '入库不含税金额', value: inb, kind: 'money' },
      { label: '发票不含税金额', value: inv, kind: 'money' },
      { label: '订单-入库差异', value: Math.round((po - inb) * 100) / 100, kind: 'money' },
      { label: '订单-发票差异', value: Math.round((po - inv) * 100) / 100, kind: 'money' },
    ]
  }
  if (type === 'purchase') {
    const srcLabel = s.source ? dictLookup('requisitionSource', s.source).label : '-'
    return [
      { label: '采购申请单号', value: s.reqNo ?? detail.row.bizNo ?? '-' },
      { label: '申请来源', value: srcLabel },
      { label: '关联工单', value: s.woId ? `#${s.woId}` : '-' },
      { label: '申请原因', value: s.reason ?? detail.row.reason },
    ]
  }
  if (type === 'stock_adjust') {
    if (s.kind === 'stocktake') {
      return [
        { label: '盘点单号', value: s.stocktakeNo ?? '-' },
        { label: '盘点仓库', value: s.warehouseId != null ? `仓 #${s.warehouseId}` : '-' },
      ]
    }
    return [
      { label: '配件', value: s.partId != null ? `#${s.partId}` : s.partNo ?? '-' },
      { label: '仓库', value: s.warehouseId != null ? `仓 #${s.warehouseId}` : '-' },
      { label: '原数量', value: s.oldQty ?? '-' },
      { label: '目标数量', value: s.newQty ?? '-' },
      { label: '差异数量', value: s.diffQty ?? '-' },
      { label: '原因', value: s.reason ?? '-' },
    ]
  }
  if (type === 'refund') {
    if (s.noSource) {
      return [
        { label: '退货方式', value: '无单退货（需审批后生成退货单）' },
        { label: '退货原因', value: s.reason ?? detail.row.reason },
        { label: '备注', value: s.remark || '-' },
        { label: '退入仓库', value: s.warehouseId != null ? `仓 #${s.warehouseId}` : '默认仓' },
      ]
    }
    return []
  }
  const fields: CtxField[] = []
  for (const [k, v] of Object.entries(s)) {
    if (v == null || typeof v === 'object') continue
    fields.push({ label: k, value: String(v) })
  }
  return fields
})

const ctxTables = computed<CtxTable[]>(() => {
  const s = snapshot.value
  if (!s || !detail.row) return []
  const type = detail.row.bizType
  const tables: CtxTable[] = []
  if (type === 'purchase') {
    if (Array.isArray(s.items) && s.items.length) {
      tables.push({
        title: '申请明细',
        rows: s.items,
        cols: [
          { prop: 'partId', label: '配件', width: 80 },
          { prop: 'qty', label: '数量', width: 90 },
          { prop: 'remark', label: '备注' },
        ],
      })
    }
    if (Array.isArray(s.priceHistory) && s.priceHistory.length) {
      tables.push({
        title: '历史采购价参考',
        rows: s.priceHistory,
        cols: [
          { prop: 'partName', label: '配件名称' },
          { prop: 'lastPrice', label: '最近价', kind: 'money', width: 100 },
          { prop: 'minPrice', label: '最低价', kind: 'money', width: 100 },
          { prop: 'maxPrice', label: '最高价', kind: 'money', width: 100 },
          { prop: 'orderCount', label: '订单数', width: 80 },
        ],
      })
    }
  }
  if (type === 'stock_adjust' && s.kind === 'stocktake' && Array.isArray(s.items)) {
    tables.push({
      title: '盘点差异明细',
      rows: s.items,
      cols: [
        { prop: 'PartId', label: '配件ID', width: 80 },
        { prop: 'BookQty', label: '账面', width: 80 },
        { prop: 'ActualQty', label: '实盘', width: 80 },
        { prop: 'DiffQty', label: '差异', width: 80 },
        { prop: 'ReasonCategory', label: '差异原因', width: 95 },
        { prop: 'CostPrice', label: '成本价', kind: 'money', width: 95 },
      ],
    })
  }
  if (type === 'transfer' && Array.isArray(s.items)) {
    tables.push({
      title: '调拨明细',
      rows: s.items,
      cols: [
        { prop: 'partId', label: '配件ID', width: 80 },
        { prop: 'batchNo', label: '批次号', width: 140 },
        { prop: 'qty', label: '数量', width: 90 },
      ],
    })
  }
  if (type === 'refund' && s.noSource && Array.isArray(s.items)) {
    tables.push({
      title: '无单退货明细',
      rows: s.items.map((it: any) => ({
        ...it,
        serialNosText: Array.isArray(it.serialNos) ? it.serialNos.join(',') : it.serialNos ?? '-',
      })),
      cols: [
        { prop: 'partNo', label: '配件编码', width: 100 },
        { prop: 'partName', label: '配件名称' },
        { prop: 'qty', label: '数量', width: 70 },
        { prop: 'unitPrice', label: '退货单价', kind: 'money', width: 95 },
        { prop: 'amount', label: '金额', kind: 'money', width: 95 },
        {
          prop: 'resellable',
          label: '处置',
          kind: 'bool',
          width: 90,
          trueText: '可再销售',
          falseText: '报废',
        },
        { prop: 'batchNo', label: '批次', width: 100 },
        { prop: 'serialNosText', label: '序列号', width: 140 },
      ],
    })
  }
  return tables
})

const showRawSnapshot = computed(
  () =>
    !!detail.row?.snapshotJson &&
    ctxFields.value.length === 0 &&
    ctxTables.value.length === 0,
)

async function load() {
  loading.value = true
  try {
    rows.value = await listApprovals(tab.value, bizType.value || undefined)
  } finally {
    loading.value = false
  }
}

function onTabChange() {
  if (detail.visible) detail.visible = false
  load()
}

async function loadCc(id: number) {
  try {
    ccList.value = await listCc(id)
  } catch {
    ccList.value = []
  }
}

async function refreshDetail(id: number) {
  try {
    const fresh = await getApproval(id)
    if (detail.row?.id === id) detail.row = fresh
  } catch {
    /* keep current row */
  }
}

async function openDetail(row: ApprovalDto) {
  detail.row = row
  detail.visible = true
  ccUserIds.value = []
  ccList.value = []
  ensureUsers()
  await Promise.all([loadCc(row.id), refreshDetail(row.id)])
}

async function ensureUsers() {
  if (userOptions.value.length) return
  usersLoading.value = true
  try {
    userOptions.value = await listUsers()
  } finally {
    usersLoading.value = false
  }
}

async function doAddCc() {
  if (!detail.row || !ccUserIds.value.length) return
  ccAdding.value = true
  try {
    await addCc(detail.row.id, ccUserIds.value, user.currentId)
    ElMessage.success('已添加抄送')
    ccUserIds.value = []
    await loadCc(detail.row.id)
  } finally {
    ccAdding.value = false
  }
}

function openApprove(row: ApprovalDto) {
  approveDialog.row = row
  approveDialog.comment = ''
  approveDialog.visible = true
}

function openReject(row: ApprovalDto) {
  rejectDialog.row = row
  rejectDialog.comment = ''
  rejectDialog.visible = true
}

async function doApprove() {
  if (!approveDialog.row) return
  acting.value = true
  try {
    const result = await approve(approveDialog.row.id, {
      approverId: user.currentId,
      comment: approveDialog.comment || undefined,
    })
    ElMessage.success(result.status === 'approved' ? '审批已通过，业务动作已执行' : '已通过，进入下一审批节点')
    approveDialog.visible = false
    await load()
  } finally {
    acting.value = false
  }
}

async function doReject() {
  if (!rejectDialog.row) return
  if (!rejectDialog.comment.trim()) return ElMessage.warning('驳回原因必填')
  acting.value = true
  try {
    await reject(rejectDialog.row.id, {
      approverId: user.currentId,
      comment: rejectDialog.comment.trim(),
    })
    ElMessage.success('已驳回')
    rejectDialog.visible = false
    await load()
  } finally {
    acting.value = false
  }
}

function openPriceAdjust() {
  priceDlg.part = null
  priceDlg.retailPrice = null
  priceDlg.minSalePrice = null
  priceDlg.effectiveFrom = ''
  priceDlg.reason = ''
  priceDlg.visible = true
}

function onPricePartChange(part: PartRow | PartRow[] | null) {
  const p = Array.isArray(part) ? part[0] ?? null : part
  if (p) priceDlg.retailPrice = p.retailPrice ?? null
}

async function doPriceAdjust() {
  if (!priceDlg.part) return ElMessage.warning('请选择配件')
  if (priceDlg.retailPrice == null && priceDlg.minSalePrice == null) {
    return ElMessage.warning('新零售价与最低售价至少填写一项')
  }
  if (!priceDlg.reason.trim()) return ElMessage.warning('调整原因必填')
  priceDlg.saving = true
  try {
    const created = await submitPriceAdjust({
      partId: priceDlg.part.id,
      retailPrice: priceDlg.retailPrice,
      minSalePrice: priceDlg.minSalePrice,
      effectiveFrom: priceDlg.effectiveFrom || null,
      reason: priceDlg.reason.trim(),
      operatorId: user.currentId,
    })
    ElMessage.success(`价格调整申请已提交（审批单 #${created.id}）`)
    priceDlg.visible = false
    tab.value = 'initiated'
    await load()
  } finally {
    priceDlg.saving = false
  }
}

function openMerge() {
  mergeDlg.source = null
  mergeDlg.target = null
  mergeDlg.reason = ''
  mergeDlg.visible = true
}

async function doMerge() {
  if (!mergeDlg.source || !mergeDlg.target) return ElMessage.warning('请选择源客户与目标客户')
  if (mergeDlg.source.id === mergeDlg.target.id) return ElMessage.warning('源客户与目标客户不能相同')
  if (!mergeDlg.reason.trim()) return ElMessage.warning('合并原因必填')
  mergeDlg.saving = true
  try {
    const created = await submitCustomerMerge({
      sourceId: mergeDlg.source.id,
      targetId: mergeDlg.target.id,
      reason: mergeDlg.reason.trim(),
      operatorId: user.currentId,
    })
    ElMessage.success(`客户合并申请已提交（审批单 #${created.id}）`)
    mergeDlg.visible = false
    tab.value = 'initiated'
    await load()
  } finally {
    mergeDlg.saving = false
  }
}

onMounted(async () => {
  load()
  if (canSubmit.value || can('approval:approve')) ensureUsers()
})
</script>

<style scoped>
.section-title {
  margin: 18px 0 8px;
  font-size: 14px;
}

.timeline {
  padding-left: 4px;
}

.ctx-table {
  margin-top: 10px;
}

.ctx-table-title {
  font-size: 13px;
  color: #606266;
  margin-bottom: 6px;
}

.cc-list {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  margin-bottom: 8px;
}

.cc-add {
  display: flex;
  gap: 8px;
  align-items: center;
}

.snapshot {
  background: #f6f8fa;
  border: 1px solid #ebeef5;
  border-radius: 4px;
  padding: 10px;
  font-size: 12px;
  line-height: 1.6;
  max-height: 260px;
  overflow: auto;
}
</style>
