<template>
  <div class="pf-page">
    <div class="pf-card">
      <div class="pf-toolbar">
        <el-select v-model="status" placeholder="全部状态" clearable style="width: 130px" @change="search(1)">
          <el-option v-for="opt in statusOptions" :key="opt.value" :label="opt.label" :value="opt.value" />
        </el-select>
        <el-input
          v-model="keyword"
          placeholder="报价单号 / 客户 / 车牌"
          clearable
          style="width: 220px"
          @keyup.enter="search(1)"
          @clear="search(1)"
        />
        <el-button type="primary" icon="Search" @click="search(1)">查询</el-button>
        <el-button icon="RefreshLeft" @click="reset">重置</el-button>
        <div class="spacer" />
        <el-button
          v-if="can('quotation:manage')"
          type="primary"
          icon="Plus"
          @click="$router.push('/quotations/new')"
        >新建报价单</el-button>
      </div>

      <PfTable
        :columns="columns"
        :data="rows"
        :loading="loading"
        :total="total"
        v-model:page="page"
        v-model:size="size"
        storage-key="quotation-list"
        @refresh="load"
        @row-click="goDetail"
      >
        <template #col:quoteNo="{ row }">
          <span class="pf-link">{{ row.quoteNo }}</span>
        </template>
        <template #col:status="{ row }">
          <StatusTag kind="quotation" :value="row.status" />
        </template>
        <template #col:amount="{ row }">
          <AmountText :value="row.totalAmount" />
        </template>
        <template #col:validUntil="{ row }">
          {{ fmtDate(row.validUntil) }}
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
import { listQuotations } from '@/api/quotation'
import type { QuotationListRow } from '@/api/types'
import { dictOptions } from '@/utils/dict'
import { fmtDate, fmtDateTime } from '@/utils/format'
import { usePerm } from '@/utils/perm'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'

const router = useRouter()
const { can } = usePerm()
const status = ref('')
const keyword = ref('')
const rows = ref<QuotationListRow[]>([])
const total = ref(0)
const page = ref(1)
const size = ref(20)
const loading = ref(false)

const statusOptions = dictOptions('quotation')

const columns: PfColumn[] = [
  { prop: 'quoteNo', label: '报价单号', width: 150, fixed: 'left' },
  { prop: 'customerName', label: '客户', minWidth: 110 },
  { prop: 'plateNo', label: '车牌', width: 110 },
  { prop: 'status', label: '状态', width: 110 },
  { prop: 'amount', label: '报价金额', width: 110, align: 'right' },
  { prop: 'validUntil', label: '有效期至', width: 110 },
  { prop: 'createdAt', label: '创建时间', width: 150 },
]

async function load() {
  loading.value = true
  try {
    const result = await listQuotations({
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

function goDetail(row: QuotationListRow) {
  router.push(`/quotations/${row.id}`)
}

watch([page, size], () => load())
onMounted(load)
</script>
