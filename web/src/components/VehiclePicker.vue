<template>
  <div class="vehicle-picker">
    <el-input
      :model-value="displayText"
      readonly
      :placeholder="customerId ? '点击选择车辆' : '请先选择客户'"
      :disabled="!customerId"
      @click="open"
    >
      <template #suffix>
        <el-icon><Search /></el-icon>
      </template>
    </el-input>

    <el-dialog v-model="visible" title="选择车辆" width="780px" append-to-body>
      <div class="dialog-toolbar">
        <el-input
          v-model="keyword"
          placeholder="车牌号 / VIN / 品牌车系"
          clearable
          style="width: 250px"
          @keyup.enter="search(1)"
          @clear="search(1)"
        />
        <el-button type="primary" icon="Search" @click="search(1)">查询</el-button>
        <div class="spacer" />
        <el-button :icon="showCreate ? 'Minus' : 'Plus'" @click="showCreate = !showCreate">
          {{ showCreate ? '收起新增' : '新增车辆' }}
        </el-button>
      </div>

      <el-form v-if="showCreate" :model="createForm" inline class="create-form" label-width="64px">
        <el-form-item label="车牌" required>
          <el-input v-model="createForm.plateNo" placeholder="如 川A12345" style="width: 130px" />
        </el-form-item>
        <el-form-item label="品牌">
          <el-input v-model="createForm.brand" placeholder="如 大众" style="width: 110px" />
        </el-form-item>
        <el-form-item label="车系">
          <el-input v-model="createForm.series" placeholder="如 朗逸" style="width: 110px" />
        </el-form-item>
        <el-form-item label="年款">
          <el-input v-model="createForm.modelYear" placeholder="2022" style="width: 90px" />
        </el-form-item>
        <el-form-item label="VIN">
          <el-input v-model="createForm.vin" placeholder="车架号" style="width: 170px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="creating" @click="create">保存并选中</el-button>
        </el-form-item>
      </el-form>

      <el-table
        v-loading="loading"
        :data="rows"
        border
        stripe
        size="small"
        highlight-current-row
        @row-dblclick="onDblClick"
        @row-click="onRowClick"
      >
        <el-table-column width="42" align="center">
          <template #default="{ row }">
            <el-radio v-model="singleId" :value="row.id" class="cell-radio">&nbsp;</el-radio>
          </template>
        </el-table-column>
        <el-table-column prop="plateNo" label="车牌" width="120" />
        <el-table-column label="品牌车系" min-width="140">
          <template #default="{ row }">
            {{ [row.brand, row.series].filter(Boolean).join(' / ') || '—' }}
          </template>
        </el-table-column>
        <el-table-column prop="modelYear" label="年款" width="80" />
        <el-table-column prop="vin" label="VIN" min-width="150" show-overflow-tooltip />
        <el-table-column prop="customerName" label="所属客户" width="120" />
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
        <el-button @click="visible = false">取消</el-button>
        <el-button type="primary" :disabled="singleId === null" @click="confirm">确定</el-button>
      </div>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { createVehicle, searchVehicles } from '@/api/master'
import type { VehicleRow } from '@/api/types'

const props = defineProps<{
  modelValue?: VehicleRow | null
  customerId?: number | null
}>()

const emit = defineEmits<{
  (e: 'update:modelValue', value: VehicleRow | null): void
  (e: 'change', value: VehicleRow | null): void
}>()

const visible = ref(false)
const keyword = ref('')
const rows = ref<VehicleRow[]>([])
const total = ref(0)
const page = ref(1)
const size = 10
const loading = ref(false)
const singleId = ref<number | null>(null)
const showCreate = ref(false)
const creating = ref(false)
const createForm = reactive({
  plateNo: '',
  brand: '',
  series: '',
  modelYear: '',
  vin: '',
})

const displayText = computed(() => {
  const one = props.modelValue
  if (!one) return ''
  const brandSeries = [one.brand, one.series].filter(Boolean).join(' ')
  return brandSeries ? `${one.plateNo}（${brandSeries}）` : one.plateNo
})

function open() {
  if (!props.customerId) return
  visible.value = true
  singleId.value = props.modelValue?.id ?? null
  page.value = 1
  load()
}

async function load() {
  loading.value = true
  try {
    const result = await searchVehicles({
      customerId: props.customerId ?? undefined,
      keyword: keyword.value || undefined,
      page: page.value,
      size,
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

function onRowClick(row: VehicleRow) {
  singleId.value = row.id
}

function onDblClick(row: VehicleRow) {
  singleId.value = row.id
  confirm()
}

function confirm() {
  const row = rows.value.find((r) => r.id === singleId.value)
  if (!row) return
  emit('update:modelValue', row)
  emit('change', row)
  visible.value = false
}

async function create() {
  if (!props.customerId) return
  if (!createForm.plateNo.trim()) {
    ElMessage.warning('车牌号必填')
    return
  }
  creating.value = true
  try {
    const created = await createVehicle({
      customerId: props.customerId,
      plateNo: createForm.plateNo.trim(),
      brand: createForm.brand || undefined,
      series: createForm.series || undefined,
      modelYear: createForm.modelYear || undefined,
      vin: createForm.vin || undefined,
    })
    ElMessage.success(`车辆已创建：${created.plateNo}`)
    showCreate.value = false
    createForm.plateNo = ''
    createForm.brand = ''
    createForm.series = ''
    createForm.modelYear = ''
    createForm.vin = ''
    keyword.value = ''
    await search(1)
    singleId.value = created.id
  } finally {
    creating.value = false
  }
}
</script>

<script lang="ts">
export default { name: 'VehiclePicker' }
</script>

<style scoped>
.dialog-toolbar {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 10px;
}

.dialog-toolbar .spacer,
.dialog-footer .spacer {
  flex: 1;
}

.create-form {
  background: #f7f8fa;
  padding: 10px 12px 2px;
  border-radius: 6px;
  margin-bottom: 10px;
}

.dialog-footer {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-top: 12px;
}

.cell-radio :deep(.el-radio__label) {
  display: none;
}
</style>
