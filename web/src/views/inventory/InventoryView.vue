<template>
  <div class="pf-page">
    <div class="pf-card">
      <el-tabs v-model="tab" @tab-change="onTabChange">
        <!-- ===== 实时库存 ===== -->
        <el-tab-pane label="实时库存" name="stock">
          <div class="pf-toolbar">
            <el-select v-model="stock.warehouseId" placeholder="全部仓库" clearable style="width: 150px" @change="loadStock(1)">
              <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
            </el-select>
            <el-input
              v-model="stock.kw"
              placeholder="配件编码 / 名称"
              clearable
              style="width: 200px"
              @keyup.enter="loadStock(1)"
              @clear="loadStock(1)"
            />
            <el-checkbox v-model="stock.onlyInStock" @change="loadStock(1)">仅看有库存</el-checkbox>
            <el-button type="primary" icon="Search" @click="loadStock(1)">查询</el-button>
            <div class="spacer" />
            <span class="pf-muted">现存量 / 锁定量 / 可用量 / 在途量，成本列仅库管/财务/店长可见</span>
          </div>
          <PfTable
            :columns="stockCols"
            :data="stock.rows"
            :loading="stock.loading"
            :total="stock.total"
            v-model:page="stock.page"
            v-model:size="stock.size"
            row-key="partId"
            storage-key="inv-stock"
            @refresh="loadStock()"
          >
            <template #col:qty="{ row }">
              <span class="pf-num" :class="{ zero: Number(row.qty) <= 0 }">{{ row.qty }}</span>
            </template>
            <template #col:available="{ row }">
              <span class="pf-num" :class="{ zero: Number(row.available) <= 0 }">{{ row.available }}</span>
            </template>
            <template #col:inTransitQty="{ row }">
              <span class="pf-num">{{ row.inTransitQty ?? 0 }}</span>
            </template>
            <template #col:costAmount="{ row }">
              <AmountText :value="row.costAmount" empty="无权限" />
            </template>
            <template #col:avgCost="{ row }">
              <AmountText :value="row.avgCost" empty="无权限" />
            </template>
            <template #col:actions="{ row }">
              <el-tooltip v-if="!canAdjust" content="需库管/店长权限" placement="top">
                <span><el-button link type="primary" size="small" disabled>调整</el-button></span>
              </el-tooltip>
              <el-button v-else link type="primary" @click="openAdjust(row)">调整</el-button>
            </template>
          </PfTable>
        </el-tab-pane>

        <!-- ===== 出入库流水 ===== -->
        <el-tab-pane label="出入库流水" name="txn" lazy>
          <div class="pf-toolbar">
            <el-select v-model="txn.warehouseId" placeholder="全部仓库" clearable style="width: 140px" @change="loadTxn(1)">
              <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
            </el-select>
            <el-select v-model="txn.txnType" placeholder="全部类型" clearable style="width: 140px" @change="loadTxn(1)">
              <el-option v-for="o in txnTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
            </el-select>
            <el-date-picker
              v-model="txn.range"
              type="daterange"
              value-format="YYYY-MM-DD"
              start-placeholder="开始"
              end-placeholder="结束"
              style="width: 250px"
              @change="loadTxn(1)"
            />
            <el-input
              v-model="txn.kw"
              placeholder="配件 / 单号 / 序列号"
              clearable
              style="width: 200px"
              @keyup.enter="loadTxn(1)"
              @clear="loadTxn(1)"
            />
            <el-button type="primary" icon="Search" @click="loadTxn(1)">查询</el-button>
          </div>
          <PfTable
            :columns="txnCols"
            :data="txn.rows"
            :loading="txn.loading"
            :total="txn.total"
            v-model:page="txn.page"
            v-model:size="txn.size"
            storage-key="inv-txn"
            @refresh="loadTxn()"
          >
            <template #col:txnType="{ row }">
              <StatusTag kind="stockTxnType" :value="row.txnType" />
            </template>
            <template #col:qtyChange="{ row }">
              <span class="pf-num" :class="Number(row.qtyChange) >= 0 ? 'in' : 'out'">
                {{ Number(row.qtyChange) > 0 ? '+' : '' }}{{ row.qtyChange }}
              </span>
            </template>
            <template #col:costPrice="{ row }">
              <AmountText :value="row.costPrice" empty="无权限" />
            </template>
            <template #col:costAmount="{ row }">
              <AmountText :value="row.costAmount" empty="无权限" />
            </template>
            <template #col:createdAt="{ row }">
              {{ fmtDateTime(row.createdAt) }}
            </template>
          </PfTable>
        </el-tab-pane>

        <!-- ===== 批次 ===== -->
        <el-tab-pane label="库存批次" name="batches" lazy>
          <div class="pf-toolbar">
            <el-select v-model="batch.warehouseId" placeholder="选择仓库" style="width: 160px" @change="loadBatches">
              <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
            </el-select>
            <div style="width: 240px">
              <PartPicker v-model="batch.part" @change="loadBatches" />
            </div>
            <el-button v-if="batch.part" @click="clearBatchPart">清除配件</el-button>
            <el-button icon="Refresh" @click="loadBatches">刷新</el-button>
            <div class="spacer" />
            <span class="pf-muted">批次件出库默认按 FIFO（效期优先），出库可指定批次</span>
          </div>
          <el-table :data="batch.rows" border size="small" v-loading="batch.loading" empty-text="暂无批次库存">
            <el-table-column prop="warehouseName" label="仓库" width="120" />
            <el-table-column prop="partNo" label="配件编码" width="120" />
            <el-table-column prop="partName" label="配件名称" min-width="160" />
            <el-table-column prop="batchNo" label="批次号" width="150" />
            <el-table-column label="批次数量" width="100" align="right">
              <template #default="{ row }">
                <span class="pf-num">{{ row.qty }}</span>
              </template>
            </el-table-column>
            <el-table-column label="成本单价" width="110" align="right">
              <template #default="{ row }"><AmountText :value="row.costPrice" /></template>
            </el-table-column>
            <el-table-column label="生产日期" width="110">
              <template #default="{ row }">{{ row.productionDate || '—' }}</template>
            </el-table-column>
            <el-table-column label="有效期" width="110">
              <template #default="{ row }">{{ row.expireDate || '—' }}</template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- ===== 调拨 ===== -->
        <el-tab-pane label="库存调拨" name="transfers" lazy>
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadTransfers">刷新</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canTransfer" content="需库管/店长调拨权限" placement="top">
              <span><el-button type="primary" icon="Plus" disabled>新建调拨单</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openTrCreate">新建调拨单</el-button>
          </div>
          <el-table :data="transfers" border size="small" v-loading="trLoading" empty-text="暂无调拨单">
            <el-table-column prop="transferNo" label="调拨单号" width="155" />
            <el-table-column label="调拨性质" width="120">
              <template #default="{ row }">
                <StatusTag kind="transferNature" :value="row.nature" />
              </template>
            </el-table-column>
            <el-table-column label="调出 → 调入" min-width="210">
              <template #default="{ row }">
                {{ row.fromWarehouseName || `仓${row.fromWarehouseId}` }}（{{ storeLabel(row.fromStoreId) }}）
                →
                {{ row.toWarehouseName || `仓${row.toWarehouseId}` }}（{{ storeLabel(row.toStoreId) }}）
              </template>
            </el-table-column>
            <el-table-column label="明细" width="60" align="center">
              <template #default="{ row }">{{ row.items?.length ?? 0 }}</template>
            </el-table-column>
            <el-table-column label="调拨金额" width="110" align="right">
              <template #default="{ row }"><AmountText :value="transferAmount(row)" /></template>
            </el-table-column>
            <el-table-column label="状态" width="100">
              <template #default="{ row }">
                <StatusTag kind="transferStatus" :value="row.status" />
              </template>
            </el-table-column>
            <el-table-column label="创建时间" width="140">
              <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="200" align="center" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" @click="openTrDetail(row)">详情</el-button>
                <el-button
                  v-if="row.status === 'draft'"
                  link
                  type="primary"
                  :disabled="!canTransfer"
                  @click="doSubmitTransfer(row)"
                >提交审批</el-button>
                <el-button
                  v-if="row.status === 'approved'"
                  link
                  type="success"
                  :disabled="!canTransfer || row.fromStoreId !== storeStore.currentId"
                  @click="doOutbound(row)"
                >调拨出库</el-button>
                <el-button
                  v-if="row.status === 'in_transit'"
                  link
                  type="warning"
                  :disabled="!canTransfer || row.toStoreId !== storeStore.currentId"
                  @click="doInbound(row)"
                >调拨入库</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- ===== 盘点 ===== -->
        <el-tab-pane label="库存盘点" name="stocktakes" lazy>
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadStocktakes">刷新</el-button>
            <div class="spacer" />
            <el-tooltip v-if="!canStocktake" content="需库管/店长盘点权限" placement="top">
              <span><el-button type="primary" icon="Plus" disabled>新建盘点</el-button></span>
            </el-tooltip>
            <el-button v-else type="primary" icon="Plus" @click="openStCreate">新建盘点</el-button>
          </div>
          <el-table :data="stocktakes" border size="small" v-loading="stLoading" empty-text="暂无盘点单">
            <el-table-column prop="stocktakeNo" label="盘点单号" width="155" />
            <el-table-column label="盘点类型" width="110">
              <template #default="{ row }">
                <StatusTag kind="stocktakeType" :value="row.stocktakeType" />
              </template>
            </el-table-column>
            <el-table-column prop="warehouseName" label="盘点仓库" width="120" />
            <el-table-column label="明细" width="70" align="center">
              <template #default="{ row }">{{ row.items?.length ?? 0 }}</template>
            </el-table-column>
            <el-table-column label="状态" width="100">
              <template #default="{ row }">
                <StatusTag kind="stocktakeStatus" :value="row.status" />
              </template>
            </el-table-column>
            <el-table-column label="库存冻结" width="95" align="center">
              <template #default="{ row }">
                <el-tag v-if="row.frozen" type="warning" size="small">冻结中</el-tag>
                <span v-else class="pf-muted">已解冻</span>
              </template>
            </el-table-column>
            <el-table-column prop="remark" label="备注" min-width="140" show-overflow-tooltip>
              <template #default="{ row }">{{ row.remark || '—' }}</template>
            </el-table-column>
            <el-table-column label="创建时间" width="140">
              <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="100" align="center" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" @click="openStView(row)">
                  {{ row.status === 'counting' ? '录入/查看' : '查看' }}
                </el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- ===== 内部结算 ===== -->
        <el-tab-pane label="内部结算" name="internal" lazy>
          <div class="pf-toolbar">
            <el-button icon="Refresh" @click="loadInternal">刷新</el-button>
            <div class="spacer" />
            <span class="pf-muted">跨门店调拨入库后自动生成内部结算单，调出/调入双方双签后生效，双签前冻结修改</span>
          </div>
          <el-table :data="internalList" border size="small" v-loading="isLoading" empty-text="暂无内部结算单">
            <el-table-column prop="settleNo" label="结算单号" width="150" />
            <el-table-column prop="transferId" label="调拨单ID" width="90" align="center" />
            <el-table-column label="调出方 → 调入方" min-width="190">
              <template #default="{ row }">
                {{ storeLabel(row.fromStoreId) }} → {{ storeLabel(row.toStoreId) }}
              </template>
            </el-table-column>
            <el-table-column prop="period" label="期间" width="90" />
            <el-table-column label="金额" width="110" align="right">
              <template #default="{ row }"><AmountText :value="row.amount" /></template>
            </el-table-column>
            <el-table-column label="状态" width="115">
              <template #default="{ row }">
                <StatusTag kind="internalSettleStatus" :value="row.status" />
              </template>
            </el-table-column>
            <el-table-column label="调出方签字" width="150">
              <template #default="{ row }">
                {{ row.fromSignedAt ? fmtDateTime(row.fromSignedAt) : '—' }}
              </template>
            </el-table-column>
            <el-table-column label="调入方签字" width="150">
              <template #default="{ row }">
                {{ row.toSignedAt ? fmtDateTime(row.toSignedAt) : '—' }}
              </template>
            </el-table-column>
            <el-table-column label="操作" width="90" align="center" fixed="right">
              <template #default="{ row }">
                <el-button
                  v-if="row.status === 'pending_sign'"
                  link
                  type="primary"
                  :disabled="!canSign"
                  @click="doSignInternal(row)"
                >签字</el-button>
                <span v-else class="pf-muted">已生效</span>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>
      </el-tabs>
    </div>

    <!-- 库存调整 -->
    <el-dialog v-model="adjust.visible" :title="`库存调整 · ${adjust.partNo}`" width="440px">
      <el-form label-width="90px">
        <el-form-item label="仓库">{{ adjust.warehouseName }}</el-form-item>
        <el-form-item label="当前数量">{{ adjust.oldQty }}</el-form-item>
        <el-form-item label="目标数量" required>
          <el-input-number v-model="adjust.newQty" :min="0" style="width: 100%" />
        </el-form-item>
        <el-form-item label="调整原因" required>
          <el-input v-model="adjust.reason" type="textarea" :rows="3" placeholder="盘点差异/损耗说明" />
        </el-form-item>
        <div class="pf-muted">序列号件不支持数量调整；提交后进入店长审批，终审通过自动生成调整流水。</div>
      </el-form>
      <template #footer>
        <el-button @click="adjust.visible = false">取消</el-button>
        <el-button type="primary" :loading="adjust.saving" @click="submitAdjust">提交审批</el-button>
      </template>
    </el-dialog>

    <!-- 新建调拨 -->
    <el-dialog v-model="trCreate.visible" title="新建调拨单" width="860px">
      <el-form label-width="90px">
        <el-row :gutter="12">
          <el-col :span="8">
            <el-form-item label="调出仓" required>
              <el-select v-model="trCreate.fromWarehouseId" style="width: 100%">
                <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="调入仓" required>
              <el-select v-model="trCreate.toWarehouseId" filterable placeholder="选择调入仓" style="width: 100%">
                <el-option
                  v-for="w in transferWhs"
                  :key="w.id"
                  :label="`${w.storeName || '门店'} · ${w.name}${w.isDefault ? '（默认）' : ''}`"
                  :value="w.id"
                />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="调拨性质" required>
              <el-select v-model="trCreate.nature" style="width: 100%">
                <el-option v-for="o in transferNatureOptions" :key="o.value" :label="o.label" :value="o.value" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="24">
            <el-form-item label="备注">
              <el-input v-model="trCreate.remark" />
            </el-form-item>
          </el-col>
        </el-row>
        <div class="hint-line">跨门店调拨：审批通过 → 调出仓出库进入在途虚拟仓 → 调入门店入库，自动生成内部结算单；序列号件暂不支持调拨</div>
      </el-form>
      <div class="section-title">
        调拨明细
        <el-button link type="primary" icon="Plus" @click="addTrLine">添加配件</el-button>
      </div>
      <el-table :data="trCreate.items" border size="small">
        <el-table-column label="配件" min-width="250">
          <template #default="{ row }">
            <PartPicker v-model="row.part" />
          </template>
        </el-table-column>
        <el-table-column label="数量" width="140">
          <template #default="{ row }">
            <el-input-number v-model="row.qty" :min="0.01" :precision="2" style="width: 100%" />
          </template>
        </el-table-column>
        <el-table-column label="指定批次（可选，空则 FIFO）" width="210">
          <template #default="{ row }">
            <el-input v-model="row.batchNo" clearable placeholder="批次管理件可指定" />
          </template>
        </el-table-column>
        <el-table-column label="操作" width="70" align="center">
          <template #default="{ $index }">
            <el-button link type="danger" @click="trCreate.items.splice($index, 1)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="trCreate.visible = false">取消</el-button>
        <el-button type="primary" :loading="trCreate.saving" @click="submitTrCreate">保存调拨单</el-button>
      </template>
    </el-dialog>

    <!-- 调拨单详情 -->
    <el-dialog v-model="trView.visible" :title="`调拨单 ${trView.data?.transferNo ?? ''}`" width="760px">
      <template v-if="trView.data">
        <el-descriptions :column="3" border size="small">
          <el-descriptions-item label="状态">
            <StatusTag kind="transferStatus" :value="trView.data.status" />
          </el-descriptions-item>
          <el-descriptions-item label="调拨性质">
            <StatusTag kind="transferNature" :value="trView.data.nature" />
          </el-descriptions-item>
          <el-descriptions-item label="创建时间">{{ fmtDateTime(trView.data.createdAt) }}</el-descriptions-item>
          <el-descriptions-item label="调出仓">
            {{ trView.data.fromWarehouseName }}（{{ storeLabel(trView.data.fromStoreId) }}）
          </el-descriptions-item>
          <el-descriptions-item label="调入仓">
            {{ trView.data.toWarehouseName }}（{{ storeLabel(trView.data.toStoreId) }}）
          </el-descriptions-item>
          <el-descriptions-item label="审批单">{{ trView.data.approvalId ?? '—' }}</el-descriptions-item>
          <el-descriptions-item label="在途时间">
            {{ trView.data.inTransitAt ? fmtDateTime(trView.data.inTransitAt) : '—' }}
          </el-descriptions-item>
          <el-descriptions-item label="入库时间">
            {{ trView.data.inboundAt ? fmtDateTime(trView.data.inboundAt) : '—' }}
          </el-descriptions-item>
          <el-descriptions-item label="备注">{{ trView.data.remark || '—' }}</el-descriptions-item>
        </el-descriptions>
        <div class="detail-actions">
          <el-button
            v-if="trView.data.status === 'draft'"
            type="primary"
            size="small"
            :disabled="!canTransfer"
            @click="doSubmitTransfer(trView.data)"
          >提交审批</el-button>
          <el-button
            v-if="trView.data.status === 'approved'"
            type="success"
            size="small"
            :disabled="!canTransfer || trView.data.fromStoreId !== storeStore.currentId"
            @click="doOutbound(trView.data)"
          >调拨出库</el-button>
          <el-button
            v-if="trView.data.status === 'in_transit'"
            type="warning"
            size="small"
            :disabled="!canTransfer || trView.data.toStoreId !== storeStore.currentId"
            @click="doInbound(trView.data)"
          >调拨入库</el-button>
        </div>
        <div class="section-title">调拨明细</div>
        <el-table :data="trView.data.items" border size="small">
          <el-table-column prop="partNo" label="配件编码" width="120" />
          <el-table-column prop="partName" label="配件名称" min-width="150" />
          <el-table-column prop="batchNo" label="批次" width="130">
            <template #default="{ row }">{{ row.batchNo || '—' }}</template>
          </el-table-column>
          <el-table-column prop="qty" label="数量" width="90" align="right" />
          <el-table-column label="成本单价" width="100" align="right">
            <template #default="{ row }"><AmountText :value="row.costPrice" /></template>
          </el-table-column>
          <el-table-column label="金额" width="110" align="right">
            <template #default="{ row }"><AmountText :value="row.amount" /></template>
          </el-table-column>
        </el-table>
      </template>
    </el-dialog>

    <!-- 新建盘点 -->
    <el-dialog v-model="stCreate.visible" title="新建盘点（盘点期冻结库存）" width="720px">
      <el-form label-width="90px">
        <el-row :gutter="12">
          <el-col :span="8">
            <el-form-item label="盘点类型" required>
              <el-select v-model="stCreate.type" style="width: 100%">
                <el-option v-for="o in stocktakeTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="盘点仓库" required>
              <el-select v-model="stCreate.warehouseId" style="width: 100%">
                <el-option v-for="w in warehouses" :key="w.id" :label="w.name" :value="w.id" />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="备注">
              <el-input v-model="stCreate.remark" />
            </el-form-item>
          </el-col>
        </el-row>
      </el-form>
      <el-alert
        type="warning"
        :closable="false"
        show-icon
        title="盘点开始后该仓库冻结出入库，直至盘点提交审批通过（或无差异直接完成）后解冻"
      />
      <template v-if="stCreate.type !== 'full'">
        <div class="section-title">
          盘点配件（抽盘 / 循环盘点需指定配件）
          <el-button link type="primary" icon="Plus" @click="stCreate.parts.push(null)">添加配件</el-button>
        </div>
        <el-table :data="stCreate.parts" border size="small">
          <el-table-column label="配件" min-width="260">
            <template #default="{ row, $index }">
              <PartPicker :model-value="row" @update:model-value="(p) => setStPart($index, pickPart(p))" />
            </template>
          </el-table-column>
          <el-table-column label="操作" width="70" align="center">
            <template #default="{ $index }">
              <el-button link type="danger" @click="stCreate.parts.splice($index, 1)">删除</el-button>
            </template>
          </el-table-column>
        </el-table>
      </template>
      <div v-else class="hint-line">全盘将自动带入所选仓库当前全部库存明细</div>
      <template #footer>
        <el-button @click="stCreate.visible = false">取消</el-button>
        <el-button type="primary" :loading="stCreate.saving" @click="submitStCreate">开始盘点</el-button>
      </template>
    </el-dialog>

    <!-- 盘点录入/查看 -->
    <el-dialog v-model="stView.visible" :title="`盘点单 ${stView.data?.stocktakeNo ?? ''}`" width="980px">
      <template v-if="stView.data">
        <el-descriptions :column="4" border size="small">
          <el-descriptions-item label="类型">
            <StatusTag kind="stocktakeType" :value="stView.data.stocktakeType" />
          </el-descriptions-item>
          <el-descriptions-item label="仓库">{{ stView.data.warehouseName }}</el-descriptions-item>
          <el-descriptions-item label="状态">
            <StatusTag kind="stocktakeStatus" :value="stView.data.status" />
          </el-descriptions-item>
          <el-descriptions-item label="库存冻结">
            <el-tag v-if="stView.data.frozen" type="warning" size="small">冻结中</el-tag>
            <span v-else class="pf-muted">已解冻</span>
          </el-descriptions-item>
        </el-descriptions>
        <el-table :data="stView.lines" border size="small" style="margin-top: 10px">
          <el-table-column prop="partNo" label="配件编码" width="110" />
          <el-table-column prop="partName" label="配件名称" min-width="140" />
          <el-table-column prop="bookQty" label="账面数量" width="85" align="right" />
          <el-table-column label="实盘数量" width="130">
            <template #default="{ row }">
              <el-input-number
                v-model="row.actualQty"
                :min="0"
                :precision="2"
                :disabled="stView.data.status !== 'counting'"
                style="width: 100%"
              />
            </template>
          </el-table-column>
          <el-table-column label="差异" width="80" align="right">
            <template #default="{ row }">
              <span class="pf-num" :class="lineDiff(row) > 0 ? 'in' : lineDiff(row) < 0 ? 'out' : ''">
                {{ lineDiff(row) > 0 ? '+' : '' }}{{ lineDiff(row) }}
              </span>
            </template>
          </el-table-column>
          <el-table-column label="差异原因分类" width="120">
            <template #default="{ row }">
              <el-select
                v-model="row.reasonCategory"
                clearable
                placeholder="差异必选"
                :disabled="stView.data.status !== 'counting'"
                size="small"
              >
                <el-option v-for="o in stocktakeReasonOptions" :key="o.value" :label="o.label" :value="o.value" />
              </el-select>
            </template>
          </el-table-column>
          <el-table-column label="原因说明" min-width="130">
            <template #default="{ row }">
              <el-input
                v-model="row.reason"
                size="small"
                :disabled="stView.data.status !== 'counting'"
                placeholder="可选"
              />
            </template>
          </el-table-column>
          <el-table-column label="操作" width="80" align="center">
            <template #default="{ row }">
              <el-button
                v-if="stView.data.status === 'counting'"
                link
                type="primary"
                :loading="row.saving"
                :disabled="!canStocktake"
                @click="saveStLine(row)"
              >保存</el-button>
              <span v-else class="pf-muted">{{ row.savedActual ?? '—' }}</span>
            </template>
          </el-table-column>
        </el-table>
        <div v-if="stView.data.status === 'counting'" class="hint-line">
          逐行保存实盘数量；存在差异必须选择差异原因分类。全部录入完成后点击【提交盘点】进入店长审批
        </div>
      </template>
      <template #footer>
        <el-button @click="stView.visible = false">关闭</el-button>
        <el-button
          v-if="stView.data?.status === 'counting'"
          type="primary"
          :loading="stSubmitting"
          :disabled="!canStocktake"
          @click="submitSt"
        >提交盘点</el-button>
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
import { useUserStore } from '@/stores/user'
import { useStoreStore } from '@/stores/store'
import { usePerm } from '@/utils/perm'
import { dictOptions } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import {
  createStocktake,
  createTransfer,
  getStocktake,
  getTransfer,
  inboundTransfer,
  listBatches,
  listInternalSettlements,
  listStocktakes,
  listStocks,
  listStockTxns,
  listTransfers,
  listTransferWarehouses,
  outboundTransfer,
  signInternalSettlement,
  submitStocktake,
  submitTransfer,
  updateStocktakeItem,
} from '@/api/inventory'
import { listWarehouses } from '@/api/master'
import { submitStockAdjust } from '@/api/card'
import type {
  BatchDto,
  InternalSettlementDto,
  PartRow,
  StockListRow,
  StockTransferDto,
  StockTxnRow,
  StocktakeDto,
  WarehouseRow,
  WarehouseStoreOption,
} from '@/api/types'

const user = useUserStore()
const storeStore = useStoreStore()
const { can } = usePerm()
const canAdjust = computed(() => can('stock:adjust'))
const canTransfer = computed(() => can('stock:transfer'))
const canStocktake = computed(() => can('stock:stocktake'))
const canSign = computed(() => can('stock:transfer') || can('settle:create') || can('settle:pay'))
const tab = ref('stock')
const warehouses = ref<WarehouseRow[]>([])
const transferWhs = ref<WarehouseStoreOption[]>([])
const txnTypeOptions = dictOptions('stockTxnType')
const transferNatureOptions = dictOptions('transferNature')
const stocktakeTypeOptions = dictOptions('stocktakeType')
const stocktakeReasonOptions = dictOptions('stocktakeReason')

function storeLabel(id: number): string {
  return storeStore.list.find((s) => s.id === id)?.name ?? `门店${id}`
}

const stock = reactive({
  warehouseId: null as number | null,
  kw: '',
  onlyInStock: true,
  rows: [] as StockListRow[],
  total: 0,
  page: 1,
  size: 20,
  loading: false,
})

const txn = reactive({
  warehouseId: null as number | null,
  txnType: '',
  range: null as [string, string] | null,
  kw: '',
  rows: [] as StockTxnRow[],
  total: 0,
  page: 1,
  size: 20,
  loading: false,
})

const stockCols: PfColumn[] = [
  { prop: 'partNo', label: '配件编码', width: 120, fixed: 'left' },
  { prop: 'name', label: '名称', minWidth: 160 },
  { prop: 'brand', label: '品牌', width: 100 },
  { prop: 'spec', label: '规格', width: 110 },
  { prop: 'unit', label: '单位', width: 70, align: 'center' },
  { prop: 'warehouseName', label: '仓库', width: 120 },
  { prop: 'qty', label: '现存量', width: 90, align: 'right' },
  { prop: 'lockedQty', label: '锁定量', width: 90, align: 'right' },
  { prop: 'available', label: '可用量', width: 90, align: 'right' },
  { prop: 'inTransitQty', label: '在途量', width: 90, align: 'right' },
  { prop: 'costAmount', label: '成本金额', width: 110, align: 'right' },
  { prop: 'avgCost', label: '均价', width: 100, align: 'right' },
  { prop: 'actions', label: '操作', width: 80, align: 'center', required: true },
]

const txnCols: PfColumn[] = [
  { prop: 'createdAt', label: '时间', width: 140, fixed: 'left' },
  { prop: 'txnType', label: '类型', width: 110 },
  { prop: 'partNo', label: '配件编码', width: 120 },
  { prop: 'partName', label: '配件名称', minWidth: 150 },
  { prop: 'warehouseName', label: '仓库', width: 110 },
  { prop: 'qtyChange', label: '数量', width: 90, align: 'right' },
  { prop: 'costPrice', label: '成本单价', width: 100, align: 'right' },
  { prop: 'costAmount', label: '成本金额', width: 110, align: 'right' },
  { prop: 'serialNo', label: '序列号', width: 130 },
  { prop: 'operatorName', label: '操作人', width: 90 },
  { prop: 'remark', label: '备注', minWidth: 160 },
]

async function loadStock(reset?: number) {
  if (reset) stock.page = reset
  stock.loading = true
  try {
    const r = await listStocks({
      warehouseId: stock.warehouseId ?? undefined,
      keyword: stock.kw || undefined,
      onlyInStock: stock.onlyInStock,
      page: stock.page,
      size: stock.size,
    })
    stock.rows = r.rows
    stock.total = r.total
  } finally {
    stock.loading = false
  }
}

async function loadTxn(reset?: number) {
  if (reset) txn.page = reset
  txn.loading = true
  try {
    const r = await listStockTxns({
      warehouseId: txn.warehouseId ?? undefined,
      txnType: txn.txnType || undefined,
      keyword: txn.kw || undefined,
      from: txn.range?.[0],
      to: txn.range?.[1],
      page: txn.page,
      size: txn.size,
    })
    txn.rows = r.rows
    txn.total = r.total
  } finally {
    txn.loading = false
  }
}

// ===== 批次 =====
const batch = reactive({
  warehouseId: null as number | null,
  part: null as PartRow | null,
  rows: [] as BatchDto[],
  loading: false,
})

function defaultWarehouseId(): number | null {
  return (
    warehouses.value.find((w) => w.isDefault)?.id ??
    warehouses.value[0]?.id ??
    null
  )
}

async function loadBatches() {
  batch.loading = true
  try {
    if (!batch.warehouseId) {
      batch.rows = []
      return
    }
    batch.rows = await listBatches({
      warehouseId: batch.warehouseId,
      partId: batch.part?.id,
    })
  } finally {
    batch.loading = false
  }
}

function clearBatchPart() {
  batch.part = null
  loadBatches()
}

// ===== 调拨 =====
const transfers = ref<StockTransferDto[]>([])
const trLoading = ref(false)

function transferAmount(t: StockTransferDto): number {
  return (t.items ?? []).reduce((sum, i) => sum + Number(i.amount), 0)
}

async function loadTransfers() {
  trLoading.value = true
  try {
    transfers.value = await listTransfers()
  } finally {
    trLoading.value = false
  }
}

interface TrLine {
  part: PartRow | null
  qty: number
  batchNo: string
}
const trCreate = reactive({
  visible: false,
  saving: false,
  fromWarehouseId: null as number | null,
  toWarehouseId: null as number | null,
  nature: 'internal',
  remark: '',
  items: [] as TrLine[],
})

function addTrLine() {
  trCreate.items.push({ part: null, qty: 1, batchNo: '' })
}

function openTrCreate() {
  trCreate.fromWarehouseId = defaultWarehouseId()
  trCreate.toWarehouseId = null
  trCreate.nature = 'internal'
  trCreate.remark = ''
  trCreate.items = []
  addTrLine()
  trCreate.visible = true
}

async function submitTrCreate() {
  if (!trCreate.fromWarehouseId) {
    ElMessage.warning('请选择调出仓')
    return
  }
  if (!trCreate.toWarehouseId) {
    ElMessage.warning('请选择调入仓')
    return
  }
  if (trCreate.fromWarehouseId === trCreate.toWarehouseId) {
    ElMessage.warning('调出仓与调入仓不能相同')
    return
  }
  const items = trCreate.items.filter((i) => i.part && Number(i.qty) > 0)
  if (!items.length) {
    ElMessage.warning('请至少添加一条有效明细')
    return
  }
  trCreate.saving = true
  try {
    const t = await createTransfer({
      fromWarehouseId: trCreate.fromWarehouseId,
      toWarehouseId: trCreate.toWarehouseId,
      nature: trCreate.nature,
      remark: trCreate.remark.trim() || null,
      operatorId: user.currentId,
      items: items.map((i) => ({
        partId: i.part!.id,
        qty: Number(i.qty),
        batchNo: i.batchNo.trim() || null,
      })),
    })
    trCreate.visible = false
    ElMessage.success(`调拨单已创建：${t.transferNo}（草稿）`)
    loadTransfers()
  } finally {
    trCreate.saving = false
  }
}

const trView = reactive({ visible: false, data: null as StockTransferDto | null })

function openTrDetail(row: StockTransferDto) {
  trView.data = row
  trView.visible = true
}

async function afterTransferChange(t: StockTransferDto) {
  loadTransfers()
  if (trView.visible && trView.data?.id === t.id) trView.data = await getTransfer(t.id)
  loadStock()
  if (tab.value === 'internal') loadInternal()
}

async function doSubmitTransfer(t: StockTransferDto) {
  try {
    await ElMessageBox.confirm(`确认提交调拨单 ${t.transferNo} 审批？`, '提交审批', { type: 'warning' })
  } catch {
    return
  }
  await submitTransfer(t.id, { operatorId: user.currentId, reason: '库存调拨' })
  ElMessage.success('调拨单已提交店长审批')
  await afterTransferChange(t)
}

async function doOutbound(t: StockTransferDto) {
  try {
    await ElMessageBox.confirm(
      `确认调拨出库 ${t.transferNo}？将从调出仓扣减库存并转入在途虚拟仓。`,
      '调拨出库',
      { type: 'warning' },
    )
  } catch {
    return
  }
  await outboundTransfer(t.id, { operatorId: user.currentId })
  ElMessage.success('调拨出库完成，货物进入在途仓')
  await afterTransferChange(t)
}

async function doInbound(t: StockTransferDto) {
  try {
    await ElMessageBox.confirm(
      `确认调拨入库 ${t.transferNo}？将从在途仓转入调入仓（跨门店自动生成内部结算单）。`,
      '调拨入库',
      { type: 'warning' },
    )
  } catch {
    return
  }
  await inboundTransfer(t.id, { operatorId: user.currentId })
  ElMessage.success('调拨入库完成')
  await afterTransferChange(t)
}

// ===== 盘点 =====
const stocktakes = ref<StocktakeDto[]>([])
const stLoading = ref(false)
const stSubmitting = ref(false)

async function loadStocktakes() {
  stLoading.value = true
  try {
    stocktakes.value = await listStocktakes()
  } finally {
    stLoading.value = false
  }
}

const stCreate = reactive({
  visible: false,
  saving: false,
  type: 'full',
  warehouseId: null as number | null,
  remark: '',
  parts: [] as (PartRow | null)[],
})

function openStCreate() {
  stCreate.type = 'full'
  stCreate.warehouseId = defaultWarehouseId()
  stCreate.remark = ''
  stCreate.parts = []
  stCreate.visible = true
}

function pickPart(p: PartRow | PartRow[] | null): PartRow | null {
  return Array.isArray(p) ? p[0] ?? null : p
}

function setStPart(index: number, part: PartRow | null) {
  stCreate.parts[index] = part
}

async function submitStCreate() {
  if (!stCreate.warehouseId) {
    ElMessage.warning('请选择盘点仓库')
    return
  }
  let partIds: number[] | null = null
  if (stCreate.type !== 'full') {
    partIds = stCreate.parts.filter((p): p is PartRow => !!p).map((p) => p.id)
    if (!partIds.length) {
      ElMessage.warning('抽盘/循环盘点需指定至少一个配件')
      return
    }
  }
  stCreate.saving = true
  try {
    const st = await createStocktake({
      type: stCreate.type,
      warehouseId: stCreate.warehouseId,
      remark: stCreate.remark.trim() || null,
      partIds,
      operatorId: user.currentId,
    })
    stCreate.visible = false
    ElMessage.success(`盘点单已创建：${st.stocktakeNo}，仓库已冻结`)
    loadStocktakes()
    // 直接打开录入弹窗
    await openStView(st)
  } finally {
    stCreate.saving = false
  }
}

interface StEditRow {
  id: number
  partId: number
  partNo: string
  partName: string
  bookQty: number
  actualQty: number | undefined
  savedActual: number | null
  diffQty: number
  reasonCategory: string
  reason: string
  costPrice: number
  saving: boolean
}

const stView = reactive({
  visible: false,
  data: null as StocktakeDto | null,
  lines: [] as StEditRow[],
})

function lineDiff(line: StEditRow): number {
  if (line.actualQty === undefined || line.actualQty === null) return 0
  const diff = Number(line.actualQty) - Number(line.bookQty)
  return Math.round(diff * 10000) / 10000
}

function applyStData(dto: StocktakeDto) {
  stView.data = dto
  stView.lines = dto.items.map((i) => ({
    id: i.id,
    partId: i.partId,
    partNo: i.partNo,
    partName: i.partName,
    bookQty: Number(i.bookQty),
    actualQty: i.actualQty === null || i.actualQty === undefined ? undefined : Number(i.actualQty),
    savedActual: i.actualQty === null || i.actualQty === undefined ? null : Number(i.actualQty),
    diffQty: Number(i.diffQty),
    reasonCategory: i.reasonCategory ?? '',
    reason: i.reason ?? '',
    costPrice: Number(i.costPrice),
    saving: false,
  }))
}

async function openStView(row: StocktakeDto) {
  const dto = await getStocktake(row.id)
  applyStData(dto)
  stView.visible = true
}

async function saveStLine(line: StEditRow) {
  if (!stView.data) return
  if (line.actualQty === undefined || line.actualQty === null) {
    ElMessage.warning('请输入实盘数量')
    return
  }
  const diff = lineDiff(line)
  if (diff !== 0 && !line.reasonCategory) {
    ElMessage.warning('存在盘点差异必须选择差异原因分类')
    return
  }
  line.saving = true
  try {
    const dto = await updateStocktakeItem(stView.data.id, line.id, {
      actualQty: Number(line.actualQty),
      reasonCategory: diff !== 0 ? line.reasonCategory : null,
      reason: line.reason.trim() || null,
    })
    applyStData(dto)
    ElMessage.success('实盘数量已保存')
  } finally {
    line.saving = false
  }
}

async function submitSt() {
  if (!stView.data) return
  try {
    await ElMessageBox.confirm(
      '提交盘点后：无差异直接完成并解冻仓库；存在差异将进入店长审批，审批通过后生成盘盈/盘亏流水并解冻仓库。',
      '提交盘点',
      { type: 'warning' },
    )
  } catch {
    return
  }
  stSubmitting.value = true
  try {
    const dto = await submitStocktake(stView.data.id, { operatorId: user.currentId })
    applyStData(dto)
    if (dto.status === 'approved') ElMessage.success('盘点完成，仓库已解冻')
    else ElMessage.success(`盘点差异已提交审批（审批单 #${dto.approvalId ?? ''}）`)
    loadStocktakes()
    loadStock()
  } finally {
    stSubmitting.value = false
  }
}

// ===== 内部结算 =====
const internalList = ref<InternalSettlementDto[]>([])
const isLoading = ref(false)

async function loadInternal() {
  isLoading.value = true
  try {
    internalList.value = await listInternalSettlements()
  } finally {
    isLoading.value = false
  }
}

async function doSignInternal(row: InternalSettlementDto) {
  try {
    await ElMessageBox.confirm(
      `确认代表【${storeLabel(storeStore.currentId)}】在内部结算单 ${row.settleNo} 上签字？`,
      '内部结算签字',
      { type: 'warning' },
    )
  } catch {
    return
  }
  await signInternalSettlement(row.id)
  ElMessage.success('签字成功，双签后内部结算单自动生效')
  loadInternal()
}

function onTabChange(name: string) {
  if (name === 'txn') loadTxn()
  else if (name === 'batches') {
    if (!batch.warehouseId) batch.warehouseId = defaultWarehouseId()
    loadBatches()
  } else if (name === 'transfers') loadTransfers()
  else if (name === 'stocktakes') loadStocktakes()
  else if (name === 'internal') loadInternal()
}

// ===== 库存调整 =====
const adjust = reactive({
  visible: false,
  saving: false,
  partId: 0,
  partNo: '',
  warehouseId: null as number | null,
  warehouseName: '',
  oldQty: 0,
  newQty: 0,
  reason: '',
})

async function openAdjust(row: StockListRow) {
  adjust.partId = row.partId
  adjust.partNo = `${row.partNo} ${row.name}`
  adjust.warehouseId = row.warehouseId
  adjust.warehouseName = row.warehouseName
  adjust.oldQty = Number(row.qty)
  adjust.newQty = Number(row.qty)
  adjust.reason = ''
  adjust.visible = true
}

async function submitAdjust() {
  if (adjust.newQty === adjust.oldQty) {
    ElMessage.warning('目标数量与当前一致，无需调整')
    return
  }
  if (!adjust.reason.trim()) {
    ElMessage.warning('调整原因必填')
    return
  }
  adjust.saving = true
  try {
    const r = await submitStockAdjust({
      partId: adjust.partId,
      warehouseId: adjust.warehouseId,
      newQty: adjust.newQty,
      reason: adjust.reason.trim(),
      operatorId: user.currentId,
    })
    adjust.visible = false
    ElMessage.success(`调整申请已提交（${r.summary}）`)
  } finally {
    adjust.saving = false
  }
}

watch([() => stock.page, () => stock.size], () => loadStock())
watch([() => txn.page, () => txn.size], () => loadTxn())

onMounted(async () => {
  warehouses.value = await listWarehouses()
  batch.warehouseId = defaultWarehouseId()
  loadStock()
  const [whs] = await Promise.all([listTransferWarehouses()])
  transferWhs.value = whs
})
</script>

<style scoped>
.zero {
  color: #f56c6c;
}

.in {
  color: #67c23a;
}

.out {
  color: #f56c6c;
}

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

.hint-line {
  margin-top: 8px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
</style>
