<template>
  <div class="pf-page">
    <div class="pf-card" style="max-width: 860px">
      <h3 class="pf-page-title">接车开单</h3>
      <el-form :model="form" label-width="96px" class="intake-form">
        <el-form-item label="客户" required>
          <CustomerPicker v-model="customer" @change="onCustomerChange" />
        </el-form-item>
        <el-form-item label="车辆" required>
          <VehiclePicker v-model="vehicle" :customer-id="customer?.id ?? null" />
          <div v-if="!customer" class="pf-muted" style="width: 100%">
            先选择客户，再选择或新增其名下车辆
          </div>
        </el-form-item>
        <el-form-item label="工单类型" required>
          <el-radio-group v-model="form.woType">
            <el-radio-button value="repair">维修</el-radio-button>
            <el-radio-button value="maintain">保养</el-radio-button>
            <el-radio-button value="carwash">洗车</el-radio-button>
            <el-radio-button value="insurance">理赔</el-radio-button>
            <el-radio-button value="rework">返修</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <template v-if="form.woType === 'insurance'">
          <el-form-item label="保险公司">
            <el-select v-model="form.insurerId" placeholder="选择承保公司" clearable filterable style="width: 260px">
              <el-option v-for="o in insurers" :key="o.id" :label="o.name" :value="o.id" />
            </el-select>
            <span class="pf-muted" style="margin-left: 8px">需先在基础资料将客户类型维护为保险公司</span>
          </el-form-item>
          <el-form-item label="报案号">
            <el-input v-model="form.claimNo" placeholder="保司报案号（可稍后在工单详情补录）" style="width: 260px" />
          </el-form-item>
        </template>
        <el-form-item label="进厂里程" required>
          <el-input-number v-model="form.intakeMileage" :min="1" :step="1000" style="width: 180px" />
          <span class="pf-muted" style="margin-left: 8px">公里</span>
        </el-form-item>
        <el-form-item label="来源">
          <el-select v-model="form.source" style="width: 160px">
            <el-option label="进店" value="walkin" />
            <el-option label="电话预约" value="phone" />
            <el-option label="线上预约" value="online" />
            <el-option label="保险推送" value="insurance" />
            <el-option label="其他" value="other" />
          </el-select>
        </el-form-item>
        <el-form-item label="故障描述">
          <el-input
            v-model="form.faultDesc"
            type="textarea"
            :rows="3"
            maxlength="300"
            show-word-limit
            placeholder="客户描述的故障现象 / 本次维修诉求"
          />
        </el-form-item>
        <el-alert
          v-if="!can('wo:create')"
          type="info"
          :closable="false"
          show-icon
          title="当前身份为只读查看（intake:view）；开单需前台/店长权限（wo:create）"
          style="margin-bottom: 12px"
        />
        <el-form-item>
          <el-button v-if="can('wo:create')" type="primary" :loading="submitting" @click="submit">开单并进入工单</el-button>
          <el-button @click="$router.push('/work-orders')">返回工单列表</el-button>
        </el-form-item>
      </el-form>
    </div>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { createIntake } from '@/api/wo'
import { listInsurers, registerClaim } from '@/api/insurance'
import type { CustomerRow, InsurerOption, VehicleRow } from '@/api/types'
import { useUserStore } from '@/stores/user'
import { usePerm } from '@/utils/perm'
import CustomerPicker from '@/components/CustomerPicker.vue'
import VehiclePicker from '@/components/VehiclePicker.vue'

const router = useRouter()
const user = useUserStore()
const { can } = usePerm()

const customer = ref<CustomerRow | null>(null)
const vehicle = ref<VehicleRow | null>(null)
const submitting = ref(false)
const insurers = ref<InsurerOption[]>([])
const form = reactive({
  woType: 'repair',
  insurerId: undefined as number | undefined,
  claimNo: '',
  intakeMileage: undefined as number | undefined,
  source: 'walkin',
  faultDesc: '',
})

function onCustomerChange() {
  vehicle.value = null
}

onMounted(async () => {
  try {
    insurers.value = await listInsurers()
  } catch {
    insurers.value = []
  }
})

async function submit() {
  if (!customer.value) return ElMessage.warning('请选择客户')
  if (!vehicle.value) return ElMessage.warning('请选择车辆')
  if (!form.intakeMileage || form.intakeMileage <= 0)
    return ElMessage.warning('进厂里程必填')
  submitting.value = true
  try {
    const wo = await createIntake({
      customerId: customer.value.id,
      vehicleId: vehicle.value.id,
      intakeMileage: form.intakeMileage,
      faultDesc: form.faultDesc || undefined,
      woType: form.woType,
      source: form.source,
      operatorId: user.currentId,
    })
    if (form.woType === 'insurance' && form.insurerId) {
      if (form.claimNo.trim()) {
        try {
          await registerClaim(wo.id, {
            insurerId: form.insurerId,
            claimNo: form.claimNo.trim(),
            operatorId: user.currentId,
          })
        } catch {
          ElMessage.warning('工单已创建，但立案未成功，请到工单详情补登记')
        }
      } else {
        ElMessage.info('理赔工单已创建，报案号与定损可在工单详情登记')
      }
    }
    ElMessage.success('接车开单成功')
    router.push(`/work-orders/${wo.id}`)
  } finally {
    submitting.value = false
  }
}
</script>

<style scoped>
.intake-form {
  padding-top: 6px;
}
</style>
