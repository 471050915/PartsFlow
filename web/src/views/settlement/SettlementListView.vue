<template>
  <div class="pf-page">
    <div class="pf-card">
      <div class="pf-toolbar">
        <el-select v-model="status" placeholder="全部状态" clearable style="width: 130px" @change="search(1)">
          <el-option v-for="opt in statusOptions" :key="opt.value" :label="opt.label" :value="opt.value" />
        </el-select>
        <el-input
          v-model="keyword"
          placeholder="结算单号 / 客户"
          clearable
          style="width: 220px"
          @keyup.enter="search(1)"
          @clear="search(1)"
        />
        <el-button type="primary" icon="Search" @click="search(1)">查询</el-button>
        <el-button icon="RefreshLeft" @click="reset">重置</el-button>
      </div>

      <PfTable
        :columns="columns"
        :data="rows"
        :loading="loading"
        :total="total"
        v-model:page="page"
        v-model:size="size"
        storage-key="settlement-list"
        @refresh="load"
        @row-click="goDetail"
      >
        <template #col:settleNo="{ row }">
          <span class="pf-link">{{ row.settleNo }}</span>
        </template>
        <template #col:biz="{ row }">
          <span v-if="row.bizType === 'work_order'" class="pf-link" @click.stop="$router.push(`/work-orders/${row.bizId}`)">
            工单 #{{ row.bizId }}
          </span>
          <span v-else>{{ row.bizType }} #{{ row.bizId }}</span>
        </template>
        <template #col:status="{ row }">
          <StatusTag kind="settlement" :value="row.status" />
        </template>
        <template #col:amount="{ row }">
          <AmountText :value="row.amount" />
        </template>
        <template #col:paidAmount="{ row }">
          <AmountText :value="row.paidAmount" />
        </template>
        <template #col:remain="{ row }">
          <span :class="{ 'text-danger': row.amount - row.paidAmount > 0 }">
            <AmountText :value="row.amount - row.paidAmount" />
          </span>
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
import { listSettlements } from '@/api/settlement'
import type { SettlementListRow } from '@/api/types'
import { dictOptions } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'

const router = useRouter()
const status = ref('')
const keyword = ref('')
const rows = ref<SettlementListRow[]>([])
const total = ref(0)
const page = ref(1)
const size = ref(20)
const loading = ref(false)

const statusOptions = dictOptions('settlement')

const columns: PfColumn[] = [
  { prop: 'settleNo', label: '结算单号', width: 150, fixed: 'left' },
  { prop: 'biz', label: '业务来源', width: 110 },
  { prop: 'customerName', label: '客户', minWidth: 110 },
  { prop: 'status', label: '状态', width: 100 },
  { prop: 'amount', label: '应收金额', width: 110, align: 'right' },
  { prop: 'paidAmount', label: '已收金额', width: 110, align: 'right' },
  { prop: 'remain', label: '未收金额', width: 110, align: 'right' },
  { prop: 'createdAt', label: '创建时间', width: 140 },
]

async function load() {
  loading.value = true
  try {
    const result = await listSettlements({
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

function goDetail(row: SettlementListRow) {
  router.push(`/settlements/${row.id}`)
}

watch([page, size], () => load())
onMounted(load)
</script>

<style scoped>
.text-danger {
  color: #e6a23c;
}
</style>
