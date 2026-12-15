<template>
  <div class="dash">
    <div class="hero">
      <div>
        <h1 class="hero-title">汽修工作台</h1>
        <p class="hero-sub">接车开单 · 派工施工 · 质检结算 · 交车回访 · 理赔跟进</p>
      </div>
      <div class="hero-date">
        <el-icon><Calendar /></el-icon>
        <span>{{ dateLabel }}</span>
      </div>
    </div>

    <div class="kpi-grid">
      <div v-if="has('wo:view')" class="card kpi">
        <div class="kpi-top">
          <el-icon class="kpi-icon"><Van /></el-icon>
          <span>今日进厂台次</span>
        </div>
        <div class="kpi-value">{{ todayIntake }}<span class="kpi-unit">台</span></div>
        <div class="kpi-sub">
          <template v-if="intakeDelta !== null">
            较昨日
            <span class="delta" :class="intakeDelta >= 0 ? 'up' : 'down'">
              {{ intakeDelta >= 0 ? '+' : '' }}{{ intakeDelta }} 台
            </span>
          </template>
          <template v-else>昨日进厂 {{ yesterdayIntake }} 台</template>
        </div>
      </div>

      <div v-if="has('wo:view')" class="card kpi">
        <div class="kpi-top">
          <el-icon class="kpi-icon"><Odometer /></el-icon>
          <span>在厂车辆</span>
        </div>
        <div class="kpi-value">{{ activeCount }}<span class="kpi-unit">台</span></div>
        <div class="kpi-sub">施工中 {{ workingCount }} · 待配件 {{ waitingPartsCount }}</div>
      </div>

      <div v-if="has('report:revenue')" class="card kpi">
        <div class="kpi-top">
          <el-icon class="kpi-icon"><Money /></el-icon>
          <span>今日结算产值</span>
        </div>
        <div class="kpi-value">¥{{ fmtAmount(todayRevenue) }}</div>
        <div class="kpi-sub">
          <template v-if="revDelta.text">
            较昨日 <span class="delta" :class="revDelta.cls">{{ revDelta.text }} {{ revDelta.arrow }}</span>
          </template>
          <template v-else>较昨日 —</template>
        </div>
      </div>

      <div v-if="has('wo:view')" class="card kpi clickable" @click="router.push('/work-orders')">
        <div class="kpi-top">
          <el-icon class="kpi-icon"><Checked /></el-icon>
          <span>待质检 · 待结算</span>
        </div>
        <div class="kpi-value">{{ qualityCount }}<span class="kpi-unit">台</span></div>
        <div class="kpi-sub">质检中 {{ qcCount }} · 待结算 {{ settlingCount }}</div>
      </div>

      <div v-if="has('wo:view')" class="card kpi clickable" @click="router.push('/work-orders')">
        <div class="kpi-top">
          <el-icon class="kpi-icon"><CircleCheck /></el-icon>
          <span>待交车</span>
        </div>
        <div class="kpi-value">{{ deliverWaitCount }}<span class="kpi-unit">台</span></div>
        <div class="kpi-sub">已结算未交车 · 请及时通知客户</div>
      </div>
    </div>

    <div v-if="has('wo:view')" class="row">
      <div class="card board-card">
        <div class="card-head">
          <div class="card-title">
            车间施工看板
            <span class="board-hint">工单实时归位，点击车辆进入工单</span>
          </div>
          <span class="link" @click="router.push('/work-orders')">全部工单 ›</span>
        </div>
        <div class="board">
          <div v-for="col in boardCols" :key="col.key" class="board-col">
            <div class="board-col-head">
              <span class="board-dot" :style="{ background: col.color }"></span>
              <span class="board-name">{{ col.name }}</span>
              <span class="board-count">{{ col.cards.length }}</span>
            </div>
            <div v-if="!col.cards.length" class="board-empty">暂无车辆</div>
            <div v-else class="board-cards">
              <div
                v-for="row in col.cards.slice(0, 3)"
                :key="row.id"
                class="veh-card"
                @click="router.push(`/work-orders/${row.id}`)"
              >
                <div class="veh-top">
                  <span class="veh-plate">{{ row.plateNo || '—' }}</span>
                  <span class="chip" :class="'tone-' + woTypeTone(row.woType)">
                    {{ dictLookup('woType', row.woType).label }}
                  </span>
                </div>
                <div class="veh-model">{{ modelOf(row) }} · {{ row.customerName }}</div>
                <div class="veh-bottom">
                  <StatusTag kind="wo" :value="row.status" />
                  <span class="veh-amount">¥{{ fmtAmount(row.totalAmount) }}</span>
                </div>
              </div>
              <div
                v-if="col.cards.length > 3"
                class="board-more"
                @click="router.push('/work-orders')"
              >
                +{{ col.cards.length - 3 }} 台更多
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div v-if="has('report:revenue') || has('wo:view')" class="row trend-row">
      <div v-if="has('report:revenue')" class="card chart-card">
        <div class="card-head">
          <div class="card-title">产值与进厂趋势</div>
          <div class="range-pills">
            <button
              v-for="opt in RANGE_OPTIONS"
              :key="opt.value"
              :class="{ active: rangeDays === opt.value }"
              @click="rangeDays = opt.value"
            >
              {{ opt.label }}
            </button>
          </div>
        </div>
        <div class="legend">
          <span><i class="lg-bar" style="background: #223963"></i>结算产值（¥）</span>
          <span><i class="lg-bar" style="background: #75b46e"></i>进厂台次（台）</span>
          <span><i class="lg-line"></i>收款笔数（笔）</span>
        </div>
        <svg
          class="chart-svg"
          :viewBox="`0 0 ${chart.w} ${chart.h}`"
          preserveAspectRatio="xMidYMid meet"
        >
          <g v-for="g in chart.grid" :key="g.y">
            <line
              :x1="chart.left"
              :x2="chart.left + chart.plotW"
              :y1="g.y"
              :y2="g.y"
              stroke="#eef1f6"
              stroke-width="1"
            />
            <text :x="chart.left - 8" :y="g.y + 4" text-anchor="end" class="axis-text">
              {{ g.revLabel }}
            </text>
            <text
              :x="chart.left + chart.plotW + 8"
              :y="g.y + 4"
              text-anchor="start"
              class="axis-text"
            >
              {{ g.cntLabel }}
            </text>
          </g>

          <g v-for="g in chart.groups" :key="g.key">
            <title>{{ g.key }}：结算产值 ¥{{ fmtAmount(g.revenue) }}（{{ g.payCount }} 笔），进厂 {{ g.newWos }} 台</title>
            <rect
              v-if="g.revH"
              :x="g.revX"
              :y="g.revY"
              :width="chart.bw"
              :height="g.revH"
              rx="3"
              fill="#223963"
            />
            <rect
              v-if="g.woH"
              :x="g.woX"
              :y="g.woY"
              :width="chart.bw"
              :height="g.woH"
              rx="3"
              fill="#75b46e"
            />
            <template v-if="g.showLabel">
              <text :x="g.cx" :y="chart.baseY + 16" text-anchor="middle" class="axis-text">
                {{ g.label }}
              </text>
              <text
                v-if="chart.showWeekday"
                :x="g.cx"
                :y="chart.baseY + 30"
                text-anchor="middle"
                class="axis-text dim"
              >
                {{ g.weekday }}
              </text>
            </template>
          </g>

          <polyline
            :points="chart.linePoints"
            fill="none"
            stroke="#d68141"
            stroke-width="2"
            stroke-linejoin="round"
            stroke-linecap="round"
          />
          <circle
            v-for="g in chart.groups"
            :key="'dot-' + g.key"
            :cx="g.dotX"
            :cy="g.dotY"
            r="3"
            fill="#fff"
            stroke="#d68141"
            stroke-width="2"
          />
        </svg>
        <div v-if="!chart.hasData" class="chart-empty">该区间暂无收款与接车数据</div>
      </div>

      <div v-if="has('wo:view')" class="card donut-card">
        <div class="card-head">
          <div class="card-title">工单状态分布</div>
          <span class="link" @click="router.push('/work-orders')">全部工单 ›</span>
        </div>
        <div class="donut-body">
          <div class="donut-wrap">
            <svg viewBox="0 0 180 180" class="donut-svg">
              <circle cx="90" cy="90" r="62" fill="none" stroke="#eef1f6" stroke-width="22" />
              <circle
                v-for="(s, i) in donutSegs"
                :key="i"
                cx="90"
                cy="90"
                r="62"
                fill="none"
                :stroke="s.color"
                stroke-width="22"
                :stroke-dasharray="s.dasharray"
                :stroke-dashoffset="s.dashoffset"
                transform="rotate(-90 90 90)"
              />
            </svg>
            <div class="donut-center">
              <div class="donut-total">{{ totalWos }}</div>
              <div class="donut-label">工单总数</div>
            </div>
          </div>
          <div class="donut-legend">
            <div v-for="b in buckets" :key="b.name" class="dl-row">
              <i class="dl-dot" :style="{ background: b.color }"></i>
              <span class="dl-name">{{ b.name }}</span>
              <span class="dl-count">{{ b.count }}</span>
              <span class="dl-pct">{{ b.pct }}%</span>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div v-if="has('approval:view') || has('wo:view')" class="row list-row">
      <div v-if="has('approval:view')" class="card">
        <div class="card-head">
          <div class="card-title">
            待办审批
            <span class="count-pill">{{ pendingApprovals.length }}</span>
          </div>
          <button class="btn-navy" @click="router.push('/approvals')">去审批</button>
        </div>
        <div v-if="!pendingApprovals.length" class="empty-soft">
          <el-icon class="ok"><CircleCheck /></el-icon>
          <span>暂无待审批事项</span>
        </div>
        <div v-else class="todo-list">
          <div
            v-for="item in pendingApprovals.slice(0, 5)"
            :key="item.id"
            class="todo-row"
            @click="router.push('/approvals')"
          >
            <span class="chip" :class="'tone-' + bizTone(item.bizType)">
              {{ dictLookup('approvalBizType', item.bizType).label }}
            </span>
            <span class="todo-summary">{{ item.summary }}</span>
            <span class="todo-time">{{ fmtShort(item.createdAt) }}</span>
          </div>
        </div>
      </div>

      <div v-if="has('wo:view')" class="card">
        <div class="card-head">
          <div class="card-title">最新进厂</div>
          <span class="link" @click="router.push('/work-orders')">全部工单 ›</span>
        </div>
        <div v-if="!recentWos.length" class="empty-soft">
          <span>暂无工单</span>
        </div>
        <div v-else class="wo-list">
          <div
            v-for="row in recentWos"
            :key="row.id"
            class="wo-row"
            @click="router.push(`/work-orders/${row.id}`)"
          >
            <span class="wo-dot" :style="{ background: statusColor(row.status) }"></span>
            <span class="wo-time">{{ fmtShort(row.createdAt) }}</span>
            <div class="wo-main">
              <div class="wo-head">
                <span class="wo-plate">{{ row.plateNo || '—' }}</span>
                <span class="chip" :class="'tone-' + woTypeTone(row.woType)">
                  {{ dictLookup('woType', row.woType).label }}
                </span>
              </div>
              <div class="wo-sub">{{ modelOf(row) }} · {{ row.customerName }}</div>
            </div>
            <StatusTag kind="wo" :value="row.status" />
            <span class="wo-amount">¥{{ fmtAmount(row.totalAmount) }}</span>
          </div>
        </div>
      </div>
    </div>

    <div class="row tools-row">
      <div v-if="quickTiles.length" class="card">
        <div class="card-head">
          <div class="card-title">快捷操作</div>
        </div>
        <div class="tiles">
          <div
            v-for="t in quickTiles"
            :key="t.path"
            class="tile"
            @click="router.push(t.path)"
          >
            <span class="tile-icon" :class="'tone-' + t.tone">
              <el-icon><component :is="t.icon" /></el-icon>
            </span>
            <span class="tile-label">{{ t.label }}</span>
          </div>
        </div>
      </div>

      <div v-if="has('report:tech')" class="card">
        <div class="card-head">
          <div class="card-title">
            技师产值
            <span class="board-hint">近7天工时</span>
          </div>
          <span class="link" @click="router.push({ path: '/reports', query: { tab: 'tech' } })">
            业绩报表 ›
          </span>
        </div>
        <div v-if="!techTop.length" class="empty-soft">
          <span>近7天暂无技师工时</span>
        </div>
        <div v-else class="tech-list">
          <div v-for="(t, i) in techTop" :key="t.techName" class="tech-row">
            <span class="tech-rank" :class="'rank-' + (i + 1)">{{ i + 1 }}</span>
            <div class="tech-main">
              <div class="tech-line">
                <span class="tech-name">{{ t.techName }}</span>
                <span class="tech-count">{{ t.woCount }} 单</span>
              </div>
              <div class="tech-bar">
                <i :style="{ width: techPct(t) + '%' }"></i>
              </div>
            </div>
            <span class="tech-amount">¥{{ fmtAmount(t.laborAmount) }}</span>
          </div>
        </div>
      </div>

      <div v-if="has('report:slow-moving')" class="card">
        <div class="card-head">
          <div class="card-title">
            呆滞件提醒
            <span class="count-pill amber">{{ slowCount }}</span>
          </div>
          <span class="link" @click="router.push({ path: '/reports', query: { tab: 'slow' } })">
            查看报表 ›
          </span>
        </div>
        <div v-if="!slowTop.length" class="empty-soft">
          <el-icon class="ok"><CircleCheck /></el-icon>
          <span>库存周转良好，暂无 90 天以上呆滞件</span>
        </div>
        <div v-else class="slow-list">
          <div
            v-for="row in slowTop"
            :key="`${row.partId}-${row.warehouseId}`"
            class="slow-row"
            @click="router.push({ path: '/reports', query: { tab: 'slow' } })"
          >
            <div class="slow-main">
              <div class="slow-name">
                {{ row.partName }}<span class="slow-qty">× {{ row.qty }}</span>
              </div>
              <div class="slow-meta">
                {{ row.partNo }} · {{ row.warehouseName }}<template v-if="row.costAmount != null"> · 占用 ¥{{ fmtAmount(row.costAmount) }}</template>
              </div>
            </div>
            <span class="chip tone-amber">{{ row.idleDays }} 天</span>
          </div>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import dayjs from 'dayjs'
import { listWorkOrders } from '@/api/wo'
import { listPending } from '@/api/approval'
import { dailyRevenue, slowMoving, techPerformance } from '@/api/report'
import type {
  ApprovalDto,
  DailyRevenueRow,
  SlowMovingRow,
  TechPerfRow,
  WorkOrderListRow,
} from '@/api/types'
import { fmtAmount } from '@/utils/format'
import { dictLookup } from '@/utils/dict'
import { usePerm } from '@/utils/perm'
import StatusTag from '@/components/StatusTag.vue'

const router = useRouter()
const { has } = usePerm()

const revenueRows = ref<DailyRevenueRow[]>([])
const allWos = ref<WorkOrderListRow[]>([])
const pendingApprovals = ref<ApprovalDto[]>([])
const slowRows = ref<SlowMovingRow[]>([])
const techRows = ref<TechPerfRow[]>([])

const dateLabel = computed(() => {
  const d = dayjs()
  const wd = ['周日', '周一', '周二', '周三', '周四', '周五', '周六'][d.day()]
  return `${d.format('YYYY年M月D日')} ${wd}`
})

const ACTIVE_STATUSES = [
  'created',
  'inspecting',
  'quoted',
  'loss_assessed',
  'confirming',
  'waiting_parts',
  'working',
  'adding',
  'waiting_supplement',
  'completed',
  'qc',
  'settling',
]
const WORKING_STATUSES = ['working', 'adding']
const QC_WAIT_STATUSES = ['completed', 'qc']
const SETTLING_STATUSES = ['settling']
const DELIVER_WAIT_STATUSES = ['settled']

const revenueByDay = computed(() => {
  const map = new Map<string, { amount: number; payCount: number }>()
  for (const r of revenueRows.value) {
    const key = String(r.day).slice(0, 10)
    const cur = map.get(key) ?? { amount: 0, payCount: 0 }
    cur.amount += Number(r.amount)
    cur.payCount += Number(r.payCount)
    map.set(key, cur)
  }
  return map
})

const wosByDay = computed(() => {
  const map = new Map<string, number>()
  for (const w of allWos.value) {
    const key = String(w.createdAt).slice(0, 10)
    map.set(key, (map.get(key) ?? 0) + 1)
  }
  return map
})

const todayRevenue = computed(
  () => revenueByDay.value.get(dayjs().format('YYYY-MM-DD'))?.amount ?? 0,
)
const yesterdayRevenue = computed(
  () => revenueByDay.value.get(dayjs().subtract(1, 'day').format('YYYY-MM-DD'))?.amount ?? 0,
)

const revDelta = computed(() => {
  const t = todayRevenue.value
  const y = yesterdayRevenue.value
  if (t === 0 && y === 0) return { text: '', arrow: '', cls: '' }
  if (y === 0) return { text: '今日新增', arrow: '↗', cls: 'up' }
  const pct = Math.round(((t - y) / y) * 100)
  if (pct === 0) return { text: '0%', arrow: '', cls: 'flat' }
  return pct > 0
    ? { text: `+${pct}%`, arrow: '↗', cls: 'up' }
    : { text: `${pct}%`, arrow: '↘', cls: 'down' }
})

const todayKey = computed(() => dayjs().format('YYYY-MM-DD'))
const yesterdayKey = computed(() => dayjs().subtract(1, 'day').format('YYYY-MM-DD'))
const todayIntake = computed(
  () => allWos.value.filter((w) => String(w.createdAt).slice(0, 10) === todayKey.value).length,
)
const yesterdayIntake = computed(
  () => allWos.value.filter((w) => String(w.createdAt).slice(0, 10) === yesterdayKey.value).length,
)
const intakeDelta = computed(() =>
  allWos.value.length ? todayIntake.value - yesterdayIntake.value : null,
)

const totalWos = computed(() => allWos.value.length)
const activeCount = computed(
  () => allWos.value.filter((w) => ACTIVE_STATUSES.includes(w.status)).length,
)
const workingCount = computed(
  () => allWos.value.filter((w) => WORKING_STATUSES.includes(w.status)).length,
)
const waitingPartsCount = computed(
  () => allWos.value.filter((w) => w.status === 'waiting_parts').length,
)
const qcCount = computed(
  () => allWos.value.filter((w) => QC_WAIT_STATUSES.includes(w.status)).length,
)
const settlingCount = computed(
  () => allWos.value.filter((w) => SETTLING_STATUSES.includes(w.status)).length,
)
const qualityCount = computed(() => qcCount.value + settlingCount.value)
const deliverWaitCount = computed(
  () => allWos.value.filter((w) => DELIVER_WAIT_STATUSES.includes(w.status)).length,
)

const slowCount = computed(() => slowRows.value.length)
const slowTop = computed(() =>
  [...slowRows.value].sort((a, b) => b.idleDays - a.idleDays).slice(0, 4),
)

const recentWos = computed(() => allWos.value.slice(0, 6))

const techTop = computed(() =>
  [...techRows.value].sort((a, b) => b.laborAmount - a.laborAmount).slice(0, 4),
)
const techMax = computed(() => Math.max(...techTop.value.map((t) => t.laborAmount), 0))
function techPct(row: TechPerfRow) {
  return techMax.value ? 12 + Math.round((row.laborAmount / techMax.value) * 88) : 0
}

const BOARD_COLS = [
  {
    key: 'wait',
    name: '待施工',
    color: '#8a79c9',
    statuses: [
      'created',
      'inspecting',
      'quoted',
      'loss_assessed',
      'confirming',
      'waiting_parts',
      'waiting_supplement',
    ],
  },
  { key: 'working', name: '施工中', color: '#75b46e', statuses: ['working', 'adding'] },
  { key: 'qc', name: '待质检', color: '#efbd3a', statuses: ['completed', 'qc'] },
  { key: 'settling', name: '待结算', color: '#d68141', statuses: ['settling'] },
  { key: 'deliver', name: '待交车', color: '#223963', statuses: ['settled'] },
]
const boardCols = computed(() =>
  BOARD_COLS.map((c) => ({
    ...c,
    cards: allWos.value.filter((w) => c.statuses.includes(w.status)),
  })),
)

const bucketDefs = [
  {
    name: '待施工/待确认',
    color: '#8a79c9',
    statuses: [
      'created',
      'inspecting',
      'quoted',
      'loss_assessed',
      'confirming',
      'waiting_parts',
      'waiting_supplement',
    ],
  },
  { name: '施工中', color: '#75b46e', statuses: ['working', 'adding'] },
  { name: '质检/待结算', color: '#efbd3a', statuses: ['completed', 'qc', 'settling'] },
  { name: '已结算/交车', color: '#223963', statuses: ['settled', 'delivered'] },
  { name: '已关闭/取消', color: '#d68141', statuses: ['closed', 'cancelled'] },
]

const buckets = computed(() => {
  const total = totalWos.value
  return bucketDefs.map((b) => {
    const count = allWos.value.filter((w) => b.statuses.includes(w.status)).length
    return { ...b, count, pct: total ? Math.round((count / total) * 100) : 0 }
  })
})

const DONUT_C = 2 * Math.PI * 62
const donutSegs = computed(() => {
  const total = totalWos.value
  let acc = 0
  return buckets.value
    .filter((b) => b.count > 0 && total > 0)
    .map((b) => {
      const len = (b.count / total) * DONUT_C
      const visible = Math.max(len - 2, 0.5)
      const seg = {
        color: b.color,
        dasharray: `${visible} ${DONUT_C - visible}`,
        dashoffset: -acc,
      }
      acc += len
      return seg
    })
})

const RANGE_OPTIONS = [
  { label: '近7天', value: 7 },
  { label: '近14天', value: 14 },
  { label: '近30天', value: 30 },
]
const rangeDays = ref(7)

const trendDays = computed(() => {
  const n = rangeDays.value
  const revMap = revenueByDay.value
  const woMap = wosByDay.value
  const arr = []
  for (let i = n - 1; i >= 0; i--) {
    const d = dayjs().subtract(i, 'day')
    const key = d.format('YYYY-MM-DD')
    const rev = revMap.get(key) ?? { amount: 0, payCount: 0 }
    arr.push({
      key,
      label: d.format('MM/DD'),
      weekday: '周' + '日一二三四五六'[d.day()],
      revenue: rev.amount,
      payCount: rev.payCount,
      newWos: woMap.get(key) ?? 0,
    })
  }
  return arr
})

const CH = { w: 720, h: 250, left: 46, top: 18, right: 34 }

function niceStep(raw: number) {
  if (raw <= 0) return 1
  const exp = Math.floor(Math.log10(raw))
  const f = raw / 10 ** exp
  const nf = f <= 1 ? 1 : f <= 2 ? 2 : f <= 3 ? 3 : f <= 5 ? 5 : 10
  return nf * 10 ** exp
}

function fmtAxis(v: number) {
  if (v >= 10000) return `${+(v / 10000).toFixed(1)}万`
  return String(Math.round(v * 100) / 100)
}

const chart = computed(() => {
  const data = trendDays.value
  const n = data.length
  const showWeekday = n <= 7
  const bottom = showWeekday ? 40 : 28
  const plotW = CH.w - CH.left - CH.right
  const plotH = CH.h - CH.top - bottom
  const maxRev = Math.max(...data.map((d) => d.revenue), 0)
  const maxCnt = Math.max(...data.map((d) => Math.max(d.payCount, d.newWos)), 0)
  const revStep = Math.max(1, niceStep(maxRev / 4))
  const cntStep = Math.max(1, niceStep(maxCnt / 4))
  const revMax = revStep * 4
  const cntMax = cntStep * 4
  const baseY = CH.top + plotH
  const slotW = plotW / n
  const bw = Math.max(4, Math.min(14, slotW * 0.22))
  const barGap = 2

  const grid = [0, 1, 2, 3, 4].map((k) => ({
    y: CH.top + plotH - (plotH * k) / 4,
    revLabel: fmtAxis(revStep * k),
    cntLabel: String(Math.round(cntStep * k)),
  }))

  const labelStep = n <= 7 ? 1 : n <= 14 ? 2 : 5
  const groups = data.map((d, i) => {
    const cx = CH.left + slotW * (i + 0.5)
    const revH = d.revenue > 0 ? Math.max(2, (d.revenue / revMax) * plotH) : 0
    const woH = d.newWos > 0 ? Math.max(2, (d.newWos / cntMax) * plotH) : 0
    return {
      ...d,
      cx,
      revX: cx - bw - barGap / 2,
      revY: baseY - revH,
      revH,
      woX: cx + barGap / 2,
      woY: baseY - woH,
      woH,
      dotX: cx,
      dotY: baseY - (d.payCount / cntMax) * plotH,
      showLabel: i % labelStep === 0,
    }
  })

  return {
    w: CH.w,
    h: CH.h,
    left: CH.left,
    plotW,
    baseY,
    bw,
    grid,
    groups,
    linePoints: groups.map((g) => `${g.dotX},${g.dotY}`).join(' '),
    hasData: data.some((d) => d.revenue > 0 || d.payCount > 0 || d.newWos > 0),
    showWeekday,
  }
})

const quickTileDefs = [
  { label: '接车开单', path: '/intake', icon: 'Van', tone: 'blue', perm: 'intake:view' },
  { label: '报价单', path: '/quotations', icon: 'Document', tone: 'green', perm: 'quotation:view' },
  { label: '工单管理', path: '/work-orders', icon: 'Tickets', tone: 'amber', perm: 'wo:view' },
  { label: '结算单', path: '/settlements', icon: 'Money', tone: 'orange', perm: 'settle:view' },
  { label: '理赔中心', path: '/insurance', icon: 'Umbrella', tone: 'purple', perm: 'insurance:view' },
  { label: '库存配件', path: '/inventory', icon: 'Box', tone: 'blue', perm: 'stock:view' },
]
const quickTiles = computed(() => quickTileDefs.filter((t) => has(t.perm)))

function modelOf(row: WorkOrderListRow) {
  return [row.brand, row.series].filter(Boolean).join(' ') || '车型未登记'
}

function woTypeTone(woType: string) {
  const map: Record<string, string> = {
    repair: 'blue',
    maintain: 'green',
    carwash: 'amber',
    insurance: 'purple',
    rework: 'red',
  }
  return map[woType] ?? 'blue'
}

function fmtShort(value?: string | null) {
  if (!value) return '—'
  return dayjs(value).format('MM-DD HH:mm')
}

function bizTone(bizType: string) {
  const map: Record<string, string> = {
    quotation_price: 'amber',
    wo_discount: 'amber',
    settlement_amount: 'blue',
    credit: 'red',
    card_refund: 'red',
    stock_adjust: 'purple',
  }
  return map[bizType] ?? 'blue'
}

function statusColor(status: string) {
  if (['settled', 'delivered'].includes(status)) return '#223963'
  if (['working', 'adding', 'waiting_parts'].includes(status)) return '#75b46e'
  if (['completed', 'qc', 'settling'].includes(status)) return '#efbd3a'
  if (status === 'closed') return '#d68141'
  if (status === 'cancelled') return '#c75b57'
  return '#8a79c9'
}

async function load() {
  const today = dayjs().format('YYYY-MM-DD')
  const from = dayjs().subtract(29, 'day').format('YYYY-MM-DD')
  const techFrom = dayjs().subtract(6, 'day').format('YYYY-MM-DD')
  const [rev, wos, approvals, slow, tech] = await Promise.all([
    has('report:revenue')
      ? dailyRevenue(from, today).catch(() => [] as DailyRevenueRow[])
      : Promise.resolve([] as DailyRevenueRow[]),
    has('wo:view')
      ? listWorkOrders({ page: 1, size: 200 }).catch(() => ({
          total: 0,
          rows: [] as WorkOrderListRow[],
        }))
      : Promise.resolve({ total: 0, rows: [] as WorkOrderListRow[] }),
    has('approval:view')
      ? listPending().catch(() => [] as ApprovalDto[])
      : Promise.resolve([] as ApprovalDto[]),
    has('report:slow-moving')
      ? slowMoving(90).catch(() => [] as SlowMovingRow[])
      : Promise.resolve([] as SlowMovingRow[]),
    has('report:tech')
      ? techPerformance(techFrom, today).catch(() => [] as TechPerfRow[])
      : Promise.resolve([] as TechPerfRow[]),
  ])
  revenueRows.value = rev
  allWos.value = wos.rows
  pendingApprovals.value = approvals
  slowRows.value = slow
  techRows.value = tech
}

onMounted(load)
</script>

<style scoped>
.dash {
  padding: 18px 22px 28px;
  max-width: 1600px;
  margin: 0 auto;
}

.hero {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 16px;
}

.hero-title {
  margin: 0;
  font-size: 26px;
  font-weight: 800;
  letter-spacing: 0.5px;
  color: var(--pf-ink, #1b2b47);
}

.hero-sub {
  margin: 6px 0 0;
  font-size: 13px;
  color: #8a93a5;
}

.hero-date {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 8px 14px;
  font-size: 13px;
  color: #5d6980;
  background: #fff;
  border-radius: 10px;
  box-shadow: 0 1px 4px rgba(31, 50, 90, 0.06);
  white-space: nowrap;
}

.card {
  min-width: 0;
  padding: 18px 20px;
  background: #fff;
  border: 1px solid rgba(233, 237, 243, 0.9);
  border-radius: 14px;
  box-shadow: 0 2px 10px rgba(31, 50, 90, 0.06);
}

.kpi-grid {
  display: grid;
  grid-template-columns: repeat(5, minmax(0, 1fr));
  gap: 14px;
}

.board-card {
  min-width: 0;
}

.board-hint {
  font-size: 12px;
  font-weight: 400;
  color: #98a2b3;
}

.board {
  display: grid;
  grid-template-columns: repeat(5, minmax(0, 1fr));
  gap: 12px;
}

.board-col {
  min-width: 0;
  padding: 10px;
  background: #f7f9fc;
  border-radius: 12px;
}

.board-col-head {
  display: flex;
  align-items: center;
  gap: 7px;
  padding: 2px 2px 9px;
  font-size: 13px;
  font-weight: 600;
  color: #2c3a55;
}

.board-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  flex-shrink: 0;
}

.board-name {
  flex: 1;
}

.board-count {
  min-width: 20px;
  height: 18px;
  padding: 0 6px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  font-size: 11px;
  font-weight: 600;
  color: #5d6980;
  background: #e9edf4;
  border-radius: 9px;
}

.board-empty {
  display: flex;
  align-items: center;
  justify-content: center;
  min-height: 64px;
  font-size: 12px;
  color: #b3bccb;
  border: 1px dashed #e1e7f0;
  border-radius: 9px;
}

.board-cards {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.veh-card {
  padding: 9px 10px;
  background: #fff;
  border: 1px solid #edf1f7;
  border-radius: 10px;
  cursor: pointer;
  transition: all 0.15s;
}

.veh-card:hover {
  border-color: #c9d4e6;
  box-shadow: 0 4px 10px rgba(31, 50, 90, 0.08);
  transform: translateY(-1px);
}

.veh-top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 6px;
}

.veh-plate {
  font-size: 13px;
  font-weight: 700;
  color: #1b2b47;
  letter-spacing: 0.3px;
  white-space: nowrap;
}

.veh-top .chip {
  padding: 1px 7px;
  font-size: 11px;
}

.veh-model {
  margin-top: 3px;
  font-size: 12px;
  color: #8a93a5;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.veh-bottom {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 6px;
  margin-top: 7px;
}

.veh-amount {
  font-size: 12px;
  font-weight: 700;
  color: #2c3a55;
  font-variant-numeric: tabular-nums;
}

.board-more {
  padding: 6px 0 2px;
  font-size: 12px;
  color: #8a93a5;
  text-align: center;
  cursor: pointer;
}

.board-more:hover {
  color: var(--pf-navy, #223963);
}

.kpi {
  display: flex;
  flex-direction: column;
  padding: 16px 18px;
}

.kpi.clickable {
  cursor: pointer;
  transition: transform 0.15s, box-shadow 0.15s;
}

.kpi.clickable:hover {
  transform: translateY(-2px);
  box-shadow: 0 6px 18px rgba(31, 50, 90, 0.1);
}

.kpi-top {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 13px;
  color: #5d6980;
}

.kpi-icon {
  font-size: 18px;
  color: var(--pf-navy, #223963);
}

.kpi-value {
  margin-top: 10px;
  font-size: 24px;
  font-weight: 800;
  line-height: 1.15;
  color: var(--pf-ink, #1b2b47);
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.kpi-unit {
  margin-left: 2px;
  font-size: 15px;
  font-weight: 700;
}

.kpi-sub {
  margin-top: 8px;
  font-size: 12px;
  color: #8a93a5;
}

.delta.up {
  color: #d68141;
  font-weight: 600;
}

.delta.down {
  color: #6aa86a;
  font-weight: 600;
}

.delta.flat {
  color: #8a93a5;
}

.progress {
  height: 6px;
  margin-top: 12px;
  border-radius: 3px;
  background: #eef1f6;
  overflow: hidden;
}

.progress-fill {
  height: 100%;
  border-radius: 3px;
  background: linear-gradient(90deg, #3a5a92, #223963);
  transition: width 0.4s;
}

.row {
  display: grid;
  gap: 14px;
  margin-top: 14px;
}

.trend-row {
  grid-template-columns: minmax(0, 1.6fr) minmax(0, 1fr);
}

.list-row {
  grid-template-columns: minmax(0, 1fr) minmax(0, 1.25fr);
}

.tools-row {
  grid-template-columns: minmax(0, 1.15fr) minmax(0, 1fr) minmax(0, 1fr);
}

.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  margin-bottom: 14px;
}

.card-title {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 15px;
  font-weight: 700;
  color: var(--pf-ink, #1b2b47);
}

.link {
  font-size: 12px;
  color: #8a93a5;
  cursor: pointer;
  white-space: nowrap;
}

.link:hover {
  color: var(--pf-navy, #223963);
}

.count-pill {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 22px;
  height: 20px;
  padding: 0 7px;
  font-size: 12px;
  font-weight: 600;
  color: #3f6fd1;
  background: #e9f1fd;
  border-radius: 10px;
}

.count-pill.amber {
  color: #b98a22;
  background: #fdf3dd;
}

.btn-navy {
  padding: 6px 14px;
  font-size: 12px;
  font-weight: 500;
  color: #fff;
  background: var(--pf-navy, #223963);
  border: none;
  border-radius: 8px;
  cursor: pointer;
}

.btn-navy:hover {
  background: #1b2e4f;
}

.range-pills {
  display: inline-flex;
  gap: 2px;
  padding: 3px;
  background: #f3f5f9;
  border-radius: 9px;
}

.range-pills button {
  padding: 4px 12px;
  font-size: 12px;
  color: #5d6980;
  background: transparent;
  border: none;
  border-radius: 7px;
  cursor: pointer;
}

.range-pills button.active {
  font-weight: 600;
  color: #fff;
  background: var(--pf-navy, #223963);
}

.legend {
  display: flex;
  flex-wrap: wrap;
  gap: 16px;
  margin-bottom: 6px;
  font-size: 12px;
  color: #5d6980;
}

.legend span {
  display: inline-flex;
  align-items: center;
  gap: 6px;
}

.lg-bar {
  display: inline-block;
  width: 10px;
  height: 10px;
  border-radius: 3px;
}

.lg-line {
  display: inline-block;
  width: 14px;
  height: 0;
  border-top: 2px solid #d68141;
  border-radius: 2px;
}

.chart-card {
  position: relative;
}

.chart-svg {
  display: block;
  width: 100%;
  height: auto;
}

.axis-text {
  font-size: 11px;
  fill: #98a2b3;
}

.axis-text.dim {
  font-size: 10px;
  fill: #b3bccb;
}

.chart-empty {
  position: absolute;
  inset: 80px 0 0 0;
  display: flex;
  align-items: center;
  justify-content: center;
  font-size: 13px;
  color: #98a2b3;
  pointer-events: none;
}

.donut-body {
  display: flex;
  align-items: center;
  gap: 18px;
}

.donut-wrap {
  position: relative;
  flex-shrink: 0;
  width: 170px;
  height: 170px;
}

.donut-svg {
  display: block;
  width: 100%;
  height: 100%;
}

.donut-center {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  pointer-events: none;
}

.donut-total {
  font-size: 26px;
  font-weight: 800;
  line-height: 1.1;
  color: var(--pf-ink, #1b2b47);
  font-variant-numeric: tabular-nums;
}

.donut-label {
  margin-top: 2px;
  font-size: 12px;
  color: #8a93a5;
}

.donut-legend {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 11px;
}

.dl-row {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 12.5px;
  color: #3c4a63;
}

.dl-dot {
  flex-shrink: 0;
  width: 8px;
  height: 8px;
  border-radius: 50%;
}

.dl-name {
  flex: 1;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.dl-count {
  font-weight: 600;
  font-variant-numeric: tabular-nums;
}

.dl-pct {
  width: 38px;
  text-align: right;
  color: #8a93a5;
  font-variant-numeric: tabular-nums;
}

.empty-soft {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 8px;
  min-height: 130px;
  font-size: 13px;
  color: #98a2b3;
}

.empty-soft .ok {
  font-size: 26px;
  color: #9cc79a;
}

.todo-list,
.wo-list,
.slow-list {
  display: flex;
  flex-direction: column;
}

.todo-row,
.wo-row,
.slow-row {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 9px 6px;
  border-bottom: 1px solid #f0f2f7;
  border-radius: 8px;
  cursor: pointer;
}

.todo-row:last-child,
.wo-row:last-child,
.slow-row:last-child {
  border-bottom: none;
}

.todo-row:hover,
.wo-row:hover,
.slow-row:hover {
  background: #f7f9fc;
}

.todo-summary {
  flex: 1;
  min-width: 0;
  font-size: 13px;
  color: #2c3a55;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.todo-time {
  flex-shrink: 0;
  font-size: 12px;
  color: #98a2b3;
  font-variant-numeric: tabular-nums;
}

.chip {
  display: inline-flex;
  align-items: center;
  flex-shrink: 0;
  padding: 2px 9px;
  font-size: 12px;
  font-weight: 500;
  border-radius: 6px;
}

.tone-green {
  color: #4f9550;
  background: #e8f4e6;
}

.tone-amber {
  color: #b98a22;
  background: #fdf3dd;
}

.tone-purple {
  color: #7765c2;
  background: #f0ecfa;
}

.tone-blue {
  color: #3f6fd1;
  background: #e9f1fd;
}

.tone-red {
  color: #c9504a;
  background: #fdeceb;
}

.tone-orange {
  color: #c97a2f;
  background: #fff0e3;
}

.wo-dot {
  flex-shrink: 0;
  width: 8px;
  height: 8px;
  border-radius: 50%;
}

.wo-time {
  flex-shrink: 0;
  width: 78px;
  font-size: 12px;
  color: #98a2b3;
  font-variant-numeric: tabular-nums;
}

.wo-main {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
  overflow: hidden;
}

.wo-head {
  display: flex;
  align-items: center;
  gap: 8px;
}

.wo-head .chip {
  padding: 1px 7px;
  font-size: 11px;
}

.wo-plate {
  font-size: 13px;
  font-weight: 600;
  color: #2c3a55;
  white-space: nowrap;
}

.wo-sub {
  font-size: 12px;
  color: #98a2b3;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.wo-amount {
  flex-shrink: 0;
  width: 82px;
  text-align: right;
  font-size: 13px;
  font-weight: 600;
  color: #2c3a55;
  font-variant-numeric: tabular-nums;
}

.tiles {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 12px;
}

.tile {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 8px;
  padding: 14px 8px;
  background: #fff;
  border: 1px solid #eef1f6;
  border-radius: 12px;
  cursor: pointer;
  transition: all 0.15s;
}

.tile:hover {
  border-color: #c9d4e6;
  box-shadow: 0 4px 12px rgba(31, 50, 90, 0.08);
  transform: translateY(-2px);
}

.tile-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 38px;
  height: 38px;
  font-size: 19px;
  border-radius: 12px;
}

.tile-label {
  font-size: 13px;
  font-weight: 500;
  color: #2c3a55;
}

.tech-list {
  display: flex;
  flex-direction: column;
  gap: 11px;
}

.tech-row {
  display: flex;
  align-items: center;
  gap: 10px;
}

.tech-rank {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 20px;
  height: 20px;
  flex-shrink: 0;
  font-size: 11px;
  font-weight: 700;
  color: #8a93a5;
  background: #f0f3f8;
  border-radius: 6px;
}

.tech-rank.rank-1 {
  color: #a97a10;
  background: #fdf0cf;
}

.tech-rank.rank-2 {
  color: #6c7d99;
  background: #e9eef6;
}

.tech-rank.rank-3 {
  color: #a0643a;
  background: #fbeadd;
}

.tech-main {
  flex: 1;
  min-width: 0;
}

.tech-line {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 8px;
}

.tech-name {
  font-size: 13px;
  font-weight: 600;
  color: #2c3a55;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.tech-count {
  flex-shrink: 0;
  font-size: 11px;
  color: #98a2b3;
}

.tech-bar {
  height: 5px;
  margin-top: 5px;
  background: #eef1f6;
  border-radius: 3px;
  overflow: hidden;
}

.tech-bar i {
  display: block;
  height: 100%;
  border-radius: 3px;
  background: linear-gradient(90deg, #3a5a92, #223963);
}

.tech-amount {
  flex-shrink: 0;
  width: 78px;
  text-align: right;
  font-size: 13px;
  font-weight: 600;
  color: #2c3a55;
  font-variant-numeric: tabular-nums;
}

.slow-main {
  flex: 1;
  min-width: 0;
}

.slow-name {
  font-size: 13px;
  font-weight: 600;
  color: #2c3a55;
}

.slow-qty {
  margin-left: 4px;
  font-size: 12px;
  font-weight: 500;
  color: #8a93a5;
}

.slow-meta {
  margin-top: 2px;
  font-size: 12px;
  color: #98a2b3;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

@media (max-width: 1180px) {
  .kpi-grid {
    grid-template-columns: repeat(3, minmax(0, 1fr));
  }
  .board {
    grid-template-columns: repeat(3, minmax(0, 1fr));
  }
  .tools-row {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  }
}

@media (max-width: 1100px) {
  .trend-row,
  .list-row {
    grid-template-columns: minmax(0, 1fr);
  }
  .board {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 860px) {
  .kpi-grid,
  .tools-row {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
  .board {
    grid-template-columns: minmax(0, 1fr);
  }
  .hero {
    flex-direction: column;
    align-items: flex-start;
  }
}
</style>
