<template>
  <div class="customer-picker">
    <el-input
      :model-value="displayText"
      readonly
      placeholder="点击选择客户"
      @click="open"
    >
      <template #suffix>
        <el-icon><Search /></el-icon>
      </template>
    </el-input>

    <el-dialog v-model="visible" title="选择客户" width="760px" append-to-body>
      <div class="dialog-toolbar">
        <el-input
          v-model="keyword"
          placeholder="客户编号 / 姓名 / 电话"
          clearable
          style="width: 260px"
          @keyup.enter="search(1)"
          @clear="search(1)"
        />
        <el-button type="primary" icon="Search" @click="search(1)">查询</el-button>
        <div class="spacer" />
        <el-button :icon="showCreate ? 'Minus' : 'Plus'" @click="showCreate = !showCreate">
          {{ showCreate ? '收起新增' : '新增客户' }}
        </el-button>
      </div>

      <el-form v-if="showCreate" :model="createForm" inline class="create-form" label-width="72px">
        <el-form-item label="姓名" required>
          <el-input v-model="createForm.name" placeholder="客户姓名" style="width: 140px" />
        </el-form-item>
        <el-form-item label="电话" required>
          <el-input v-model="createForm.phone" placeholder="手机号" style="width: 150px" />
        </el-form-item>
        <el-form-item label="类型">
          <el-select v-model="createForm.custType" style="width: 110px">
            <el-option label="个人" value="individual" />
            <el-option label="单位车队" value="fleet" />
            <el-option label="保险公司" value="insurer" />
            <el-option label="同行" value="peer" />
          </el-select>
        </el-form-item>
        <el-form-item label="信用额度">
          <el-input-number v-model="createForm.creditLimit" :min="0" :precision="2" style="width: 130px" />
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
        <el-table-column prop="customerNo" label="编号" width="110" />
        <el-table-column prop="name" label="姓名" min-width="120" />
        <el-table-column prop="phone" label="电话" width="130" />
        <el-table-column label="类型" width="100">
          <template #default="{ row }">
            <StatusTag kind="custType" :value="row.custType" />
          </template>
        </el-table-column>
        <el-table-column label="信用额度" width="110" align="right">
          <template #default="{ row }">
            <AmountText :value="row.creditLimit" />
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
        <el-button @click="visible = false">取消</el-button>
        <el-button type="primary" :disabled="singleId === null" @click="confirm">确定</el-button>
      </div>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { createCustomer, searchCustomers } from '@/api/master'
import type { CustomerRow } from '@/api/types'
import StatusTag from './StatusTag.vue'
import AmountText from './AmountText.vue'

const props = defineProps<{ modelValue?: CustomerRow | null }>()
const emit = defineEmits<{
  (e: 'update:modelValue', value: CustomerRow | null): void
  (e: 'change', value: CustomerRow | null): void
}>()

const visible = ref(false)
const keyword = ref('')
const rows = ref<CustomerRow[]>([])
const total = ref(0)
const page = ref(1)
const size = 10
const loading = ref(false)
const singleId = ref<number | null>(null)
const showCreate = ref(false)
const creating = ref(false)
const createForm = reactive({
  name: '',
  phone: '',
  custType: 'individual',
  creditLimit: 0,
})

const displayText = computed(() => {
  const one = props.modelValue
  return one ? `${one.name}（${one.customerNo}）` : ''
})

function open() {
  visible.value = true
  singleId.value = props.modelValue?.id ?? null
  page.value = 1
  load()
}

async function load() {
  loading.value = true
  try {
    const result = await searchCustomers(keyword.value || undefined, page.value, size)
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

function onRowClick(row: CustomerRow) {
  singleId.value = row.id
}

function onDblClick(row: CustomerRow) {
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
  if (!createForm.name.trim() || !createForm.phone.trim()) {
    ElMessage.warning('姓名和电话必填')
    return
  }
  creating.value = true
  try {
    const created = await createCustomer({
      name: createForm.name.trim(),
      phone: createForm.phone.trim(),
      custType: createForm.custType,
      creditLimit: createForm.creditLimit,
    })
    ElMessage.success(`客户已创建：${created.customerNo}`)
    showCreate.value = false
    createForm.name = ''
    createForm.phone = ''
    keyword.value = created.customerNo
    await search(1)
    singleId.value = created.id
  } finally {
    creating.value = false
  }
}
</script>

<script lang="ts">
export default { name: 'CustomerPicker' }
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
