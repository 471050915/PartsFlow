<template>
  <div class="pf-page">
    <div class="pf-card">
      <el-tabs v-model="tab">
        <!-- ===== 销售单 ===== -->
        <el-tab-pane label="销售单" name="orders">
          <div class="pf-toolbar">
            <el-select v-model="status" placeholder="全部状态" clearable style="width: 130px" @change="load(1)">
              <el-option v-for="o in statusOptions" :key="o.value" :label="o.label" :value="o.value" />
            </el-select>
            <el-input
              v-model="keyword"
              placeholder="销售单号 / 客户"
              clearable
              style="width: 220px"
              @keyup.enter="load(1)"
              @clear="load(1)"
            />
            <el-button type="primary" icon="Search" @click="load(1)">查询</el-button>
            <el-button icon="RefreshLeft" @click="reset">重置</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canManage" content="需前台/店长权限" placement="top">
              <span><el-button type="primary" icon="Plus" disabled>新建销售单</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openCreate">新建销售单</el-button>
          </div>

          <PfTable
            :columns="columns"
            :data="rows"
            :loading="loading"
            :total="total"
            v-model:page="page"
            v-model:size="size"
            storage-key="so-list"
            @refresh="load()"
            @row-click="openDetail"
          >
            <template #col:soNo="{ row }">
              <span class="pf-link">{{ row.soNo }}</span>
            </template>
            <template #col:soType="{ row }">
              <StatusTag kind="soType" :value="row.soType" />
            </template>
            <template #col:status="{ row }">
              <StatusTag kind="soStatus" :value="row.status" />
            </template>
            <template #col:totalAmount="{ row }">
              <AmountText :value="row.totalAmount" />
            </template>
            <template #col:createdAt="{ row }">
              {{ fmtDateTime(row.createdAt) }}
            </template>
          </PfTable>
        </el-tab-pane>

        <!-- ===== 销售退货 ===== -->
        <el-tab-pane label="销售退货" name="returns">
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadReturns">刷新</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canReturn" content="需库管/财务/店长退货权限" placement="top">
              <span><el-button type="warning" icon="Plus" disabled>新建无单退货申请</el-button></span>
            </el-tooltip>
            <el-button v-else type="warning" icon="Plus" @click="openNoSource">新建无单退货申请</el-button>
            <el-button type="primary" icon="DocumentChecked" :disabled="!canReturn" @click="openNoSrcGen">
              审批通过后生成退货单
            </el-button>
          </div>
          <el-table :data="returns" border size="small" v-loading="returnLoading" empty-text="暂无销售退货单">
            <el-table-column prop="returnNo" label="退货单号" width="160" />
            <el-table-column label="原销售单" width="150">
              <template #default="{ row }">
                {{ row.soNo || '—' }}
                <el-tag v-if="row.noSource" size="small" type="warning" style="margin-left: 4px">无单</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="退货原因" width="130">
              <template #default="{ row }">
                <StatusTag kind="salesReturnReason" :value="row.reason" />
              </template>
            </el-table-column>
            <el-table-column label="明细" width="70" align="center">
              <template #default="{ row }">{{ row.items?.length ?? 0 }}</template>
            </el-table-column>
            <el-table-column label="应退金额" width="110" align="right">
              <template #default="{ row }"><AmountText :value="row.refundAmount" /></template>
            </el-table-column>
            <el-table-column label="状态" width="100">
              <template #default="{ row }">
                <StatusTag kind="salesReturnStatus" :value="row.status" />
              </template>
            </el-table-column>
            <el-table-column prop="remark" label="备注" min-width="140" show-overflow-tooltip>
              <template #default="{ row }">{{ row.remark || '—' }}</template>
            </el-table-column>
            <el-table-column label="退货时间" width="140">
              <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="130" align="center" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" @click="openReturnDetail(row)">详情</el-button>
                <el-button
                  v-if="row.status === 'stocked'"
                  link
                  type="success"
                  :disabled="!canReturn"
                  @click="doRefund(row)"
                >退款</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>
      </el-tabs>
    </div>

    <!-- 新建销售单 -->
    <el-dialog v-model="create.visible" title="新建销售单（配件零售/批发）" width="960px">
      <el-form label-width="90px">
        <el-row :gutter="12">
          <el-col :span="6">
            <el-form-item label="销售类型">
              <el-select v-model="create.soType" style="width: 100%">
                <el-option v-for="o in soTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="客户" required>
              <CustomerPicker v-model="create.customer" />
            </el-form-item>
          </el-col>
          <el-col :span="5">
            <el-form-item label="出库仓">
              <el-select v-model="create.warehouseId" placeholder="默认仓" clearable style="width: 100%">
                <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="5">
            <el-form-item label="整单优惠">
              <el-input-number v-model="create.discountAmount" :min="0" :precision="2" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="24">
            <el-form-item label="备注">
              <el-input v-model="create.remark" />
            </el-form-item>
          </el-col>
        </el-row>
      </el-form>

      <div class="section-title">
        销售明细
        <el-button link type="primary" icon="Plus" @click="addLine">添加配件</el-button>
      </div>
      <el-table :data="create.items" border size="small">
        <el-table-column label="配件" min-width="250">
          <template #default="{ row }">
            <PartPicker v-model="row.part" @change="(p: any) => onPickPart(row, p)" />
          </template>
        </el-table-column>
        <el-table-column label="数量" width="120">
          <template #default="{ row }">
            <el-input-number v-model="row.qty" :min="0.01" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="单价" width="130">
          <template #default="{ row }">
            <el-input-number v-model="row.unitPrice" :min="0" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="折扣(%)" width="110">
          <template #default="{ row }">
            <el-input-number v-model="row.discountRate" :min="1" :max="100" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="序列号（逗号分隔）" min-width="200">
          <template #default="{ row }">
            <el-input
              v-model="row.serialInput"
              :disabled="!row.part?.serialManaged"
              :placeholder="row.part?.serialManaged ? '出库前须逐件登记序列号' : '非序列号件'"
            />
          </template>
        </el-table-column>
        <el-table-column label="操作" width="70" align="center">
          <template #default="{ $index }">
            <el-button link type="danger" @click="create.items.splice($index, 1)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <div class="sum-line">
        合计（含优惠）：<AmountText :value="createTotal" />
      </div>

      <template #footer>
        <el-button @click="create.visible = false">取消</el-button>
        <el-button type="primary" :loading="create.saving" @click="submitCreate">保存销售单</el-button>
      </template>
    </el-dialog>

    <!-- 销售单详情 -->
    <el-drawer v-model="detail.visible" :title="`销售单 ${detail.data?.soNo ?? ''}`" size="720px">
      <template v-if="detail.data">
        <el-descriptions :column="3" border size="small">
          <el-descriptions-item label="状态">
            <StatusTag kind="soStatus" :value="detail.data.status" />
          </el-descriptions-item>
          <el-descriptions-item label="类型">
            <StatusTag kind="soType" :value="detail.data.soType" />
          </el-descriptions-item>
          <el-descriptions-item label="仓库">W{{ detail.data.warehouseId }}</el-descriptions-item>
          <el-descriptions-item label="原价合计">
            <AmountText :value="detail.data.grossAmount" />
          </el-descriptions-item>
          <el-descriptions-item label="优惠">
            <AmountText :value="detail.data.discountAmount" />
          </el-descriptions-item>
          <el-descriptions-item label="应收合计">
            <AmountText :value="detail.data.totalAmount" />
          </el-descriptions-item>
          <el-descriptions-item label="结算单">{{ detail.data.settlementId ?? '—' }}</el-descriptions-item>
          <el-descriptions-item label="备注" :span="2">{{ detail.data.remark || '—' }}</el-descriptions-item>
        </el-descriptions>

        <div class="detail-actions">
          <el-button
            v-if="detail.data.status === 'draft'"
            type="primary"
            size="small"
            :disabled="!canManage"
            @click="doConfirm"
          >确认销售单</el-button>
          <el-button
            v-if="detail.data.status === 'confirmed'"
            type="success"
            size="small"
            :disabled="!canShip"
            @click="doShip"
          >出库</el-button>
          <el-button
            v-if="detail.data.status === 'shipped' && !detail.data.settlementId"
            type="warning"
            size="small"
            :disabled="!canSettle"
            @click="doSettle"
          >生成结算单</el-button>
          <el-button
            v-if="detail.data.settlementId && has('settle:view')"
            size="small"
            @click="$router.push(`/settlements/${detail.data.settlementId}`)"
          >查看结算单</el-button>
          <el-button
            v-if="['shipped', 'settled'].includes(detail.data.status)"
            type="danger"
            size="small"
            plain
            :disabled="!canReturn"
            @click="openSoReturn"
          >发起退货</el-button>
        </div>

        <div class="section-title">销售明细</div>
        <el-table :data="detail.data.items" border size="small">
          <el-table-column prop="partName" label="配件" min-width="170" />
          <el-table-column prop="qty" label="数量" width="80" align="right" />
          <el-table-column label="单价" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.unitPrice" /></template>
          </el-table-column>
          <el-table-column prop="discountRate" label="折扣%" width="80" align="right" />
          <el-table-column label="金额" width="110" align="right">
            <template #default="{ row }"><AmountText :value="row.lineAmount" /></template>
          </el-table-column>
          <el-table-column label="序列号" min-width="170">
            <template #default="{ row }">{{ parseSerials(row.serialNos) || '—' }}</template>
          </el-table-column>
        </el-table>
      </template>
    </el-drawer>

    <!-- 原单退货 -->
    <el-dialog v-model="soRet.visible" title="销售退货（原单退货）" width="840px">
      <el-form label-width="90px">
        <el-row :gutter="12">
          <el-col :span="10">
            <el-form-item label="退货原因" required>
              <el-select v-model="soRet.reason" style="width: 100%">
                <el-option v-for="o in returnReasonOptions" :key="o.value" :label="o.label" :value="o.value" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="14">
            <el-form-item label="备注">
              <el-input v-model="soRet.remark" placeholder="可选" />
            </el-form-item>
          </el-col>
        </el-row>
      </el-form>
      <el-table :data="soRet.lines" border size="small">
        <el-table-column prop="partName" label="配件" min-width="150" />
        <el-table-column prop="soldQty" label="销售数量" width="85" align="right" />
        <el-table-column label="退货数量" width="130">
          <template #default="{ row }">
            <el-input-number v-model="row.returnQty" :min="0" :max="row.soldQty" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="可再销售" width="90" align="center">
          <template #default="{ row }">
            <el-switch v-model="row.resellable" />
          </template>
        </el-table-column>
        <el-table-column label="退还序列号（逗号分隔）" min-width="190">
          <template #default="{ row }">
            <el-input v-model="row.serialInput" :disabled="!row.resellable" placeholder="序列号件必填，不可再销售直接报废" />
          </template>
        </el-table-column>
      </el-table>
      <div class="hint-line">原单退货按原销售单价冲回；可再销售件退库并恢复库存，不可再销售件不入库（序列号件直接报废）</div>
      <template #footer>
        <el-button @click="soRet.visible = false">取消</el-button>
        <el-button type="danger" :loading="soRet.saving" @click="submitSoReturn">确认退货</el-button>
      </template>
    </el-dialog>

    <!-- 无单退货申请 -->
    <el-dialog v-model="noSrc.visible" title="无单退货申请（需店长审批）" width="820px">
      <el-form label-width="90px">
        <el-row :gutter="12">
          <el-col :span="10">
            <el-form-item label="退货原因" required>
              <el-input v-model="noSrc.reason" placeholder="如：客户无票退回" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="入库仓库">
              <el-select v-model="noSrc.warehouseId" clearable placeholder="默认仓" style="width: 100%">
                <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="6">
            <el-form-item label="备注">
              <el-input v-model="noSrc.remark" />
            </el-form-item>
          </el-col>
        </el-row>
      </el-form>
      <div class="section-title">
        退货明细
        <el-button link type="primary" icon="Plus" @click="addNoSrcLine">添加配件</el-button>
      </div>
      <el-table :data="noSrc.items" border size="small">
        <el-table-column label="配件" min-width="200">
          <template #default="{ row }">
            <PartPicker v-model="row.part" />
          </template>
        </el-table-column>
        <el-table-column label="数量" width="110">
          <template #default="{ row }">
            <el-input-number v-model="row.qty" :min="0.01" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="退货单价" width="120">
          <template #default="{ row }">
            <el-input-number v-model="row.unitPrice" :min="0" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="可再销售" width="80" align="center">
          <template #default="{ row }">
            <el-switch v-model="row.resellable" />
          </template>
        </el-table-column>
        <el-table-column label="批次号" width="110">
          <template #default="{ row }">
            <el-input v-model="row.batchNo" />
          </template>
        </el-table-column>
        <el-table-column label="序列号" width="150">
          <template #default="{ row }">
            <el-input v-model="row.serialInput" placeholder="逗号分隔" />
          </template>
        </el-table-column>
        <el-table-column label="操作" width="60" align="center">
          <template #default="{ $index }">
            <el-button link type="danger" @click="noSrc.items.splice($index, 1)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="noSrc.visible = false">取消</el-button>
        <el-button type="primary" :loading="noSrc.saving" @click="submitNoSrc">提交审批</el-button>
      </template>
    </el-dialog>

    <!-- 无单退货：审批通过后生成退货单 -->
    <el-dialog v-model="noSrcGen.visible" title="无单退货：审批通过后生成退货单" width="760px">
      <el-form label-width="100px">
        <el-form-item label="审批单 ID" required>
          <div class="inline-row">
            <el-input-number
              v-model="noSrcGen.approvalId"
              :min="0"
              :controls="false"
              placeholder="请输入审批单 ID"
              style="width: 200px"
            />
            <el-button @click="loadApproval">查询审批单</el-button>
          </div>
        </el-form-item>
        <el-form-item label="入库仓库">
          <el-select v-model="noSrcGen.warehouseId" clearable placeholder="默认仓" style="width: 100%">
            <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
          </el-select>
        </el-form-item>
      </el-form>
      <template v-if="noSrcGen.approval">
        <el-alert
          :type="noSrcGen.approval.status === 'approved' ? 'success' : 'warning'"
          :closable="false"
          show-icon
          :title="`审批单 #${noSrcGen.approval.id} · ${noSrcGen.approval.summary} · 状态：${approvalLabel(noSrcGen.approval.status)}`"
        />
        <el-table :data="snapItems" border size="small" style="margin-top: 10px">
          <el-table-column prop="partName" label="配件" min-width="150" />
          <el-table-column prop="qty" label="数量" width="80" align="right" />
          <el-table-column prop="unitPrice" label="单价" width="100" align="right" />
          <el-table-column label="可再销售" width="90" align="center">
            <template #default="{ row }">{{ row.resellable === false ? '否' : '是' }}</template>
          </el-table-column>
          <el-table-column prop="batchNo" label="批次" width="120">
            <template #default="{ row }">{{ row.batchNo || '—' }}</template>
          </el-table-column>
        </el-table>
      </template>
      <div class="hint-line">审批通过后按申请快照明细生成退货单并退库，原审批单随即核销</div>
      <template #footer>
        <el-button @click="noSrcGen.visible = false">取消</el-button>
        <el-button
          type="primary"
          :loading="noSrcGen.saving"
          :disabled="!noSrcGen.approval || noSrcGen.approval.status !== 'approved'"
          @click="submitNoSrcGen"
        >生成退货单</el-button>
      </template>
    </el-dialog>

    <!-- 退货单详情 -->
    <el-dialog v-model="returnView.visible" :title="`销售退货单 ${returnView.data?.returnNo ?? ''}`" width="780px">
      <template v-if="returnView.data">
        <el-descriptions :column="2" border size="small">
          <el-descriptions-item label="状态">
            <StatusTag kind="salesReturnStatus" :value="returnView.data.status" />
          </el-descriptions-item>
          <el-descriptions-item label="来源">
            {{ returnView.data.noSource ? '无单退货（已审批）' : `原单 ${returnView.data.soNo || ''}` }}
          </el-descriptions-item>
          <el-descriptions-item label="退货原因">
            <StatusTag kind="salesReturnReason" :value="returnView.data.reason" />
          </el-descriptions-item>
          <el-descriptions-item label="应退金额">
            <AmountText :value="returnView.data.refundAmount" />
          </el-descriptions-item>
          <el-descriptions-item label="备注" :span="2">{{ returnView.data.remark || '—' }}</el-descriptions-item>
          <el-descriptions-item label="退货时间">{{ fmtDateTime(returnView.data.createdAt) }}</el-descriptions-item>
          <el-descriptions-item label="审批单">{{ returnView.data.approvalId ?? '—' }}</el-descriptions-item>
        </el-descriptions>
        <el-table :data="returnView.data.items" border size="small" style="margin-top: 10px">
          <el-table-column prop="partName" label="配件" min-width="150" />
          <el-table-column prop="qty" label="数量" width="80" align="right" />
          <el-table-column label="应退金额" width="110" align="right">
            <template #default="{ row }"><AmountText :value="row.refundAmount" /></template>
          </el-table-column>
          <el-table-column label="可再销售" width="90" align="center">
            <template #default="{ row }">
              <el-tag :type="row.resellable ? 'success' : 'danger'" size="small">
                {{ row.resellable ? '可再销售' : '报废' }}
              </el-tag>
            </template>
          </el-table-column>
          <el-table-column label="序列号" min-width="160">
            <template #default="{ row }">{{ parseSerials(row.serialNos) || '—' }}</template>
          </el-table-column>
        </el-table>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import PartPicker from '@/components/PartPicker.vue'
import CustomerPicker from '@/components/CustomerPicker.vue'
import { useUserStore } from '@/stores/user'
import { usePerm } from '@/utils/perm'
import { dictLookup, dictOptions } from '@/utils/dict'
import { fmtAmount, fmtDateTime } from '@/utils/format'
import {
  confirmSalesOrder,
  createNoSourceReturn,
  createSalesOrder,
  createSalesReturn,
  createSettlementFromSo,
  getSalesOrder,
  listSalesOrders,
  listSalesReturns,
  refundSalesReturn,
  requestNoSourceReturn,
  shipSalesOrder,
} from '@/api/sales'
import { getApproval } from '@/api/approval'
import { listWarehouses } from '@/api/master'
import type {
  ApprovalDto,
  CustomerRow,
  PartRow,
  SalesOrderDto,
  SalesOrderListRow,
  SalesReturnDto,
  WarehouseRow,
} from '@/api/types'

const user = useUserStore()
const { can, has } = usePerm()
const canManage = computed(() => can('sales:manage'))
const canShip = computed(() => can('sales:ship'))
const canSettle = computed(() => can('settle:create'))
const canReturn = computed(() => can('sales:return'))

const statusOptions = dictOptions('soStatus')
const soTypeOptions = dictOptions('soType')
const returnReasonOptions = dictOptions('salesReturnReason').filter((o) => o.value !== 'no_order')

const tab = ref<'orders' | 'returns'>('orders')

const status = ref('')
const keyword = ref('')
const rows = ref<SalesOrderListRow[]>([])
const total = ref(0)
const page = ref(1)
const size = ref(20)
const loading = ref(false)
const warehouses = ref<WarehouseRow[]>([])

const columns: PfColumn[] = [
  { prop: 'soNo', label: '销售单号', width: 150, fixed: 'left' },
  { prop: 'soType', label: '类型', width: 80 },
  { prop: 'customerName', label: '客户', minWidth: 130 },
  { prop: 'warehouseName', label: '出库仓', width: 110 },
  { prop: 'status', label: '状态', width: 100 },
  { prop: 'itemCount', label: '明细数', width: 80, align: 'right' },
  { prop: 'totalAmount', label: '应收合计', width: 110, align: 'right' },
  { prop: 'createdAt', label: '创建时间', width: 140 },
]

function parseSerials(raw?: string | null): string {
  if (!raw) return ''
  try {
    return (JSON.parse(raw) as string[]).join(', ')
  } catch {
    return raw
  }
}

function approvalLabel(value: string): string {
  return dictLookup('approval', value).label
}

async function load(reset?: number) {
  if (reset) page.value = reset
  loading.value = true
  try {
    const r = await listSalesOrders({
      status: status.value || undefined,
      keyword: keyword.value || undefined,
      page: page.value,
      size: size.value,
    })
    rows.value = r.rows
    total.value = r.total
  } finally {
    loading.value = false
  }
}

function reset() {
  status.value = ''
  keyword.value = ''
  load(1)
}

// ===== 新建 =====
interface SoLine {
  part: PartRow | null
  qty: number
  unitPrice: number
  discountRate: number
  serialInput: string
}
const create = reactive({
  visible: false,
  saving: false,
  soType: 'retail',
  customer: null as CustomerRow | null,
  warehouseId: null as number | null,
  discountAmount: 0,
  remark: '',
  items: [] as SoLine[],
})

const createTotal = computed(() => {
  const gross = create.items.reduce(
    (sum, i) => sum + Number(i.qty) * Number(i.unitPrice) * (Number(i.discountRate) / 100),
    0,
  )
  return Math.max(gross - Number(create.discountAmount), 0)
})

function openCreate() {
  create.soType = 'retail'
  create.customer = null
  create.warehouseId = warehouses.value.find((w) => w.isDefault)?.id ?? warehouses.value[0]?.id ?? null
  create.discountAmount = 0
  create.remark = ''
  create.items = []
  addLine()
  create.visible = true
}

function addLine() {
  create.items.push({ part: null, qty: 1, unitPrice: 0, discountRate: 100, serialInput: '' })
}

function onPickPart(line: SoLine, part: PartRow | PartRow[] | null) {
  if (!part || Array.isArray(part)) return
  line.part = part
  if (part.retailPrice != null) line.unitPrice = Number(part.retailPrice)
}

async function submitCreate() {
  if (!create.customer) {
    ElMessage.warning('请选择客户')
    return
  }
  const whId = create.warehouseId ?? warehouses.value.find((w) => w.isDefault)?.id
  if (!whId) {
    ElMessage.warning('请选择出库仓库')
    return
  }
  const items = create.items.filter((i) => i.part && i.qty > 0)
  if (!items.length) {
    ElMessage.warning('请至少添加一条有效明细')
    return
  }
  const payload: {
    partId: number
    qty: number
    unitPrice: number
    discountRate: number
    serialNos?: string[]
  }[] = []
  for (const i of items) {
    const serialNos = i.serialInput
      .split(/[,，\s]+/)
      .map((s) => s.trim())
      .filter(Boolean)
    if (i.part!.serialManaged && serialNos.length !== Number(i.qty)) {
      ElMessage.warning(`${i.part!.name} 为序列号件，需登记 ${i.qty} 个序列号`)
      return
    }
    payload.push({
      partId: i.part!.id,
      qty: i.qty,
      unitPrice: i.unitPrice,
      discountRate: i.discountRate,
      serialNos: i.part!.serialManaged ? serialNos : undefined,
    })
  }
  create.saving = true
  try {
    const so = await createSalesOrder({
      soType: create.soType,
      customerId: create.customer.id,
      warehouseId: whId,
      discountAmount: create.discountAmount,
      remark: create.remark || undefined,
      items: payload,
    })
    create.visible = false
    ElMessage.success(`销售单已创建：${so.soNo}`)
    load(1)
  } finally {
    create.saving = false
  }
}

// ===== 详情 =====
const detail = reactive({ visible: false, data: null as SalesOrderDto | null })

async function openDetail(row: SalesOrderListRow) {
  detail.data = await getSalesOrder(row.id)
  detail.visible = true
}

async function refreshDetail() {
  if (!detail.data) return
  detail.data = await getSalesOrder(detail.data.id)
}

async function doConfirm() {
  if (!detail.data) return
  await confirmSalesOrder(detail.data.id)
  ElMessage.success('销售单已确认')
  await refreshDetail()
  load()
}

async function doShip() {
  if (!detail.data) return
  try {
    await ElMessageBox.confirm('确认出库？将扣减库存并生成销售出库流水。', '出库确认', { type: 'warning' })
  } catch {
    return
  }
  await shipSalesOrder(detail.data.id, { operatorId: user.currentId })
  ElMessage.success('出库完成')
  await refreshDetail()
  load()
}

async function doSettle() {
  if (!detail.data) return
  const s = await createSettlementFromSo(detail.data.id, { operatorId: user.currentId })
  ElMessage.success(`结算单已生成：${s.settleNo}`)
  await refreshDetail()
  load()
}

// ===== 原单退货 =====
interface SoReturnLine {
  soItemId: number
  partName: string
  soldQty: number
  returnQty: number
  resellable: boolean
  serialInput: string
}
const soRet = reactive({
  visible: false,
  saving: false,
  reason: 'quality',
  remark: '',
  lines: [] as SoReturnLine[],
})

function openSoReturn() {
  if (!detail.data) return
  soRet.reason = 'quality'
  soRet.remark = ''
  soRet.lines = detail.data.items.map((i) => ({
    soItemId: i.id,
    partName: i.partName,
    soldQty: Number(i.qty),
    returnQty: 0,
    resellable: true,
    serialInput: '',
  }))
  if (!soRet.lines.length) {
    ElMessage.warning('该销售单没有可退明细')
    return
  }
  soRet.visible = true
}

async function submitSoReturn() {
  if (!detail.data) return
  const items = soRet.lines
    .filter((l) => Number(l.returnQty) > 0)
    .map((l) => {
      const serialNos = l.serialInput
        .split(/[,，\s]+/)
        .map((s) => s.trim())
        .filter(Boolean)
      return {
        soItemId: l.soItemId,
        qty: Number(l.returnQty),
        resellable: l.resellable,
        serialNos: serialNos.length ? serialNos : null,
      }
    })
  if (!items.length) {
    ElMessage.warning('请填写退货数量')
    return
  }
  soRet.saving = true
  try {
    const ret = await createSalesReturn({
      soId: detail.data.id,
      reason: soRet.reason,
      remark: soRet.remark.trim() || null,
      operatorId: user.currentId,
      items,
    })
    soRet.visible = false
    ElMessage.success(`退货单 ${ret.returnNo} 已生成并退库，应退 ${fmtAmount(ret.refundAmount)} 元`)
    await refreshDetail()
    load()
    loadReturns()
  } finally {
    soRet.saving = false
  }
}

// ===== 销售退货列表 =====
const returns = ref<SalesReturnDto[]>([])
const returnLoading = ref(false)

async function loadReturns() {
  returnLoading.value = true
  try {
    returns.value = await listSalesReturns()
  } finally {
    returnLoading.value = false
  }
}

async function doRefund(row: SalesReturnDto) {
  try {
    await ElMessageBox.confirm(
      `确认退款 ${fmtAmount(row.refundAmount)} 元？原单按原价冲回，退货单记录永久留痕。`,
      `退货退款 ${row.returnNo}`,
      { type: 'warning' },
    )
  } catch {
    return
  }
  await refundSalesReturn(row.id, { operatorId: user.currentId })
  ElMessage.success('退款完成')
  loadReturns()
}

const returnView = reactive({ visible: false, data: null as SalesReturnDto | null })

function openReturnDetail(row: SalesReturnDto) {
  returnView.data = row
  returnView.visible = true
}

// ===== 无单退货申请 =====
interface NoSrcLine {
  part: PartRow | null
  qty: number
  unitPrice: number
  resellable: boolean
  batchNo: string
  serialInput: string
}
const noSrc = reactive({
  visible: false,
  saving: false,
  reason: '',
  remark: '',
  warehouseId: null as number | null,
  items: [] as NoSrcLine[],
})

function openNoSource() {
  noSrc.reason = ''
  noSrc.remark = ''
  noSrc.warehouseId = warehouses.value.find((w) => w.isDefault)?.id ?? null
  noSrc.items = []
  addNoSrcLine()
  noSrc.visible = true
}

function addNoSrcLine() {
  noSrc.items.push({ part: null, qty: 1, unitPrice: 0, resellable: true, batchNo: '', serialInput: '' })
}

async function submitNoSrc() {
  if (!noSrc.reason.trim()) {
    ElMessage.warning('请填写退货原因')
    return
  }
  const items = noSrc.items.filter((i) => i.part && Number(i.qty) > 0)
  if (!items.length) {
    ElMessage.warning('请至少添加一条有效明细')
    return
  }
  noSrc.saving = true
  try {
    const approval = await requestNoSourceReturn({
      reason: noSrc.reason.trim(),
      remark: noSrc.remark.trim() || null,
      warehouseId: noSrc.warehouseId,
      operatorId: user.currentId,
      items: items.map((i) => {
        const serialNos = i.serialInput
          .split(/[,，\s]+/)
          .map((s) => s.trim())
          .filter(Boolean)
        return {
          partId: i.part!.id,
          qty: Number(i.qty),
          unitPrice: Number(i.unitPrice),
          resellable: i.resellable,
          batchNo: i.batchNo.trim() || null,
          serialNos: serialNos.length ? serialNos : null,
        }
      }),
    })
    noSrc.visible = false
    ElMessage.success(`无单退货申请已提交，审批单 #${approval.id}（待店长审批）`)
    tab.value = 'returns'
    loadReturns()
  } finally {
    noSrc.saving = false
  }
}

// ===== 无单退货：审批通过后生成 =====
interface SnapItem {
  partId: number
  partNo?: string
  partName?: string
  qty: number
  unitPrice: number
  resellable?: boolean
  batchNo?: string | null
  serialNos?: string[] | null
}
const noSrcGen = reactive({
  visible: false,
  saving: false,
  approvalId: undefined as number | undefined,
  approval: null as ApprovalDto | null,
  warehouseId: null as number | null,
})

const snapItems = computed<SnapItem[]>(() => {
  const raw = noSrcGen.approval?.snapshotJson
  if (!raw) return []
  try {
    const obj = JSON.parse(raw) as { items?: SnapItem[] }
    return obj.items ?? []
  } catch {
    return []
  }
})

function openNoSrcGen() {
  noSrcGen.approvalId = undefined
  noSrcGen.approval = null
  noSrcGen.warehouseId = warehouses.value.find((w) => w.isDefault)?.id ?? null
  noSrcGen.visible = true
}

async function loadApproval() {
  if (!noSrcGen.approvalId) {
    ElMessage.warning('请输入审批单 ID')
    return
  }
  noSrcGen.approval = await getApproval(Number(noSrcGen.approvalId))
}

async function submitNoSrcGen() {
  if (!noSrcGen.approval) return
  if (noSrcGen.approval.status !== 'approved') {
    ElMessage.warning('审批单尚未通过')
    return
  }
  noSrcGen.saving = true
  try {
    const ret = await createNoSourceReturn(noSrcGen.approval.id, {
      reason: 'no_order',
      remark: null,
      warehouseId: noSrcGen.warehouseId,
      operatorId: user.currentId,
      items: [],
    })
    noSrcGen.visible = false
    ElMessage.success(`无单退货单 ${ret.returnNo} 已生成并退库`)
    loadReturns()
  } finally {
    noSrcGen.saving = false
  }
}

watch(tab, (t) => {
  if (t === 'orders') load()
  else if (t === 'returns') loadReturns()
})

watch([page, size], () => load())

onMounted(async () => {
  load()
  warehouses.value = await listWarehouses()
})
</script>

<style scoped>
.section-title {
  font-size: 13px;
  font-weight: 600;
  margin: 14px 0 8px;
  display: flex;
  align-items: center;
  gap: 8px;
}

.detail-actions {
  display: flex;
  gap: 8px;
  margin: 12px 0 4px;
}

.sum-line {
  display: flex;
  justify-content: flex-end;
  align-items: center;
  gap: 4px;
  padding: 10px 4px 0;
  font-weight: 600;
}

.inline-row {
  display: flex;
  align-items: center;
  gap: 8px;
  width: 100%;
}

.hint-line {
  margin-top: 8px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
</style>
