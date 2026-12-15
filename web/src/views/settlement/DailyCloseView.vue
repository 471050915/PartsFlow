<template>
  <div class="pf-page">
    <div class="pf-card">
      <div class="pf-card-title">
        <span>每日日结</span>
        <el-button icon="Back" @click="$router.push('/settlements')">返回结算单</el-button>
      </div>

      <div class="pf-toolbar">
        <el-date-picker
          v-model="date"
          type="date"
          value-format="YYYY-MM-DD"
          placeholder="选择日期"
          style="width: 160px"
          @change="loadPreview"
        />
        <el-select
          v-model="shift"
          filterable
          allow-create
          default-first-option
          placeholder="班次"
          style="width: 130px"
          @change="loadPreview"
        >
          <el-option v-for="s in shifts" :key="s" :label="s" :value="s" />
        </el-select>
        <el-button type="primary" icon="Refresh" @click="loadPreview">刷新汇总</el-button>
      </div>

      <el-alert
        v-if="preview?.alreadyClosed"
        type="warning"
        :closable="false"
        show-icon
        title="该日期该班次已完成日结，请勿重复提交"
        style="margin-bottom: 12px"
      />

      <el-row :gutter="14">
        <el-col :span="12">
          <el-descriptions :column="2" border size="small">
            <el-descriptions-item label="日结日期">{{ preview?.closeDate ?? date }}</el-descriptions-item>
            <el-descriptions-item label="班次">{{ preview?.shiftName ?? shift }}</el-descriptions-item>
            <el-descriptions-item label="实收合计">
              <span class="grand"><AmountText :value="preview?.receivableTotal ?? 0" /></span>
            </el-descriptions-item>
            <el-descriptions-item label="现金应收">
              <AmountText :value="preview?.cashExpected ?? 0" />
            </el-descriptions-item>
          </el-descriptions>
        </el-col>
        <el-col :span="12">
          <el-table :data="preview?.summary ?? []" border size="small" empty-text="当日无收款记录">
            <el-table-column label="支付方式" width="130">
              <template #default="{ row }">
                <StatusTag kind="payMethod" :value="row.payMethod" />
              </template>
            </el-table-column>
            <el-table-column prop="count" label="笔数" width="80" align="right" />
            <el-table-column label="金额" align="right">
              <template #default="{ row }"><AmountText :value="row.amount" /></template>
            </el-table-column>
          </el-table>
        </el-col>
      </el-row>
    </div>

    <div class="pf-card">
      <div class="pf-card-title"><span>现金盘点与交班签字</span></div>
      <el-form label-width="100px" style="max-width: 720px">
        <el-form-item label="现金实点" required>
          <el-input-number v-model="form.cashCounted" :min="0" :precision="2" :step="100" style="width: 180px" />
          <span class="pf-muted" style="margin-left: 10px">账面现金应收 ¥{{ preview?.cashExpected ?? 0 }}</span>
        </el-form-item>
        <el-form-item label="现金差异">
          <span :class="diff === 0 ? 'diff-ok' : 'diff-bad'">
            {{ diff > 0 ? '+' : '' }}{{ diff.toFixed(2) }} 元
          </span>
          <el-tag v-if="diff !== 0" type="danger" size="small" effect="plain" style="margin-left: 8px">
            账实不平，必须填写差异说明
          </el-tag>
        </el-form-item>
        <el-form-item label="差异说明" :required="diff !== 0">
          <el-input
            v-model="form.diffReason"
            type="textarea"
            :rows="2"
            placeholder="现金差异原因（不平必填）"
          />
        </el-form-item>
        <el-form-item label="交班人" required>
          <el-input v-model="form.signerName" placeholder="交班签字人姓名" style="width: 220px" />
        </el-form-item>
        <el-form-item label="签字确认" required>
          <el-input
            v-model="form.signatureData"
            placeholder="签字文本 / 电子签名串（必填）"
            style="width: 360px"
          />
        </el-form-item>
        <el-form-item>
          <el-tooltip v-if="!canClose" :content="`当前身份无权日结${store.canWrite ? '' : '（跨店只读）'}`" placement="top">
            <span><el-button type="primary" icon="CircleCheck" disabled>提交日结</el-button></span>
          </el-tooltip>
          <el-button v-else type="primary" icon="CircleCheck" :loading="saving" :disabled="preview?.alreadyClosed" @click="submit">
            提交日结
          </el-button>
        </el-form-item>
      </el-form>
    </div>

    <div class="pf-card">
      <div class="pf-card-title"><span>日结记录</span></div>
      <el-table v-loading="loading" :data="closes" border stripe size="small" empty-text="暂无日结记录">
        <el-table-column prop="closeNo" label="日结单号" width="150" />
        <el-table-column prop="closeDate" label="日期" width="110" />
        <el-table-column prop="shiftName" label="班次" width="80" />
        <el-table-column label="实收合计" width="110" align="right">
          <template #default="{ row }"><AmountText :value="row.receivableTotal" /></template>
        </el-table-column>
        <el-table-column label="现金应收" width="110" align="right">
          <template #default="{ row }"><AmountText :value="row.cashExpected" /></template>
        </el-table-column>
        <el-table-column label="现金实点" width="110" align="right">
          <template #default="{ row }"><AmountText :value="row.cashCounted" /></template>
        </el-table-column>
        <el-table-column label="差异" width="100" align="right">
          <template #default="{ row }">
            <span :class="Number(row.cashDiff) === 0 ? 'diff-ok' : 'diff-bad'">
              {{ Number(row.cashDiff) > 0 ? '+' : '' }}{{ Number(row.cashDiff).toFixed(2) }}
            </span>
          </template>
        </el-table-column>
        <el-table-column prop="diffReason" label="差异说明" min-width="150" show-overflow-tooltip />
        <el-table-column prop="signerName" label="交班人" width="90" />
        <el-table-column prop="status" label="状态" width="80" />
        <el-table-column label="日结时间" width="140">
          <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
        </el-table-column>
      </el-table>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { createDailyClose, listDailyCloses, previewDailyClose } from '@/api/settlement'
import type { DailyCloseDto, DailyClosePreviewDto } from '@/api/types'
import { todayStr, fmtDateTime } from '@/utils/format'
import { usePerm } from '@/utils/perm'
import { useUserStore } from '@/stores/user'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'

const user = useUserStore()
const { can, store } = usePerm()
const canClose = computed(() => can('settle:daily-close'))

const shifts = ['全天', '早班', '晚班']
const date = ref(todayStr())
const shift = ref('全天')
const preview = ref<DailyClosePreviewDto | null>(null)
const closes = ref<DailyCloseDto[]>([])
const loading = ref(false)
const saving = ref(false)

const form = reactive({
  cashCounted: 0,
  diffReason: '',
  signerName: user.current.username,
  signatureData: '',
})

const diff = computed(() => {
  const expected = Number(preview.value?.cashExpected ?? 0)
  return Math.round((Number(form.cashCounted || 0) - expected) * 100) / 100
})

async function loadPreview() {
  const p = await previewDailyClose(date.value, shift.value)
  preview.value = p
  form.cashCounted = Number(p.cashExpected)
}

async function loadCloses() {
  loading.value = true
  try {
    closes.value = await listDailyCloses()
  } finally {
    loading.value = false
  }
}

async function submit() {
  if (!canClose.value) return
  if (diff.value !== 0 && !form.diffReason.trim()) return ElMessage.warning('现金账实不平，请填写差异说明')
  if (!form.signerName.trim()) return ElMessage.warning('请填写交班人')
  if (!form.signatureData.trim()) return ElMessage.warning('请填写签字确认')
  saving.value = true
  try {
    const d = await createDailyClose({
      closeDate: date.value,
      shiftName: shift.value,
      cashCounted: Number(form.cashCounted),
      diffReason: form.diffReason.trim() || undefined,
      signerName: form.signerName.trim(),
      signatureData: form.signatureData.trim(),
    })
    ElMessage.success(`日结完成：${d.closeNo}`)
    form.diffReason = ''
    form.signatureData = ''
    await Promise.all([loadPreview(), loadCloses()])
  } finally {
    saving.value = false
  }
}

onMounted(async () => {
  await loadPreview()
  await loadCloses()
})
</script>

<style scoped>
.pf-card-title {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 14px;
  font-weight: 600;
  margin-bottom: 12px;
}

.grand {
  color: #f56c6c;
  font-weight: 700;
}

.diff-ok {
  color: #67c23a;
  font-weight: 600;
}

.diff-bad {
  color: #f56c6c;
  font-weight: 600;
}
</style>
