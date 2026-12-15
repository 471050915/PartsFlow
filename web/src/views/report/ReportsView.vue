<template>
  <div class="pf-page">
    <div class="pf-card">
      <div class="pf-toolbar">
        <el-radio-group v-model="tab" @change="onTabChange">
          <el-radio-button v-for="t in allowedTabs" :key="t.value" :value="t.value">
            {{ t.label }}
          </el-radio-button>
        </el-radio-group>

        <template v-if="tab !== 'slow'">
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
        <template v-else>
          <span class="pf-muted">无出库天数 ≥</span>
          <el-input-number v-model="slowDays" :min="1" :max="3650" style="width: 110px" />
        </template>

        <el-button type="primary" icon="Search" :loading="loading" @click="load">查询</el-button>
        <template v-if="tab === 'ranking'">
          <span class="pf-muted">Top</span>
          <el-input-number v-model="top" :min="5" :max="100" :step="5" style="width: 100px" />
        </template>
      </div>

      <el-alert
        v-if="scopeHint"
        type="info"
        :closable="false"
        show-icon
        :title="scopeHint"
        style="margin-bottom: 8px"
      />

      <!-- 日营收 -->
      <template v-if="tab === 'revenue'">
        <el-table v-loading="loading" :data="revenueRows" border stripe size="small" show-summary :summary-method="revenueSummary" empty-text="该区间无收款数据">
          <el-table-column prop="day" label="日期" width="130" />
          <el-table-column label="支付方式" width="120">
            <template #default="{ row }"><StatusTag kind="payMethod" :value="row.payMethod" /></template>
          </el-table-column>
          <el-table-column label="金额" width="150" align="right">
            <template #default="{ row }"><AmountText :value="row.amount" /></template>
          </el-table-column>
          <el-table-column prop="payCount" label="笔数" width="100" align="right" />
        </el-table>
      </template>

      <!-- 技师业绩 -->
      <template v-else-if="tab === 'tech'">
        <el-table v-loading="loading" :data="techRows" border stripe size="small" show-summary :summary-method="techSummary" empty-text="该区间无技师工时">
          <el-table-column type="index" label="#" width="46" align="center" />
          <el-table-column prop="techName" label="技师" min-width="140" />
          <el-table-column prop="woCount" label="工单数" width="110" align="right" />
          <el-table-column label="工时产值" width="150" align="right">
            <template #default="{ row }"><AmountText :value="row.laborAmount" /></template>
          </el-table-column>
        </el-table>
      </template>

      <!-- 呆滞件 -->
      <template v-else-if="tab === 'slow'">
        <el-alert
          v-if="costMasked"
          type="info"
          :closable="false"
          show-icon
          title="成本金额已按角色脱敏（需要 data:cost:view 权限，演示可切换身份为店长/库管）"
          style="margin-bottom: 8px"
        />
        <el-table v-loading="loading" :data="slowRows" border stripe size="small" empty-text="无呆滞件">
          <el-table-column type="index" label="#" width="46" align="center" />
          <el-table-column prop="partNo" label="配件编码" width="130" />
          <el-table-column prop="partName" label="配件名称" min-width="170" show-overflow-tooltip />
          <el-table-column prop="warehouseName" label="仓库" width="120" />
          <el-table-column prop="qty" label="库存数量" width="100" align="right" />
          <el-table-column label="成本金额" width="130" align="right">
            <template #default="{ row }">
              <span v-if="row.costAmount === null" class="pf-muted" title="无 data:cost:view 权限">已脱敏</span>
              <AmountText v-else :value="row.costAmount" />
            </template>
          </el-table-column>
          <el-table-column label="最近出库" width="140">
            <template #default="{ row }">{{ row.lastOutAt ? fmtDateTime(row.lastOutAt) : '从未出库' }}</template>
          </el-table-column>
          <el-table-column label="呆滞天数" width="110" align="right">
            <template #default="{ row }">
              <el-tag :type="row.idleDays >= 180 ? 'danger' : row.idleDays >= 90 ? 'warning' : 'info'" size="small">
                {{ row.idleDays }} 天
              </el-tag>
            </template>
          </el-table-column>
        </el-table>
      </template>

      <!-- 客户排行 -->
      <template v-else>
        <el-table v-loading="loading" :data="rankingRows" border stripe size="small" empty-text="该区间无客户收款">
          <el-table-column label="排名" width="70" align="center">
            <template #default="{ $index }">
              <el-tag v-if="$index < 3" :type="['danger', 'warning', 'success'][$index]" effect="dark" size="small">
                {{ $index + 1 }}
              </el-tag>
              <span v-else>{{ $index + 1 }}</span>
            </template>
          </el-table-column>
          <el-table-column prop="customerNo" label="客户编号" width="120" />
          <el-table-column prop="customerName" label="客户" min-width="150" />
          <el-table-column prop="settleCount" label="结算单数" width="110" align="right" />
          <el-table-column label="实收合计" width="150" align="right">
            <template #default="{ row }"><AmountText :value="row.paidTotal" /></template>
          </el-table-column>
          <el-table-column label="最近付款" width="140">
            <template #default="{ row }">{{ row.lastPaidAt ? fmtDateTime(row.lastPaidAt) : '—' }}</template>
          </el-table-column>
        </el-table>
      </template>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import {
  customerRanking,
  dailyRevenue,
  slowMoving,
  techPerformance,
} from '@/api/report'
import type {
  CustomerRankRow,
  DailyRevenueRow,
  SlowMovingRow,
  TechPerfRow,
} from '@/api/types'
import { daysAgoStr, fmtDateTime, todayStr } from '@/utils/format'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import { usePerm } from '@/utils/perm'

type TabKey = 'revenue' | 'tech' | 'slow' | 'ranking'

const ALL_TABS: { value: TabKey; label: string; perm: string }[] = [
  { value: 'revenue', label: '日营收', perm: 'report:revenue' },
  { value: 'tech', label: '技师业绩', perm: 'report:tech' },
  { value: 'slow', label: '呆滞件', perm: 'report:slow-moving' },
  { value: 'ranking', label: '客户排行', perm: 'report:customer' },
]

const route = useRoute()
const { has } = usePerm()
const allowedTabs = computed(() => ALL_TABS.filter((t) => has(t.perm)))
const initialTab: TabKey = (() => {
  const hit = allowedTabs.value.find((t) => t.value === String(route.query.tab))
  return hit?.value ?? allowedTabs.value[0]?.value ?? 'revenue'
})()
const tab = ref<TabKey>(initialTab)
const scopeHint = computed(() => {
  if (!has('data:report:all:view')) {
    if (tab.value === 'tech') return '当前身份仅可查看本人工时业绩数据（按登录技师过滤）'
    if (tab.value === 'ranking') return '当前身份仅可查看本人开单客户的收款排行（按登录前台过滤）'
  }
  return ''
})
const loading = ref(false)
const range = ref<[string, string]>([daysAgoStr(30), todayStr()])
const slowDays = ref(90)
const top = ref(10)

const revenueRows = ref<DailyRevenueRow[]>([])
const techRows = ref<TechPerfRow[]>([])
const slowRows = ref<SlowMovingRow[]>([])
const rankingRows = ref<CustomerRankRow[]>([])

const costMasked = computed(() =>
  slowRows.value.some((r) => r.costAmount === null && r.qty > 0),
)

function revenueSummary({ columns }: { columns: any[] }) {
  const sums: string[] = []
  columns.forEach((col, index) => {
    if (index === 0) return (sums[index] = '合计')
    if (col.label === '金额')
      sums[index] = '¥' + revenueRows.value.reduce((a, r) => a + r.amount, 0).toFixed(2)
    else if (col.label === '笔数')
      sums[index] = String(revenueRows.value.reduce((a, r) => a + r.payCount, 0))
    else sums[index] = ''
  })
  return sums
}

function techSummary({ columns }: { columns: any[] }) {
  const sums: string[] = []
  columns.forEach((col, index) => {
    if (index === 0) return (sums[index] = '合计')
    if (col.label === '工单数')
      sums[index] = String(techRows.value.reduce((a, r) => a + r.woCount, 0))
    else if (col.label === '工时产值')
      sums[index] = '¥' + techRows.value.reduce((a, r) => a + r.laborAmount, 0).toFixed(2)
    else sums[index] = ''
  })
  return sums
}

async function load() {
  loading.value = true
  try {
    if (tab.value === 'revenue') {
      revenueRows.value = await dailyRevenue(range.value[0], range.value[1])
    } else if (tab.value === 'tech') {
      techRows.value = await techPerformance(range.value[0], range.value[1])
    } else if (tab.value === 'slow') {
      slowRows.value = await slowMoving(slowDays.value)
    } else {
      rankingRows.value = await customerRanking(range.value[0], range.value[1], top.value)
    }
  } finally {
    loading.value = false
  }
}

function onTabChange() {
  load()
}

onMounted(load)
</script>
