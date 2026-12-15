<template>
  <div class="pf-page">
    <div class="pf-card">
      <div class="pf-toolbar">
        <el-select v-model="status" placeholder="全部状态" clearable style="width: 130px" @change="search(1)">
          <el-option v-for="opt in statusOptions" :key="opt.value" :label="opt.label" :value="opt.value" />
        </el-select>
        <el-input
          v-model="keyword"
          placeholder="单号 / 客户 / 车牌"
          clearable
          style="width: 220px"
          @keyup.enter="search(1)"
          @clear="search(1)"
        />
        <el-button type="primary" icon="Search" @click="search(1)">查询</el-button>
        <el-button icon="RefreshLeft" @click="reset">重置</el-button>
        <div class="spacer" />
        <el-button
          v-if="can('wo:create')"
          type="primary"
          icon="Plus"
          @click="$router.push('/intake')"
        >接车开单</el-button>
      </div>

      <PfTable
        :columns="columns"
        :data="rows"
        :loading="loading"
        :total="total"
        v-model:page="page"
        v-model:size="size"
        storage-key="wo-list"
        @refresh="load"
        @row-click="goDetail"
      >
        <template #col:woNo="{ row }">
          <span class="pf-link">{{ row.woNo }}</span>
        </template>
        <template #col:type="{ row }">
          <StatusTag kind="woType" :value="row.woType" />
        </template>
        <template #col:status="{ row }">
          <StatusTag kind="wo" :value="row.status" />
        </template>
        <template #col:amount="{ row }">
          <AmountText :value="row.totalAmount" />
        </template>
        <template #col:brandSeries="{ row }">
          {{ [row.brand, row.series].filter(Boolean).join(' ') || '—' }}
        </template>
        <template #col:createdAt="{ row }">
          {{ fmtDateTime(row.createdAt) }}
        </template>
      </PfTable>
    </div>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { listWorkOrders } from '@/api/wo'
import type { WorkOrderListRow } from '@/api/types'
import { dictOptions } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import { usePerm } from '@/utils/perm'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'

const router = useRouter()
const { can } = usePerm()
const status = ref('')
const keyword = ref('')
const rows = ref<WorkOrderListRow[]>([])
const total = ref(0)
const page = ref(1)
const size = ref(20)
const loading = ref(false)

const statusOptions = dictOptions('wo')

const columns: PfColumn[] = [
  { prop: 'woNo', label: '单号', width: 140, fixed: 'left' },
  { prop: 'customerName', label: '客户', minWidth: 100 },
  { prop: 'plateNo', label: '车牌', width: 110 },
  { prop: 'brandSeries', label: '品牌车系', minWidth: 120 },
  { prop: 'type', label: '类型', width: 80 },
  { prop: 'status', label: '状态', width: 110 },
  { prop: 'amount', label: '应收合计', width: 110, align: 'right' },
  { prop: 'intakeMileage', label: '进厂里程', width: 100, align: 'right' },
  { prop: 'createdAt', label: '接车时间', width: 140 },
]

async function load() {
  loading.value = true
  try {
    const result = await listWorkOrders({
      status: status.value || undefined,
      keyword: keyword.value || undefined,
      page: page.value,
      size: size.value,
    })
    rows.value = result.rows
    total.value = result.total
  } finally {
    loading.value = false
  }
}

function search(resetPage: number) {
  page.value = resetPage
  load()
}

function reset() {
  status.value = ''
  keyword.value = ''
  search(1)
}

function goDetail(row: WorkOrderListRow) {
  router.push(`/work-orders/${row.id}`)
}

watch([page, size], () => load())
onMounted(load)
</script>
