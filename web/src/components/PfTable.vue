<template>
  <div class="pf-table">
    <div class="pf-table-toolbar">
      <div class="left">
        <slot name="toolbar" />
      </div>
      <div class="right">
        <el-tooltip content="刷新" placement="top">
          <el-button text circle icon="Refresh" @click="$emit('refresh')" />
        </el-tooltip>
        <el-popover trigger="click" width="190" placement="bottom-end">
          <template #reference>
            <el-button text circle icon="Setting" />
          </template>
          <div class="col-settings">
            <div class="col-settings-title">显示列</div>
            <el-checkbox
              v-for="col in columns"
              :key="col.prop"
              :model-value="!hidden.includes(col.prop)"
              :disabled="col.required"
              @change="() => toggle(col.prop)"
            >
              {{ col.label }}
            </el-checkbox>
            <el-button link type="primary" size="small" @click="resetColumns">恢复默认</el-button>
          </div>
        </el-popover>
      </div>
    </div>

    <el-table
      :data="data"
      v-loading="loading"
      border
      stripe
      size="small"
      :row-key="rowKey"
      :highlight-current-row="highlight"
      @row-click="(row: any) => $emit('row-click', row)"
    >
      <el-table-column v-if="showIndex" type="index" label="#" width="46" align="center" fixed />
      <el-table-column
        v-for="col in visibleColumns"
        :key="col.prop"
        :prop="col.prop"
        :label="col.label"
        :width="col.width"
        :min-width="col.minWidth"
        :align="col.align ?? 'left'"
        :fixed="col.fixed"
        :show-overflow-tooltip="col.tooltip !== false"
      >
        <template v-if="hasColSlot(col.prop)" #default="scope">
          <slot :name="`col:${col.prop}`" :row="scope.row" :index="scope.$index" />
        </template>
      </el-table-column>
    </el-table>

    <div v-if="total !== undefined" class="pf-table-footer">
      <el-pagination
        background
        layout="total, sizes, prev, pager, next"
        :total="total"
        :page-size="size"
        :current-page="page"
        :page-sizes="[10, 20, 50, 100]"
        @update:current-page="(p: number) => $emit('update:page', p)"
        @update:page-size="(s: number) => $emit('update:size', s)"
      />
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, useSlots, watch } from 'vue'

export interface PfColumn {
  prop: string
  label: string
  width?: number | string
  minWidth?: number | string
  align?: 'left' | 'center' | 'right'
  fixed?: boolean | 'left' | 'right'
  tooltip?: boolean
  required?: boolean
}

const props = withDefaults(
  defineProps<{
    columns: PfColumn[]
    data: unknown[]
    loading?: boolean
    total?: number
    page?: number
    size?: number
    showIndex?: boolean
    rowKey?: string
    highlight?: boolean
    storageKey?: string
  }>(),
  {
    loading: false,
    page: 1,
    size: 20,
    showIndex: true,
    rowKey: 'id',
    highlight: true,
  },
)

defineEmits<{
  (e: 'refresh'): void
  (e: 'row-click', row: any): void
  (e: 'update:page', page: number): void
  (e: 'update:size', size: number): void
}>()

const slots = useSlots()
const hasColSlot = (prop: string) => Boolean(slots[`col:${prop}`])

const storageKey = computed(() => (props.storageKey ? `pf-cols-${props.storageKey}` : ''))
const hidden = ref<string[]>(loadHidden())

function loadHidden(): string[] {
  if (!props.storageKey) return []
  try {
    return JSON.parse(localStorage.getItem(`pf-cols-${props.storageKey}`) ?? '[]')
  } catch {
    return []
  }
}

watch(
  () => props.storageKey,
  () => {
    hidden.value = loadHidden()
  },
)

function toggle(prop: string) {
  const idx = hidden.value.indexOf(prop)
  if (idx >= 0) hidden.value.splice(idx, 1)
  else hidden.value.push(prop)
  if (props.storageKey)
    localStorage.setItem(`pf-cols-${props.storageKey}`, JSON.stringify(hidden.value))
}

function resetColumns() {
  hidden.value = []
  if (props.storageKey) localStorage.removeItem(`pf-cols-${props.storageKey}`)
}

const visibleColumns = computed(() =>
  props.columns.filter((c) => c.required || !hidden.value.includes(c.prop)),
)
</script>

<style scoped>
.pf-table-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  min-height: 30px;
  margin-bottom: 6px;
}

.pf-table-toolbar .left {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

.col-settings {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.col-settings-title {
  font-size: 12px;
  color: #909399;
  margin-bottom: 4px;
}

.pf-table-footer {
  display: flex;
  justify-content: flex-end;
  padding-top: 10px;
}
</style>
