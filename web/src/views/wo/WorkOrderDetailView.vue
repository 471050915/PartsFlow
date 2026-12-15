<template>
  <div class="pf-page" v-loading="loading">
    <div v-if="detail" class="pf-card">
      <div class="detail-head">
        <div class="head-left">
          <span class="wo-no">{{ detail.woNo }}</span>
          <StatusTag kind="wo" :value="detail.status" />
          <StatusTag kind="woType" :value="detail.woType" />
          <el-tag v-if="detail.suspendReason" type="warning" size="small" effect="plain">
            {{ detail.suspendReason }}
          </el-tag>
          <el-tag v-if="detail.reworkFlag" type="danger" size="small" effect="dark">返工单</el-tag>
          <el-tag
            v-if="detail.parentWoId"
            type="info"
            size="small"
            effect="plain"
            class="clickable"
            @click="$router.push(`/work-orders/${detail.parentWoId}`)"
          >
            原工单 #{{ detail.parentWoId }}
          </el-tag>
          <el-tag
            v-if="detail.quotationId"
            type="primary"
            size="small"
            effect="plain"
            class="clickable"
            @click="$router.push(`/quotations/${detail.quotationId}`)"
          >
            报价单 #{{ detail.quotationId }}
          </el-tag>
          <el-tag v-if="detail.voidReason" type="danger" size="small" effect="plain">
            作废：{{ detail.voidReason }}
          </el-tag>
        </div>
        <div class="head-actions">
          <el-button icon="Back" @click="$router.push('/work-orders')">返回列表</el-button>
          <el-button v-if="can('wo:inspect')" icon="DocumentChecked" @click="openInspection">环检录入</el-button>
          <el-button v-if="can('wo:inspect')" icon="EditPen" @click="openPoa">委托书签署</el-button>
          <el-button v-if="can('wo:qc')" icon="Finished" @click="openQc">录入质检</el-button>
          <el-button
            v-if="can('wo:void') && detail.status !== 'closed' && detail.status !== 'cancelled'"
            type="danger"
            plain
            icon="CircleClose"
            @click="openVoid"
          >
            作废工单
          </el-button>
          <el-button v-if="can('wo:item:add')" icon="Plus" @click="openItemDialog('add')">添加明细</el-button>
          <el-button v-if="can('wo:addon')" icon="CirclePlus" @click="openItemDialog('addon')">增项</el-button>
          <el-button v-if="can('wo:discount')" icon="PriceTag" @click="openDiscount">整单优惠</el-button>
          <el-button
            v-if="detail.woType === 'insurance' && can('insurance:manage')"
            icon="EditPen"
            @click="openClaimDialog"
          >
            立案 / 定损
          </el-button>
          <el-button
            v-if="detail.status === 'settling' && !detail.settlementId && can('settle:create')"
            type="primary"
            icon="Money"
            :loading="creatingSettlement"
            @click="createSettlement"
          >
            生成结算单
          </el-button>
          <el-button
            v-if="detail.settlementId && has('settle:view')"
            type="success"
            icon="View"
            @click="$router.push(`/settlements/${detail.settlementId}`)"
          >
            查看结算单
          </el-button>
          <el-dropdown v-if="manualTransitions.length" trigger="click" @command="onTransition">
            <el-button type="primary">
              状态流转<el-icon class="el-icon--right"><ArrowDown /></el-icon>
            </el-button>
            <template #dropdown>
              <el-dropdown-menu>
                <el-dropdown-item
                  v-for="to in manualTransitions"
                  :key="to"
                  :command="to"
                  :divided="to === 'cancelled'"
                  :style="to === 'cancelled' ? 'color:#f56c6c' : ''"
                >
                  {{ woTransitions[to] ?? to }}
                </el-dropdown-item>
              </el-dropdown-menu>
            </template>
          </el-dropdown>
        </div>
      </div>

      <div class="meta-strip">
        <div class="meta-item"><span class="label">客户</span>{{ detail.customerName }}<span class="pf-muted">（{{ detail.customerPhone }}）</span></div>
        <div class="meta-item"><span class="label">车辆</span>{{ detail.plateNo }} {{ [detail.brand, detail.series].filter(Boolean).join(' ') }}</div>
        <div class="meta-item"><span class="label">VIN</span>{{ detail.vin || '—' }}</div>
        <div class="meta-item"><span class="label">进厂里程</span>{{ detail.intakeMileage ?? '—' }} km</div>
        <div class="meta-item"><span class="label">接车时间</span>{{ fmtDateTime(detail.createdAt) }}</div>
        <div class="meta-item"><span class="label">故障描述</span><span class="fault">{{ detail.faultDesc || '—' }}</span></div>
      </div>

      <el-descriptions :column="7" border size="small" class="amount-strip">
        <el-descriptions-item label="配件"><AmountText :value="detail.partsAmount" /></el-descriptions-item>
        <el-descriptions-item label="工时"><AmountText :value="detail.laborAmount" /></el-descriptions-item>
        <el-descriptions-item label="辅料"><AmountText :value="detail.auxAmount" /></el-descriptions-item>
        <el-descriptions-item label="管理费">
          <AmountText :value="detail.manageAmount" />
          <span v-if="detail.manageFeeRate > 10" class="over-cap">({{ detail.manageFeeRate }}%)</span>
        </el-descriptions-item>
        <el-descriptions-item label="其他"><AmountText :value="detail.otherAmount" /></el-descriptions-item>
        <el-descriptions-item label="整单优惠">
          <span class="discount">-<AmountText :value="detail.discountAmount" prefix="" /></span>
        </el-descriptions-item>
        <el-descriptions-item label="应收合计">
          <span class="total"><AmountText :value="detail.totalAmount" /></span>
        </el-descriptions-item>
      </el-descriptions>

      <el-descriptions
        v-if="detail.woType === 'insurance'"
        :column="7"
        border
        size="small"
        class="insurance-strip"
      >
        <el-descriptions-item label="保险公司">
          {{ detail.insurerName || '未立案' }}
        </el-descriptions-item>
        <el-descriptions-item label="报案号">{{ detail.claimNo || '—' }}</el-descriptions-item>
        <el-descriptions-item label="定损金额">
          <AmountText v-if="detail.lossAssessAmount != null" :value="detail.lossAssessAmount" />
          <span v-else class="pf-muted">未定损</span>
        </el-descriptions-item>
        <el-descriptions-item label="误差率">
          <el-tag
            v-if="detail.lossVarianceRate != null"
            :type="Math.abs(detail.lossVarianceRate) > 3 ? 'danger' : 'success'"
            size="small"
            effect="plain"
          >
            {{ Number(detail.lossVarianceRate) > 0 ? '+' : '' }}{{ detail.lossVarianceRate }}%
          </el-tag>
          <span v-else class="pf-muted">—</span>
        </el-descriptions-item>
        <el-descriptions-item label="差异承担">
          <StatusTag v-if="detail.lossOverBearer" kind="lossOverBearer" :value="detail.lossOverBearer" />
          <span v-else class="pf-muted">—</span>
        </el-descriptions-item>
        <el-descriptions-item label="旧件残值">
          <template v-if="detail.salvageAmount != null">
            <AmountText :value="detail.salvageAmount" />
            <span v-if="detail.salvageNote" class="pf-muted">（{{ detail.salvageNote }}）</span>
          </template>
          <span v-else class="pf-muted">未登记</span>
        </el-descriptions-item>
        <el-descriptions-item label="定损提示">
          <span class="pf-muted">报价与定损误差 ±3% 须登记差异承担</span>
        </el-descriptions-item>
      </el-descriptions>

      <div class="card-title">维修项目</div>
      <el-table :data="detail.items" border stripe size="small">
        <el-table-column type="index" label="#" width="46" align="center" />
        <el-table-column label="类型" width="80">
          <template #default="{ row }"><StatusTag kind="itemType" :value="row.itemType" /></template>
        </el-table-column>
        <el-table-column prop="itemName" label="项目 / 配件" min-width="160" />
        <el-table-column prop="qualityGrade" label="质级" width="70" />
        <el-table-column prop="qty" label="数量" width="80" align="right" />
        <el-table-column label="单价" width="100" align="right">
          <template #default="{ row }"><AmountText :value="row.unitPrice" /></template>
        </el-table-column>
        <el-table-column label="折扣率" width="80" align="right">
          <template #default="{ row }">{{ Number(row.discountRate) }}%</template>
        </el-table-column>
        <el-table-column label="金额" width="110" align="right">
          <template #default="{ row }"><AmountText :value="row.lineAmount" /></template>
        </el-table-column>
        <el-table-column label="来源" width="80">
          <template #default="{ row }"><StatusTag kind="itemSource" :value="row.itemSource" /></template>
        </el-table-column>
        <el-table-column label="确认" width="90">
          <template #default="{ row }"><StatusTag kind="confirmStatus" :value="row.confirmStatus" /></template>
        </el-table-column>
        <el-table-column label="操作" width="150" fixed="right">
          <template #default="{ row }">
            <el-button
              v-if="row.itemType === 'part' && row.status !== 'cancelled' && can('stock:issue')"
              link
              type="primary"
              @click="openIssue(row)"
            >
              领料
            </el-button>
            <el-button
              v-if="row.confirmStatus === 'pending' && can('wo:item:add')"
              link
              type="warning"
              @click="openConfirmAddOn(row)"
            >
              确认增项
            </el-button>
          </template>
        </el-table-column>
      </el-table>

      <div class="card-title" style="margin-top: 18px">环检与委托书</div>
      <div class="inspect-head">
        <el-tag :type="detail.inspectionCompleted ? 'success' : 'warning'" size="small">
          环检{{ detail.inspectionCompleted ? '已完成' : '未完成' }}
        </el-tag>
        <el-tag :type="detail.poaSigned ? 'success' : 'danger'" size="small">
          委托书{{ detail.poaSigned ? '已签署' : '未签署' }}
        </el-tag>
        <span class="pf-muted">未完成环检并签署委托书，不得进入报价</span>
      </div>
      <template v-if="inspection">
        <el-descriptions :column="4" border size="small" class="inspect-strip">
          <el-descriptions-item label="油量">{{ inspection.fuelLevel || '—' }}</el-descriptions-item>
          <el-descriptions-item label="环检照片">{{ inspection.photoCount }} 张</el-descriptions-item>
          <el-descriptions-item label="损伤特写">{{ inspection.damageCloseupCount }} 张</el-descriptions-item>
          <el-descriptions-item label="委托书签署">
            <template v-if="inspection.poaSigned">
              {{ dictLookup('poaSignType', inspection.poaSignType).label }} · {{ inspection.poaSigner }} ·
              {{ fmtDateTime(inspection.poaSignedAt) }}
            </template>
            <span v-else class="pf-muted">未签署</span>
          </el-descriptions-item>
          <el-descriptions-item label="客户诉求原话" :span="4">
            {{ inspection.customerStatement || '—' }}
          </el-descriptions-item>
          <el-descriptions-item label="随车物品" :span="4">
            {{ inspection.belongingsJson || '—' }}
          </el-descriptions-item>
        </el-descriptions>
        <div class="inspect-dims">
          <div v-for="dim in inspectionDims" :key="dim.key" class="inspect-dim">
            <div class="dim-title">{{ dim.label }}</div>
            <div v-if="dim.items.length" class="dim-items">
              <div v-for="(it, i) in dim.items" :key="i" class="dim-item">
                <span class="dim-name">{{ it.item || `项${i + 1}` }}</span>
                <StatusTag kind="inspectionItemStatus" :value="it.status" />
                <span v-if="it.note" class="pf-muted">{{ it.note }}</span>
              </div>
            </div>
            <span v-else class="pf-muted">未录入</span>
          </div>
        </div>
      </template>
      <div v-else class="pf-muted">尚未录入环检记录</div>

      <div class="card-title" style="margin-top: 18px">三级质检</div>
      <el-table :data="detail.qcRecords ?? []" border stripe size="small" empty-text="暂无质检记录">
        <el-table-column label="#" type="index" width="46" align="center" />
        <el-table-column label="质检类型" width="100">
          <template #default="{ row }"><StatusTag kind="qcType" :value="row.checkType" /></template>
        </el-table-column>
        <el-table-column label="结果" width="90">
          <template #default="{ row }"><StatusTag kind="qcResult" :value="row.result" /></template>
        </el-table-column>
        <el-table-column label="检查人" width="120">
          <template #default="{ row }">{{ userName(row.checkerId) }}</template>
        </el-table-column>
        <el-table-column label="路试" width="70">
          <template #default="{ row }">{{ row.roadTest ? '是' : '否' }}</template>
        </el-table-column>
        <el-table-column prop="failReason" label="不合格原因" min-width="160">
          <template #default="{ row }">{{ row.failReason || '—' }}</template>
        </el-table-column>
        <el-table-column label="时间" width="160">
          <template #default="{ row }">{{ fmtDateTime(row.createdAt) }}</template>
        </el-table-column>
      </el-table>

      <div class="card-title" style="margin-top: 18px">状态记录</div>
      <el-timeline class="timeline">
        <el-timeline-item
          v-for="(log, idx) in reversedLogs"
          :key="idx"
          :timestamp="fmtDateTime(log.createdAt)"
          placement="top"
        >
          <span class="log-action">{{ actionLabel(log.action) }}</span>
          <span class="pf-muted" style="margin-left: 8px">
            {{ log.fromStatus ? dictLookup('wo', log.fromStatus).label + ' → ' : '' }}{{ dictLookup('wo', log.toStatus).label }}
            · 操作人 #{{ log.operatorId }}
          </span>
          <div v-if="log.remark" class="pf-muted">{{ log.remark }}</div>
        </el-timeline-item>
      </el-timeline>
    </div>

    <!-- 明细弹窗 -->
    <el-dialog v-model="itemDialog.visible" :title="itemDialog.mode === 'addon' ? '增项（需客户确认）' : '添加明细'" width="620px">
      <el-form label-width="90px">
        <el-form-item label="明细类型" required>
          <el-select v-model="itemDialog.form.itemType" style="width: 160px" @change="onItemTypeChange">
            <el-option label="配件" value="part" />
            <el-option label="工时" value="labor" />
            <el-option label="辅料" value="aux_material" />
            <el-option label="管理费" value="manage_fee" />
            <el-option label="其他" value="other" />
            <el-option label="外委" value="outsource" />
          </el-select>
        </el-form-item>
        <el-form-item v-if="itemDialog.form.itemType === 'part'" label="选择配件">
          <PartPicker v-model="itemDialog.part" @change="onPartPicked" />
        </el-form-item>
        <el-form-item label="名称" required>
          <el-input v-model="itemDialog.form.itemName" placeholder="项目名称" />
        </el-form-item>
        <el-form-item label="数量" required>
          <el-input-number v-model="itemDialog.form.qty" :min="0.01" :precision="2" style="width: 140px" />
        </el-form-item>
        <el-form-item label="单价" required>
          <el-input-number v-model="itemDialog.form.unitPrice" :min="0" :precision="2" style="width: 140px" />
        </el-form-item>
        <el-form-item v-if="itemDialog.mode === 'add'" label="折扣率">
          <el-input-number v-model="itemDialog.form.discountRate" :min="1" :max="100" style="width: 140px" />
          <span class="pf-muted" style="margin-left: 6px">%</span>
        </el-form-item>
        <el-form-item v-if="itemDialog.form.itemType === 'labor'" label="技师">
          <el-select v-model="itemDialog.form.techId" clearable placeholder="未指派" style="width: 160px">
            <el-option v-for="u in techUsers" :key="u.id" :label="u.realName" :value="u.id" />
          </el-select>
        </el-form-item>
        <el-alert
          v-if="itemDialog.mode === 'addon'"
          type="warning"
          :closable="false"
          show-icon
          title="增项将挂起工单，待客户确认（留存签字/微信/照片证据）后才能继续施工"
        />
      </el-form>
      <template #footer>
        <el-button @click="itemDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="itemDialog.submitting" @click="submitItem">保存</el-button>
      </template>
    </el-dialog>

    <!-- 增项确认 -->
    <el-dialog v-model="confirmDialog.visible" title="增项客户确认" width="480px">
      <el-form label-width="80px">
        <el-form-item label="证据" required>
          <el-input
            v-model="confirmDialog.evidence"
            type="textarea"
            :rows="3"
            placeholder="签字单编号 / 微信聊天截图编号 / 照片编号"
          />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="confirmDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="confirmDialog.submitting" @click="submitConfirmAddOn">确认</el-button>
      </template>
    </el-dialog>

    <!-- 领料 -->
    <el-dialog v-model="issueDialog.visible" title="领料出库" width="460px">
      <el-form label-width="90px">
        <el-form-item label="配件">{{ issueDialog.itemName }}</el-form-item>
        <el-form-item label="领料数量" required>
          <el-input-number v-model="issueDialog.qty" :min="0.01" :precision="2" style="width: 140px" />
        </el-form-item>
        <el-form-item label="序列号">
          <el-input v-model="issueDialog.serialNo" placeholder="序列号件（轮胎/电瓶）必填" />
        </el-form-item>
        <el-alert type="info" :closable="false" show-icon title="从默认仓出库，按移动加权均价计成本；需要库管权限（stock:issue）" />
      </el-form>
      <template #footer>
        <el-button @click="issueDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="issueDialog.submitting" @click="submitIssue">出库</el-button>
      </template>
    </el-dialog>

    <!-- 状态流转 -->
    <el-dialog v-model="transitionDialog.visible" :title="`流转：${woTransitions[transitionDialog.to] ?? transitionDialog.to}`" width="440px">
      <el-input v-model="transitionDialog.remark" type="textarea" :rows="3" placeholder="备注（可选；取消工单建议填写原因）" />
      <template #footer>
        <el-button @click="transitionDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="transitionDialog.submitting" @click="submitTransition">确认</el-button>
      </template>
    </el-dialog>

    <!-- 整单优惠 -->
    <el-dialog v-model="discountDialog.visible" title="整单优惠" width="460px">
      <el-form label-width="90px">
        <el-form-item label="优惠金额" required>
          <el-input-number v-model="discountDialog.amount" :min="0.01" :precision="2" style="width: 150px" />
        </el-form-item>
        <el-form-item label="原因" required>
          <el-input v-model="discountDialog.reason" type="textarea" :rows="2" placeholder="优惠原因（必填，超限将进入店长审批）" />
        </el-form-item>
        <el-alert
          type="info"
          :closable="false"
          show-icon
          :title="`应收 ¥${detail?.grossAmount ?? 0}，10% 上限 ¥${capAmount}；未超限直接生效`"
        />
      </el-form>
      <template #footer>
        <el-button @click="discountDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="discountDialog.submitting" @click="submitDiscount">提交</el-button>
      </template>
    </el-dialog>

    <!-- 理赔立案 / 定损登记 -->
    <el-dialog v-model="claimDialog.visible" title="理赔立案 / 定损登记" width="560px">
      <el-form label-width="100px">
        <el-form-item label="保险公司" required>
          <el-select v-model="claimDialog.form.insurerId" filterable placeholder="选择承保公司" style="width: 100%">
            <el-option v-for="o in insurers" :key="o.id" :label="o.name" :value="o.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="报案号" required>
          <el-input v-model="claimDialog.form.claimNo" placeholder="保司报案号" />
        </el-form-item>
        <el-form-item label="定损金额">
          <el-input-number v-model="claimDialog.form.lossAssessAmount" :min="0.01" :precision="2" style="width: 180px" />
          <span class="pf-muted" style="margin-left: 8px">保司核定的维修金额；工单状态将进入「已定损」</span>
        </el-form-item>
        <el-form-item label="差异承担">
          <el-select v-model="claimDialog.form.lossOverBearer" clearable placeholder="误差超 3% 时必选" style="width: 220px">
            <el-option label="门店承担" value="store" />
            <el-option label="客户承担" value="customer" />
            <el-option label="向保司补充定损" value="supplement" />
          </el-select>
        </el-form-item>
        <el-form-item label="旧件残值">
          <el-input-number v-model="claimDialog.form.salvageAmount" :min="0" :precision="2" style="width: 180px" />
        </el-form-item>
        <el-form-item label="残值去向">
          <el-input v-model="claimDialog.form.salvageNote" placeholder="超 100 元必须填写（车主收回 / 门店处置）" />
        </el-form-item>
        <el-alert
          type="warning"
          :closable="false"
          show-icon
          title="报价与定损误差超过 ±3% 时必须登记差异承担；否则结算会被拦截"
        />
      </el-form>
      <template #footer>
        <el-button @click="claimDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="claimDialog.submitting" @click="submitClaim">保存</el-button>
      </template>
    </el-dialog>

    <!-- 理赔工单生成结算单（免赔额） -->
    <el-dialog v-model="deductibleDialog.visible" title="理赔直赔结算" width="520px">
      <el-form label-width="110px">
        <el-form-item label="维修总金额">
          <AmountText :value="detail?.totalAmount ?? null" />
        </el-form-item>
        <el-form-item label="车主免赔额">
          <el-input-number v-model="deductibleDialog.amount" :min="0" :precision="2" :max="detail?.totalAmount ?? 0" style="width: 180px" />
          <span class="pf-muted" style="margin-left: 8px">由车主现场支付，其余记保司应收</span>
        </el-form-item>
        <el-alert
          type="info"
          :closable="false"
          show-icon
          title="直赔口径：结算单客户记保险公司；先收车主免赔额，再对余额挂账（不占保司信用额度）"
        />
      </el-form>
      <template #footer>
        <el-button @click="deductibleDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="creatingSettlement" @click="confirmDeductibleSettlement">生成结算单</el-button>
      </template>
    </el-dialog>

    <!-- 环检录入 -->
    <el-dialog v-model="inspectionDialog.visible" title="环检录入" width="820px" top="5vh">
      <el-form label-width="90px">
        <div v-for="dim in inspectionDimMeta" :key="dim.key" class="dim-edit">
          <div class="dim-edit-head">
            <span class="dim-title">{{ dim.label }}</span>
            <el-button link type="primary" icon="Plus" @click="inspectionDialog.form[dim.key].push({ item: '', status: 'normal', note: '' })">
              添加一项
            </el-button>
          </div>
          <div
            v-for="(it, idx) in inspectionDialog.form[dim.key]"
            :key="idx"
            class="dim-edit-row"
          >
            <el-input v-model="it.item" placeholder="检查项" style="width: 180px" />
            <el-select v-model="it.status" style="width: 110px">
              <el-option
                v-for="o in dictOptions('inspectionItemStatus')"
                :key="o.value"
                :label="o.label"
                :value="o.value"
              />
            </el-select>
            <el-input v-model="it.note" placeholder="备注（损伤位置/程度）" style="flex: 1" />
            <el-button link type="danger" icon="Delete" @click="inspectionDialog.form[dim.key].splice(idx, 1)" />
          </div>
        </div>

        <el-form-item label="环检照片" required>
          <div class="photo-list">
            <div v-for="(_, idx) in inspectionDialog.form.photos" :key="idx" class="photo-row">
              <span class="pf-muted">{{ photoLabels[idx] ?? `照片${idx + 1}` }}</span>
              <el-input v-model="inspectionDialog.form.photos[idx]" placeholder="照片文件名 / URL" />
              <el-button link type="danger" icon="Delete" @click="inspectionDialog.form.photos.splice(idx, 1)" />
            </div>
            <el-button link type="primary" icon="Plus" @click="inspectionDialog.form.photos.push('')">
              添加照片
            </el-button>
          </div>
        </el-form-item>
        <el-row :gutter="12">
          <el-col :span="8">
            <el-form-item label="损伤特写" required>
              <el-input-number
                v-model="inspectionDialog.form.damageCloseupCount"
                :min="0"
                :precision="0"
                style="width: 140px"
              />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="油量" required>
              <el-select v-model="inspectionDialog.form.fuelLevel" style="width: 120px">
                <el-option v-for="f in fuelLevels" :key="f" :label="f" :value="f" />
              </el-select>
            </el-form-item>
          </el-col>
        </el-row>
        <el-form-item label="随车物品">
          <el-input
            v-model="inspectionDialog.form.belongings"
            type="textarea"
            :rows="2"
            placeholder="随车物品清单（如：备胎、千斤顶、三角牌）"
          />
        </el-form-item>
        <el-form-item label="客户诉求" required>
          <el-input
            v-model="inspectionDialog.form.customerStatement"
            type="textarea"
            :rows="2"
            placeholder="客户诉求原话（必填）"
          />
        </el-form-item>
        <el-alert
          type="info"
          :closable="false"
          show-icon
          :title="`当前损伤项 ${damagedCount} 处，需逐处上传特写照片；环检照片不少于 8 张（四角+四侧）`"
        />
      </el-form>
      <template #footer>
        <el-button @click="inspectionDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="inspectionDialog.submitting" @click="submitInspection">保存环检</el-button>
      </template>
    </el-dialog>

    <!-- 委托书签署 -->
    <el-dialog v-model="poaDialog.visible" title="委托书签署" width="520px">
      <el-form label-width="100px">
        <el-form-item label="签署方式" required>
          <el-radio-group v-model="poaDialog.form.signType">
            <el-radio value="electronic">电子签字</el-radio>
            <el-radio value="scan">纸质扫描</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="签署人" required>
          <el-input v-model="poaDialog.form.signer" placeholder="车主 / 授权委托人姓名" />
        </el-form-item>
        <el-form-item v-if="poaDialog.form.signType === 'electronic'" label="签字数据" required>
          <el-input
            v-model="poaDialog.form.signature"
            type="textarea"
            :rows="3"
            placeholder="手写签名内容 / 签字图片编号"
          />
        </el-form-item>
        <el-form-item v-else label="扫描件" required>
          <el-input v-model="poaDialog.form.scanUrl" placeholder="纸质委托书扫描件 URL / 文件编号" />
        </el-form-item>
        <el-alert
          type="info"
          :closable="false"
          show-icon
          title="委托书未签署时工单不得进入报价"
        />
      </el-form>
      <template #footer>
        <el-button @click="poaDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="poaDialog.submitting" @click="submitPoa">签署</el-button>
      </template>
    </el-dialog>

    <!-- 录入质检 -->
    <el-dialog v-model="qcDialog.visible" title="录入质检" width="540px">
      <el-form label-width="100px">
        <el-form-item label="质检类型" required>
          <el-select v-model="qcDialog.form.checkType" style="width: 160px">
            <el-option
              v-for="o in dictOptions('qcType')"
              :key="o.value"
              :label="o.label"
              :value="o.value"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="检查人" required>
          <el-select v-model="qcDialog.form.checkerId" filterable placeholder="选择检查人" style="width: 200px">
            <el-option v-for="u in allUsers" :key="u.id" :label="`${u.realName}（#${u.id}）`" :value="u.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="结果" required>
          <el-radio-group v-model="qcDialog.form.result">
            <el-radio value="pass">合格</el-radio>
            <el-radio value="fail">不合格</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item v-if="qcDialog.form.result === 'fail'" label="不合格原因" required>
          <el-input v-model="qcDialog.form.failReason" type="textarea" :rows="2" placeholder="不合格原因（必填）" />
        </el-form-item>
        <el-form-item label="路试">
          <el-switch v-model="qcDialog.form.roadTest" />
        </el-form-item>
        <el-form-item label="照片">
          <el-input v-model="qcDialog.form.photos" placeholder='照片 JSON，如 ["a.jpg"]，可为空数组' />
        </el-form-item>
        <el-alert
          v-if="qcDialog.form.checkType === 'final'"
          type="warning"
          :closable="false"
          show-icon
          title="终检人不得为施工技师本人；终检不合格将自动生成返工单并回退施工中"
        />
      </el-form>
      <template #footer>
        <el-button @click="qcDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="qcDialog.submitting" @click="submitQc">保存</el-button>
      </template>
    </el-dialog>

    <!-- 作废工单 -->
    <el-dialog v-model="voidDialog.visible" title="作废工单" width="540px">
      <div v-loading="voidDialog.loading">
        <el-alert
          v-if="voidDialog.check && !voidDialog.check.canVoid"
          type="error"
          :closable="false"
          show-icon
          title="作废前置条件未满足，无法作废"
        />
        <el-alert
          v-else-if="voidDialog.check"
          type="success"
          :closable="false"
          show-icon
          title="前置检查通过，可作废"
        />
        <ul v-if="(voidDialog.check?.blockers?.length ?? 0) > 0" class="blocker-list">
          <li v-for="(b, i) in voidDialog.check?.blockers ?? []" :key="i">{{ b }}</li>
        </ul>
        <el-form label-width="90px" style="margin-top: 12px">
          <el-form-item label="作废原因" required>
            <el-input v-model="voidDialog.reason" type="textarea" :rows="3" placeholder="作废原因（必填）" />
          </el-form-item>
        </el-form>
      </div>
      <template #footer>
        <el-button @click="voidDialog.visible = false">取消</el-button>
        <el-button
          type="danger"
          :loading="voidDialog.submitting"
          :disabled="!voidDialog.check?.canVoid"
          @click="submitVoid"
        >
          确认作废
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import {
  addItem,
  addOnItem,
  addQc,
  confirmAddOn,
  getVoidCheck,
  getWorkOrder,
  issueMaterials,
  saveInspection,
  signPoa,
  submitDiscount as apiSubmitDiscount,
  transition,
  voidWorkOrder,
} from '@/api/wo'
import { createSettlementFromWo } from '@/api/settlement'
import { listInsurers, registerClaim } from '@/api/insurance'
import { listUsers } from '@/api/master'
import type {
  InspectionDto,
  InsurerOption,
  PartRow,
  UserOption,
  VoidCheckDto,
  WorkOrderDetail,
  WorkOrderItemDto,
} from '@/api/types'
import { useUserStore } from '@/stores/user'
import { usePerm } from '@/utils/perm'
import { dictLookup, dictOptions, woActionLabel, woTransitions } from '@/utils/dict'
import { fmtDateTime } from '@/utils/format'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import PartPicker from '@/components/PartPicker.vue'

const route = useRoute()
const router = useRouter()
const user = useUserStore()
const { can, has } = usePerm()

const woId = Number(route.params.id)
const detail = ref<WorkOrderDetail | null>(null)
const loading = ref(false)
const creatingSettlement = ref(false)
const techUsers = ref<UserOption[]>([])
const allUsers = ref<UserOption[]>([])
const insurers = ref<InsurerOption[]>([])

interface DimItem {
  item: string
  status: string
  note: string
}

const inspectionDimMeta = [
  { key: 'exterior', label: '外观' },
  { key: 'interior', label: '内饰' },
  { key: 'function', label: '功能' },
  { key: 'safety', label: '安全' },
] as const

const defaultDimItems: Record<string, DimItem[]> = {
  exterior: [
    { item: '前保险杠', status: 'normal', note: '' },
    { item: '后保险杠', status: 'normal', note: '' },
    { item: '左前门', status: 'normal', note: '' },
    { item: '右前门', status: 'normal', note: '' },
    { item: '车顶', status: 'normal', note: '' },
    { item: '挡风玻璃', status: 'normal', note: '' },
  ],
  interior: [
    { item: '座椅', status: 'normal', note: '' },
    { item: '仪表台', status: 'normal', note: '' },
    { item: '中控', status: 'normal', note: '' },
    { item: '内饰板', status: 'normal', note: '' },
  ],
  function: [
    { item: '灯光', status: 'normal', note: '' },
    { item: '空调', status: 'normal', note: '' },
    { item: '车窗', status: 'normal', note: '' },
    { item: '喇叭', status: 'normal', note: '' },
  ],
  safety: [
    { item: '轮胎', status: 'normal', note: '' },
    { item: '刹车', status: 'normal', note: '' },
    { item: '安全带', status: 'normal', note: '' },
    { item: '底盘', status: 'normal', note: '' },
  ],
}

const photoLabels = ['左前角', '右前角', '左后角', '右后角', '左侧', '右侧', '车头', '车尾']
const fuelLevels = Array.from({ length: 9 }, (_, i) => `${i}/8`)

const inspection = computed<InspectionDto | null>(() => detail.value?.inspection ?? null)

const inspectionDims = computed(() =>
  inspectionDimMeta.map((d) => ({
    ...d,
    items: parseDim(d.key === 'exterior' ? inspection.value?.exteriorJson
      : d.key === 'interior' ? inspection.value?.interiorJson
        : d.key === 'function' ? inspection.value?.functionJson
          : inspection.value?.safetyJson),
  })),
)

function parseDim(json?: string | null): DimItem[] {
  if (!json) return []
  try {
    const arr = JSON.parse(json)
    if (!Array.isArray(arr)) return []
    return arr.map((x) => ({
      item: String(x?.item ?? x?.name ?? ''),
      status: String(x?.status ?? 'pending'),
      note: String(x?.note ?? ''),
    }))
  } catch {
    return []
  }
}

function userName(id: number): string {
  const u = allUsers.value.find((x) => x.id === id)
  return u ? `${u.realName}（#${id}）` : `#${id}`
}

const ALLOWED: Record<string, string[]> = {
  created: ['inspecting', 'working', 'settling', 'cancelled'],
  inspecting: ['quoted', 'working', 'cancelled'],
  quoted: ['confirming', 'loss_assessed', 'cancelled'],
  loss_assessed: ['confirming', 'cancelled'],
  confirming: ['working', 'waiting_parts', 'quoted', 'cancelled'],
  waiting_parts: ['working', 'cancelled'],
  working: ['adding', 'waiting_supplement', 'completed', 'cancelled'],
  adding: ['working', 'cancelled'],
  waiting_supplement: ['working', 'cancelled'],
  completed: ['qc'],
  qc: ['settling', 'working'],
  settling: ['settled'],
  settled: ['delivered'],
  delivered: ['closed'],
  closed: [],
  cancelled: [],
}

const manualTransitions = computed(() => {
  if (!can('wo:transition')) return []
  const status = detail.value?.status ?? ''
  return (ALLOWED[status] ?? []).filter((t) => t !== 'adding' && t !== 'settled')
})

const reversedLogs = computed(() => [...(detail.value?.logs ?? [])].reverse())

const capAmount = computed(() =>
  Math.round(((detail.value?.grossAmount ?? 0) * 0.1) * 100) / 100,
)

function actionLabel(action: string): string {
  return woActionLabel[action] ?? woTransitions[action] ?? action
}

async function load() {
  loading.value = true
  try {
    detail.value = await getWorkOrder(woId)
  } finally {
    loading.value = false
  }
}

// ===== 明细弹窗 =====
const itemDialog = reactive({
  visible: false,
  mode: 'add' as 'add' | 'addon',
  submitting: false,
  part: null as PartRow | null,
  form: {
    itemType: 'part',
    itemName: '',
    qty: 1,
    unitPrice: 0,
    discountRate: 100,
    techId: null as number | null,
  },
})

function openItemDialog(mode: 'add' | 'addon') {
  itemDialog.mode = mode
  itemDialog.visible = true
  itemDialog.part = null
  itemDialog.form = {
    itemType: 'part',
    itemName: '',
    qty: 1,
    unitPrice: 0,
    discountRate: 100,
    techId: null,
  }
}

function onItemTypeChange() {
  itemDialog.part = null
  if (itemDialog.form.itemType !== 'part') itemDialog.form.itemName = ''
}

function onPartPicked(part: PartRow | PartRow[] | null) {
  const p = part as PartRow | null
  if (!p) return
  itemDialog.form.itemName = p.name
  itemDialog.form.unitPrice = Number(p.retailPrice ?? 0)
}

async function submitItem() {
  if (!itemDialog.form.itemName.trim()) return ElMessage.warning('请填写名称')
  if (!itemDialog.form.qty || itemDialog.form.qty <= 0) return ElMessage.warning('数量必须大于 0')
  if (itemDialog.form.itemType === 'labor' && !itemDialog.form.unitPrice)
    return ElMessage.warning('工时明细必须有单价')
  itemDialog.submitting = true
  try {
    const payload = {
      itemType: itemDialog.form.itemType,
      refId: itemDialog.form.itemType === 'part' ? (itemDialog.part?.id ?? null) : null,
      itemName: itemDialog.form.itemName.trim(),
      qty: itemDialog.form.qty,
      unitPrice: itemDialog.form.unitPrice,
      operatorId: user.currentId,
      discountRate: itemDialog.form.discountRate,
      techId: itemDialog.form.techId,
    }
    if (itemDialog.mode === 'addon') await addOnItem(woId, payload)
    else await addItem(woId, payload)
    ElMessage.success(itemDialog.mode === 'addon' ? '增项已提交，等待客户确认' : '明细已添加')
    itemDialog.visible = false
    await load()
  } finally {
    itemDialog.submitting = false
  }
}

// ===== 增项确认 =====
const confirmDialog = reactive({
  visible: false,
  submitting: false,
  itemId: 0,
  evidence: '',
})

function openConfirmAddOn(row: WorkOrderItemDto) {
  confirmDialog.itemId = row.id
  confirmDialog.evidence = ''
  confirmDialog.visible = true
}

async function submitConfirmAddOn() {
  if (!confirmDialog.evidence.trim()) return ElMessage.warning('必须留存确认证据')
  confirmDialog.submitting = true
  try {
    await confirmAddOn(woId, confirmDialog.itemId, {
      evidence: confirmDialog.evidence.trim(),
      operatorId: user.currentId,
    })
    ElMessage.success('增项已确认')
    confirmDialog.visible = false
    await load()
  } finally {
    confirmDialog.submitting = false
  }
}

// ===== 领料 =====
const issueDialog = reactive({
  visible: false,
  submitting: false,
  itemId: 0,
  itemName: '',
  qty: 1,
  serialNo: '',
})

function openIssue(row: WorkOrderItemDto) {
  issueDialog.itemId = row.id
  issueDialog.itemName = row.itemName
  issueDialog.qty = Number(row.qty)
  issueDialog.serialNo = ''
  issueDialog.visible = true
}

async function submitIssue() {
  issueDialog.submitting = true
  try {
    await issueMaterials(woId, {
      itemId: issueDialog.itemId,
      qty: issueDialog.qty,
      operatorId: user.currentId,
      serialNo: issueDialog.serialNo || undefined,
    })
    ElMessage.success('领料出库成功')
    issueDialog.visible = false
    await load()
  } finally {
    issueDialog.submitting = false
  }
}

// ===== 状态流转 =====
const transitionDialog = reactive({
  visible: false,
  submitting: false,
  to: '',
  remark: '',
})

function onTransition(to: string) {
  transitionDialog.to = to
  transitionDialog.remark = ''
  transitionDialog.visible = true
}

async function submitTransition() {
  transitionDialog.submitting = true
  try {
    await transition(woId, {
      to: transitionDialog.to,
      action: transitionDialog.to,
      operatorId: user.currentId,
      remark: transitionDialog.remark || undefined,
    })
    ElMessage.success(`已流转为「${woTransitions[transitionDialog.to] ?? transitionDialog.to}」`)
    transitionDialog.visible = false
    await load()
  } finally {
    transitionDialog.submitting = false
  }
}

// ===== 理赔立案 / 定损 =====
const claimDialog = reactive({
  visible: false,
  submitting: false,
  form: {
    insurerId: undefined as number | undefined,
    claimNo: '',
    lossAssessAmount: undefined as number | undefined,
    lossOverBearer: '' as string,
    salvageAmount: undefined as number | undefined,
    salvageNote: '',
  },
})

function openClaimDialog() {
  claimDialog.form = {
    insurerId: detail.value?.insurerId ?? undefined,
    claimNo: detail.value?.claimNo ?? '',
    lossAssessAmount: detail.value?.lossAssessAmount ?? undefined,
    lossOverBearer: detail.value?.lossOverBearer ?? '',
    salvageAmount: detail.value?.salvageAmount ?? undefined,
    salvageNote: detail.value?.salvageNote ?? '',
  }
  claimDialog.visible = true
}

async function submitClaim() {
  const f = claimDialog.form
  if (!f.insurerId) return ElMessage.warning('请选择保险公司')
  if (!f.claimNo.trim()) return ElMessage.warning('报案号必填')
  if (f.salvageAmount != null && f.salvageAmount > 100 && !f.salvageNote.trim())
    return ElMessage.warning('旧件残值超过 100 元必须填写去向说明')
  claimDialog.submitting = true
  try {
    const result = await registerClaim(woId, {
      insurerId: f.insurerId,
      claimNo: f.claimNo.trim(),
      lossAssessAmount: f.lossAssessAmount ?? null,
      lossOverBearer: f.lossOverBearer || null,
      salvageAmount: f.salvageAmount ?? null,
      salvageNote: f.salvageNote.trim() || null,
      operatorId: user.currentId,
    })
    if (result.lossVarianceRate != null && Math.abs(result.lossVarianceRate) > 3)
      ElMessage.warning(`报价与定损误差 ${result.lossVarianceRate}%（超 ±3%），已登记差异承担`)
    else ElMessage.success('理赔信息已保存')
    claimDialog.visible = false
    await load()
  } finally {
    claimDialog.submitting = false
  }
}

// ===== 结算 =====
const deductibleDialog = reactive({
  visible: false,
  amount: 0,
})

function createSettlement() {
  if (detail.value?.woType === 'insurance') {
    deductibleDialog.amount = 0
    deductibleDialog.visible = true
    return
  }
  doCreateSettlement()
}

async function doCreateSettlement(deductibleAmount?: number) {
  creatingSettlement.value = true
  try {
    const settlement = await createSettlementFromWo(woId, {
      operatorId: user.currentId,
      deductibleAmount,
    })
    ElMessage.success('结算单已生成')
    deductibleDialog.visible = false
    router.push(`/settlements/${settlement.id}`)
  } finally {
    creatingSettlement.value = false
  }
}

function confirmDeductibleSettlement() {
  doCreateSettlement(deductibleDialog.amount)
}

// ===== 整单优惠 =====
const discountDialog = reactive({
  visible: false,
  submitting: false,
  amount: 0,
  reason: '',
})

function openDiscount() {
  discountDialog.amount = 0
  discountDialog.reason = ''
  discountDialog.visible = true
}

async function submitDiscount() {
  if (!discountDialog.amount || discountDialog.amount <= 0)
    return ElMessage.warning('优惠金额必须大于 0')
  if (!discountDialog.reason.trim()) return ElMessage.warning('优惠原因必填')
  discountDialog.submitting = true
  try {
    const result = await apiSubmitDiscount(woId, {
      discountAmount: discountDialog.amount,
      reason: discountDialog.reason.trim(),
      operatorId: user.currentId,
    })
    ElMessage.success(result.message ?? '已提交')
    discountDialog.visible = false
    await load()
  } finally {
    discountDialog.submitting = false
  }
}

onMounted(async () => {
  await load()
  try {
    techUsers.value = await listUsers('tech')
  } catch {
    techUsers.value = []
  }
  try {
    allUsers.value = await listUsers()
  } catch {
    allUsers.value = []
  }
  try {
    insurers.value = await listInsurers()
  } catch {
    insurers.value = []
  }
})

// ===== 环检 =====
const inspectionDialog = reactive({
  visible: false,
  submitting: false,
  form: {
    exterior: [] as DimItem[],
    interior: [] as DimItem[],
    function: [] as DimItem[],
    safety: [] as DimItem[],
    photos: [] as string[],
    damageCloseupCount: 0,
    belongings: '',
    fuelLevel: '4/8',
    customerStatement: '',
  },
})

const damagedCount = computed(
  () =>
    ['exterior', 'interior', 'function', 'safety'].reduce(
      (sum, key) =>
        sum + (inspectionDialog.form[key as keyof typeof inspectionDialog.form] as DimItem[])
          .filter((x) => x.status === 'damaged').length,
      0,
    ),
)

function openInspection() {
  const ins = inspection.value
  const form = inspectionDialog.form
  for (const d of inspectionDimMeta) {
    const parsed = ins ? parseDim(d.key === 'exterior' ? ins.exteriorJson
      : d.key === 'interior' ? ins.interiorJson
        : d.key === 'function' ? ins.functionJson : ins.safetyJson) : []
    form[d.key] = parsed.length
      ? parsed
      : defaultDimItems[d.key].map((x) => ({ ...x }))
  }
  form.photos = ins && ins.photoCount > 0
    ? Array.from({ length: ins.photoCount }, (_, i) => `环检照片-${i + 1}.jpg`)
    : photoLabels.map((l) => `环检-${l}.jpg`)
  form.damageCloseupCount = ins?.damageCloseupCount ?? 0
  form.belongings = ins?.belongingsJson ?? ''
  form.fuelLevel = ins?.fuelLevel ?? '4/8'
  form.customerStatement = ins?.customerStatement ?? ''
  inspectionDialog.visible = true
}

async function submitInspection() {
  const f = inspectionDialog.form
  if (f.photos.filter((p) => p.trim()).length < 8)
    return ElMessage.warning('环检照片不少于 8 张（四角+四侧）')
  if (damagedCount.value > 0 && f.damageCloseupCount < damagedCount.value)
    return ElMessage.warning(`存在 ${damagedCount.value} 处损伤，特写照片数量不足`)
  if (!f.customerStatement.trim()) return ElMessage.warning('客户诉求原话必填')
  inspectionDialog.submitting = true
  try {
    await saveInspection(woId, {
      exteriorJson: JSON.stringify(f.exterior.filter((x) => x.item.trim())),
      interiorJson: JSON.stringify(f.interior.filter((x) => x.item.trim())),
      functionJson: JSON.stringify(f.function.filter((x) => x.item.trim())),
      safetyJson: JSON.stringify(f.safety.filter((x) => x.item.trim())),
      photos: f.photos.map((p) => p.trim()).filter(Boolean),
      damageCloseupCount: f.damageCloseupCount,
      belongingsJson: f.belongings.trim() || null,
      fuelLevel: f.fuelLevel,
      customerStatement: f.customerStatement.trim(),
    })
    ElMessage.success('环检记录已保存')
    inspectionDialog.visible = false
    await load()
  } finally {
    inspectionDialog.submitting = false
  }
}

// ===== 委托书 =====
const poaDialog = reactive({
  visible: false,
  submitting: false,
  form: {
    signType: 'electronic',
    signer: '',
    signature: '',
    scanUrl: '',
  },
})

function openPoa() {
  const ins = inspection.value
  poaDialog.form = {
    signType: ins?.poaSignType || 'electronic',
    signer: ins?.poaSigner || detail.value?.customerName || '',
    signature: ins?.poaSignature || '',
    scanUrl: ins?.poaScanUrl || '',
  }
  poaDialog.visible = true
}

async function submitPoa() {
  const f = poaDialog.form
  if (!f.signer.trim()) return ElMessage.warning('签署人必填')
  if (f.signType === 'electronic' && !f.signature.trim())
    return ElMessage.warning('电子签字必须提供签字数据')
  if (f.signType === 'scan' && !f.scanUrl.trim())
    return ElMessage.warning('纸质委托书必须提供扫描件')
  poaDialog.submitting = true
  try {
    await signPoa(woId, {
      signType: f.signType,
      signer: f.signer.trim(),
      signature: f.signType === 'electronic' ? f.signature.trim() : null,
      scanUrl: f.signType === 'scan' ? f.scanUrl.trim() : null,
    })
    ElMessage.success('委托书已签署')
    poaDialog.visible = false
    await load()
  } finally {
    poaDialog.submitting = false
  }
}

// ===== 质检 =====
const qcDialog = reactive({
  visible: false,
  submitting: false,
  form: {
    checkType: 'self',
    checkerId: 0,
    result: 'pass',
    failReason: '',
    photos: '[]',
    roadTest: false,
  },
})

function openQc() {
  qcDialog.form = {
    checkType: 'self',
    checkerId: user.currentId,
    result: 'pass',
    failReason: '',
    photos: '[]',
    roadTest: false,
  }
  qcDialog.visible = true
}

async function submitQc() {
  const f = qcDialog.form
  if (!f.checkerId) return ElMessage.warning('请选择检查人')
  if (f.result === 'fail' && !f.failReason.trim())
    return ElMessage.warning('不合格原因必填')
  qcDialog.submitting = true
  try {
    const res = await addQc(woId, {
      checkType: f.checkType,
      checkerId: f.checkerId,
      result: f.result,
      failReason: f.result === 'fail' ? f.failReason.trim() : undefined,
      photos: f.photos.trim() || '[]',
      roadTest: f.roadTest,
    })
    if (res.reworkWoId) {
      ElMessage.warning(`终检不合格，已自动生成返工单 ${res.reworkWoNo ?? `#${res.reworkWoId}`}`)
    } else {
      ElMessage.success('质检记录已保存')
    }
    qcDialog.visible = false
    await load()
  } finally {
    qcDialog.submitting = false
  }
}

// ===== 作废 =====
const voidDialog = reactive({
  visible: false,
  loading: false,
  submitting: false,
  reason: '',
  check: null as VoidCheckDto | null,
})

async function openVoid() {
  voidDialog.reason = ''
  voidDialog.check = null
  voidDialog.visible = true
  voidDialog.loading = true
  try {
    voidDialog.check = await getVoidCheck(woId)
  } finally {
    voidDialog.loading = false
  }
}

async function submitVoid() {
  if (!voidDialog.reason.trim()) return ElMessage.warning('作废原因必填')
  voidDialog.submitting = true
  try {
    await voidWorkOrder(woId, { reason: voidDialog.reason.trim(), operatorId: user.currentId })
    ElMessage.success('工单已作废')
    voidDialog.visible = false
    await load()
  } finally {
    voidDialog.submitting = false
  }
}
</script>

<style scoped>
.detail-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  flex-wrap: wrap;
}

.head-left {
  display: flex;
  align-items: center;
  gap: 8px;
}

.wo-no {
  font-size: 17px;
  font-weight: 700;
}

.head-actions {
  display: flex;
  align-items: center;
  gap: 6px;
  flex-wrap: wrap;
}

.head-actions .el-button {
  margin-left: 0;
}

.meta-strip {
  display: flex;
  flex-wrap: wrap;
  gap: 6px 26px;
  margin: 12px 0;
  padding: 10px 12px;
  background: #f7f8fa;
  border-radius: 6px;
  font-size: 13px;
}

.meta-item .label {
  color: #909399;
  margin-right: 6px;
}

.fault {
  max-width: 260px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  display: inline-block;
  vertical-align: bottom;
}

.amount-strip {
  margin-bottom: 16px;
}

.insurance-strip {
  margin-bottom: 16px;
}

.total {
  color: #f56c6c;
  font-weight: 700;
}

.discount {
  color: #e6a23c;
}

.over-cap {
  color: #f56c6c;
  font-size: 12px;
}

.card-title {
  font-weight: 600;
  font-size: 14px;
  margin-bottom: 10px;
}

.timeline {
  padding: 4px 0 0 4px;
  max-height: 300px;
  overflow-y: auto;
}

.log-action {
  font-weight: 600;
  font-size: 13px;
}

.clickable {
  cursor: pointer;
}

.inspect-head {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 8px;
}

.inspect-strip {
  margin-bottom: 10px;
}

.inspect-dims {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 10px;
}

.inspect-dim {
  border: 1px solid #ebeef5;
  border-radius: 6px;
  padding: 8px 10px;
  font-size: 12px;
}

.dim-title {
  font-weight: 600;
  margin-bottom: 6px;
  font-size: 13px;
}

.dim-items {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.dim-item {
  display: flex;
  align-items: center;
  gap: 6px;
  flex-wrap: wrap;
}

.dim-name {
  font-weight: 500;
}

.dim-edit {
  border: 1px solid #ebeef5;
  border-radius: 6px;
  padding: 8px 10px;
  margin-bottom: 10px;
}

.dim-edit-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 6px;
}

.dim-edit-row {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 6px;
}

.photo-list {
  width: 100%;
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.photo-row {
  display: flex;
  align-items: center;
  gap: 8px;
}

.blocker-list {
  margin: 10px 0 0;
  padding-left: 20px;
  color: #f56c6c;
  font-size: 13px;
}
</style>
