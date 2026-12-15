<template>
  <div class="pf-page">
    <div class="pf-card">
      <el-tabs v-model="tab">
        <!-- ===== 采购订单 ===== -->
        <el-tab-pane label="采购订单" name="orders">
          <div class="pf-toolbar">
            <el-select v-model="status" placeholder="全部状态" clearable style="width: 130px" @change="load(1)">
              <el-option v-for="o in statusOptions" :key="o.value" :label="o.label" :value="o.value" />
            </el-select>
            <el-input
              v-model="keyword"
              placeholder="采购单号 / 供应商"
              clearable
              style="width: 220px"
              @keyup.enter="load(1)"
              @clear="load(1)"
            />
            <el-button type="primary" icon="Search" @click="load(1)">查询</el-button>
            <el-button icon="RefreshLeft" @click="reset">重置</el-button>
            <div class="spacer" />
            <el-button icon="Money" @click="openTolerance">三单容差</el-button>
            <el-tooltip v-if="!canCreate" content="需库管/店长维护权限或前台采购申请权限" placement="top">
              <span><el-button type="primary" icon="Plus" disabled>新建采购单</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openCreate">新建采购单</el-button>
          </div>

          <PfTable
            :columns="columns"
            :data="rows"
            :loading="loading"
            :total="total"
            v-model:page="page"
            v-model:size="size"
            storage-key="po-list"
            @refresh="load()"
            @row-click="openDetail"
          >
            <template #col:poNo="{ row }">
              <span class="pf-link">{{ row.poNo }}</span>
            </template>
            <template #col:status="{ row }">
              <StatusTag kind="poStatus" :value="row.status" />
            </template>
            <template #col:orderAmount="{ row }">
              <AmountText :value="row.orderAmount" />
            </template>
            <template #col:receivedAmount="{ row }">
              <AmountText :value="row.receivedAmount" />
            </template>
            <template #col:createdAt="{ row }">
              {{ fmtDateTime(row.createdAt) }}
            </template>
          </PfTable>
        </el-tab-pane>

        <!-- ===== 采购申请 ===== -->
        <el-tab-pane label="采购申请" name="requisitions">
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadRequisitions">刷新</el-button>
            <div class="spacer" />
            <el-button type="primary" icon="Plus" :disabled="!canCreate" @click="openReqCreate">新建申请</el-button>
          </div>
          <el-table :data="requisitions" border size="small" v-loading="reqLoading" empty-text="暂无采购申请">
            <el-table-column prop="reqNo" label="申请单号" width="160" />
            <el-table-column label="来源" width="120">
              <template #default="{ row }">
                <StatusTag kind="requisitionSource" :value="row.source" />
              </template>
            </el-table-column>
            <el-table-column prop="reason" label="申请原因" min-width="180" show-overflow-tooltip />
            <el-table-column label="明细" width="70" align="center">
              <template #default="{ row }">{{ row.items?.length ?? 0 }}</template>
            </el-table-column>
            <el-table-column label="状态" width="110">
              <template #default="{ row }">
                <StatusTag kind="requisitionStatus" :value="row.status" />
              </template>
            </el-table-column>
            <el-table-column label="关联采购单" width="150">
              <template #default="{ row }">{{ row.poNo || '—' }}</template>
            </el-table-column>
            <el-table-column label="创建时间" width="140">
              <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="220" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" @click="openReqDetail(row)">详情</el-button>
                <el-button
                  v-if="row.status === 'draft'"
                  link
                  type="primary"
                  :disabled="!canCreate"
                  @click="doSubmitReq(row)"
                >提交审批</el-button>
                <el-button
                  v-if="row.status === 'approved'"
                  link
                  type="success"
                  :disabled="!canManage"
                  @click="openConvert(row)"
                >转采购订单</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- ===== 应付付款 ===== -->
        <el-tab-pane label="应付付款" name="payables">
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadPayables">刷新</el-button>
            <div class="spacer" />
            <el-button icon="Money" @click="openTolerance">三单容差</el-button>
          </div>
          <el-table :data="payables" border size="small" v-loading="payLoading" empty-text="暂无应付单">
            <el-table-column prop="payableNo" label="应付单号" width="150" />
            <el-table-column label="采购单号" width="140">
              <template #default="{ row }">{{ poNoOf(row) }}</template>
            </el-table-column>
            <el-table-column label="供应商" min-width="140">
              <template #default="{ row }">{{ supplierNameOf(row) }}</template>
            </el-table-column>
            <el-table-column prop="invoiceNo" label="发票号" width="130">
              <template #default="{ row }">{{ row.invoiceNo || '—' }}</template>
            </el-table-column>
            <el-table-column label="应付金额" width="110" align="right">
              <template #default="{ row }"><AmountText :value="row.amount" /></template>
            </el-table-column>
            <el-table-column label="已付金额" width="110" align="right">
              <template #default="{ row }"><AmountText :value="row.paidAmount" /></template>
            </el-table-column>
            <el-table-column label="状态" width="100">
              <template #default="{ row }">
                <StatusTag kind="payableStatus" :value="row.status" />
              </template>
            </el-table-column>
            <el-table-column label="创建时间" width="140">
              <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="130" align="center" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" :disabled="row.status === 'paid' || !canPay" @click="openPay(row)">付款</el-button>
                <el-button link @click="openPayments(row)">记录</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- ===== 采购退货 ===== -->
        <el-tab-pane label="采购退货" name="returns">
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadReturns">刷新</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canReturn" content="需库管/店长权限" placement="top">
              <span><el-button type="danger" icon="Plus" plain disabled>新建退货</el-button></span>
            </el-tooltip>
            <el-button v-else type="danger" icon="Plus" plain @click="openReturnNew">新建退货</el-button>
          </div>
          <el-table :data="returns" border size="small" v-loading="returnLoading" empty-text="暂无采购退货单">
            <el-table-column prop="returnNo" label="退货单号" width="160" />
            <el-table-column prop="inboundId" label="原入库单ID" width="110" align="center" />
            <el-table-column prop="warehouseName" label="退货仓库" width="120">
              <template #default="{ row }">{{ row.warehouseName || '—' }}</template>
            </el-table-column>
            <el-table-column prop="reason" label="退货原因" min-width="180" show-overflow-tooltip />
            <el-table-column label="退货金额" width="120" align="right">
              <template #default="{ row }"><AmountText :value="row.totalAmount" /></template>
            </el-table-column>
            <el-table-column label="退货时间" width="140">
              <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="90" align="center" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" @click="openReturnDetail(row)">详情</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>
      </el-tabs>
    </div>

    <!-- 新建采购单 -->
    <el-dialog v-model="create.visible" title="新建采购单" width="920px">
      <el-form label-width="90px">
        <el-row :gutter="12">
          <el-col :span="8">
            <el-form-item label="供应商" required>
              <el-select v-model="create.supplierId" filterable placeholder="选择供应商" style="width: 100%">
                <el-option v-for="s in suppliers" :key="s.id" :label="`${s.name}（${s.supplierNo}）`" :value="s.id" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="入库仓库">
              <el-select v-model="create.warehouseId" placeholder="默认仓" clearable style="width: 100%">
                <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="预计到货">
              <el-date-picker v-model="create.expectedAt" value-format="YYYY-MM-DD" style="width: 100%" />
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
        采购明细
        <el-button link type="primary" icon="Plus" @click="addLine">添加配件</el-button>
      </div>
      <el-table :data="create.items" border size="small">
        <el-table-column label="配件" min-width="280">
          <template #default="{ row }">
            <PartPicker v-model="row.part" @change="(p: any) => onPickPart(row, p)" />
          </template>
        </el-table-column>
        <el-table-column label="数量" width="140">
          <template #default="{ row }">
            <el-input-number v-model="row.qty" :min="0.01" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="采购单价" width="150">
          <template #default="{ row }">
            <el-input-number v-model="row.unitPrice" :min="0" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="金额" width="110" align="right">
          <template #default="{ row }">
            <AmountText :value="Number(row.qty) * Number(row.unitPrice)" />
          </template>
        </el-table-column>
        <el-table-column label="操作" width="70" align="center">
          <template #default="{ $index }">
            <el-button link type="danger" @click="create.items.splice($index, 1)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <div class="sum-line">
        合计金额：<AmountText :value="createTotal" />
      </div>

      <template #footer>
        <el-button @click="create.visible = false">取消</el-button>
        <el-button type="primary" :loading="create.saving" @click="submitCreate">保存采购单</el-button>
      </template>
    </el-dialog>

    <!-- 采购单详情 -->
    <el-drawer v-model="detail.visible" :title="`采购单 ${detail.data?.poNo ?? ''}`" size="860px">
      <template v-if="detail.data">
        <el-descriptions :column="3" border size="small">
          <el-descriptions-item label="状态">
            <StatusTag kind="poStatus" :value="detail.data.status" />
          </el-descriptions-item>
          <el-descriptions-item label="供应商">{{ detail.data.supplierName }}</el-descriptions-item>
          <el-descriptions-item label="入库仓库">{{ detail.data.warehouseName }}</el-descriptions-item>
          <el-descriptions-item label="下单日期">{{ detail.data.orderDate }}</el-descriptions-item>
          <el-descriptions-item label="预计到货">{{ detail.data.expectedAt || '—' }}</el-descriptions-item>
          <el-descriptions-item label="创建时间">{{ fmtDateTime(detail.data.createdAt) }}</el-descriptions-item>
          <el-descriptions-item label="订单金额">
            <AmountText :value="detail.data.orderAmount" />
          </el-descriptions-item>
          <el-descriptions-item label="已收金额">
            <AmountText :value="detail.data.receivedAmount" />
          </el-descriptions-item>
          <el-descriptions-item label="备注">{{ detail.data.remark || '—' }}</el-descriptions-item>
        </el-descriptions>

        <div class="detail-actions">
          <el-button
            v-if="detail.data.status === 'draft'"
            type="primary"
            size="small"
            :disabled="!canManage"
            @click="doConfirm"
          >确认采购</el-button>
          <el-button
            v-if="['confirmed', 'partial_received'].includes(detail.data.status)"
            type="success"
            size="small"
            :disabled="!canReceive"
            @click="openReceiptDialog"
          >到货验收</el-button>
          <el-button
            v-if="!['draft', 'cancelled'].includes(detail.data.status)"
            type="primary"
            size="small"
            plain
            :disabled="!canManage"
            @click="openInvoiceDialog"
          >登记发票</el-button>
          <el-button
            v-if="['draft', 'confirmed'].includes(detail.data.status)"
            type="danger"
            size="small"
            plain
            :disabled="!canManage"
            @click="doCancel"
          >取消采购</el-button>
        </div>

        <div class="section-title">采购明细</div>
        <el-table :data="detail.data.items" border size="small">
          <el-table-column prop="partName" label="配件" min-width="180" />
          <el-table-column prop="unit" label="单位" width="70" align="center" />
          <el-table-column prop="qty" label="数量" width="90" align="right" />
          <el-table-column label="单价" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.unitPrice" /></template>
          </el-table-column>
          <el-table-column prop="receivedQty" label="已收" width="90" align="right" />
          <el-table-column label="序列号" width="80" align="center">
            <template #default="{ row }">
              <el-tag v-if="row.serialManaged" size="small" type="warning">必录</el-tag>
              <span v-else class="pf-muted">—</span>
            </template>
          </el-table-column>
        </el-table>

        <div class="section-title">到货验收单</div>
        <el-table :data="detail.receipts" border size="small" empty-text="暂无验收单">
          <el-table-column prop="receiptNo" label="验收单号" width="150" />
          <el-table-column label="状态" width="90">
            <template #default="{ row }">
              <StatusTag kind="receiptStatus" :value="row.status" />
            </template>
          </el-table-column>
          <el-table-column label="验收明细" min-width="200">
            <template #default="{ row }">
              <span v-for="(it, idx) in row.items" :key="it.id">
                {{ idx > 0 ? '、' : '' }}{{ it.partName }}×{{ it.qty }}<template v-if="it.batchNo">（批次 {{ it.batchNo }}）</template>
              </span>
            </template>
          </el-table-column>
          <el-table-column label="创建时间" width="130">
            <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
          </el-table-column>
          <el-table-column label="操作" width="110" align="center">
            <template #default="{ row }">
              <el-button
                v-if="row.status === 'inspected'"
                type="success"
                size="small"
                :disabled="!canReceive"
                @click="openInboundDialog(row)"
              >确认入库</el-button>
              <span v-else class="pf-muted">已入库</span>
            </template>
          </el-table-column>
        </el-table>

        <div class="section-title">入库记录</div>
        <el-table :data="detail.inbounds" border size="small" empty-text="暂无入库单">
          <el-table-column prop="inboundNo" label="入库单号" width="150" />
          <el-table-column label="总成本" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.totalCost" /></template>
          </el-table-column>
          <el-table-column label="运费 / 其他" width="130" align="right">
            <template #default="{ row }">{{ fmtAmount(row.freightCost) }} / {{ fmtAmount(row.otherCost) }}</template>
          </el-table-column>
          <el-table-column label="分摊方式" width="100">
            <template #default="{ row }">
              <StatusTag kind="allocationMethod" :value="row.allocationMethod" />
            </template>
          </el-table-column>
          <el-table-column label="入库时间" width="130">
            <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
          </el-table-column>
          <el-table-column label="操作" width="130" align="center">
            <template #default="{ row }">
              <el-button link type="primary" @click="openInboundDetail(row)">明细</el-button>
              <el-button link type="danger" :disabled="!canReturn" @click="openReturnFromInbound(row)">退货</el-button>
            </template>
          </el-table-column>
        </el-table>

        <div class="section-title">发票与应付</div>
        <el-table :data="detail.invoices" border size="small" empty-text="暂未登记发票">
          <el-table-column prop="invoiceNo" label="发票号" width="140" />
          <el-table-column prop="invoiceDate" label="开票日期" width="105" />
          <el-table-column label="不含税" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.amountExTax" /></template>
          </el-table-column>
          <el-table-column label="税额" width="90" align="right">
            <template #default="{ row }"><AmountText :value="row.taxAmount" /></template>
          </el-table-column>
          <el-table-column label="价税合计" width="105" align="right">
            <template #default="{ row }"><AmountText :value="row.totalAmount" /></template>
          </el-table-column>
          <el-table-column label="应付单号" min-width="140">
            <template #default="{ row }">{{ row.payableNo || '—' }}</template>
          </el-table-column>
        </el-table>
        <el-table :data="detail.payables" border size="small" empty-text="暂无应付单" style="margin-top: 8px">
          <el-table-column prop="payableNo" label="应付单号" width="150" />
          <el-table-column label="发票号" width="130">
            <template #default="{ row }">{{ row.invoiceNo || '—' }}</template>
          </el-table-column>
          <el-table-column label="应付金额" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.amount" /></template>
          </el-table-column>
          <el-table-column label="已付" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.paidAmount" /></template>
          </el-table-column>
          <el-table-column label="状态" width="100">
            <template #default="{ row }">
              <StatusTag kind="payableStatus" :value="row.status" />
            </template>
          </el-table-column>
          <el-table-column label="操作" width="130" align="center">
            <template #default="{ row }">
              <el-button link type="primary" :disabled="row.status === 'paid' || !canPay" @click="openPay(row)">付款</el-button>
              <el-button link @click="openPayments(row)">记录</el-button>
            </template>
          </el-table-column>
        </el-table>
      </template>
    </el-drawer>

    <!-- 到货验收 -->
    <el-dialog v-model="receiptDlg.visible" title="到货验收" width="780px">
      <el-table :data="receiptDlg.lines" border size="small">
        <el-table-column prop="partName" label="配件" min-width="160" />
        <el-table-column label="未收数量" width="90" align="right">
          <template #default="{ row }">{{ row.remain }}</template>
        </el-table-column>
        <el-table-column label="到货数量" width="140">
          <template #default="{ row }">
            <el-input-number v-model="row.qty" :min="0" :max="row.remain" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="批次号" width="190">
          <template #default="{ row }">
            <el-input v-model="row.batchNo" placeholder="批次管理配件必填" clearable />
          </template>
        </el-table-column>
      </el-table>
      <el-input v-model="receiptDlg.remark" placeholder="验收备注（可选）" style="margin-top: 10px" />
      <template #footer>
        <el-button @click="receiptDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="receiptDlg.saving" @click="submitReceipt">确认验收</el-button>
      </template>
    </el-dialog>

    <!-- 确认入库 -->
    <el-dialog v-model="inboundDlg.visible" :title="`确认入库 ${inboundDlg.receipt?.receiptNo ?? ''}`" width="880px">
      <el-descriptions :column="3" border size="small">
        <el-descriptions-item label="验收单号">{{ inboundDlg.receipt?.receiptNo }}</el-descriptions-item>
        <el-descriptions-item label="入库仓库">{{ inboundDlg.receipt?.warehouseName }}</el-descriptions-item>
        <el-descriptions-item label="状态">
          <StatusTag kind="receiptStatus" :value="inboundDlg.receipt?.status" />
        </el-descriptions-item>
      </el-descriptions>
      <el-table :data="inboundDlg.lines" border size="small" style="margin-top: 10px">
        <el-table-column prop="partName" label="配件" min-width="130" />
        <el-table-column prop="qty" label="数量" width="70" align="right" />
        <el-table-column label="不含税单价" width="100" align="right">
          <template #default="{ row }"><AmountText :value="row.unitPrice" /></template>
        </el-table-column>
        <el-table-column label="批次号" width="140">
          <template #default="{ row }">{{ row.batchNo || '—' }}</template>
        </el-table-column>
        <el-table-column label="序列号（逗号分隔）" min-width="210">
          <template #default="{ row }">
            <el-input
              v-model="row.serialInput"
              :disabled="!row.serialManaged"
              :placeholder="row.serialManaged ? '逐件录入，数量需与序列号数一致' : '非序列号件'"
            />
          </template>
        </el-table-column>
      </el-table>
      <el-form label-width="100px" style="margin-top: 10px">
        <el-row :gutter="12">
          <el-col :span="8">
            <el-form-item label="运费">
              <el-input-number v-model="inboundDlg.freightCost" :min="0" :precision="2" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="其他直接费用">
              <el-input-number v-model="inboundDlg.otherCost" :min="0" :precision="2" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="费用分摊">
              <el-select v-model="inboundDlg.allocationMethod" style="width: 100%">
                <el-option
                  v-for="o in allocationOptions"
                  :key="o.value"
                  :label="o.label"
                  :value="o.value"
                />
              </el-select>
            </el-form-item>
          </el-col>
        </el-row>
      </el-form>
      <div class="hint-line">入库成本 = 采购价（不含税）+ 运费分摊 + 其他费用分摊，单价不含税存储、税额单列</div>
      <template #footer>
        <el-button @click="inboundDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="inboundDlg.saving" @click="submitInbound">确认入库</el-button>
      </template>
    </el-dialog>

    <!-- 入库单明细 -->
    <el-dialog v-model="inboundView.visible" :title="`入库单 ${inboundView.data?.inboundNo ?? ''}`" width="900px">
      <template v-if="inboundView.data">
        <el-descriptions :column="4" border size="small">
          <el-descriptions-item label="仓库">{{ inboundView.data.warehouseName }}</el-descriptions-item>
          <el-descriptions-item label="运费">{{ fmtAmount(inboundView.data.freightCost) }}</el-descriptions-item>
          <el-descriptions-item label="其他费用">{{ fmtAmount(inboundView.data.otherCost) }}</el-descriptions-item>
          <el-descriptions-item label="总成本">{{ fmtAmount(inboundView.data.totalCost) }}</el-descriptions-item>
        </el-descriptions>
        <el-table :data="inboundView.data.items" border size="small" style="margin-top: 10px">
          <el-table-column prop="partName" label="配件" min-width="140" />
          <el-table-column prop="qty" label="数量" width="70" align="right" />
          <el-table-column label="不含税单价" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.unitPriceExTax" /></template>
          </el-table-column>
          <el-table-column label="金额(不含税)" width="105" align="right">
            <template #default="{ row }"><AmountText :value="row.amountExTax" /></template>
          </el-table-column>
          <el-table-column label="税额" width="85" align="right">
            <template #default="{ row }"><AmountText :value="row.taxAmount" /></template>
          </el-table-column>
          <el-table-column label="运费分摊" width="90" align="right">
            <template #default="{ row }"><AmountText :value="row.freightAlloc" /></template>
          </el-table-column>
          <el-table-column label="其他分摊" width="90" align="right">
            <template #default="{ row }"><AmountText :value="row.otherAlloc" /></template>
          </el-table-column>
          <el-table-column label="入库单价" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.unitCost" /></template>
          </el-table-column>
          <el-table-column label="总成本" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.totalCost" /></template>
          </el-table-column>
          <el-table-column label="批次" width="110">
            <template #default="{ row }">{{ row.batchNo || '—' }}</template>
          </el-table-column>
        </el-table>
      </template>
    </el-dialog>

    <!-- 登记发票 -->
    <el-dialog v-model="invoiceDlg.visible" title="登记采购发票" width="520px">
      <el-form label-width="100px">
        <el-form-item label="发票号" required>
          <el-input v-model="invoiceDlg.invoiceNo" placeholder="请输入发票号" />
        </el-form-item>
        <el-form-item label="开票日期">
          <el-date-picker v-model="invoiceDlg.invoiceDate" value-format="YYYY-MM-DD" style="width: 100%" />
        </el-form-item>
        <el-form-item label="不含税金额">
          <el-input-number v-model="invoiceDlg.amountExTax" :min="0" :precision="2" style="width: 100%" />
        </el-form-item>
        <el-form-item label="税额">
          <el-input-number v-model="invoiceDlg.taxAmount" :min="0" :precision="2" style="width: 100%" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="invoiceDlg.remark" />
        </el-form-item>
      </el-form>
      <div class="hint-line">保存后自动生成同名应付单（AP 编号）</div>
      <template #footer>
        <el-button @click="invoiceDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="invoiceDlg.saving" @click="submitInvoice">保存发票</el-button>
      </template>
    </el-dialog>

    <!-- 付款 -->
    <el-dialog v-model="payDlg.visible" :title="`应付付款 ${payDlg.payable?.payableNo ?? ''}`" width="560px">
      <template v-if="payDlg.payable">
        <el-descriptions :column="2" border size="small">
          <el-descriptions-item label="应付金额">{{ fmtAmount(payDlg.payable.amount) }}</el-descriptions-item>
          <el-descriptions-item label="已付金额">{{ fmtAmount(payDlg.payable.paidAmount) }}</el-descriptions-item>
        </el-descriptions>
        <el-alert
          v-if="payDlg.mismatchMsg"
          type="error"
          :closable="false"
          show-icon
          style="margin-top: 10px"
          :title="payDlg.mismatchMsg"
        />
        <el-form label-width="100px" style="margin-top: 12px">
          <el-form-item label="付款方式" required>
            <el-select v-model="payDlg.payMethod" style="width: 100%">
              <el-option v-for="o in purchasePayMethods" :key="o.value" :label="o.label" :value="o.value" />
            </el-select>
          </el-form-item>
          <el-form-item label="付款金额" required>
            <el-input-number v-model="payDlg.amount" :min="0" :precision="2" style="width: 100%" />
          </el-form-item>
          <el-form-item label="三单差异审批">
            <div class="inline-row">
              <el-input-number
                v-model="payDlg.approvalId"
                :min="0"
                :controls="false"
                placeholder="审批单 ID（可选）"
                style="flex: 1"
              />
              <el-button :disabled="!canPay" @click="submitMismatch">提交三单差异审批</el-button>
            </div>
          </el-form-item>
          <el-form-item label="备注">
            <el-input v-model="payDlg.remark" />
          </el-form-item>
        </el-form>
        <div class="hint-line">付款前自动校验订单 / 入库 / 发票三单不含税金额；超出容差需店长审批通过并填入审批单 ID</div>
      </template>
      <template #footer>
        <el-button @click="payDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="payDlg.saving" @click="submitPay">确认付款</el-button>
      </template>
    </el-dialog>

    <!-- 付款记录 -->
    <el-dialog v-model="paymentsDlg.visible" :title="`付款记录 ${paymentsDlg.payableNo}`" width="680px">
      <el-table :data="paymentsDlg.rows" border size="small" v-loading="paymentsDlg.loading" empty-text="暂无付款记录">
        <el-table-column prop="paymentNo" label="付款单号" width="160" />
        <el-table-column label="付款方式" width="100">
          <template #default="{ row }">
            <StatusTag kind="payMethod" :value="row.payMethod" />
          </template>
        </el-table-column>
        <el-table-column label="金额" width="110" align="right">
          <template #default="{ row }"><AmountText :value="row.amount" /></template>
        </el-table-column>
        <el-table-column label="付款时间" width="140">
          <template #default="{ row }">{{ fmtDateTime(row.paidAt) }}</template>
        </el-table-column>
        <el-table-column prop="remark" label="备注" min-width="120">
          <template #default="{ row }">{{ row.remark || '—' }}</template>
        </el-table-column>
      </el-table>
    </el-dialog>

    <!-- 三单容差 -->
    <el-dialog v-model="tolDlg.visible" title="采购三单匹配容差" width="440px">
      <el-form label-width="120px">
        <el-form-item label="容差比例（%）">
          <el-input-number v-model="tolDlg.pct" :min="0" :precision="2" :step="0.5" style="width: 100%" />
        </el-form-item>
      </el-form>
      <div class="hint-line">订单、入库、发票三单不含税金额两两偏差均不得超过该容差，否则付款需店长审批</div>
      <template #footer>
        <el-button @click="tolDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="tolDlg.saving" :disabled="!canManage && !canPay" @click="saveTolerance">
          保存
        </el-button>
      </template>
    </el-dialog>

    <!-- 采购退货 -->
    <el-dialog v-model="returnDlg.visible" title="采购退货" width="840px">
      <el-form label-width="100px">
        <el-form-item label="原入库单号" required>
          <div class="inline-row" style="width: 100%">
            <el-input
              v-model="returnDlg.inboundIdText"
              :disabled="returnDlg.lockedInbound"
              placeholder="输入原入库单 ID"
              style="width: 200px"
            />
            <el-button :disabled="returnDlg.lockedInbound" @click="loadReturnInbound()">加载入库单</el-button>
            <span v-if="returnDlg.info" class="pf-muted">{{ returnDlg.info }}</span>
          </div>
        </el-form-item>
        <el-form-item label="退货原因" required>
          <el-input v-model="returnDlg.reason" placeholder="如：质量问题、错发、多收" />
        </el-form-item>
      </el-form>
      <el-table :data="returnDlg.lines" border size="small" empty-text="请先加载原入库单">
        <el-table-column prop="partName" label="配件" min-width="130" />
        <el-table-column prop="inQty" label="入库数量" width="90" align="right" />
        <el-table-column label="退货数量" width="140">
          <template #default="{ row }">
            <el-input-number v-model="row.returnQty" :min="0" :max="row.inQty" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="批次号" width="120">
          <template #default="{ row }">{{ row.batchNo || '—' }}</template>
        </el-table-column>
        <el-table-column label="序列号（逗号分隔）" min-width="190">
          <template #default="{ row }">
            <el-input v-model="row.serialInput" placeholder="序列号件退货需录入" />
          </template>
        </el-table-column>
      </el-table>
      <div class="hint-line">采购退货必须关联原入库单，无源退货只能走报损流程</div>
      <template #footer>
        <el-button @click="returnDlg.visible = false">取消</el-button>
        <el-button type="danger" :loading="returnDlg.saving" @click="submitReturn">确认退货</el-button>
      </template>
    </el-dialog>

    <!-- 采购退货详情 -->
    <el-dialog v-model="returnView.visible" :title="`采购退货单 ${returnView.data?.returnNo ?? ''}`" width="760px">
      <template v-if="returnView.data">
        <el-descriptions :column="2" border size="small">
          <el-descriptions-item label="原入库单ID">{{ returnView.data.inboundId }}</el-descriptions-item>
          <el-descriptions-item label="仓库">{{ returnView.data.warehouseName || '—' }}</el-descriptions-item>
          <el-descriptions-item label="退货原因" :span="2">{{ returnView.data.reason }}</el-descriptions-item>
          <el-descriptions-item label="退货金额">
            <AmountText :value="returnView.data.totalAmount" />
          </el-descriptions-item>
          <el-descriptions-item label="退货时间">{{ fmtDateTime(returnView.data.createdAt) }}</el-descriptions-item>
        </el-descriptions>
        <el-table :data="returnView.data.items" border size="small" style="margin-top: 10px">
          <el-table-column prop="partName" label="配件" min-width="150" />
          <el-table-column prop="qty" label="数量" width="90" align="right" />
          <el-table-column label="成本单价" width="110" align="right">
            <template #default="{ row }"><AmountText :value="row.unitCost" /></template>
          </el-table-column>
          <el-table-column label="金额" width="110" align="right">
            <template #default="{ row }"><AmountText :value="row.amount" /></template>
          </el-table-column>
          <el-table-column label="批次" width="120">
            <template #default="{ row }">{{ row.batchNo || '—' }}</template>
          </el-table-column>
        </el-table>
      </template>
    </el-dialog>

    <!-- 新建采购申请 -->
    <el-dialog v-model="reqDlg.visible" title="新建采购申请" width="780px">
      <el-form label-width="90px">
        <el-row :gutter="12">
          <el-col :span="8">
            <el-form-item label="来源">
              <el-select v-model="reqDlg.source" style="width: 100%">
                <el-option v-for="o in reqSourceOptions" :key="o.value" :label="o.label" :value="o.value" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="工单 ID">
              <el-input-number v-model="reqDlg.woId" :min="0" :controls="false" placeholder="可选" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="申请原因">
              <el-input v-model="reqDlg.reason" placeholder="提交审批时必填" />
            </el-form-item>
          </el-col>
        </el-row>
      </el-form>
      <div class="section-title">
        申请明细
        <el-button link type="primary" icon="Plus" @click="addReqLine">添加配件</el-button>
      </div>
      <el-table :data="reqDlg.items" border size="small">
        <el-table-column label="配件" min-width="260">
          <template #default="{ row }">
            <PartPicker v-model="row.part" />
          </template>
        </el-table-column>
        <el-table-column label="数量" width="140">
          <template #default="{ row }">
            <el-input-number v-model="row.qty" :min="0.01" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="备注" min-width="150">
          <template #default="{ row }">
            <el-input v-model="row.remark" />
          </template>
        </el-table-column>
        <el-table-column label="操作" width="70" align="center">
          <template #default="{ $index }">
            <el-button link type="danger" @click="reqDlg.items.splice($index, 1)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="reqDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="reqDlg.saving" @click="submitReqCreate">保存草稿</el-button>
      </template>
    </el-dialog>

    <!-- 采购申请详情 -->
    <el-dialog v-model="reqView.visible" :title="`采购申请 ${reqView.data?.reqNo ?? ''}`" width="760px">
      <template v-if="reqView.data">
        <el-descriptions :column="3" border size="small">
          <el-descriptions-item label="状态">
            <StatusTag kind="requisitionStatus" :value="reqView.data.status" />
          </el-descriptions-item>
          <el-descriptions-item label="来源">
            <StatusTag kind="requisitionSource" :value="reqView.data.source" />
          </el-descriptions-item>
          <el-descriptions-item label="工单 ID">{{ reqView.data.woId ?? '—' }}</el-descriptions-item>
          <el-descriptions-item label="申请原因" :span="2">{{ reqView.data.reason || '—' }}</el-descriptions-item>
          <el-descriptions-item label="关联采购单">{{ reqView.data.poNo || '—' }}</el-descriptions-item>
        </el-descriptions>
        <div class="section-title">申请明细</div>
        <el-table :data="reqView.data.items" border size="small">
          <el-table-column prop="partNo" label="配件编码" width="120" />
          <el-table-column prop="partName" label="配件名称" min-width="160" />
          <el-table-column prop="unit" label="单位" width="70" align="center" />
          <el-table-column prop="qty" label="数量" width="90" align="right" />
          <el-table-column prop="remark" label="备注" min-width="150">
            <template #default="{ row }">{{ row.remark || '—' }}</template>
          </el-table-column>
        </el-table>
        <template v-if="reqView.data.priceHistory && reqView.data.priceHistory.length">
          <div class="section-title">历史采购价参考</div>
          <el-table :data="reqView.data.priceHistory" border size="small">
            <el-table-column prop="partName" label="配件" min-width="150" />
            <el-table-column label="最近采购价" width="110" align="right">
              <template #default="{ row }"><AmountText :value="row.lastPrice" /></template>
            </el-table-column>
            <el-table-column label="最低价" width="100" align="right">
              <template #default="{ row }"><AmountText :value="row.minPrice" /></template>
            </el-table-column>
            <el-table-column label="最高价" width="100" align="right">
              <template #default="{ row }"><AmountText :value="row.maxPrice" /></template>
            </el-table-column>
            <el-table-column prop="orderCount" label="历史订单数" width="100" align="center" />
          </el-table>
        </template>
      </template>
    </el-dialog>

    <!-- 申请转采购订单 -->
    <el-dialog v-model="convertDlg.visible" :title="`转采购订单 ${convertDlg.reqNo}`" width="600px">
      <el-form label-width="100px">
        <el-form-item label="供应商" required>
          <el-select v-model="convertDlg.supplierId" filterable placeholder="选择供应商" style="width: 100%">
            <el-option v-for="s in suppliers" :key="s.id" :label="`${s.name}（${s.supplierNo}）`" :value="s.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="入库仓库">
          <el-select v-model="convertDlg.warehouseId" clearable placeholder="默认仓" style="width: 100%">
            <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="下单日期">
          <el-date-picker v-model="convertDlg.orderDate" value-format="YYYY-MM-DD" style="width: 100%" />
        </el-form-item>
        <el-form-item label="预计到货">
          <el-date-picker v-model="convertDlg.expectedAt" value-format="YYYY-MM-DD" style="width: 100%" />
        </el-form-item>
      </el-form>
      <div class="hint-line">转单价格优先取历史采购价，无历史价取配件档案采购价</div>
      <template #footer>
        <el-button @click="convertDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="convertDlg.saving" @click="submitConvert">生成采购单</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import axios from 'axios'
import { ElMessage, ElMessageBox } from 'element-plus'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import PartPicker from '@/components/PartPicker.vue'
import { useUserStore } from '@/stores/user'
import { usePerm } from '@/utils/perm'
import { dictOptions } from '@/utils/dict'
import { fmtAmount, fmtDateTime, todayStr } from '@/utils/format'
import {
  cancelPurchaseOrder,
  confirmPurchaseOrder,
  convertRequisition,
  createInvoice,
  createPurchaseOrder,
  createPurchaseReturn,
  createReceipt,
  createRequisition,
  getInbound,
  getPurchaseOrder,
  getPurchaseTolerance,
  inboundReceipt,
  listPayablePayments,
  listPayables,
  listPoInbounds,
  listPoInvoices,
  listPoReceipts,
  listPurchaseOrders,
  listPurchaseReturns,
  listRequisitions,
  payPayable,
  setPurchaseTolerance,
  submitMismatchApproval,
  submitRequisition,
} from '@/api/purchase'
import { listSuppliers, listWarehouses } from '@/api/master'
import type {
  InboundDto,
  InvoiceDto,
  PartRow,
  PayableDto,
  PaymentDto,
  PurchaseOrderDto,
  PurchaseOrderListRow,
  PurchaseReturnDto,
  ReceiptDto,
  RequisitionDto,
  SupplierRow,
  WarehouseRow,
} from '@/api/types'

const user = useUserStore()
const { can } = usePerm()
const canCreate = computed(() => can('purchase:manage') || can('purchase:request'))
const canManage = computed(() => can('purchase:manage'))
const canReceive = computed(() => can('purchase:receive'))
const canPay = computed(() => can('purchase:pay'))
const canReturn = computed(() => can('purchase:return'))
const statusOptions = dictOptions('poStatus')
const reqSourceOptions = dictOptions('requisitionSource')
const allocationOptions = dictOptions('allocationMethod')
const purchasePayMethods = [
  { value: 'bank', label: '银行转账' },
  { value: 'cash', label: '现金' },
  { value: 'wechat', label: '微信' },
  { value: 'alipay', label: '支付宝' },
]

function errMsg(e: unknown): string {
  if (axios.isAxiosError(e)) {
    const data = e.response?.data as { error?: string } | undefined
    if (data?.error) return data.error
  }
  return e instanceof Error ? e.message : String(e)
}

const tab = ref<'orders' | 'requisitions' | 'payables' | 'returns'>('orders')

const status = ref('')
const keyword = ref('')
const rows = ref<PurchaseOrderListRow[]>([])
const total = ref(0)
const page = ref(1)
const size = ref(20)
const loading = ref(false)
const suppliers = ref<SupplierRow[]>([])
const warehouses = ref<WarehouseRow[]>([])

const columns: PfColumn[] = [
  { prop: 'poNo', label: '采购单号', width: 150, fixed: 'left' },
  { prop: 'supplierName', label: '供应商', minWidth: 150 },
  { prop: 'warehouseName', label: '入库仓', width: 110 },
  { prop: 'status', label: '状态', width: 110 },
  { prop: 'orderDate', label: '下单日期', width: 110 },
  { prop: 'expectedAt', label: '预计到货', width: 110 },
  { prop: 'orderAmount', label: '订单金额', width: 110, align: 'right' },
  { prop: 'receivedAmount', label: '已收金额', width: 110, align: 'right' },
  { prop: 'createdAt', label: '创建时间', width: 140 },
]

async function load(reset?: number) {
  if (reset) page.value = reset
  loading.value = true
  try {
    const r = await listPurchaseOrders({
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

// ===== 新建采购单 =====
interface CreateLine {
  part: PartRow | null
  qty: number
  unitPrice: number
}
const create = reactive({
  visible: false,
  saving: false,
  supplierId: null as number | null,
  warehouseId: null as number | null,
  expectedAt: '' as string | null,
  remark: '',
  items: [] as CreateLine[],
})

const createTotal = computed(() =>
  create.items.reduce((sum, i) => sum + Number(i.qty) * Number(i.unitPrice), 0),
)

function openCreate() {
  create.supplierId = null
  create.warehouseId = warehouses.value.find((w) => w.isDefault)?.id ?? null
  create.expectedAt = null
  create.remark = ''
  create.items = []
  addLine()
  create.visible = true
}

function addLine() {
  create.items.push({ part: null, qty: 1, unitPrice: 0 })
}

function onPickPart(line: CreateLine, part: PartRow | PartRow[] | null) {
  if (!part || Array.isArray(part)) return
  line.part = part
  if (part.purchasePrice != null) line.unitPrice = Number(part.purchasePrice)
}

async function submitCreate() {
  if (!create.supplierId) {
    ElMessage.warning('请选择供应商')
    return
  }
  const items = create.items.filter((i) => i.part && i.qty > 0)
  if (!items.length) {
    ElMessage.warning('请至少添加一条有效明细')
    return
  }
  create.saving = true
  try {
    const po = await createPurchaseOrder({
      supplierId: create.supplierId,
      warehouseId: create.warehouseId,
      expectedAt: create.expectedAt || null,
      remark: create.remark || undefined,
      items: items.map((i) => ({
        partId: i.part!.id,
        qty: i.qty,
        unitPrice: i.unitPrice,
      })),
    })
    create.visible = false
    ElMessage.success(`采购单已创建：${po.poNo}`)
    load(1)
  } finally {
    create.saving = false
  }
}

// ===== 采购单详情 =====
const detail = reactive({
  visible: false,
  data: null as PurchaseOrderDto | null,
  receipts: [] as ReceiptDto[],
  inbounds: [] as InboundDto[],
  invoices: [] as InvoiceDto[],
  payables: [] as PayableDto[],
})

async function loadDetail(id: number, show: boolean) {
  const [po, receipts, inbounds, invoices, payables] = await Promise.all([
    getPurchaseOrder(id),
    listPoReceipts(id),
    listPoInbounds(id),
    listPoInvoices(id),
    listPayables(id),
  ])
  detail.data = po
  detail.receipts = receipts
  detail.inbounds = inbounds
  detail.invoices = invoices
  detail.payables = payables
  if (show) detail.visible = true
}

async function refreshDetail() {
  if (!detail.data) return
  await loadDetail(detail.data.id, false)
}

async function openDetail(row: PurchaseOrderListRow) {
  await loadDetail(row.id, true)
}

async function doConfirm() {
  if (!detail.data) return
  await confirmPurchaseOrder(detail.data.id)
  ElMessage.success('采购单已确认')
  await refreshDetail()
  load()
}

async function doCancel() {
  if (!detail.data) return
  try {
    await ElMessageBox.confirm('确认取消该采购单？', '取消采购', { type: 'warning' })
  } catch {
    return
  }
  await cancelPurchaseOrder(detail.data.id)
  ElMessage.success('采购单已取消')
  await refreshDetail()
  load()
}

// ===== 到货验收 =====
interface ReceiptLine {
  poItemId: number
  partName: string
  remain: number
  qty: number
  batchNo: string
}
const receiptDlg = reactive({
  visible: false,
  saving: false,
  remark: '',
  lines: [] as ReceiptLine[],
})

function openReceiptDialog() {
  if (!detail.data) return
  receiptDlg.lines = detail.data.items
    .filter((i) => Number(i.qty) > Number(i.receivedQty))
    .map((i) => ({
      poItemId: i.id,
      partName: i.partName,
      remain: Number(i.qty) - Number(i.receivedQty),
      qty: Number(i.qty) - Number(i.receivedQty),
      batchNo: '',
    }))
  receiptDlg.remark = ''
  if (!receiptDlg.lines.length) {
    ElMessage.warning('该采购单没有未收明细')
    return
  }
  receiptDlg.visible = true
}

async function submitReceipt() {
  if (!detail.data) return
  const items = receiptDlg.lines
    .filter((l) => Number(l.qty) > 0)
    .map((l) => ({
      poItemId: l.poItemId,
      qty: Number(l.qty),
      batchNo: l.batchNo.trim() || null,
    }))
  if (!items.length) {
    ElMessage.warning('请填写到货数量')
    return
  }
  receiptDlg.saving = true
  try {
    const receipt = await createReceipt({
      poId: detail.data.id,
      warehouseId: detail.data.warehouseId,
      remark: receiptDlg.remark || null,
      operatorId: user.currentId,
      items,
    })
    receiptDlg.visible = false
    ElMessage.success(`到货验收单已生成：${receipt.receiptNo}，请确认入库`)
    await refreshDetail()
  } finally {
    receiptDlg.saving = false
  }
}

// ===== 确认入库 =====
interface InboundLine {
  receiptItemId: number
  partName: string
  qty: number
  unitPrice: number
  batchNo: string | null
  serialManaged: boolean
  serialInput: string
}
const inboundDlg = reactive({
  visible: false,
  saving: false,
  receipt: null as ReceiptDto | null,
  freightCost: 0,
  otherCost: 0,
  allocationMethod: 'amount',
  lines: [] as InboundLine[],
})

function openInboundDialog(receipt: ReceiptDto) {
  inboundDlg.receipt = receipt
  inboundDlg.freightCost = 0
  inboundDlg.otherCost = 0
  inboundDlg.allocationMethod = 'amount'
  inboundDlg.lines = receipt.items.map((it) => {
    const poItem = detail.data?.items.find((p) => p.id === it.poItemId)
    return {
      receiptItemId: it.id,
      partName: it.partName ?? `#${it.partId}`,
      qty: Number(it.qty),
      unitPrice: Number(it.unitPrice),
      batchNo: it.batchNo ?? null,
      serialManaged: !!poItem?.serialManaged,
      serialInput: '',
    }
  })
  inboundDlg.visible = true
}

async function submitInbound() {
  if (!inboundDlg.receipt) return
  const serials: { receiptItemId: number; serialNos: string[] }[] = []
  for (const l of inboundDlg.lines) {
    if (!l.serialManaged) continue
    const sns = l.serialInput
      .split(/[,，\s]+/)
      .map((s) => s.trim())
      .filter(Boolean)
    if (sns.length !== l.qty) {
      ElMessage.warning(`${l.partName} 序列号数量需与入库数量一致（整件）`)
      return
    }
    serials.push({ receiptItemId: l.receiptItemId, serialNos: sns })
  }
  inboundDlg.saving = true
  try {
    const inbound = await inboundReceipt(inboundDlg.receipt.id, {
      freightCost: Number(inboundDlg.freightCost),
      otherCost: Number(inboundDlg.otherCost),
      allocationMethod: inboundDlg.allocationMethod,
      serials: serials.length ? serials : undefined,
      operatorId: user.currentId,
    })
    inboundDlg.visible = false
    ElMessage.success(`入库完成：${inbound.inboundNo}，库存已更新`)
    await refreshDetail()
    load()
  } finally {
    inboundDlg.saving = false
  }
}

// ===== 入库单明细 =====
const inboundView = reactive({ visible: false, data: null as InboundDto | null })

function openInboundDetail(row: InboundDto) {
  inboundView.data = row
  inboundView.visible = true
}

// ===== 登记发票 =====
const invoiceDlg = reactive({
  visible: false,
  saving: false,
  invoiceNo: '',
  invoiceDate: todayStr(),
  amountExTax: 0,
  taxAmount: 0,
  remark: '',
})

function openInvoiceDialog() {
  if (!detail.data) return
  const inboundExTax = detail.inbounds.reduce(
    (sum, ib) => sum + ib.items.reduce((s, it) => s + Number(it.amountExTax), 0),
    0,
  )
  const poExTax = detail.data.items.reduce((sum, it) => sum + Number(it.qty) * Number(it.unitPrice), 0)
  const base = Math.round((inboundExTax > 0 ? inboundExTax : poExTax) * 100) / 100
  invoiceDlg.invoiceNo = ''
  invoiceDlg.invoiceDate = todayStr()
  invoiceDlg.amountExTax = base
  invoiceDlg.taxAmount = Math.round(base * 0.13 * 100) / 100
  invoiceDlg.remark = ''
  invoiceDlg.visible = true
}

async function submitInvoice() {
  if (!detail.data) return
  if (!invoiceDlg.invoiceNo.trim()) {
    ElMessage.warning('请填写发票号')
    return
  }
  invoiceDlg.saving = true
  try {
    const inv = await createInvoice(detail.data.id, {
      invoiceNo: invoiceDlg.invoiceNo.trim(),
      invoiceDate: invoiceDlg.invoiceDate,
      amountExTax: Number(invoiceDlg.amountExTax),
      taxAmount: Number(invoiceDlg.taxAmount),
      remark: invoiceDlg.remark || undefined,
      operatorId: user.currentId,
    })
    invoiceDlg.visible = false
    ElMessage.success(`发票已登记，应付单 ${inv.payableNo ?? ''} 已生成`)
    await refreshDetail()
    if (tab.value === 'payables') loadPayables()
  } finally {
    invoiceDlg.saving = false
  }
}

// ===== 应付付款 =====
const payables = ref<PayableDto[]>([])
const payLoading = ref(false)
const poLookup = ref<Record<number, PurchaseOrderListRow>>({})

function poNoOf(row: PayableDto): string {
  return row.poNo || poLookup.value[row.poId]?.poNo || `#${row.poId}`
}

function supplierNameOf(row: PayableDto): string {
  return row.supplierName || poLookup.value[row.poId]?.supplierName || '—'
}

async function loadPayables() {
  payLoading.value = true
  try {
    const [list, poPage] = await Promise.all([
      listPayables(),
      listPurchaseOrders({ page: 1, size: 200 }),
    ])
    payables.value = list
    const map: Record<number, PurchaseOrderListRow> = {}
    for (const p of poPage.rows) map[p.id] = p
    poLookup.value = map
  } finally {
    payLoading.value = false
  }
}

const payDlg = reactive({
  visible: false,
  saving: false,
  payable: null as PayableDto | null,
  payMethod: 'bank',
  amount: 0,
  remark: '',
  approvalId: undefined as number | undefined,
  mismatchMsg: '',
})

function openPay(payable: PayableDto) {
  payDlg.payable = payable
  payDlg.payMethod = 'bank'
  payDlg.amount = Math.round((Number(payable.amount) - Number(payable.paidAmount)) * 100) / 100
  payDlg.remark = ''
  payDlg.approvalId = undefined
  payDlg.mismatchMsg = ''
  payDlg.visible = true
}

async function submitMismatch() {
  if (!payDlg.payable) return
  let reason = ''
  try {
    const r = await ElMessageBox.prompt('请填写三单差异说明（订单 / 入库 / 发票金额不一致原因）', '提交三单差异审批', {
      inputValue: '订单、入库与发票金额存在差异，申请付款',
      inputValidator: (v: string) => (v && v.trim() ? true : '请填写差异原因'),
    })
    reason = r.value
  } catch {
    return
  }
  const res = await submitMismatchApproval(payDlg.payable.poId, {
    reason: reason.trim(),
    operatorId: user.currentId,
  })
  payDlg.approvalId = res.id
  ElMessage.success(`已提交三单差异审批 #${res.id}，店长审批通过后回填审批单 ID 再付款`)
}

async function submitPay() {
  if (!payDlg.payable) return
  if (!payDlg.payMethod) {
    ElMessage.warning('请选择付款方式')
    return
  }
  if (!(Number(payDlg.amount) > 0)) {
    ElMessage.warning('付款金额需大于 0')
    return
  }
  payDlg.saving = true
  payDlg.mismatchMsg = ''
  try {
    await payPayable(payDlg.payable.id, {
      payMethod: payDlg.payMethod,
      amount: Number(payDlg.amount),
      remark: payDlg.remark || undefined,
      approvalId: payDlg.approvalId ?? null,
      operatorId: user.currentId,
    })
    payDlg.visible = false
    ElMessage.success('付款成功')
    if (detail.visible) await refreshDetail()
    if (tab.value === 'payables') await loadPayables()
  } catch (e) {
    const msg = errMsg(e)
    if (msg.includes('三单')) payDlg.mismatchMsg = msg
  } finally {
    payDlg.saving = false
  }
}

const paymentsDlg = reactive({
  visible: false,
  loading: false,
  payableNo: '',
  rows: [] as PaymentDto[],
})

async function openPayments(payable: PayableDto) {
  paymentsDlg.payableNo = payable.payableNo
  paymentsDlg.rows = []
  paymentsDlg.visible = true
  paymentsDlg.loading = true
  try {
    paymentsDlg.rows = await listPayablePayments(payable.id)
  } finally {
    paymentsDlg.loading = false
  }
}

// ===== 三单容差 =====
const tolDlg = reactive({ visible: false, saving: false, pct: 0 })

async function openTolerance() {
  const r = await getPurchaseTolerance()
  tolDlg.pct = Number(r.tolerancePct)
  tolDlg.visible = true
}

async function saveTolerance() {
  tolDlg.saving = true
  try {
    const r = await setPurchaseTolerance(Number(tolDlg.pct))
    ElMessage.success(`容差已保存为 ${r.tolerancePct}%`)
    tolDlg.visible = false
  } finally {
    tolDlg.saving = false
  }
}

// ===== 采购申请 =====
const requisitions = ref<RequisitionDto[]>([])
const reqLoading = ref(false)

async function loadRequisitions() {
  reqLoading.value = true
  try {
    requisitions.value = await listRequisitions()
  } finally {
    reqLoading.value = false
  }
}

interface ReqLine {
  part: PartRow | null
  qty: number
  remark: string
}
const reqDlg = reactive({
  visible: false,
  saving: false,
  source: 'replenish',
  woId: undefined as number | undefined,
  reason: '',
  items: [] as ReqLine[],
})

function openReqCreate() {
  reqDlg.source = 'replenish'
  reqDlg.woId = undefined
  reqDlg.reason = ''
  reqDlg.items = []
  addReqLine()
  reqDlg.visible = true
}

function addReqLine() {
  reqDlg.items.push({ part: null, qty: 1, remark: '' })
}

async function submitReqCreate() {
  const items = reqDlg.items.filter((i) => i.part && Number(i.qty) > 0)
  if (!items.length) {
    ElMessage.warning('请至少添加一条有效明细')
    return
  }
  reqDlg.saving = true
  try {
    const req = await createRequisition({
      source: reqDlg.source,
      woId: reqDlg.woId ?? null,
      reason: reqDlg.reason.trim() || null,
      operatorId: user.currentId,
      items: items.map((i) => ({
        partId: i.part!.id,
        qty: Number(i.qty),
        remark: i.remark.trim() || null,
      })),
    })
    reqDlg.visible = false
    ElMessage.success(`采购申请已保存：${req.reqNo}`)
    loadRequisitions()
  } finally {
    reqDlg.saving = false
  }
}

async function doSubmitReq(row: RequisitionDto) {
  let reason = ''
  try {
    const r = await ElMessageBox.prompt('请填写采购申请原因（审批必填）', `提交审批 ${row.reqNo}`, {
      inputValue: row.reason ?? '',
      inputValidator: (v: string) => (v && v.trim() ? true : '请填写申请原因'),
    })
    reason = r.value
  } catch {
    return
  }
  await submitRequisition(row.id, { operatorId: user.currentId, reason: reason.trim() })
  ElMessage.success('采购申请已提交店长审批')
  loadRequisitions()
}

const reqView = reactive({ visible: false, data: null as RequisitionDto | null })

async function openReqDetail(row: RequisitionDto) {
  reqView.data = row
  reqView.visible = true
}

const convertDlg = reactive({
  visible: false,
  saving: false,
  reqId: 0,
  reqNo: '',
  supplierId: null as number | null,
  warehouseId: null as number | null,
  orderDate: todayStr(),
  expectedAt: '' as string | null,
})

function openConvert(row: RequisitionDto) {
  convertDlg.reqId = row.id
  convertDlg.reqNo = row.reqNo
  convertDlg.supplierId = null
  convertDlg.warehouseId = warehouses.value.find((w) => w.isDefault)?.id ?? null
  convertDlg.orderDate = todayStr()
  convertDlg.expectedAt = null
  convertDlg.visible = true
}

async function submitConvert() {
  if (!convertDlg.supplierId) {
    ElMessage.warning('请选择供应商')
    return
  }
  convertDlg.saving = true
  try {
    const po = await convertRequisition(convertDlg.reqId, {
      supplierId: convertDlg.supplierId,
      operatorId: user.currentId,
      warehouseId: convertDlg.warehouseId,
      orderDate: convertDlg.orderDate || null,
      expectedAt: convertDlg.expectedAt || null,
    })
    convertDlg.visible = false
    ElMessage.success(`已生成采购单 ${po.poNo}（草稿）`)
    tab.value = 'orders'
    await Promise.all([load(1), loadRequisitions()])
  } finally {
    convertDlg.saving = false
  }
}

// ===== 采购退货 =====
const returns = ref<PurchaseReturnDto[]>([])
const returnLoading = ref(false)

async function loadReturns() {
  returnLoading.value = true
  try {
    returns.value = await listPurchaseReturns()
  } finally {
    returnLoading.value = false
  }
}

interface ReturnLine {
  inboundItemId: number
  partName: string
  inQty: number
  returnQty: number
  batchNo: string | null
  serialInput: string
}
const returnDlg = reactive({
  visible: false,
  saving: false,
  inboundIdText: '',
  lockedInbound: false,
  info: '',
  reason: '',
  lines: [] as ReturnLine[],
})

async function fillReturnInbound(inboundId: number) {
  const inbound = await getInbound(inboundId)
  if (!inbound) throw new Error('not found')
  const po = await getPurchaseOrder(inbound.poId)
  returnDlg.inboundIdText = String(inboundId)
  returnDlg.info = `${inbound.inboundNo} · 采购单 ${po.poNo} · ${inbound.warehouseName ?? ''}`
  returnDlg.lines = inbound.items.map((it) => {
    return {
      inboundItemId: it.id,
      partName: it.partName ?? `#${it.partId}`,
      inQty: Number(it.qty),
      returnQty: 0,
      batchNo: it.batchNo ?? null,
      serialInput: '',
    }
  })
}

async function loadReturnInbound() {
  const id = Number(returnDlg.inboundIdText)
  if (!id) {
    ElMessage.warning('请输入原入库单 ID')
    return
  }
  await fillReturnInbound(id)
}

function openReturnNew() {
  returnDlg.inboundIdText = ''
  returnDlg.lockedInbound = false
  returnDlg.info = ''
  returnDlg.reason = ''
  returnDlg.lines = []
  returnDlg.visible = true
}

async function openReturnFromInbound(inbound: InboundDto) {
  returnDlg.lockedInbound = true
  returnDlg.info = ''
  returnDlg.reason = ''
  returnDlg.lines = []
  returnDlg.visible = true
  await fillReturnInbound(inbound.id)
}

async function submitReturn() {
  const inboundId = Number(returnDlg.inboundIdText)
  if (!inboundId) {
    ElMessage.warning('请先加载原入库单')
    return
  }
  if (!returnDlg.reason.trim()) {
    ElMessage.warning('请填写退货原因')
    return
  }
  const items = returnDlg.lines.filter((l) => Number(l.returnQty) > 0)
  if (!items.length) {
    ElMessage.warning('请填写退货数量')
    return
  }
  returnDlg.saving = true
  try {
    const ret = await createPurchaseReturn({
      inboundId,
      reason: returnDlg.reason.trim(),
      operatorId: user.currentId,
      items: items.map((l) => {
        const serialNos = l.serialInput
          .split(/[,，\s]+/)
          .map((s) => s.trim())
          .filter(Boolean)
        return {
          inboundItemId: l.inboundItemId,
          qty: Number(l.returnQty),
          batchNo: l.batchNo,
          serialNos: serialNos.length ? serialNos : null,
        }
      }),
    })
    returnDlg.visible = false
    ElMessage.success(`采购退货单已生成：${ret.returnNo}`)
    if (detail.visible) await refreshDetail()
    loadReturns()
  } finally {
    returnDlg.saving = false
  }
}

const returnView = reactive({ visible: false, data: null as PurchaseReturnDto | null })

function openReturnDetail(row: PurchaseReturnDto) {
  returnView.data = row
  returnView.visible = true
}

watch(tab, (t) => {
  if (t === 'orders') load()
  else if (t === 'requisitions') loadRequisitions()
  else if (t === 'payables') loadPayables()
  else if (t === 'returns') loadReturns()
})

watch([page, size], () => load())

onMounted(async () => {
  load()
  const [s, w] = await Promise.all([listSuppliers({ page: 1, size: 100 }), listWarehouses()])
  suppliers.value = s.rows
  warehouses.value = w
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
