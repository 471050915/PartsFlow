<template>
  <div class="pf-page">
    <div class="pf-card">
      <div class="pf-toolbar">
        <el-radio-group v-model="tab" @change="onTabChange">
          <el-radio-button v-for="t in allowedTabs" :key="t.value" :value="t.value">
            {{ t.label }}
          </el-radio-button>
        </el-radio-group>

        <template v-if="tab !== 'rules'">
          <el-date-picker
            v-model="range"
            type="daterange"
            value-format="YYYY-MM-DD"
            :clearable="false"
            start-placeholder="开始日期"
            end-placeholder="结束日期"
            style="width: 250px"
          />
        </template>
        <el-button type="primary" icon="Search" :loading="loading" @click="reload">查询</el-button>
        <el-button icon="RefreshLeft" @click="resetFilters">重置</el-button>

        <div class="spacer" />

        <template v-if="tab === 'records' && canSettle">
          <el-button type="success" plain :disabled="selectedIds.length === 0" @click="batchConfirm">
            批量确认{{ selectedIds.length ? `（${selectedIds.length}）` : '' }}
          </el-button>
          <el-button type="primary" :disabled="selectedIds.length === 0" @click="batchPay">
            批量发放{{ selectedIds.length ? `（${selectedIds.length}）` : '' }}
          </el-button>
        </template>
        <template v-if="tab === 'rules'">
          <el-button v-if="can('commission:rule')" type="primary" icon="Plus" @click="openRuleDialog('create')">
            新建规则
          </el-button>
          <el-button
            v-else-if="has('commission:view')"
            type="primary"
            icon="Plus"
            @click="openRuleDialog('requestCreate')"
          >
            申请新建规则
          </el-button>
        </template>
      </div>

      <!-- 次级筛选 -->
      <div class="pf-toolbar sub-filter">
        <template v-if="tab === 'my'">
          <el-select v-model="filterStatus" placeholder="全部状态" clearable style="width: 130px">
            <el-option v-for="o in statusOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
          <el-select v-model="filterType" placeholder="全部提成类型" clearable style="width: 160px">
            <el-option v-for="o in typeOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
        </template>
        <template v-else-if="tab === 'summary'">
          <el-select v-model="filterUserId" placeholder="全部员工" clearable filterable style="width: 180px">
            <el-option
              v-for="u in userOptions"
              :key="u.id"
              :label="`${u.realName}（${u.username}）`"
              :value="u.id"
            />
          </el-select>
          <el-select v-model="filterType" placeholder="全部提成类型" clearable style="width: 160px">
            <el-option v-for="o in typeOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
          <span class="pf-muted">按员工汇总区间内的计提基数与各状态提成；点击员工行可下钻明细</span>
        </template>
        <template v-else-if="tab === 'records'">
          <el-select v-model="filterUserId" placeholder="全部员工" clearable filterable style="width: 180px">
            <el-option
              v-for="u in userOptions"
              :key="u.id"
              :label="`${u.realName}（${u.username}）`"
              :value="u.id"
            />
          </el-select>
          <el-select v-model="filterType" placeholder="全部提成类型" clearable style="width: 160px">
            <el-option v-for="o in typeOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
          <el-select v-model="filterStatus" placeholder="全部状态" clearable style="width: 130px">
            <el-option v-for="o in statusOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
          <el-select v-model="filterSourceType" placeholder="全部来源" clearable style="width: 130px">
            <el-option v-for="o in sourceOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
          <el-input
            v-model="filterKeyword"
            placeholder="单号 / 员工 / 规则"
            clearable
            style="width: 200px"
            @keyup.enter="reload"
            @clear="reload"
          />
        </template>
        <template v-else>
          <el-select v-model="filterType" placeholder="全部提成类型" clearable style="width: 160px">
            <el-option v-for="o in typeOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
          <el-checkbox v-model="includeInactive">含已停用规则</el-checkbox>
        </template>
      </div>

      <!-- 技术提成表 / 员工汇总 -->
      <template v-if="tab === 'summary'">
        <el-table
          v-loading="loading"
          :data="summaryRows"
          border
          stripe
          size="small"
          show-summary
          :summary-method="summarySummary"
          empty-text="该区间无提成记录"
          @row-click="drillUser"
        >
          <el-table-column type="index" label="#" width="46" align="center" />
          <el-table-column prop="userName" label="员工" min-width="130" />
          <el-table-column prop="recordCount" label="记录数" width="90" align="right" />
          <el-table-column label="计提基数" width="135" align="right">
            <template #default="{ row }"><AmountText :value="row.baseTotal" /></template>
          </el-table-column>
          <el-table-column label="待确认" width="120" align="right">
            <template #default="{ row }"><AmountText :value="row.pendingAmount" /></template>
          </el-table-column>
          <el-table-column label="已确认" width="120" align="right">
            <template #default="{ row }"><AmountText :value="row.confirmedAmount" /></template>
          </el-table-column>
          <el-table-column label="已发放" width="120" align="right">
            <template #default="{ row }"><AmountText :value="row.paidAmount" /></template>
          </el-table-column>
          <el-table-column label="已冲回" width="120" align="right">
            <template #default="{ row }">
              <span :class="{ 'reverse-text': row.reversedAmount > 0 }">
                <AmountText :value="row.reversedAmount" />
              </span>
            </template>
          </el-table-column>
          <el-table-column label="有效合计" width="130" align="right">
            <template #default="{ row }">
              <strong><AmountText :value="row.activeAmount" /></strong>
            </template>
          </el-table-column>
        </el-table>
      </template>

      <!-- 我的提成 -->
      <template v-else-if="tab === 'my'">
        <div class="stat-row">
          <div class="stat-card">
            <div class="stat-label">待确认</div>
            <div class="stat-value"><AmountText :value="mySummary?.pendingAmount ?? 0" /></div>
          </div>
          <div class="stat-card">
            <div class="stat-label">已确认</div>
            <div class="stat-value"><AmountText :value="mySummary?.confirmedAmount ?? 0" /></div>
          </div>
          <div class="stat-card">
            <div class="stat-label">已发放</div>
            <div class="stat-value success"><AmountText :value="mySummary?.paidAmount ?? 0" /></div>
          </div>
          <div class="stat-card">
            <div class="stat-label">已冲回</div>
            <div class="stat-value danger"><AmountText :value="mySummary?.reversedAmount ?? 0" /></div>
          </div>
          <div class="stat-card">
            <div class="stat-label">有效合计（待确认+已确认+已发放）</div>
            <div class="stat-value"><AmountText :value="mySummary?.activeAmount ?? 0" /></div>
          </div>
        </div>
        <el-table
          v-loading="loading"
          :data="rows"
          border
          stripe
          size="small"
          empty-text="该区间暂无我的提成记录"
        >
          <el-table-column prop="settleDate" label="计提日期" width="110" />
          <el-table-column label="来源" width="200">
            <template #default="{ row }">
              <StatusTag kind="commissionSourceType" :value="row.sourceType" />
              <span class="source-no">{{ row.sourceNo }}</span>
            </template>
          </el-table-column>
          <el-table-column label="提成类型" width="125">
            <template #default="{ row }"><StatusTag kind="commissionType" :value="row.commissionType" /></template>
          </el-table-column>
          <el-table-column prop="ruleName" label="命中规则" min-width="160" show-overflow-tooltip />
          <el-table-column label="计提基数" width="120" align="right">
            <template #default="{ row }"><AmountText :value="row.baseAmount" /></template>
          </el-table-column>
          <el-table-column label="比例/定额" width="100" align="right">
            <template #default="{ row }">{{ rateText(row.calcMode, row.rate) }}</template>
          </el-table-column>
          <el-table-column label="提成金额" width="125" align="right">
            <template #default="{ row }">
              <strong><AmountText :value="row.commissionAmount" /></strong>
            </template>
          </el-table-column>
          <el-table-column label="状态" width="95" align="center">
            <template #default="{ row }"><StatusTag kind="commissionStatus" :value="row.status" /></template>
          </el-table-column>
          <el-table-column label="发放/冲回" min-width="190">
            <template #default="{ row }">
              <StatusCell :row="row" />
            </template>
          </el-table-column>
        </el-table>
        <div class="pf-table-footer">
          <el-pagination
            :current-page="page"
            :page-size="size"
            :total="total"
            :page-sizes="[10, 20, 50, 100]"
            layout="total, sizes, prev, pager, next"
            background
            small
            @current-change="onPageChange"
            @size-change="onSizeChange"
          />
        </div>
      </template>

      <!-- 提成明细 -->
      <template v-else-if="tab === 'records'">
        <el-table
          ref="recordTableRef"
          v-loading="loading"
          :data="rows"
          row-key="id"
          border
          stripe
          size="small"
          empty-text="该筛选条件无提成记录"
          @selection-change="onSelectionChange"
        >
          <el-table-column v-if="canSettle" type="selection" width="44" reserve-selection />
          <el-table-column prop="settleDate" label="计提日期" width="105" />
          <el-table-column prop="userName" label="员工" width="100" show-overflow-tooltip />
          <el-table-column label="提成类型" width="125">
            <template #default="{ row }"><StatusTag kind="commissionType" :value="row.commissionType" /></template>
          </el-table-column>
          <el-table-column label="来源单号" width="175">
            <template #default="{ row }">
              <StatusTag kind="commissionSourceType" :value="row.sourceType" />
              <span class="source-no">{{ row.sourceNo }}</span>
            </template>
          </el-table-column>
          <el-table-column prop="settlementNo" label="结算单号" width="150" show-overflow-tooltip />
          <el-table-column prop="ruleName" label="命中规则" min-width="150" show-overflow-tooltip />
          <el-table-column label="计提基数" width="110" align="right">
            <template #default="{ row }"><AmountText :value="row.baseAmount" /></template>
          </el-table-column>
          <el-table-column label="比例/定额" width="100" align="right">
            <template #default="{ row }">{{ rateText(row.calcMode, row.rate) }}</template>
          </el-table-column>
          <el-table-column label="提成金额" width="115" align="right">
            <template #default="{ row }">
              <strong><AmountText :value="row.commissionAmount" /></strong>
            </template>
          </el-table-column>
          <el-table-column label="状态" width="90" align="center">
            <template #default="{ row }"><StatusTag kind="commissionStatus" :value="row.status" /></template>
          </el-table-column>
          <el-table-column label="发放/冲回" min-width="190">
            <template #default="{ row }">
              <StatusCell :row="row" />
            </template>
          </el-table-column>
        </el-table>
        <div class="pf-table-footer">
          <el-pagination
            :current-page="page"
            :page-size="size"
            :total="total"
            :page-sizes="[10, 20, 50, 100]"
            layout="total, sizes, prev, pager, next"
            background
            small
            @current-change="onPageChange"
            @size-change="onSizeChange"
          />
        </div>
      </template>

      <!-- 提成规则 -->
      <template v-else>
        <el-alert
          type="info"
          :closable="false"
          show-icon
          title="规则按门店独立维护；命中优先级：指定员工 > 指定角色 > 全员通用，同优先级取生效日期最新；返工工单不计提成。财务可提交规则变更申请，由店长在审批中心审批通过后生效。"
          style="margin-bottom: 8px"
        />
        <el-table
          v-loading="loading"
          :data="ruleRows"
          border
          stripe
          size="small"
          empty-text="暂无提成规则"
        >
          <el-table-column prop="ruleName" label="规则名称" min-width="170" show-overflow-tooltip />
          <el-table-column label="提成类型" width="125">
            <template #default="{ row }">
              <StatusTag kind="commissionType" :value="row.commissionType" />
            </template>
          </el-table-column>
          <el-table-column label="适用对象" min-width="150">
            <template #default="{ row }">{{ targetText(row) }}</template>
          </el-table-column>
          <el-table-column label="计算方式" width="110">
            <template #default="{ row }">
              <StatusTag kind="commissionCalcMode" :value="row.calcMode" />
            </template>
          </el-table-column>
          <el-table-column label="比例/定额" width="105" align="right">
            <template #default="{ row }">{{ rateText(row.calcMode, row.rate) }}</template>
          </el-table-column>
          <el-table-column label="生效日期" width="110">
            <template #default="{ row }">{{ fmtDate(row.effectiveFrom) }}</template>
          </el-table-column>
          <el-table-column label="状态" width="80" align="center">
            <template #default="{ row }">
              <el-tag :type="row.isActive ? 'success' : 'info'" size="small">
                {{ row.isActive ? '启用' : '停用' }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column prop="remark" label="备注" min-width="150" show-overflow-tooltip>
            <template #default="{ row }">{{ row.remark || '—' }}</template>
          </el-table-column>
          <el-table-column label="操作" width="140" fixed="right">
            <template #default="{ row }">
              <template v-if="can('commission:rule')">
                <el-button link type="primary" size="small" @click="openRuleDialog('edit', row)">编辑</el-button>
                <el-button
                  v-if="row.isActive"
                  link
                  type="danger"
                  size="small"
                  @click="disableRule(row)"
                >
                  停用
                </el-button>
              </template>
              <template v-else-if="has('commission:view')">
                <el-button
                  v-if="row.isActive"
                  link
                  type="warning"
                  size="small"
                  @click="openRuleDialog('requestUpdate', row)"
                >
                  申请修改
                </el-button>
                <span v-else class="pf-muted">已停用</span>
              </template>
            </template>
          </el-table-column>
        </el-table>
      </template>
    </div>

    <el-dialog
      v-model="ruleDialog.visible"
      :title="ruleDialogTitle"
      width="580px"
      :close-on-click-modal="false"
    >
      <el-form label-width="92px">
        <el-form-item label="规则名称" required>
          <el-input
            v-model="ruleForm.ruleName"
            maxlength="64"
            show-word-limit
            placeholder="如：技师工时提成 15%"
          />
        </el-form-item>
        <el-form-item label="提成类型" required>
          <el-select v-model="ruleForm.commissionType" style="width: 100%">
            <el-option v-for="o in typeOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item label="适用对象">
          <div class="target-box">
            <el-radio-group v-model="ruleForm.targetMode">
              <el-radio-button value="none">全员通用</el-radio-button>
              <el-radio-button value="role">指定角色</el-radio-button>
              <el-radio-button value="user">指定员工</el-radio-button>
            </el-radio-group>
            <el-select
              v-if="ruleForm.targetMode === 'role'"
              v-model="ruleForm.targetRole"
              placeholder="选择角色"
              style="width: 180px; margin-top: 6px"
            >
              <el-option v-for="o in roleOptions" :key="o.value" :label="o.label" :value="o.value" />
            </el-select>
            <el-select
              v-else-if="ruleForm.targetMode === 'user'"
              v-model="ruleForm.targetUserId"
              filterable
              placeholder="选择员工"
              style="width: 220px; margin-top: 6px"
            >
              <el-option
                v-for="u in userOptions"
                :key="u.id"
                :label="`${u.realName}（${u.username}）`"
                :value="u.id"
              />
            </el-select>
            <div class="pf-muted target-hint">
              适用对象只能是全员、指定角色、指定员工三者之一；指定员工优先级最高
            </div>
          </div>
        </el-form-item>
        <el-form-item label="计算方式" required>
          <el-radio-group v-model="ruleForm.calcMode">
            <el-radio-button value="percent">按比例 %</el-radio-button>
            <el-radio-button value="fixed">固定金额</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item :label="ruleForm.calcMode === 'percent' ? '提成比例' : '固定金额'" required>
          <el-input-number
            v-model="ruleForm.rate"
            :min="0.01"
            :max="ruleForm.calcMode === 'percent' ? 100 : 100000"
            :precision="2"
            :step="1"
            style="width: 180px"
          />
          <span class="rate-hint">
            {{ ruleForm.calcMode === 'percent' ? '%（按计提基数计提）' : '元/条（按件定额）' }}
          </span>
        </el-form-item>
        <el-form-item label="生效日期">
          <el-date-picker
            v-model="ruleForm.effectiveFrom"
            type="date"
            value-format="YYYY-MM-DD"
            style="width: 180px"
          />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="ruleForm.isActive" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="ruleForm.remark" type="textarea" :rows="2" maxlength="255" placeholder="选填" />
        </el-form-item>
        <el-form-item v-if="isRequestMode" label="申请原因" required>
          <el-input
            v-model="ruleDialog.reason"
            type="textarea"
            :rows="2"
            maxlength="200"
            placeholder="说明调整原因，供店长审批"
          />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="ruleDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="ruleDialog.submitting" @click="submitRuleDialog">
          {{ isRequestMode ? '提交审批' : '保存' }}
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, defineComponent, h, onMounted, reactive, ref, type PropType } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  commissionSummary,
  confirmCommissions,
  createCommissionRule,
  disableCommissionRule,
  listCommissionRules,
  listCommissions,
  listMyCommissions,
  myCommissionSummary,
  payCommissions,
  submitCommissionRuleRequest,
  updateCommissionRule,
} from '@/api/commission'
import { listUsers } from '@/api/master'
import type {
  CommissionRecordRow,
  CommissionRuleInput,
  CommissionRuleRow,
  CommissionSummaryRow,
  UserOption,
} from '@/api/types'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import { dictLookup, dictOptions } from '@/utils/dict'
import { daysAgoStr, fmtAmount, fmtDate, fmtDateTime, todayStr } from '@/utils/format'
import { usePerm } from '@/utils/perm'

type TabKey = 'summary' | 'records' | 'my' | 'rules'
type RuleDialogMode = 'create' | 'edit' | 'requestCreate' | 'requestUpdate'

const StatusCell = defineComponent({
  props: {
    row: { type: Object as PropType<CommissionRecordRow>, required: true },
  },
  setup(props) {
    return () => {
      const r = props.row
      if (r.status === 'reversed') {
        return h('span', { class: 'reverse-text' }, r.reverseReason || '已冲回')
      }
      if (r.paidAt) {
        return h('span', { class: 'pf-muted' }, `发放 ${fmtDateTime(r.paidAt)}`)
      }
      if (r.confirmedAt) {
        return h('span', { class: 'pf-muted' }, `确认 ${fmtDateTime(r.confirmedAt)}`)
      }
      return h('span', { class: 'pf-muted' }, '—')
    }
  },
})

const ALL_TABS: { value: TabKey; label: string; perm: string[] }[] = [
  { value: 'summary', label: '技师提成表', perm: ['commission:view'] },
  { value: 'records', label: '提成明细', perm: ['commission:view'] },
  { value: 'my', label: '我的提成', perm: ['commission:self'] },
  { value: 'rules', label: '提成规则', perm: ['commission:view', 'commission:rule'] },
]

const route = useRoute()
const { has, can } = usePerm()
const allowedTabs = computed(() => ALL_TABS.filter((t) => t.perm.some((p) => has(p))))
const initialTab: TabKey = (() => {
  const hit = allowedTabs.value.find((t) => t.value === String(route.query.tab))
  return hit?.value ?? allowedTabs.value[0]?.value ?? 'my'
})()
const tab = ref<TabKey>(initialTab)
const canSettle = computed(() => can('commission:settle'))

const typeOptions = dictOptions('commissionType')
const statusOptions = dictOptions('commissionStatus')
const sourceOptions = dictOptions('commissionSourceType')
const roleOptions = dictOptions('roleCode')

const loading = ref(false)
const range = ref<[string, string]>([daysAgoStr(90), todayStr()])
const filterUserId = ref<number | null>(null)
const filterType = ref('')
const filterStatus = ref('')
const filterSourceType = ref('')
const filterKeyword = ref('')
const includeInactive = ref(false)

const rows = ref<CommissionRecordRow[]>([])
const total = ref(0)
const page = ref(1)
const size = ref(20)
const summaryRows = ref<CommissionSummaryRow[]>([])
const mySummary = ref<CommissionSummaryRow | null>(null)
const ruleRows = ref<CommissionRuleRow[]>([])
const userOptions = ref<UserOption[]>([])

const recordTableRef = ref<any>(null)
const selectedIds = ref<number[]>([])

function rateText(mode: string, rate: number) {
  const v = String(Math.round(Number(rate) * 10000) / 10000)
  return mode === 'fixed' ? `¥${v}/条` : `${v}%`
}

function targetText(row: CommissionRuleRow) {
  if (row.targetUserId) {
    return row.targetUserName
      ? `${row.targetUserName}（员工 #${row.targetUserId}）`
      : `员工 #${row.targetUserId}`
  }
  if (row.targetRole) return `角色：${dictLookup('roleCode', row.targetRole).label}`
  return '全员通用'
}

function summarySummary({ columns }: { columns: any[] }) {
  const sums: string[] = []
  const list = summaryRows.value
  const keyMap: Record<string, keyof CommissionSummaryRow> = {
    计提基数: 'baseTotal',
    待确认: 'pendingAmount',
    已确认: 'confirmedAmount',
    已发放: 'paidAmount',
    已冲回: 'reversedAmount',
    有效合计: 'activeAmount',
  }
  columns.forEach((col, index) => {
    if (index === 0) return (sums[index] = '合计')
    if (index === 1) return (sums[index] = `${list.length} 人`)
    if (col.label === '记录数') {
      return (sums[index] = String(list.reduce((a, r) => a + r.recordCount, 0)))
    }
    const key = keyMap[col.label as string]
    sums[index] = key
      ? '¥' + list.reduce((a, r) => a + Number(r[key] ?? 0), 0).toFixed(2)
      : ''
  })
  return sums
}

async function load() {
  loading.value = true
  try {
    if (tab.value === 'my') {
      const type = filterType.value || undefined
      const [res, sums] = await Promise.all([
        listMyCommissions({
          from: range.value[0],
          to: range.value[1],
          status: filterStatus.value || undefined,
          commissionType: type,
          page: page.value,
          size: size.value,
        }),
        myCommissionSummary({ from: range.value[0], to: range.value[1], commissionType: type }),
      ])
      rows.value = res.rows
      total.value = res.total
      mySummary.value = sums[0] ?? null
    } else if (tab.value === 'records') {
      const res = await listCommissions({
        from: range.value[0],
        to: range.value[1],
        userId: filterUserId.value ?? undefined,
        status: filterStatus.value || undefined,
        sourceType: filterSourceType.value || undefined,
        commissionType: filterType.value || undefined,
        keyword: filterKeyword.value.trim() || undefined,
        page: page.value,
        size: size.value,
      })
      rows.value = res.rows
      total.value = res.total
    } else if (tab.value === 'summary') {
      summaryRows.value = await commissionSummary({
        from: range.value[0],
        to: range.value[1],
        userId: filterUserId.value ?? undefined,
        commissionType: filterType.value || undefined,
      })
    } else {
      ruleRows.value = await listCommissionRules({
        includeInactive: includeInactive.value || undefined,
        commissionType: filterType.value || undefined,
      })
    }
  } finally {
    loading.value = false
  }
}

function reload() {
  page.value = 1
  selectedIds.value = []
  recordTableRef.value?.clearSelection()
  load()
}

function resetFilters() {
  range.value = [daysAgoStr(90), todayStr()]
  filterUserId.value = null
  filterType.value = ''
  filterStatus.value = ''
  filterSourceType.value = ''
  filterKeyword.value = ''
  includeInactive.value = false
  reload()
}

function onTabChange() {
  reload()
}

function onPageChange(p: number) {
  page.value = p
  load()
}

function onSizeChange(s: number) {
  size.value = s
  page.value = 1
  load()
}

function onSelectionChange(sel: CommissionRecordRow[]) {
  selectedIds.value = sel.map((r) => r.id)
}

function drillUser(row: CommissionSummaryRow) {
  if (!has('commission:view')) return
  filterUserId.value = row.userId
  filterStatus.value = ''
  filterSourceType.value = ''
  filterKeyword.value = ''
  filterType.value = ''
  tab.value = 'records'
  reload()
}

async function batchConfirm() {
  if (!selectedIds.value.length) return
  const ids = [...selectedIds.value]
  try {
    await ElMessageBox.confirm(
      `确认选中的 ${ids.length} 条提成记录？确认后状态变为「已确认」，可进入发放。`,
      '批量确认',
      { type: 'warning', confirmButtonText: '确认', cancelButtonText: '取消' },
    )
  } catch {
    return
  }
  try {
    const r = await confirmCommissions(ids)
    ElMessage.success(`已确认 ${r.updated} 条，合计 ¥${fmtAmount(r.totalAmount)}`)
    recordTableRef.value?.clearSelection()
    selectedIds.value = []
    await load()
  } catch {
    /* 拦截器已提示错误 */
  }
}

async function batchPay() {
  if (!selectedIds.value.length) return
  const ids = [...selectedIds.value]
  try {
    await ElMessageBox.confirm(
      `发放选中的 ${ids.length} 条提成记录？请确认对应提成已完成确认再发放。`,
      '批量发放',
      { type: 'warning', confirmButtonText: '发放', cancelButtonText: '取消' },
    )
  } catch {
    return
  }
  try {
    const r = await payCommissions(ids)
    ElMessage.success(`已发放 ${r.updated} 条，合计 ¥${fmtAmount(r.totalAmount)}`)
    recordTableRef.value?.clearSelection()
    selectedIds.value = []
    await load()
  } catch {
    /* 拦截器已提示错误 */
  }
}

// ===== 规则维护 / 变更申请 =====

interface RuleForm {
  ruleName: string
  commissionType: string
  targetMode: 'none' | 'role' | 'user'
  targetRole: string
  targetUserId: number | null
  calcMode: string
  rate: number
  effectiveFrom: string
  isActive: boolean
  remark: string
}

const ruleForm = reactive<RuleForm>({
  ruleName: '',
  commissionType: 'wo_labor',
  targetMode: 'none',
  targetRole: '',
  targetUserId: null,
  calcMode: 'percent',
  rate: 10,
  effectiveFrom: todayStr(),
  isActive: true,
  remark: '',
})

const ruleDialog = reactive({
  visible: false,
  mode: 'create' as RuleDialogMode,
  ruleId: null as number | null,
  reason: '',
  submitting: false,
})

const isRequestMode = computed(
  () => ruleDialog.mode === 'requestCreate' || ruleDialog.mode === 'requestUpdate',
)

const ruleDialogTitle = computed(() => {
  switch (ruleDialog.mode) {
    case 'create':
      return '新建提成规则'
    case 'edit':
      return `编辑提成规则 #${ruleDialog.ruleId}`
    case 'requestCreate':
      return '申请新建提成规则'
    default:
      return `申请修改提成规则 #${ruleDialog.ruleId}`
  }
})

function fillRuleForm(row?: CommissionRuleRow) {
  ruleForm.ruleName = row?.ruleName ?? ''
  ruleForm.commissionType = row?.commissionType ?? 'wo_labor'
  ruleForm.targetMode = row?.targetUserId ? 'user' : row?.targetRole ? 'role' : 'none'
  ruleForm.targetRole = row?.targetRole ?? ''
  ruleForm.targetUserId = row?.targetUserId ?? null
  ruleForm.calcMode = row?.calcMode ?? 'percent'
  ruleForm.rate = Number(row?.rate ?? 10)
  ruleForm.effectiveFrom = row?.effectiveFrom ? row.effectiveFrom.slice(0, 10) : todayStr()
  ruleForm.isActive = row?.isActive ?? true
  ruleForm.remark = row?.remark ?? ''
}

function openRuleDialog(mode: RuleDialogMode, row?: CommissionRuleRow) {
  ruleDialog.mode = mode
  ruleDialog.ruleId = row?.id ?? null
  ruleDialog.reason = ''
  fillRuleForm(row)
  ruleDialog.visible = true
}

function buildRuleInput(): CommissionRuleInput {
  return {
    ruleName: ruleForm.ruleName.trim(),
    commissionType: ruleForm.commissionType,
    targetRole: ruleForm.targetMode === 'role' ? ruleForm.targetRole || null : null,
    targetUserId: ruleForm.targetMode === 'user' ? ruleForm.targetUserId : null,
    calcMode: ruleForm.calcMode,
    rate: ruleForm.rate,
    effectiveFrom: ruleForm.effectiveFrom || null,
    isActive: ruleForm.isActive,
    remark: ruleForm.remark.trim() || null,
  }
}

function validateRuleForm(): string | null {
  if (!ruleForm.ruleName.trim()) return '规则名称必填'
  if (ruleForm.ruleName.trim().length > 64) return '规则名称不能超过 64 字'
  if (!ruleForm.commissionType) return '请选择提成类型'
  if (ruleForm.targetMode === 'role' && !ruleForm.targetRole) return '请选择适用角色'
  if (ruleForm.targetMode === 'user' && !ruleForm.targetUserId) return '请选择指定员工'
  if (!ruleForm.rate || ruleForm.rate <= 0) return '提成比例/金额必须大于 0'
  if (ruleForm.calcMode === 'percent' && ruleForm.rate > 100) return '提成比例不能超过 100%'
  if (ruleForm.calcMode === 'fixed' && ruleForm.rate > 100000) return '固定提成金额过大'
  if (isRequestMode.value && !ruleDialog.reason.trim()) return '请填写申请原因'
  return null
}

async function submitRuleDialog() {
  const err = validateRuleForm()
  if (err) {
    ElMessage.warning(err)
    return
  }
  const payload = buildRuleInput()
  ruleDialog.submitting = true
  try {
    if (ruleDialog.mode === 'create') {
      await createCommissionRule(payload)
      ElMessage.success('提成规则已创建')
    } else if (ruleDialog.mode === 'edit' && ruleDialog.ruleId) {
      await updateCommissionRule(ruleDialog.ruleId, payload)
      ElMessage.success('提成规则已更新')
    } else {
      const r = await submitCommissionRuleRequest({
        action: ruleDialog.mode === 'requestCreate' ? 'create' : 'update',
        ruleId: ruleDialog.mode === 'requestUpdate' ? ruleDialog.ruleId : null,
        rule: payload,
        reason: ruleDialog.reason.trim(),
      })
      ElMessage.success(`已提交审批（#${r.approvalId}），等待店长审批`)
    }
    ruleDialog.visible = false
    await load()
  } catch {
    /* 拦截器已提示错误 */
  } finally {
    ruleDialog.submitting = false
  }
}

async function disableRule(row: CommissionRuleRow) {
  try {
    await ElMessageBox.confirm(
      `确认停用规则「${row.ruleName}」？停用后新计提不再命中该规则，历史提成记录不受影响。`,
      '停用规则',
      { type: 'warning', confirmButtonText: '停用', cancelButtonText: '取消' },
    )
  } catch {
    return
  }
  try {
    await disableCommissionRule(row.id)
    ElMessage.success('规则已停用')
    await load()
  } catch {
    /* 拦截器已提示错误 */
  }
}

async function loadUserOptions() {
  try {
    userOptions.value = await listUsers()
  } catch {
    userOptions.value = []
  }
}

onMounted(() => {
  loadUserOptions()
  load()
})
</script>

<style scoped>
.sub-filter {
  padding: 8px 10px;
  background: #f7f8fa;
  border-radius: 4px;
}

.source-no {
  margin-left: 4px;
}

.stat-row {
  display: flex;
  gap: 10px;
  flex-wrap: wrap;
  margin-bottom: 10px;
}

.stat-card {
  flex: 1 1 140px;
  min-width: 140px;
  padding: 10px 12px;
  background: #f7f8fa;
  border: 1px solid #ebeef5;
  border-radius: 4px;
}

.stat-label {
  font-size: 12px;
  color: #909399;
  margin-bottom: 4px;
}

.stat-value {
  font-size: 18px;
  font-weight: 600;
  color: #303133;
  font-variant-numeric: tabular-nums;
}

.stat-value.success {
  color: #67c23a;
}

.stat-value.danger {
  color: #f56c6c;
}

.reverse-text {
  color: #f56c6c;
  font-size: 12px;
  line-height: 1.4;
}

.pf-table-footer {
  display: flex;
  justify-content: flex-end;
  padding-top: 10px;
}

.target-box {
  width: 100%;
}

.target-hint {
  margin-top: 4px;
  line-height: 1.4;
}

.rate-hint {
  margin-left: 8px;
  color: #909399;
  font-size: 12px;
}
</style>
