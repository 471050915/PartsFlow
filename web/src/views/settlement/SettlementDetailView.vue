<template>
  <div v-loading="loading" class="pf-page">
    <template v-if="detail">
      <div class="pf-card head">
        <div class="head-left">
          <span class="settle-no">{{ detail.settleNo }}</span>
          <StatusTag kind="settlement" :value="detail.status" />
          <el-tag v-if="detail.redFlushedAt" type="danger" size="small" effect="dark">
            已红冲 {{ fmtDateTime(detail.redFlushedAt) }}
          </el-tag>
          <span v-if="detail.bizType === 'work_order'" class="pf-link" @click="$router.push(`/work-orders/${detail.bizId}`)">
            源工单 #{{ detail.bizId }}
          </span>
        </div>
        <div class="head-actions">
          <el-button icon="Back" @click="$router.push('/settlements')">返回列表</el-button>
          <el-button v-if="canPay" type="primary" icon="Wallet" @click="openPay">收款</el-button>
          <el-button v-if="canCredit" type="warning" plain icon="CreditCard" @click="openCredit">挂账</el-button>
          <el-button v-if="canAdjust" icon="EditPen" @click="openAdjust">改价申请</el-button>
          <el-button
            v-if="!detail.redFlushedAt && (can('settle:redflush') || has('approval:submit'))"
            type="danger"
            plain
            icon="RefreshLeft"
            @click="openRedflush"
          >
            红冲重开
          </el-button>
        </div>
      </div>

      <div class="pf-card">
        <el-alert
          v-if="detail.redFlushedAt"
          type="error"
          :closable="false"
          show-icon
          :title="`该结算单已于 ${fmtDateTime(detail.redFlushedAt)} 红冲，原单永久留痕；工单已重新打开待重新结算`"
          class="direct-alert"
        />
        <el-alert
          v-if="isInsurerSettlement"
          type="warning"
          :closable="false"
          show-icon
          title="直赔结算：结算客户为保险公司；免赔额由车主现场支付，余额可挂账计入保司应收（不占信用额度）"
          class="direct-alert"
        />
        <el-descriptions :column="4" border size="small">
          <el-descriptions-item label="客户">
            {{ customer?.name ?? `#${detail.customerId}` }}
            <span v-if="customer" class="pf-muted">（{{ customer.customerNo }} · {{ customer.phone }}）</span>
          </el-descriptions-item>
          <el-descriptions-item label="信用额度">
            <AmountText :value="customer?.creditLimit ?? null" />
          </el-descriptions-item>
          <el-descriptions-item label="免赔额（车主自付）">
            <AmountText :value="detail.deductibleAmount" />
          </el-descriptions-item>
          <el-descriptions-item label="已收金额"><AmountText :value="detail.paidAmount" /></el-descriptions-item>
          <el-descriptions-item label="挂账金额">
            <AmountText v-if="detail.status === 'credit'" :value="detail.creditAmount" />
            <span v-else class="pf-muted">—</span>
          </el-descriptions-item>
          <el-descriptions-item label="应收金额" :span="2">
            <span class="grand"><AmountText :value="detail.amount" /></span>
          </el-descriptions-item>
          <el-descriptions-item label="未收金额" :span="2">
            <span :class="{ 'text-warning': remain > 0 }"><AmountText :value="remain" /></span>
          </el-descriptions-item>
        </el-descriptions>
      </div>

      <div class="pf-card">
        <h4 class="section-title">收款记录</h4>
        <el-table :data="detail.payments" border stripe size="small" empty-text="尚未收款">
          <el-table-column type="index" label="#" width="46" align="center" />
          <el-table-column label="支付方式" width="120">
            <template #default="{ row }">
              <StatusTag kind="payMethod" :value="row.payMethod" />
            </template>
          </el-table-column>
          <el-table-column label="金额" width="130" align="right">
            <template #default="{ row }"><AmountText :value="row.amount" /></template>
          </el-table-column>
          <el-table-column label="会员卡" width="110">
            <template #default="{ row }">{{ row.memberCardId ? `#${row.memberCardId}` : '—' }}</template>
          </el-table-column>
          <el-table-column label="卡流水" width="110">
            <template #default="{ row }">{{ row.cardTxnId ? `#${row.cardTxnId}` : '—' }}</template>
          </el-table-column>
          <el-table-column label="支付时间" min-width="140">
            <template #default="{ row }">{{ fmtDateTime(row.paidAt) }}</template>
          </el-table-column>
          <el-table-column label="合计" width="130" align="right">
            <template #default><AmountText :value="detail.paidAmount" /></template>
          </el-table-column>
        </el-table>
      </div>

      <div class="pf-card">
        <h4 class="section-title">税目明细（服务 6% / 货物 13% 按税目分行）</h4>
        <el-table :data="detail.taxLines ?? []" border stripe size="small" empty-text="暂无税目行">
          <el-table-column type="index" label="#" width="46" align="center" />
          <el-table-column prop="taxName" label="税目" width="140" />
          <el-table-column prop="taxCategory" label="类别" width="120" />
          <el-table-column label="税率" width="100" align="right">
            <template #default="{ row }">{{ row.taxRate }}%</template>
          </el-table-column>
          <el-table-column label="不含税金额" width="140" align="right">
            <template #default="{ row }"><AmountText :value="row.amountExclTax" /></template>
          </el-table-column>
          <el-table-column label="税额" width="130" align="right">
            <template #default="{ row }"><AmountText :value="row.taxAmount" /></template>
          </el-table-column>
          <el-table-column label="价税合计" width="140" align="right">
            <template #default="{ row }"><AmountText :value="row.totalAmount" /></template>
          </el-table-column>
        </el-table>
      </div>

      <div class="pf-card">
        <h4 class="section-title">红冲记录</h4>
        <el-table :data="redflushes" border stripe size="small" empty-text="无红冲记录">
          <el-table-column prop="redNo" label="红冲单号" width="160" />
          <el-table-column label="金额" width="130" align="right">
            <template #default="{ row }"><AmountText :value="row.amount" /></template>
          </el-table-column>
          <el-table-column prop="reason" label="原因" min-width="180" />
          <el-table-column label="审批单" width="100">
            <template #default="{ row }">{{ row.approvalId ? `#${row.approvalId}` : '—' }}</template>
          </el-table-column>
          <el-table-column label="操作人" width="90">
            <template #default="{ row }">#{{ row.operatorId }}</template>
          </el-table-column>
          <el-table-column label="红冲时间" width="160">
            <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
          </el-table-column>
        </el-table>
      </div>
    </template>

    <el-dialog v-model="payDialog.visible" title="收款" width="540px">
      <el-form label-width="90px">
        <el-form-item label="支付方式" required>
          <el-select v-model="payDialog.method" style="width: 180px" @change="onMethodChange">
            <el-option v-for="o in payMethodOptions" :key="o.value" :label="o.label" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item label="收款金额" required>
          <el-input-number v-model="payDialog.amount" :min="0.01" :precision="2" :max="remain" style="width: 180px" />
          <span class="pf-muted" style="margin-left: 8px">未收 ¥{{ remain }}</span>
        </el-form-item>
        <template v-if="isCardMethod">
          <el-form-item label="卡号" required>
            <el-input v-model="payDialog.cardNo" placeholder="输入会员卡号" style="width: 220px" />
          </el-form-item>
          <el-form-item v-if="payDialog.method !== 'card_balance'" label="服务项目" required>
            <el-select v-if="laborOptions.length" v-model="payDialog.serviceItemId" placeholder="选择工单工时项" style="width: 260px">
              <el-option v-for="it in laborOptions" :key="it.id" :label="it.itemName" :value="it.id" />
            </el-select>
            <el-input-number v-else v-model="payDialog.serviceItemId" :min="1" placeholder="服务项目ID" style="width: 180px" />
          </el-form-item>
          <el-form-item label=" ">
            <el-checkbox v-model="payDialog.forceConfirm">我确认非重复操作（跳过 5 分钟防重检查）</el-checkbox>
          </el-form-item>
        </template>
        <el-alert
          v-if="isCardMethod && payDialog.method === 'card_balance'"
          type="info"
          :closable="false"
          show-icon
          title="储值卡支付：从卡余额扣款，需与结算客户一致"
        />
        <el-alert
          v-if="isInsurerSettlement"
          type="warning"
          :closable="false"
          show-icon
          :title="`直赔单：其中免赔额 ¥${detail?.deductibleAmount ?? 0} 由车主支付，收款动作记录在本单`"
        />
      </el-form>
      <template #footer>
        <el-button @click="payDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="acting" @click="doPay">确认收款</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="creditDialog.visible" title="挂账" width="540px">
      <el-alert
        type="warning"
        :closable="false"
        show-icon
        :title="
          isInsurerSettlement
            ? '直赔挂账：保险公司应收不受信用额度限制，直接确认挂账即可'
            : `客户信用额度 ¥${customer?.creditLimit ?? 0}；超出额度的挂账需店长审批通过后，凭审批单号执行`
        "
        style="margin-bottom: 12px"
      />
      <el-form label-width="100px">
        <el-form-item label="本单挂账">
          <AmountText :value="remain" />
        </el-form-item>
        <el-form-item label="审批单号">
          <el-input-number v-model="creditDialog.approvalId" :min="1" placeholder="未超额度可留空" style="width: 180px" />
        </el-form-item>
        <el-form-item label="超限原因">
          <el-input v-model="creditDialog.reason" placeholder="超出信用额度时必填（用于发起审批）" style="width: 320px" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="creditDialog.visible = false">取消</el-button>
        <el-button icon="Stamp" :loading="acting" @click="submitCreditApprovalFlow">发起挂账审批</el-button>
        <el-button type="warning" :loading="acting" @click="doCredit">确认挂账</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="adjustDialog.visible" title="结算改价申请" width="520px">
      <el-alert
        type="warning"
        :closable="false"
        show-icon
        title="修改结算金额为 △ 审批项，提交后需店长审批通过才生效"
        style="margin-bottom: 12px"
      />
      <el-form label-width="90px">
        <el-form-item label="当前金额">
          <AmountText :value="detail?.amount ?? null" />
        </el-form-item>
        <el-form-item label="新金额" required>
          <el-input-number v-model="adjustDialog.newAmount" :min="0" :precision="2" style="width: 180px" />
        </el-form-item>
        <el-form-item label="修改原因" required>
          <el-input v-model="adjustDialog.reason" type="textarea" :rows="2" placeholder="必填" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="adjustDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="acting" @click="doAdjust">提交审批</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="redflushDialog.visible" title="红冲重开" width="560px">
      <el-alert
        type="warning"
        :closable="false"
        show-icon
        title="红冲后原结算单永久留痕，工单回到待结算状态可重新开单；店长可直接红冲，其他角色需作废红冲审批通过后执行"
        style="margin-bottom: 12px"
      />
      <el-form label-width="100px">
        <el-form-item label="红冲原因" required>
          <el-input v-model="redflushDialog.reason" type="textarea" :rows="3" placeholder="红冲原因（必填）" />
        </el-form-item>
        <el-form-item label="审批单号">
          <el-input-number v-model="redflushDialog.approvalId" :min="1" placeholder="店长直接红冲可留空" style="width: 200px" />
        </el-form-item>
        <el-form-item label=" ">
          <el-button icon="Stamp" :loading="acting" @click="requestRedflushApproval">发起作废红冲审批</el-button>
          <span v-if="redflushDialog.approvalId" class="pf-muted" style="margin-left: 8px">
            审批单 #{{ redflushDialog.approvalId }}（须已通过）
          </span>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="redflushDialog.visible = false">取消</el-button>
        <el-button type="danger" :loading="acting" @click="doRedflush">确认红冲</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessage } from 'element-plus'
import {
  credit,
  getSettlement,
  listRedFlushes,
  pay,
  redFlush,
  requestRedFlush,
  submitAmountAdjust,
  submitCreditApproval,
} from '@/api/settlement'
import { getCustomer } from '@/api/master'
import { getWorkOrder } from '@/api/wo'
import type { CustomerRow, RedflushDto, SettlementDetail, WorkOrderItemDto } from '@/api/types'
import { dictOptions } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import { useUserStore } from '@/stores/user'
import { usePerm } from '@/utils/perm'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'

const route = useRoute()
const user = useUserStore()
const { can, has } = usePerm()
const settleId = Number(route.params.id)

const loading = ref(false)
const acting = ref(false)
const detail = ref<SettlementDetail | null>(null)
const customer = ref<CustomerRow | null>(null)
const laborOptions = ref<WorkOrderItemDto[]>([])
const redflushes = ref<RedflushDto[]>([])

const cardMethods = ['card_balance', 'card_times', 'card_package']
const payMethodOptions = dictOptions('payMethod').filter((o) => o.value !== 'credit')

const remain = computed(() => {
  if (!detail.value) return 0
  const r = detail.value.amount - detail.value.paidAmount
  return Math.round(r * 100) / 100
})

const openStatus = computed(
  () => !!detail.value && ['unpaid', 'partial'].includes(detail.value.status),
)
const canPay = computed(() => openStatus.value && can('settle:pay'))
const canCredit = computed(() => openStatus.value && can('settle:credit'))
const canAdjust = computed(() => openStatus.value && can('settle:adjust'))

const isInsurerSettlement = computed(() => customer.value?.custType === 'insurer')

const isCardMethod = computed(() => cardMethods.includes(payDialog.method))

const payDialog = reactive({
  visible: false,
  method: 'cash',
  amount: 0,
  cardNo: '',
  serviceItemId: 1,
  forceConfirm: false,
})

const creditDialog = reactive({
  visible: false,
  approvalId: undefined as number | undefined,
  reason: '',
})

const adjustDialog = reactive({
  visible: false,
  newAmount: 0,
  reason: '',
})

async function load() {
  loading.value = true
  try {
    detail.value = await getSettlement(settleId)
    const d = detail.value
    const [c] = await Promise.allSettled([getCustomer(d.customerId)])
    customer.value = c.status === 'fulfilled' ? c.value : null
    try {
      redflushes.value = await listRedFlushes(settleId)
    } catch {
      redflushes.value = []
    }
    if (d.bizType === 'work_order') {
      try {
        const wo = await getWorkOrder(d.bizId)
        laborOptions.value = wo.items.filter((it) => it.itemType === 'labor')
      } catch {
        laborOptions.value = []
      }
    }
  } finally {
    loading.value = false
  }
}

function openPay() {
  payDialog.method = 'cash'
  payDialog.amount = remain.value
  payDialog.cardNo = ''
  payDialog.serviceItemId = laborOptions.value[0]?.id ?? 1
  payDialog.forceConfirm = false
  payDialog.visible = true
}

function onMethodChange() {
  payDialog.forceConfirm = false
}

async function doPay() {
  if (!payDialog.amount || payDialog.amount <= 0) return ElMessage.warning('收款金额必须大于 0')
  if (isCardMethod.value && !payDialog.cardNo.trim()) return ElMessage.warning('卡支付必须输入卡号')
  if (isCardMethod.value && payDialog.method !== 'card_balance' && !payDialog.serviceItemId)
    return ElMessage.warning('次卡/套餐支付必须选择服务项目')
  acting.value = true
  try {
    const result = await pay(settleId, {
      method: payDialog.method,
      amount: payDialog.amount,
      cashierId: user.currentId,
      cardNo: isCardMethod.value ? payDialog.cardNo.trim() : undefined,
      serviceItemId:
        isCardMethod.value && payDialog.method !== 'card_balance'
          ? payDialog.serviceItemId
          : undefined,
      forceConfirm: isCardMethod.value ? payDialog.forceConfirm : undefined,
    })
    ElMessage.success(
      result.status === 'paid' ? '收款完成，结算单已结清' : '收款成功',
    )
    payDialog.visible = false
    await load()
  } finally {
    acting.value = false
  }
}

function openCredit() {
  creditDialog.approvalId = undefined
  creditDialog.reason = ''
  creditDialog.visible = true
}

async function doCredit() {
  acting.value = true
  try {
    const result = await credit(settleId, {
      cashierId: user.currentId,
      approvalId: creditDialog.approvalId || undefined,
    })
    ElMessage.success(`已挂账 ¥${result.creditAmount}`)
    creditDialog.visible = false
    await load()
  } finally {
    acting.value = false
  }
}

async function submitCreditApprovalFlow() {
  if (!creditDialog.reason.trim())
    return ElMessage.warning('请填写超限原因后再发起审批')
  acting.value = true
  try {
    const log = await submitCreditApproval(settleId, {
      reason: creditDialog.reason.trim(),
      operatorId: user.currentId,
    })
    ElMessage.success(`已提交店长审批 #${log.id}，通过后在「审批单号」填入该编号确认挂账`)
    creditDialog.approvalId = log.id
  } finally {
    acting.value = false
  }
}

function openAdjust() {
  adjustDialog.newAmount = detail.value?.amount ?? 0
  adjustDialog.reason = ''
  adjustDialog.visible = true
}

async function doAdjust() {
  if (adjustDialog.newAmount === detail.value?.amount)
    return ElMessage.warning('新金额与当前金额相同')
  if (!adjustDialog.reason.trim()) return ElMessage.warning('修改原因必填')
  acting.value = true
  try {
    const log = await submitAmountAdjust(settleId, {
      newAmount: adjustDialog.newAmount,
      reason: adjustDialog.reason.trim(),
      operatorId: user.currentId,
    })
    ElMessage.success(`改价申请已提交审批 #${log.id}，店长通过后自动生效`)
    adjustDialog.visible = false
  } finally {
    acting.value = false
  }
}

onMounted(load)

// ===== 红冲 =====
const redflushDialog = reactive({
  visible: false,
  reason: '',
  approvalId: undefined as number | undefined,
})

function openRedflush() {
  redflushDialog.reason = ''
  redflushDialog.approvalId = undefined
  redflushDialog.visible = true
}

async function requestRedflushApproval() {
  if (!redflushDialog.reason.trim()) return ElMessage.warning('请先填写红冲原因')
  acting.value = true
  try {
    const log = await requestRedFlush(settleId, {
      reason: redflushDialog.reason.trim(),
      operatorId: user.currentId,
    })
    redflushDialog.approvalId = log.id
    ElMessage.success(`已提交作废红冲审批 #${log.id}，审批通过后填入审批单号执行`)
  } finally {
    acting.value = false
  }
}

async function doRedflush() {
  if (!redflushDialog.reason.trim()) return ElMessage.warning('红冲原因必填')
  acting.value = true
  try {
    await redFlush(settleId, {
      reason: redflushDialog.reason.trim(),
      operatorId: user.currentId,
      approvalId: redflushDialog.approvalId || null,
    })
    ElMessage.success('结算单已红冲，工单已重开')
    redflushDialog.visible = false
    await load()
  } finally {
    acting.value = false
  }
}
</script>

<style scoped>
.head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
}

.head-left {
  display: flex;
  align-items: center;
  gap: 12px;
}

.settle-no {
  font-size: 17px;
  font-weight: 700;
}

.head-actions {
  display: flex;
  gap: 6px;
}

.head-actions .el-button {
  margin-left: 0;
}

.section-title {
  margin: 0 0 10px;
  font-size: 14px;
}

.grand {
  color: #f56c6c;
  font-weight: 700;
}

.text-warning {
  color: #e6a23c;
  font-weight: 600;
}

.direct-alert {
  margin-bottom: 12px;
}
</style>
