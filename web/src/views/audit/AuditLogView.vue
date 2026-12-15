<template>
  <div class="pf-page">
    <div class="pf-card">
      <div class="pf-toolbar">
        <el-select v-model="bizType" placeholder="全部业务类型" clearable style="width: 160px" @change="search(1)">
          <el-option v-for="o in bizTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
        </el-select>
        <el-input
          v-model="keyword"
          placeholder="单号 / 摘要 / 操作人"
          clearable
          style="width: 220px"
          @keyup.enter="search(1)"
          @clear="search(1)"
        />
        <el-date-picker
          v-model="range"
          type="daterange"
          value-format="YYYY-MM-DD"
          start-placeholder="开始日期"
          end-placeholder="结束日期"
          style="width: 250px"
          @change="search(1)"
        />
        <el-button type="primary" icon="Search" @click="search(1)">查询</el-button>
        <el-button icon="RefreshLeft" @click="reset">重置</el-button>
        <div class="spacer" />
        <el-tag type="info" effect="plain">append-only 审计留痕</el-tag>
      </div>

      <PfTable
        :columns="columns"
        :data="rows"
        :loading="loading"
        :total="total"
        v-model:page="page"
        v-model:size="size"
        storage-key="audit-log"
        @refresh="load"
        @row-click="openDetail"
      >
        <template #col:createdAt="{ row }">
          {{ fmtDateTime(row.createdAt) }}
        </template>
        <template #col:operatorName="{ row }">
          {{ row.operatorName ?? (row.operatorId ? `#${row.operatorId}` : '—') }}
        </template>
      </PfTable>
    </div>

    <el-drawer v-model="detail.visible" title="审计日志详情" size="640px">
      <template v-if="detail.row">
        <el-descriptions :column="2" border size="small">
          <el-descriptions-item label="日志编号">#{{ detail.row.id }}</el-descriptions-item>
          <el-descriptions-item label="业务类型">{{ bizLabel(detail.row.bizType) }}</el-descriptions-item>
          <el-descriptions-item label="业务单号">{{ detail.row.bizNo ?? `#${detail.row.bizId}` }}</el-descriptions-item>
          <el-descriptions-item label="动作">{{ detail.row.action }}</el-descriptions-item>
          <el-descriptions-item label="操作人">
            {{ detail.row.operatorName ?? (detail.row.operatorId ? `#${detail.row.operatorId}` : '系统') }}
          </el-descriptions-item>
          <el-descriptions-item label="操作时间">{{ fmtDateTime(detail.row.createdAt) }}</el-descriptions-item>
          <el-descriptions-item label="摘要" :span="2">{{ detail.row.summary }}</el-descriptions-item>
        </el-descriptions>

        <h4 class="section-title">操作前</h4>
        <pre class="json-box">{{ pretty(detail.row.beforeJson) }}</pre>
        <h4 class="section-title">操作后</h4>
        <pre class="json-box">{{ pretty(detail.row.afterJson) }}</pre>
      </template>
    </el-drawer>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref, watch } from 'vue'
import { listAuditLogs } from '@/api/approval'
import type { AuditLogRow } from '@/api/types'
import { dictOptions, dictLookup } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'

const bizTypeOptions = [
  ...dictOptions('approvalBizType'),
  { value: 'work_order', label: '工单' },
  { value: 'quotation', label: '报价单' },
  { value: 'settlement', label: '结算单' },
  { value: 'purchase_order', label: '采购单' },
  { value: 'purchase_inbound', label: '采购入库' },
  { value: 'purchase_return', label: '采购退货' },
  { value: 'sales_order', label: '销售单' },
  { value: 'sales_return', label: '销售退货' },
  { value: 'stock_transfer', label: '库存调拨' },
  { value: 'stocktake', label: '库存盘点' },
  { value: 'internal_settlement', label: '内部结算' },
  { value: 'part', label: '配件档案' },
  { value: 'customer', label: '客户档案' },
]

const bizType = ref('')
const keyword = ref('')
const range = ref<[string, string] | null>(null)
const rows = ref<AuditLogRow[]>([])
const total = ref(0)
const page = ref(1)
const size = ref(20)
const loading = ref(false)
const detail = reactive({ visible: false, row: null as AuditLogRow | null })

const columns: PfColumn[] = [
  { prop: 'createdAt', label: '时间', width: 140, fixed: 'left' },
  { prop: 'bizType', label: '业务类型', width: 120 },
  { prop: 'bizNo', label: '单号', width: 140 },
  { prop: 'action', label: '动作', width: 110 },
  { prop: 'summary', label: '摘要', minWidth: 240 },
  { prop: 'operatorName', label: '操作人', width: 100 },
  { prop: 'bizId', label: '业务ID', width: 80, align: 'right' },
]

function bizLabel(code: string) {
  return dictLookup('approvalBizType', code).label === code
    ? bizTypeOptions.find((o) => o.value === code)?.label ?? code
    : dictLookup('approvalBizType', code).label
}

function pretty(raw?: string | null) {
  if (!raw) return '—'
  try {
    return JSON.stringify(JSON.parse(raw), null, 2)
  } catch {
    return raw
  }
}

async function load() {
  loading.value = true
  try {
    const r = await listAuditLogs({
      bizType: bizType.value || undefined,
      keyword: keyword.value || undefined,
      from: range.value?.[0],
      to: range.value?.[1],
      page: page.value,
      size: size.value,
    })
    rows.value = r.rows
    total.value = r.total
  } finally {
    loading.value = false
  }
}

function search(resetPage: number) {
  page.value = resetPage
  load()
}

function reset() {
  bizType.value = ''
  keyword.value = ''
  range.value = null
  search(1)
}

function openDetail(row: AuditLogRow) {
  detail.row = row
  detail.visible = true
}

watch([page, size], () => load())
onMounted(load)
</script>

<style scoped>
.section-title {
  margin: 16px 0 8px;
  font-size: 13px;
}

.json-box {
  background: #f6f8fa;
  border: 1px solid #ebeef5;
  border-radius: 4px;
  padding: 10px;
  font-size: 12px;
  line-height: 1.6;
  max-height: 240px;
  overflow: auto;
  white-space: pre-wrap;
  word-break: break-all;
}
</style>
