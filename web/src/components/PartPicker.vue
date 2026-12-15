<template>
  <div class="part-picker">
    <el-input
      :model-value="displayText"
      readonly
      :placeholder="placeholder"
      class="picker-input"
      @click="open"
    >
      <template #suffix>
        <el-icon class="picker-icon"><Search /></el-icon>
      </template>
    </el-input>

    <el-dialog
      v-model="visible"
      title="选择商品"
      width="900px"
      append-to-body
      class="picker-dialog"
    >
      <div class="dialog-toolbar">
        <el-input
          v-model="keyword"
          placeholder="编码 / 名称 / 拼音码 / 条码 / OE号"
          clearable
          style="width: 300px"
          @keyup.enter="search(1)"
          @clear="search(1)"
        />
        <el-button type="primary" icon="Search" @click="search(1)">查询</el-button>
        <span class="pf-muted">回车快速检索；双击行直接选中</span>
      </div>

      <el-table
        v-loading="loading"
        :data="rows"
        border
        stripe
        size="small"
        highlight-current-row
        @row-dblclick="onDblClick"
        @row-click="onRowClick"
        @selection-change="onSelectionChange"
      >
        <el-table-column v-if="multiple" type="selection" width="42" />
        <el-table-column v-else width="42" align="center">
          <template #default="{ row }">
            <el-radio v-model="singleId" :value="row.id" class="cell-radio">&nbsp;</el-radio>
          </template>
        </el-table-column>
        <el-table-column prop="partNo" label="编码" width="120" />
        <el-table-column prop="name" label="名称" min-width="140" />
        <el-table-column prop="brand" label="品牌" width="90" />
        <el-table-column label="品质" width="84">
          <template #default="{ row }">
            <el-tag
              size="small"
              effect="plain"
              :type="dictLookup('qualityGrade', row.qualityGrade).type"
            >
              {{ dictLookup('qualityGrade', row.qualityGrade).label }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="spec" label="规格" width="100" />
        <el-table-column prop="unit" label="单位" width="60" align="center" />
        <el-table-column label="库存" width="80" align="right">
          <template #default="{ row }">
            <span :class="{ 'stock-zero': Number(row.stockQty) <= 0 }">
              {{ Number(row.stockQty) }}
            </span>
          </template>
        </el-table-column>
        <el-table-column label="售价" width="90" align="right">
          <template #default="{ row }">
            <span v-if="row.retailPrice != null">¥{{ Number(row.retailPrice).toFixed(2) }}</span>
            <span v-else class="pf-muted">未定价</span>
          </template>
        </el-table-column>
        <el-table-column label="会员价" width="90" align="right">
          <template #default="{ row }">
            <span v-if="row.memberPrice != null">¥{{ Number(row.memberPrice).toFixed(2) }}</span>
          </template>
        </el-table-column>
      </el-table>

      <div class="dialog-footer">
        <el-pagination
          v-model:current-page="page"
          :page-size="size"
          :total="total"
          layout="total, prev, pager, next"
          small
          @current-change="load"
        />
        <div class="spacer" />
        <span v-if="multiple" class="pf-muted">已选 {{ selection.length }} 项</span>
        <el-button @click="visible = false">取消</el-button>
        <el-button type="primary" :disabled="!canConfirm" @click="confirm">确定</el-button>
      </div>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import { searchParts } from '@/api/master'
import { dictLookup } from '@/utils/dict'
import type { PartRow } from '@/api/types'

const props = withDefaults(
  defineProps<{
    modelValue?: PartRow | PartRow[] | null
    multiple?: boolean
    placeholder?: string
  }>(),
  { modelValue: null, multiple: false, placeholder: '点击选择商品' },
)

const emit = defineEmits<{
  (e: 'update:modelValue', value: PartRow | PartRow[] | null): void
  (e: 'change', value: PartRow | PartRow[] | null): void
}>()

const visible = ref(false)
const keyword = ref('')
const rows = ref<PartRow[]>([])
const total = ref(0)
const page = ref(1)
const size = 10
const loading = ref(false)
const selection = ref<PartRow[]>([])
const singleId = ref<number | null>(null)

const displayText = computed(() => {
  if (props.multiple) {
    const arr = (props.modelValue as PartRow[]) ?? []
    return arr.length ? `已选 ${arr.length} 项：${arr.map((p) => p.name).join('、')}` : ''
  }
  const one = props.modelValue as PartRow | null
  return one ? `${one.partNo}  ${one.name}` : ''
})

const canConfirm = computed(() =>
  props.multiple ? selection.value.length > 0 : singleId.value !== null,
)

function open() {
  visible.value = true
  selection.value = []
  singleId.value = null
  page.value = 1
  load()
}

async function load() {
  loading.value = true
  try {
    const result = await searchParts(keyword.value || undefined, page.value, size)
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

function onRowClick(row: PartRow) {
  if (!props.multiple) singleId.value = row.id
}

function onDblClick(row: PartRow) {
  if (props.multiple) {
    selection.value = [row]
    confirm()
  } else {
    singleId.value = row.id
    confirm()
  }
}

function confirm() {
  if (props.multiple) {
    emit('update:modelValue', selection.value)
    emit('change', selection.value)
  } else {
    const row = rows.value.find((r) => r.id === singleId.value)
    if (!row) return
    emit('update:modelValue', row)
    emit('change', row)
  }
  visible.value = false
}

function onSelectionChange(val: PartRow[]) {
  selection.value = val
}
</script>

<script lang="ts">
export default {
  name: 'PartPicker',
}
</script>

<style scoped>
.picker-input :deep(.el-input__inner) {
  cursor: pointer;
}

.picker-icon {
  cursor: pointer;
  color: #909399;
}

.dialog-toolbar {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 10px;
}

.dialog-footer {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-top: 12px;
}

.dialog-footer .spacer {
  flex: 1;
}

.stock-zero {
  color: #f56c6c;
}

.cell-radio :deep(.el-radio__label) {
  display: none;
}
</style>
