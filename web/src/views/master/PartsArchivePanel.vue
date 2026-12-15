<template>
  <div class="parts-archive">
    <div class="pf-toolbar archive-toolbar">
      <el-input
        v-model="query.keyword"
        placeholder="编码 / OE号 / 名称 / 别名 / 拼音 / 条码"
        clearable
        style="width: 300px"
        @keyup.enter="load(1)"
        @clear="load(1)"
      />
      <el-tree-select
        v-model="query.categoryId"
        :data="activeCategoryTree"
        :props="{ value: 'id', label: 'name', children: 'children' }"
        node-key="id"
        check-strictly
        filterable
        clearable
        placeholder="全部分类"
        style="width: 190px"
      />
      <el-select
        v-model="query.brand"
        filterable
        allow-create
        default-first-option
        clearable
        placeholder="品牌"
        style="width: 130px"
      >
        <el-option v-for="b in brands" :key="b" :label="b" :value="b" />
      </el-select>
      <el-button type="primary" icon="Search" @click="load(1)">查询</el-button>
      <el-button icon="Refresh" @click="resetQuery">重置</el-button>
      <el-button link type="primary" @click="advanced = !advanced">
        {{ advanced ? '收起高级 ▲' : '高级筛选 ▼' }}
      </el-button>
      <div class="spacer" />
      <el-tooltip v-if="!canMaster" content="需库管/店长权限" placement="top">
        <span><el-button icon="Upload" disabled>导入</el-button></span>
      </el-tooltip>
      <el-button v-else icon="Upload" @click="openImport">导入</el-button>
      <el-button icon="Download" @click="doExport">导出</el-button>
      <el-tooltip v-if="!canMaster" content="需库管/店长权限" placement="top">
        <span><el-button icon="Collection" disabled>分类维护</el-button></span>
      </el-tooltip>
      <el-button v-else icon="Collection" @click="openCategoryManager">分类维护</el-button>
      <el-tooltip v-if="!canMaster" content="需库管/店长权限" placement="top">
        <span><el-button type="primary" icon="Plus" disabled>新增配件</el-button></span>
      </el-tooltip>
      <el-button v-else type="primary" icon="Plus" @click="openCreate">新增配件</el-button>
    </div>

    <div v-show="advanced" class="pf-toolbar archive-toolbar advanced">
      <span class="filter-label">品质</span>
      <el-select v-model="query.qualityGrade" clearable placeholder="全部" style="width: 110px">
        <el-option v-for="o in gradeOptions" :key="o.value" :label="o.label" :value="o.value" />
      </el-select>
      <span class="filter-label">适配</span>
      <el-input v-model="query.fitmentBrand" placeholder="品牌" clearable style="width: 100px" />
      <el-input v-model="query.fitmentSeries" placeholder="车系" clearable style="width: 100px" />
      <el-input-number
        v-model="query.fitmentYear"
        :min="1950"
        :max="2100"
        :controls="false"
        placeholder="年款"
        style="width: 90px"
      />
      <el-input v-model="query.engineSpec" placeholder="排量" clearable style="width: 90px" />
      <span class="filter-label">供货</span>
      <el-select v-model="query.supplierId" clearable filterable placeholder="全部供应商" style="width: 160px">
        <el-option v-for="s in supplierOptions" :key="s.id" :label="s.name" :value="s.id" />
      </el-select>
      <el-select v-model="query.stockScope" clearable placeholder="库存范围" style="width: 120px">
        <el-option label="有可用库存" value="in" />
        <el-option label="零库存" value="out" />
        <el-option label="低于下限" value="low" />
      </el-select>
      <el-checkbox v-model="query.includeInactive">含停用</el-checkbox>
    </div>

    <PfTable
      :columns="columns"
      :data="rows"
      :loading="loading"
      :total="total"
      v-model:page="page"
      v-model:size="size"
      storage-key="part-archive"
      @refresh="load()"
      @row-click="openDetail"
    >
      <template #col:mainImageUrl="{ row }">
        <el-image
          v-if="row.mainImageUrl"
          :src="row.mainImageUrl"
          :preview-src-list="[row.mainImageUrl]"
          preview-teleported
          fit="cover"
          class="row-thumb"
          @click.stop
        />
        <div v-else class="row-thumb row-thumb-empty">
          <el-icon><Picture /></el-icon>
        </div>
      </template>
      <template #col:name="{ row }">
        <div class="name-cell">
          <span class="name-main">{{ row.name }}</span>
          <span v-if="row.alias" class="name-alias">{{ row.alias }}</span>
        </div>
      </template>
      <template #col:qualityGrade="{ row }">
        <StatusTag kind="qualityGrade" :value="row.qualityGrade" />
      </template>
      <template #col:codeSummary="{ row }">
        <div class="code-cell">
          <span v-if="row.codeSummary">{{ row.codeSummary }}</span>
          <span v-else class="pf-muted">—</span>
          <el-tag v-if="row.codeCount > 3" size="small" type="info">+{{ row.codeCount - 3 }}</el-tag>
        </div>
      </template>
      <template #col:fitmentSummary="{ row }">
        <span v-if="row.fitmentUniversal" class="pf-muted">通用件</span>
        <span v-else-if="row.fitmentSummary" :title="row.fitmentSummary" class="ellipsis-2">
          {{ row.fitmentSummary }}<span v-if="row.familyName"> </span>
        </span>
        <span v-else class="pf-muted">—</span>
      </template>
      <template #col:supplierCount="{ row }">
        <el-tag v-if="row.supplierCount > 0" size="small" effect="plain">{{ row.supplierCount }}</el-tag>
        <span v-else class="pf-muted">—</span>
      </template>
      <template #col:stockQty="{ row }">
        <span class="pf-num" :class="{ zero: Number(row.stockQty) <= 0 }">{{ row.stockQty }}</span>
      </template>
      <template #col:retailPrice="{ row }">
        <AmountText :value="row.retailPrice" />
      </template>
      <template #col:minSalePrice="{ row }">
        <AmountText :value="row.minSalePrice" empty="—" />
      </template>
      <template #col:purchasePrice="{ row }">
        <AmountText :value="row.purchasePrice" empty="无权限" />
      </template>
      <template #col:isActive="{ row }">
        <el-tag size="small" :type="row.isActive ? 'success' : 'info'">
          {{ row.isActive ? '启用' : '停用' }}
        </el-tag>
      </template>
      <template #col:actions="{ row }">
        <el-button link type="primary" @click.stop="openDetail(row)">详情</el-button>
        <el-button link type="primary" :disabled="!canMaster" @click.stop="openEdit(row)">编辑</el-button>
      </template>
    </PfTable>

    <!-- 详情抽屉 -->
    <el-drawer v-model="drawerVisible" size="60%" :with-header="false" destroy-on-close>
      <div v-loading="detailLoading" class="detail-wrap">
        <template v-if="detail">
          <div class="detail-head">
            <el-image
              v-if="mainImage"
              :src="mainImage.url"
              :preview-src-list="detail.images.map((i) => i.url)"
              preview-teleported
              fit="cover"
              class="detail-cover"
            />
            <div v-else class="detail-cover detail-cover-empty">
              <el-icon :size="28"><Picture /></el-icon>
            </div>
            <div class="detail-title">
              <div class="detail-name">
                {{ detail.part.name }}
                <StatusTag kind="qualityGrade" :value="detail.part.qualityGrade" />
                <el-tag v-if="!detail.part.isActive" size="small" type="info">停用</el-tag>
              </div>
              <div class="detail-sub">
                <span>{{ detail.part.partNo }}</span>
                <span v-if="detail.part.alias">别名：{{ detail.part.alias }}</span>
                <span v-if="detail.part.brand">品牌：{{ detail.part.brand }}</span>
                <span v-if="detail.part.categoryPath">分类：{{ detail.part.categoryPath }}</span>
              </div>
              <div class="detail-actions">
                <el-button size="small" icon="Edit" :disabled="!canMaster" @click="openEdit(detail.part)">
                  编辑档案
                </el-button>
                <el-button size="small" icon="PriceTag" @click="openPricePolicyDialog">
                  价格政策
                </el-button>
                <el-button size="small" icon="Close" @click="drawerVisible = false">关闭</el-button>
              </div>
            </div>
          </div>

          <el-descriptions :column="3" border size="small" class="detail-desc">
            <el-descriptions-item label="所属主档">{{ detail.part.familyName || '—' }}</el-descriptions-item>
            <el-descriptions-item label="规格型号">{{ detail.part.spec || '—' }}</el-descriptions-item>
            <el-descriptions-item label="产地">{{ detail.part.origin || '—' }}</el-descriptions-item>
            <el-descriptions-item label="单位">
              {{ detail.part.unit }}
              <span v-if="detail.part.purchaseUnit" class="pf-muted">
                （采购 {{ detail.part.purchaseUnit }} × {{ detail.part.conversionRate }}）
              </span>
            </el-descriptions-item>
            <el-descriptions-item label="条码">{{ detail.part.barcode || '—' }}</el-descriptions-item>
            <el-descriptions-item label="拼音码">{{ detail.part.pinyinCode || '—' }}</el-descriptions-item>
            <el-descriptions-item label="零售价">
              <AmountText :value="detail.part.retailPrice" empty="未定价" />
            </el-descriptions-item>
            <el-descriptions-item label="会员价">
              <AmountText :value="detail.part.memberPrice" empty="—" />
            </el-descriptions-item>
            <el-descriptions-item label="批发价">
              <AmountText :value="detail.part.wholesalePrice" empty="—" />
            </el-descriptions-item>
            <el-descriptions-item label="参考进价">
              <AmountText :value="detail.part.purchasePrice" empty="无权限" />
            </el-descriptions-item>
            <el-descriptions-item label="库存上下限">
              {{ detail.part.stockLower }} / {{ detail.part.stockUpper }}
            </el-descriptions-item>
            <el-descriptions-item label="序列号">
              {{ detail.part.serialManaged ? '管理' : '不管理' }}
            </el-descriptions-item>
            <el-descriptions-item label="批次管理">
              {{ detail.part.batchManaged ? '管理' : '不管理' }}
            </el-descriptions-item>
            <el-descriptions-item label="保质期(月)">{{ detail.part.shelfLifeMonths ?? '—' }}</el-descriptions-item>
            <el-descriptions-item label="质保">
              {{ detail.part.warrantyMonth ?? 0 }} 月 / {{ detail.part.warrantyKm ?? 0 }} 公里
            </el-descriptions-item>
            <el-descriptions-item label="车型适配">
              {{ detail.part.fitmentUniversal ? '通用件' : `${detail.fitments.length} 条` }}
            </el-descriptions-item>
            <el-descriptions-item label="备注" :span="3">{{ detail.part.remark || '—' }}</el-descriptions-item>
          </el-descriptions>

          <div class="detail-section">
            <div class="section-title">
              编码（一物多码 / 一码多物）
              <span class="pf-muted">共 {{ detail.codes.length }} 条，点击编码按码反查配件</span>
            </div>
            <div v-if="detail.codes.length" class="code-list">
              <el-tag
                v-for="code in detail.codes"
                :key="code.id"
                type="info"
                effect="plain"
                class="code-chip"
                @click="searchByCode(code.code)"
              >
                {{ code.code }}
                <span class="code-type">{{ codeTypeLabel(code.codeType) }}</span>
              </el-tag>
            </div>
            <div v-else class="pf-muted">暂无编码</div>
          </div>

          <div class="detail-section">
            <div class="section-title">车型适配</div>
            <el-table v-if="detail.fitments.length" :data="detail.fitments" border size="small">
              <el-table-column prop="brand" label="品牌" width="90" />
              <el-table-column prop="series" label="车系" width="110" />
              <el-table-column label="年款" width="120">
                <template #default="{ row }">
                  {{ row.yearFrom || '—' }} - {{ row.yearTo || '—' }}
                </template>
              </el-table-column>
              <el-table-column prop="engineSpec" label="排量" width="90" />
              <el-table-column prop="config" label="配置" width="110" />
              <el-table-column prop="note" label="备注" min-width="120" />
            </el-table>
            <div v-else-if="detail.part.fitmentUniversal" class="pf-muted">通用件，适配全部车型</div>
            <div v-else class="pf-muted">暂无适配车型</div>
          </div>

          <div class="detail-section">
            <div class="section-title">供货关系</div>
            <el-table v-if="detail.suppliers.length" :data="detail.suppliers" border size="small">
              <el-table-column prop="supplierName" label="供应商" min-width="140" />
              <el-table-column prop="supplierPartNo" label="供应商件号" width="130" />
              <el-table-column label="供货价" width="100" align="right">
                <template #default="{ row }">
                  <AmountText :value="row.supplyPrice" empty="无权限" />
                </template>
              </el-table-column>
              <el-table-column label="含税" width="70" align="center">
                <template #default="{ row }">{{ row.taxIncluded ? '是' : '否' }}</template>
              </el-table-column>
              <el-table-column prop="leadDays" label="货期(天)" width="90" align="center" />
              <el-table-column prop="moq" label="起订量" width="90" align="center" />
              <el-table-column label="主供" width="70" align="center">
                <template #default="{ row }">
                  <el-tag v-if="row.isPrimary" size="small" type="success">主供</el-tag>
                </template>
              </el-table-column>
              <el-table-column prop="remark" label="备注" min-width="110" />
            </el-table>
            <div v-else class="pf-muted">暂无供货关系</div>
          </div>

          <div class="detail-section">
            <div class="section-title">库存分布</div>
            <el-table v-if="detail.stocks.length" :data="detail.stocks" border size="small">
              <el-table-column prop="warehouseName" label="仓库" min-width="140" />
              <el-table-column prop="qty" label="数量" width="90" align="right" />
              <el-table-column prop="lockedQty" label="锁定" width="90" align="right" />
              <el-table-column prop="available" label="可用" width="90" align="right" />
              <el-table-column label="成本金额" width="110" align="right">
                <template #default="{ row }">
                  <AmountText :value="row.costAmount" empty="无权限" />
                </template>
              </el-table-column>
              <el-table-column label="平均成本" width="110" align="right">
                <template #default="{ row }">
                  <AmountText :value="row.avgCost" empty="无权限" />
                </template>
              </el-table-column>
            </el-table>
            <div v-else class="pf-muted">暂无库存记录</div>
          </div>

          <div class="detail-section">
            <div class="section-title">
              价格政策（门店价 / 生效日期 / 最低售价）
              <el-button link type="primary" size="small" @click="openPricePolicyDialog">
                {{ canMaster ? '维护价格政策' : '查看全部' }}
              </el-button>
            </div>
            <el-table v-if="detail.pricePolicies.length" :data="detail.pricePolicies" border size="small">
              <el-table-column prop="storeName" label="门店" width="120" />
              <el-table-column prop="effectiveFrom" label="生效日期" width="106" />
              <el-table-column label="零售价" width="92" align="right">
                <template #default="{ row }"><AmountText :value="row.retailPrice" empty="—" /></template>
              </el-table-column>
              <el-table-column label="批发价" width="92" align="right">
                <template #default="{ row }"><AmountText :value="row.wholesalePrice" empty="—" /></template>
              </el-table-column>
              <el-table-column label="会员价" width="92" align="right">
                <template #default="{ row }"><AmountText :value="row.memberPrice" empty="—" /></template>
              </el-table-column>
              <el-table-column label="最低售价" width="96" align="right">
                <template #default="{ row }"><AmountText :value="row.minSalePrice" empty="—" /></template>
              </el-table-column>
              <el-table-column label="状态" width="76" align="center">
                <template #default="{ row }">
                  <el-tag size="small" :type="row.isActive ? 'success' : 'info'">
                    {{ row.isActive ? '启用' : '停用' }}
                  </el-tag>
                </template>
              </el-table-column>
              <el-table-column prop="remark" label="备注" min-width="110" />
            </el-table>
            <div v-else class="pf-muted">暂无价格政策（使用档案基础价，底价回退参考进价）</div>
          </div>

          <div class="detail-section">
            <div class="section-title">
              图片
              <el-upload
                v-if="canMaster"
                :show-file-list="false"
                accept="image/*"
                :http-request="uploadImage"
                class="upload-inline"
              >
                <el-button size="small" icon="Upload" :loading="uploading">上传图片</el-button>
              </el-upload>
            </div>
            <div v-if="detail.images.length" class="image-list">
              <div v-for="img in detail.images" :key="img.id" class="image-item">
                <el-image
                  :src="img.url"
                  :preview-src-list="detail.images.map((i) => i.url)"
                  preview-teleported
                  fit="cover"
                  class="image-thumb"
                />
                <div class="image-ops">
                  <el-tag v-if="img.isMain" size="small" type="success">主图</el-tag>
                  <el-button
                    v-else-if="canMaster"
                    link
                    type="primary"
                    size="small"
                    @click="makeMain(img)"
                  >
                    设为主图
                  </el-button>
                  <el-button
                    v-if="canMaster"
                    link
                    type="danger"
                    size="small"
                    @click="removeImage(img)"
                  >
                    删除
                  </el-button>
                </div>
              </div>
            </div>
            <div v-else class="pf-muted">暂无图片</div>
          </div>
        </template>
      </div>
    </el-drawer>

    <!-- 新增/编辑 -->
    <el-dialog
      v-model="editDialog.visible"
      :title="editDialog.id ? '编辑配件档案' : '新增配件档案'"
      width="1000px"
      top="4vh"
      destroy-on-close
    >
      <el-tabs v-model="editTab">
        <el-tab-pane label="基础信息" name="base">
          <el-form :model="form" label-width="96px" size="default">
            <el-row :gutter="12">
              <el-col :span="8">
                <el-form-item label="配件编码">
                  <el-input v-model="form.partNo" placeholder="留空自动生成" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="通用名称" required>
                  <el-input v-model="form.name" placeholder="如 前刹车片" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="别名">
                  <el-input v-model="form.alias" placeholder="俗称/搜索别名" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="所属主档">
                  <el-input v-model="form.familyName" placeholder="留空按通用名称归组" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="配件分类">
                  <el-tree-select
                    v-model="form.categoryId"
                    :data="activeCategoryTree"
                    :props="{ value: 'id', label: 'name', children: 'children' }"
                    node-key="id"
                    check-strictly
                    filterable
                    clearable
                    placeholder="选择分类"
                    style="width: 100%"
                  />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="拼音码">
                  <el-input v-model="form.pinyinCode" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="品牌">
                  <el-input v-model="form.brand" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="品质等级">
                  <el-select v-model="form.qualityGrade" style="width: 100%">
                    <el-option v-for="o in gradeOptions" :key="o.value" :label="o.label" :value="o.value" />
                  </el-select>
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="规格型号">
                  <el-input v-model="form.spec" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="产地">
                  <el-input v-model="form.origin" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="条码">
                  <el-input v-model="form.barcode" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="单位">
                  <el-input v-model="form.unit" placeholder="个 / 套 / L" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="采购单位">
                  <el-input v-model="form.purchaseUnit" placeholder="箱 / 桶" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="换算率">
                  <el-input-number v-model="form.conversionRate" :min="0.001" :precision="3" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="最小销售单位">
                  <el-input v-model="form.minSaleUnit" placeholder="如 片 / 米" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="零售价">
                  <el-input-number v-model="form.retailPrice" :min="0" :precision="2" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="会员价">
                  <el-input-number v-model="form.memberPrice" :min="0" :precision="2" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="批发价">
                  <el-input-number v-model="form.wholesalePrice" :min="0" :precision="2" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="参考进价">
                  <el-input-number v-model="form.purchasePrice" :min="0" :precision="2" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="库存下限">
                  <el-input-number v-model="form.stockLower" :min="0" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="库存上限">
                  <el-input-number v-model="form.stockUpper" :min="0" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="保质期(月)">
                  <el-input-number v-model="form.shelfLifeMonths" :min="0" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="质保月">
                  <el-input-number v-model="form.warrantyMonth" :min="0" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="质保公里">
                  <el-input-number v-model="form.warrantyKm" :min="0" style="width: 100%" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="序列号管理">
                  <el-switch v-model="form.serialManaged" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="批次管理">
                  <el-switch v-model="form.batchManaged" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="通用件">
                  <el-switch v-model="form.fitmentUniversal" />
                </el-form-item>
              </el-col>
              <el-col :span="8">
                <el-form-item label="启用">
                  <el-switch v-model="form.isActive" />
                </el-form-item>
              </el-col>
              <el-col :span="24">
                <el-form-item label="备注">
                  <el-input v-model="form.remark" type="textarea" :rows="2" />
                </el-form-item>
              </el-col>
            </el-row>
          </el-form>
        </el-tab-pane>

        <el-tab-pane :label="`编码(${form.codes.length})`" name="codes">
          <div class="tab-actions">
            <el-button size="small" icon="Plus" @click="addCode">添加编码</el-button>
            <span class="pf-muted">一个配件可维护多个 OE/互换/品牌号；同一编码也可对应多个配件</span>
          </div>
          <el-table :data="form.codes" border size="small" empty-text="暂无编码">
            <el-table-column label="编码" min-width="180">
              <template #default="{ row }">
                <el-input v-model="row.code" placeholder="OE号 / 互换号 / 条码" />
              </template>
            </el-table-column>
            <el-table-column label="类型" width="140">
              <template #default="{ row }">
                <el-select v-model="row.codeType">
                  <el-option v-for="o in codeTypeOptions" :key="o.value" :label="o.label" :value="o.value" />
                </el-select>
              </template>
            </el-table-column>
            <el-table-column label="备注" min-width="160">
              <template #default="{ row }">
                <el-input v-model="row.note" />
              </template>
            </el-table-column>
            <el-table-column width="70" align="center">
              <template #default="{ $index }">
                <el-button link type="danger" @click="form.codes.splice($index, 1)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <el-tab-pane :label="`适配车型(${form.fitments.length})`" name="fitments">
          <div class="tab-actions">
            <el-button size="small" icon="Plus" @click="addFitment">添加适配</el-button>
            <span class="pf-muted">用于按品牌/车系/年款/排量反查配件；通用件请打开基础信息里的“通用件”</span>
          </div>
          <el-table :data="form.fitments" border size="small" empty-text="暂无适配车型">
            <el-table-column label="品牌" width="100">
              <template #default="{ row }"><el-input v-model="row.brand" /></template>
            </el-table-column>
            <el-table-column label="车系" width="110">
              <template #default="{ row }"><el-input v-model="row.series" /></template>
            </el-table-column>
            <el-table-column label="起" width="90">
              <template #default="{ row }">
                <el-input-number v-model="row.yearFrom" :min="1950" :max="2100" :controls="false" style="width: 100%" />
              </template>
            </el-table-column>
            <el-table-column label="止" width="90">
              <template #default="{ row }">
                <el-input-number v-model="row.yearTo" :min="1950" :max="2100" :controls="false" style="width: 100%" />
              </template>
            </el-table-column>
            <el-table-column label="排量" width="90">
              <template #default="{ row }"><el-input v-model="row.engineSpec" /></template>
            </el-table-column>
            <el-table-column label="配置" width="120">
              <template #default="{ row }"><el-input v-model="row.config" /></template>
            </el-table-column>
            <el-table-column label="备注" min-width="130">
              <template #default="{ row }"><el-input v-model="row.note" /></template>
            </el-table-column>
            <el-table-column width="70" align="center">
              <template #default="{ $index }">
                <el-button link type="danger" @click="form.fitments.splice($index, 1)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <el-tab-pane :label="`供货关系(${form.suppliers.length})`" name="suppliers">
          <div class="tab-actions">
            <el-button size="small" icon="Plus" @click="addSupplier">添加供货</el-button>
            <span class="pf-muted">可维护多供应商报价，并指定唯一主供</span>
          </div>
          <el-table :data="form.suppliers" border size="small" empty-text="暂无供货关系">
            <el-table-column label="供应商" min-width="170">
              <template #default="{ row }">
                <el-select v-model="row.supplierId" filterable placeholder="选择供应商" style="width: 100%">
                  <el-option v-for="s in supplierOptions" :key="s.id" :label="s.name" :value="s.id" />
                </el-select>
              </template>
            </el-table-column>
            <el-table-column label="供应商件号" width="130">
              <template #default="{ row }"><el-input v-model="row.supplierPartNo" /></template>
            </el-table-column>
            <el-table-column label="供货价" width="110">
              <template #default="{ row }">
                <el-input-number v-model="row.supplyPrice" :min="0" :precision="2" style="width: 100%" />
              </template>
            </el-table-column>
            <el-table-column label="含税" width="70" align="center">
              <template #default="{ row }"><el-switch v-model="row.taxIncluded" size="small" /></template>
            </el-table-column>
            <el-table-column label="货期(天)" width="100">
              <template #default="{ row }">
                <el-input-number v-model="row.leadDays" :min="0" :controls="false" style="width: 100%" />
              </template>
            </el-table-column>
            <el-table-column label="起订量" width="100">
              <template #default="{ row }">
                <el-input-number v-model="row.moq" :min="0" :precision="2" style="width: 100%" />
              </template>
            </el-table-column>
            <el-table-column label="主供" width="70" align="center">
              <template #default="{ row }">
                <el-checkbox
                  :model-value="row.isPrimary"
                  @change="(v: boolean) => setPrimarySupplier(row, v)"
                />
              </template>
            </el-table-column>
            <el-table-column label="备注" min-width="110">
              <template #default="{ row }"><el-input v-model="row.remark" /></template>
            </el-table-column>
            <el-table-column width="70" align="center">
              <template #default="{ $index }">
                <el-button link type="danger" @click="form.suppliers.splice($index, 1)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>
      </el-tabs>

      <template #footer>
        <el-button @click="editDialog.visible = false">取消</el-button>
        <el-button type="primary" :loading="editDialog.saving" @click="savePart">保存</el-button>
      </template>
    </el-dialog>

    <!-- 价格政策 -->
    <el-dialog
      v-model="policyDialog.visible"
      :title="`配件价格政策 · ${policyPartName}`"
      width="1040px"
      top="5vh"
      destroy-on-close
    >
      <div class="tab-actions">
        <el-button v-if="canMaster" size="small" type="primary" icon="Plus" @click="resetPolicyForm">
          新增政策
        </el-button>
        <span class="pf-muted">
          门店价优先于全网默认；未配置时回退配件档案基础价；最低售价为空时底价回退参考进价
        </span>
      </div>
      <el-table
        v-loading="policyDialog.loading"
        :data="policyDialog.rows"
        border
        size="small"
        max-height="260"
        empty-text="暂无价格政策"
      >
        <el-table-column prop="storeName" label="门店" width="120" fixed="left" />
        <el-table-column prop="effectiveFrom" label="生效日期" width="106" />
        <el-table-column label="零售价" width="96" align="right">
          <template #default="{ row }"><AmountText :value="row.retailPrice" empty="—" /></template>
        </el-table-column>
        <el-table-column label="批发价" width="96" align="right">
          <template #default="{ row }"><AmountText :value="row.wholesalePrice" empty="—" /></template>
        </el-table-column>
        <el-table-column label="会员价" width="96" align="right">
          <template #default="{ row }"><AmountText :value="row.memberPrice" empty="—" /></template>
        </el-table-column>
        <el-table-column label="最低售价" width="100" align="right">
          <template #default="{ row }"><AmountText :value="row.minSalePrice" empty="—" /></template>
        </el-table-column>
        <el-table-column label="状态" width="78" align="center">
          <template #default="{ row }">
            <el-tag size="small" :type="row.isActive ? 'success' : 'info'">
              {{ row.isActive ? '启用' : '停用' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="remark" label="备注" min-width="110" show-overflow-tooltip />
        <el-table-column v-if="canMaster" label="操作" width="110" align="center" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" @click="editPolicy(row)">编辑</el-button>
            <el-button link type="danger" @click="removePolicy(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>

      <el-form v-if="canMaster" :model="policyForm" label-width="90px" class="policy-form">
        <el-row :gutter="10">
          <el-col :span="8">
            <el-form-item label="适用门店">
              <el-select v-model="policyForm.storeId" style="width: 100%">
                <el-option label="全网默认" :value="0" />
                <el-option
                  v-for="s in activePolicyStores"
                  :key="s.id"
                  :label="s.name"
                  :value="s.id"
                />
              </el-select>
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="生效日期" required>
              <el-date-picker
                v-model="policyForm.effectiveFrom"
                type="date"
                value-format="YYYY-MM-DD"
                placeholder="选择生效日期"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
          <el-col :span="8">
            <el-form-item label="启用">
              <el-switch v-model="policyForm.isActive" />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="零售价">
              <el-input-number
                v-model="policyForm.retailPrice"
                :min="0"
                :precision="2"
                :controls="false"
                placeholder="留空不覆盖"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="批发价">
              <el-input-number
                v-model="policyForm.wholesalePrice"
                :min="0"
                :precision="2"
                :controls="false"
                placeholder="留空不覆盖"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="会员价">
              <el-input-number
                v-model="policyForm.memberPrice"
                :min="0"
                :precision="2"
                :controls="false"
                placeholder="留空不覆盖"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="最低售价">
              <el-input-number
                v-model="policyForm.minSalePrice"
                :min="0"
                :precision="2"
                :controls="false"
                placeholder="销售底价，留空不设"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
          <el-col :span="24">
            <el-form-item label="备注">
              <el-input v-model="policyForm.remark" placeholder="如 促销价 / 调整原因" />
            </el-form-item>
          </el-col>
        </el-row>
        <div class="category-form-actions">
          <el-button size="small" @click="resetPolicyForm">
            {{ policyDialog.editingId ? '取消编辑' : '清空' }}
          </el-button>
          <el-button
            size="small"
            type="primary"
            :loading="policyDialog.saving"
            @click="savePolicy"
          >
            {{ policyDialog.editingId ? '保存修改' : '新增政策' }}
          </el-button>
        </div>
      </el-form>

      <template #footer>
        <el-button @click="policyDialog.visible = false">关闭</el-button>
      </template>
    </el-dialog>

    <!-- 导入 -->
    <el-dialog v-model="importState.visible" title="批量导入配件档案" width="680px" destroy-on-close>
      <el-alert type="info" :closable="false" show-icon class="import-tip">
        <template #title>Excel 单表导入说明</template>
        <div class="import-desc">
          <div>· 通用名称必填；配件编码留空自动生成，重复编码会按行报错。</div>
          <div>· OE号/编码 与 适用车型 支持多条，使用英文分号 ; 分隔。</div>
          <div>· 适用车型格式：品牌|车系|起|止|排量|配置|备注（后四项可留空）。</div>
          <div>· 分类支持填写完整路径，如 底盘系统/制动；主供应商需先在供应商档案维护。</div>
          <div>· 单次返回逐行校验结果，校验通过的行会一次性入库。</div>
        </div>
      </el-alert>
      <div class="import-toolbar">
        <el-button icon="Download" @click="downloadTemplate">下载导入模板</el-button>
        <span class="pf-muted">建议先下载模板，按模板列名填写</span>
      </div>
      <el-upload
        drag
        :auto-upload="false"
        :limit="1"
        accept=".xlsx,.xls"
        :on-change="onImportFileChange"
        :on-remove="() => (importFile = null)"
        class="import-upload"
      >
        <el-icon class="el-icon--upload"><UploadFilled /></el-icon>
        <div class="el-upload__text">拖拽 Excel 到此处，或 <em>点击选择文件</em></div>
        <template #tip>
          <div class="el-upload__tip">仅支持 .xlsx / .xls，单文件不超过 20MB</div>
        </template>
      </el-upload>

      <div v-if="importState.result" class="import-result">
        <div class="import-summary">
          共 {{ importState.result.total }} 行：成功
          <b class="ok">{{ importState.result.success }}</b> 行，失败
          <b class="fail">{{ importState.result.failed }}</b> 行
        </div>
        <el-table
          v-if="importState.result.errors.length"
          :data="importState.result.errors"
          border
          size="small"
          max-height="220"
        >
          <el-table-column prop="row" label="行号" width="70" />
          <el-table-column prop="partNo" label="配件编码" width="140" />
          <el-table-column prop="message" label="失败原因" min-width="300" />
        </el-table>
      </div>

      <template #footer>
        <el-button @click="importState.visible = false">关闭</el-button>
        <el-button
          type="primary"
          :loading="importState.running"
          :disabled="!importFile"
          @click="runImport"
        >
          开始导入
        </el-button>
      </template>
    </el-dialog>

    <!-- 分类维护 -->
    <el-dialog v-model="categoryState.visible" title="配件分类维护" width="760px" destroy-on-close>
      <div class="tab-actions">
        <el-button size="small" type="primary" icon="Plus" @click="openCategoryCreate()">新增一级分类</el-button>
        <span class="pf-muted">分类支持三级，编码留空自动生成</span>
      </div>
      <el-table
        v-loading="categoryState.loading"
        :data="categoryTree"
        row-key="id"
        border
        size="small"
        default-expand-all
        :tree-props="{ children: 'children' }"
      >
        <el-table-column prop="code" label="编码" width="140" />
        <el-table-column prop="name" label="分类名称" min-width="200" />
        <el-table-column prop="level" label="层级" width="70" align="center" />
        <el-table-column prop="sort" label="排序" width="70" align="center" />
        <el-table-column label="状态" width="80" align="center">
          <template #default="{ row }">
            <el-tag size="small" :type="row.isActive ? 'success' : 'info'">
              {{ row.isActive ? '启用' : '停用' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="160" align="center">
          <template #default="{ row }">
            <el-button
              v-if="row.level < 3"
              link
              type="primary"
              @click="openCategoryCreate(row)"
            >
              加下级
            </el-button>
            <el-button link type="primary" @click="openCategoryEdit(row)">编辑</el-button>
          </template>
        </el-table-column>
      </el-table>

      <el-form v-if="categoryForm.visible" :model="categoryForm" label-width="90px" class="category-form">
        <el-row :gutter="10">
          <el-col :span="12">
            <el-form-item label="上级分类">
              <el-tree-select
                v-model="categoryForm.parentId"
                :data="activeCategoryTree"
                :props="{ value: 'id', label: 'name', children: 'children' }"
                node-key="id"
                check-strictly
                clearable
                :disabled="Boolean(categoryForm.id)"
                placeholder="不选为一级分类"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="分类编码">
              <el-input v-model="categoryForm.code" placeholder="留空自动生成" />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="分类名称" required>
              <el-input v-model="categoryForm.name" />
            </el-form-item>
          </el-col>
          <el-col :span="6">
            <el-form-item label="排序">
              <el-input-number v-model="categoryForm.sort" :min="0" style="width: 100%" />
            </el-form-item>
          </el-col>
          <el-col :span="6">
            <el-form-item label="启用">
              <el-switch v-model="categoryForm.isActive" />
            </el-form-item>
          </el-col>
        </el-row>
        <div class="category-form-actions">
          <el-button size="small" @click="categoryForm.visible = false">取消</el-button>
          <el-button size="small" type="primary" :loading="categoryState.saving" @click="saveCategory">
            保存分类
          </el-button>
        </div>
      </el-form>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import type { UploadFile } from 'element-plus'
import PfTable, { type PfColumn } from '@/components/PfTable.vue'
import StatusTag from '@/components/StatusTag.vue'
import AmountText from '@/components/AmountText.vue'
import { usePerm } from '@/utils/perm'
import { dictOptions } from '@/utils/dict'
import {
  createPartArchive,
  createPartCategory,
  createPartPricePolicy,
  deletePartImage,
  deletePartPricePolicy,
  downloadImportTemplate,
  exportPartArchive,
  getPartArchive,
  importPartArchive,
  listPartBrands,
  listPartCategories,
  listPartPricePolicies,
  listPartSupplierOptions,
  queryPartArchive,
  saveBlob,
  setPartMainImage,
  updatePartArchive,
  updatePartCategory,
  updatePartPricePolicy,
  uploadPartImage,
  type PartArchiveDetail,
  type PartArchiveRow,
  type PartCategoryRow,
  type PartImageRow,
  type PartImportResult,
  type SavePartArchiveInput,
  type SavePartPricePolicyInput,
  type SupplierOption,
} from '@/api/partArchive'
import { listMasterStores } from '@/api/master'
import type { MasterStoreOptionRow, PartPricePolicyRow } from '@/api/types'

const { can } = usePerm()
const canMaster = computed(() => can('master:manage'))
const gradeOptions = dictOptions('qualityGrade')

const codeTypeOptions = [
  { value: 'oe', label: '原厂号' },
  { value: 'interchange', label: '互换号' },
  { value: 'brand', label: '品牌号' },
  { value: 'alias', label: '别名' },
  { value: 'barcode', label: '条码' },
  { value: 'supplier', label: '供应商号' },
  { value: 'custom', label: '自定义' },
]

function codeTypeLabel(value: string) {
  return codeTypeOptions.find((o) => o.value === value)?.label ?? value
}

// ===== 查询 =====
const query = reactive({
  keyword: '',
  categoryId: null as number | null,
  brand: '',
  qualityGrade: '',
  fitmentBrand: '',
  fitmentSeries: '',
  fitmentYear: null as number | null,
  engineSpec: '',
  supplierId: null as number | null,
  stockScope: '',
  includeInactive: false,
})
const advanced = ref(false)
const rows = ref<PartArchiveRow[]>([])
const total = ref(0)
const page = ref(1)
const size = ref(20)
const loading = ref(false)
const brands = ref<string[]>([])
const supplierOptions = ref<SupplierOption[]>([])
const categories = ref<PartCategoryRow[]>([])

interface CategoryNode extends PartCategoryRow {
  children?: CategoryNode[]
}

const categoryTree = computed<CategoryNode[]>(() => buildCategoryTree(categories.value))
const activeCategoryTree = computed<CategoryNode[]>(() => filterActiveNodes(categoryTree.value))

function filterActiveNodes(nodes: CategoryNode[]): CategoryNode[] {
  return nodes
    .filter((n) => n.isActive)
    .map((n) => ({ ...n, children: filterActiveNodes(n.children ?? []) }))
}

function buildCategoryTree(list: PartCategoryRow[]): CategoryNode[] {
  const map = new Map<number, CategoryNode>()
  list.forEach((c) => map.set(c.id, { ...c, children: [] }))
  const roots: CategoryNode[] = []
  map.forEach((node) => {
    if (node.parentId && map.has(node.parentId)) map.get(node.parentId)!.children!.push(node)
    else roots.push(node)
  })
  const sortNodes = (nodes: CategoryNode[]) => {
    nodes.sort((a, b) => a.sort - b.sort || a.code.localeCompare(b.code))
    nodes.forEach((n) => n.children && sortNodes(n.children))
  }
  sortNodes(roots)
  return roots
}

async function load(resetPage?: number) {
  if (resetPage) page.value = resetPage
  loading.value = true
  try {
    const result = await queryPartArchive({
      ...query,
      brand: query.brand || undefined,
      qualityGrade: query.qualityGrade || undefined,
      stockScope: query.stockScope || undefined,
      page: page.value,
      size: size.value,
    })
    rows.value = result.rows
    total.value = result.total
  } finally {
    loading.value = false
  }
}

function resetQuery() {
  Object.assign(query, {
    keyword: '',
    categoryId: null,
    brand: '',
    qualityGrade: '',
    fitmentBrand: '',
    fitmentSeries: '',
    fitmentYear: null,
    engineSpec: '',
    supplierId: null,
    stockScope: '',
    includeInactive: false,
  })
  load(1)
}

async function loadOptions() {
  const [brandList, suppliers, categoryList] = await Promise.all([
    listPartBrands(),
    listPartSupplierOptions(),
    listPartCategories(true),
  ])
  brands.value = brandList
  supplierOptions.value = suppliers
  categories.value = categoryList
}

// ===== 列表 =====
const columns: PfColumn[] = [
  { prop: 'mainImageUrl', label: '图片', width: 64, align: 'center', required: true },
  { prop: 'partNo', label: '配件编码', width: 130, fixed: 'left' },
  { prop: 'name', label: '通用名称 / 别名', minWidth: 170, required: true },
  { prop: 'categoryPath', label: '分类', minWidth: 150 },
  { prop: 'brand', label: '品牌', width: 90 },
  { prop: 'qualityGrade', label: '品质', width: 88 },
  { prop: 'spec', label: '规格', width: 100 },
  { prop: 'codeSummary', label: '编码(OE/互换)', minWidth: 170 },
  { prop: 'fitmentSummary', label: '适用车型', minWidth: 180 },
  { prop: 'supplierCount', label: '供货', width: 70, align: 'center' },
  { prop: 'stockQty', label: '可用库存', width: 96, align: 'right' },
  { prop: 'retailPrice', label: '零售价', width: 96, align: 'right' },
  { prop: 'minSalePrice', label: '最低售价', width: 96, align: 'right' },
  { prop: 'purchasePrice', label: '参考进价', width: 104, align: 'right' },
  { prop: 'isActive', label: '状态', width: 76, align: 'center' },
  { prop: 'actions', label: '操作', width: 110, align: 'center', fixed: 'right', required: true },
]

// ===== 详情 =====
const drawerVisible = ref(false)
const detailLoading = ref(false)
const detail = ref<PartArchiveDetail | null>(null)
const uploading = ref(false)

const mainImage = computed(
  () => detail.value?.images.find((i) => i.isMain) ?? detail.value?.images[0] ?? null,
)

async function openDetail(row: PartArchiveRow) {
  drawerVisible.value = true
  detailLoading.value = true
  try {
    detail.value = await getPartArchive(row.id)
  } finally {
    detailLoading.value = false
  }
}

async function reloadDetail() {
  if (!detail.value) return
  detail.value = await getPartArchive(detail.value.part.id)
}

function searchByCode(code: string) {
  query.keyword = code
  drawerVisible.value = false
  load(1)
}

async function uploadImage(options: { file: File }) {
  if (!detail.value) return
  uploading.value = true
  try {
    await uploadPartImage(detail.value.part.id, options.file, false)
    ElMessage.success('图片已上传')
    await reloadDetail()
    await load()
  } finally {
    uploading.value = false
  }
}

async function makeMain(img: PartImageRow) {
  if (!detail.value) return
  await setPartMainImage(detail.value.part.id, img.id)
  ElMessage.success('已设为主图')
  await reloadDetail()
  await load()
}

async function removeImage(img: PartImageRow) {
  if (!detail.value) return
  await ElMessageBox.confirm('确认删除该图片？', '提示', { type: 'warning' })
  await deletePartImage(detail.value.part.id, img.id)
  ElMessage.success('图片已删除')
  await reloadDetail()
  await load()
}

// ===== 新增 / 编辑 =====
interface CodeDraft { code: string; codeType: string; note: string }
interface FitmentDraft {
  brand: string
  series: string
  yearFrom: number | null
  yearTo: number | null
  engineSpec: string
  config: string
  note: string
}
interface SupplierDraft {
  supplierId: number | null
  supplierPartNo: string
  supplyPrice: number | null
  taxIncluded: boolean
  leadDays: number | null
  moq: number | null
  isPrimary: boolean
  remark: string
}

function blankForm() {
  return {
    partNo: '',
    name: '',
    alias: '',
    familyName: '',
    categoryId: null as number | null,
    pinyinCode: '',
    brand: '',
    qualityGrade: 'brand',
    spec: '',
    origin: '',
    unit: '个',
    purchaseUnit: '',
    conversionRate: 1,
    minSaleUnit: '',
    barcode: '',
    purchasePrice: null as number | null,
    retailPrice: null as number | null,
    wholesalePrice: null as number | null,
    memberPrice: null as number | null,
    stockLower: 0,
    stockUpper: 0,
    serialManaged: false,
    batchManaged: false,
    shelfLifeMonths: null as number | null,
    warrantyMonth: null as number | null,
    warrantyKm: null as number | null,
    fitmentUniversal: false,
    isActive: true,
    remark: '',
    codes: [] as CodeDraft[],
    fitments: [] as FitmentDraft[],
    suppliers: [] as SupplierDraft[],
  }
}

const form = reactive(blankForm())
const editDialog = reactive({ visible: false, id: 0, saving: false })
const editTab = ref('base')

function fillForm(data: PartArchiveDetail) {
  const p = data.part
  Object.assign(form, {
    partNo: p.partNo,
    name: p.name,
    alias: p.alias ?? '',
    familyName: p.familyName ?? '',
    categoryId: p.categoryId ?? null,
    pinyinCode: p.pinyinCode ?? '',
    brand: p.brand ?? '',
    qualityGrade: p.qualityGrade,
    spec: p.spec ?? '',
    origin: p.origin ?? '',
    unit: p.unit,
    purchaseUnit: p.purchaseUnit ?? '',
    conversionRate: p.conversionRate ?? 1,
    minSaleUnit: p.minSaleUnit ?? '',
    barcode: p.barcode ?? '',
    purchasePrice: p.purchasePrice ?? null,
    retailPrice: p.retailPrice ?? null,
    wholesalePrice: p.wholesalePrice ?? null,
    memberPrice: p.memberPrice ?? null,
    stockLower: p.stockLower,
    stockUpper: p.stockUpper,
    serialManaged: p.serialManaged,
    batchManaged: p.batchManaged ?? false,
    shelfLifeMonths: p.shelfLifeMonths ?? null,
    warrantyMonth: p.warrantyMonth ?? null,
    warrantyKm: p.warrantyKm ?? null,
    fitmentUniversal: p.fitmentUniversal,
    isActive: p.isActive,
    remark: p.remark ?? '',
    codes: data.codes.map((c) => ({ code: c.code, codeType: c.codeType, note: c.note ?? '' })),
    fitments: data.fitments.map((f) => ({
      brand: f.brand ?? '',
      series: f.series ?? '',
      yearFrom: f.yearFrom ?? null,
      yearTo: f.yearTo ?? null,
      engineSpec: f.engineSpec ?? '',
      config: f.config ?? '',
      note: f.note ?? '',
    })),
    suppliers: data.suppliers.map((s) => ({
      supplierId: s.supplierId,
      supplierPartNo: s.supplierPartNo ?? '',
      supplyPrice: s.supplyPrice ?? null,
      taxIncluded: s.taxIncluded,
      leadDays: s.leadDays ?? null,
      moq: s.moq ?? null,
      isPrimary: s.isPrimary,
      remark: s.remark ?? '',
    })),
  })
}

function openCreate() {
  Object.assign(form, blankForm())
  editDialog.id = 0
  editTab.value = 'base'
  editDialog.visible = true
}

async function openEdit(row: PartArchiveRow) {
  const data = await getPartArchive(row.id)
  fillForm(data)
  editDialog.id = row.id
  editTab.value = 'base'
  editDialog.visible = true
}

function addCode() {
  form.codes.push({ code: '', codeType: 'oe', note: '' })
}

function addFitment() {
  form.fitments.push({
    brand: '',
    series: '',
    yearFrom: null,
    yearTo: null,
    engineSpec: '',
    config: '',
    note: '',
  })
}

function addSupplier() {
  form.suppliers.push({
    supplierId: null,
    supplierPartNo: '',
    supplyPrice: null,
    taxIncluded: true,
    leadDays: null,
    moq: null,
    isPrimary: form.suppliers.length === 0,
    remark: '',
  })
}

function setPrimarySupplier(row: SupplierDraft, checked: boolean) {
  form.suppliers.forEach((s) => (s.isPrimary = false))
  row.isPrimary = checked
}

function trim(value?: string | null) {
  return (value ?? '').trim() || undefined
}

async function savePart() {
  if (!form.name.trim()) {
    ElMessage.warning('通用名称必填')
    editTab.value = 'base'
    return
  }
  const codes = form.codes.filter((c) => c.code.trim())
  const fitments = form.fitments.filter(
    (f) => f.brand.trim() || f.series.trim() || f.engineSpec.trim() || f.config.trim() || f.note.trim(),
  )
  const suppliers = form.suppliers.filter((s) => s.supplierId != null)
  if (new Set(suppliers.map((s) => s.supplierId)).size !== suppliers.length) {
    ElMessage.warning('供货关系中的供应商重复')
    editTab.value = 'suppliers'
    return
  }

  const payload: SavePartArchiveInput = {
    partNo: trim(form.partNo),
    name: form.name.trim(),
    alias: trim(form.alias),
    familyName: trim(form.familyName),
    categoryId: form.categoryId,
    pinyinCode: trim(form.pinyinCode),
    brand: trim(form.brand),
    qualityGrade: form.qualityGrade,
    spec: trim(form.spec),
    origin: trim(form.origin),
    unit: form.unit?.trim() || '个',
    purchaseUnit: trim(form.purchaseUnit),
    conversionRate: form.conversionRate || 1,
    minSaleUnit: trim(form.minSaleUnit),
    barcode: trim(form.barcode),
    purchasePrice: form.purchasePrice,
    retailPrice: form.retailPrice,
    wholesalePrice: form.wholesalePrice,
    memberPrice: form.memberPrice,
    stockLower: form.stockLower ?? 0,
    stockUpper: form.stockUpper ?? 0,
    serialManaged: form.serialManaged,
    batchManaged: form.batchManaged,
    shelfLifeMonths: form.shelfLifeMonths,
    warrantyMonth: form.warrantyMonth,
    warrantyKm: form.warrantyKm,
    fitmentUniversal: form.fitmentUniversal,
    isActive: form.isActive,
    remark: trim(form.remark),
    codes: codes.map((c) => ({
      code: c.code.trim(),
      codeType: c.codeType,
      note: trim(c.note),
    })),
    fitments: fitments.map((f) => ({
      brand: trim(f.brand),
      series: trim(f.series),
      yearFrom: f.yearFrom,
      yearTo: f.yearTo,
      engineSpec: trim(f.engineSpec),
      config: trim(f.config),
      note: trim(f.note),
    })),
    suppliers: suppliers.map((s) => ({
      supplierId: s.supplierId,
      supplierPartNo: trim(s.supplierPartNo),
      supplyPrice: s.supplyPrice,
      taxIncluded: s.taxIncluded,
      leadDays: s.leadDays,
      moq: s.moq,
      isPrimary: s.isPrimary,
      remark: trim(s.remark),
    })),
  }

  editDialog.saving = true
  try {
    if (editDialog.id) await updatePartArchive(editDialog.id, payload)
    else await createPartArchive(payload)
    ElMessage.success('配件档案已保存')
    editDialog.visible = false
    await load()
    await loadOptions()
    if (drawerVisible.value) await reloadDetail()
  } finally {
    editDialog.saving = false
  }
}

// ===== 导入 / 导出 =====
const importState = reactive({
  visible: false,
  running: false,
  result: null as PartImportResult | null,
})
const importFile = ref<File | null>(null)

function openImport() {
  importState.visible = true
  importState.result = null
  importFile.value = null
}

function onImportFileChange(file: UploadFile) {
  importFile.value = file.raw ?? null
}

async function downloadTemplate() {
  const blob = await downloadImportTemplate()
  saveBlob(blob, '配件导入模板.xlsx')
}

async function runImport() {
  if (!importFile.value) return
  importState.running = true
  try {
    importState.result = await importPartArchive(importFile.value)
    const result = importState.result
    if (result.success > 0) {
      ElMessage.success(`导入成功 ${result.success} 行`)
      await load(1)
      await loadOptions()
    } else {
      ElMessage.warning('没有可导入的行，请查看失败原因')
    }
  } finally {
    importState.running = false
  }
}

async function doExport() {
  const blob = await exportPartArchive({
    ...query,
    brand: query.brand || undefined,
    qualityGrade: query.qualityGrade || undefined,
    stockScope: query.stockScope || undefined,
    page: 1,
    size: 10000,
  })
  const stamp = new Date().toISOString().slice(0, 10)
  saveBlob(blob, `配件档案_${stamp}.xlsx`)
}

// ===== 分类维护 =====
const categoryState = reactive({ visible: false, loading: false, saving: false })
const categoryForm = reactive({
  visible: false,
  id: 0,
  parentId: null as number | null,
  code: '',
  name: '',
  sort: 0,
  isActive: true,
})

async function loadCategories() {
  categoryState.loading = true
  try {
    categories.value = await listPartCategories(true)
  } finally {
    categoryState.loading = false
  }
}

async function openCategoryManager() {
  categoryState.visible = true
  categoryForm.visible = false
  await loadCategories()
}

function openCategoryCreate(parent?: CategoryNode) {
  Object.assign(categoryForm, {
    visible: true,
    id: 0,
    parentId: parent?.id ?? null,
    code: '',
    name: '',
    sort: 0,
    isActive: true,
  })
}

function openCategoryEdit(node: CategoryNode) {
  Object.assign(categoryForm, {
    visible: true,
    id: node.id,
    parentId: node.parentId ?? null,
    code: node.code,
    name: node.name,
    sort: node.sort,
    isActive: node.isActive,
  })
}

async function saveCategory() {
  if (!categoryForm.name.trim()) {
    ElMessage.warning('分类名称必填')
    return
  }
  categoryState.saving = true
  try {
    const payload = {
      code: trim(categoryForm.code),
      name: categoryForm.name.trim(),
      parentId: categoryForm.id ? null : categoryForm.parentId,
      sort: categoryForm.sort,
      isActive: categoryForm.isActive,
    }
    if (categoryForm.id) await updatePartCategory(categoryForm.id, payload)
    else await createPartCategory(payload)
    ElMessage.success('分类已保存')
    categoryForm.visible = false
    await loadCategories()
  } finally {
    categoryState.saving = false
  }
}

// ===== 价格政策 =====
const policyDialog = reactive({
  visible: false,
  partId: 0,
  loading: false,
  saving: false,
  editingId: 0,
  rows: [] as PartPricePolicyRow[],
})
const policyPartName = ref('')
const policyStores = ref<MasterStoreOptionRow[]>([])
const activePolicyStores = computed(() => policyStores.value.filter((s) => s.status))

function todayStr() {
  const d = new Date()
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${d.getFullYear()}-${m}-${day}`
}

const policyForm = reactive({
  storeId: 0,
  effectiveFrom: todayStr(),
  retailPrice: null as number | null,
  wholesalePrice: null as number | null,
  memberPrice: null as number | null,
  minSalePrice: null as number | null,
  isActive: true,
  remark: '',
})

function resetPolicyForm() {
  policyDialog.editingId = 0
  Object.assign(policyForm, {
    storeId: 0,
    effectiveFrom: todayStr(),
    retailPrice: null,
    wholesalePrice: null,
    memberPrice: null,
    minSalePrice: null,
    isActive: true,
    remark: '',
  })
}

async function openPricePolicyDialog() {
  if (!detail.value) return
  policyDialog.partId = detail.value.part.id
  policyPartName.value = `${detail.value.part.partNo} ${detail.value.part.name}`
  policyDialog.rows = detail.value.pricePolicies ?? []
  resetPolicyForm()
  policyDialog.visible = true
  policyDialog.loading = true
  try {
    const [stores, policies] = await Promise.all([
      listMasterStores(),
      listPartPricePolicies(policyDialog.partId),
    ])
    policyStores.value = stores
    policyDialog.rows = policies
  } finally {
    policyDialog.loading = false
  }
}

function editPolicy(row: PartPricePolicyRow) {
  policyDialog.editingId = row.id
  Object.assign(policyForm, {
    storeId: row.storeId,
    effectiveFrom: row.effectiveFrom?.slice(0, 10) ?? todayStr(),
    retailPrice: row.retailPrice ?? null,
    wholesalePrice: row.wholesalePrice ?? null,
    memberPrice: row.memberPrice ?? null,
    minSalePrice: row.minSalePrice ?? null,
    isActive: row.isActive,
    remark: row.remark ?? '',
  })
}

async function savePolicy() {
  if (!policyForm.effectiveFrom) {
    ElMessage.warning('生效日期必填')
    return
  }
  const hasPrice = [
    policyForm.retailPrice,
    policyForm.wholesalePrice,
    policyForm.memberPrice,
    policyForm.minSalePrice,
  ].some((v) => v !== null && v !== undefined)
  if (!hasPrice) {
    ElMessage.warning('零售价/批发价/会员价/最低售价至少填写一项')
    return
  }
  policyDialog.saving = true
  try {
    const payload: SavePartPricePolicyInput = {
      storeId: policyForm.storeId,
      effectiveFrom: policyForm.effectiveFrom,
      retailPrice: policyForm.retailPrice,
      wholesalePrice: policyForm.wholesalePrice,
      memberPrice: policyForm.memberPrice,
      minSalePrice: policyForm.minSalePrice,
      isActive: policyForm.isActive,
      remark: trim(policyForm.remark),
    }
    if (policyDialog.editingId) await updatePartPricePolicy(policyDialog.editingId, payload)
    else await createPartPricePolicy(policyDialog.partId, payload)
    ElMessage.success('价格政策已保存')
    resetPolicyForm()
    policyDialog.rows = await listPartPricePolicies(policyDialog.partId)
    await reloadDetail()
    await load()
  } finally {
    policyDialog.saving = false
  }
}

async function removePolicy(row: PartPricePolicyRow) {
  await ElMessageBox.confirm(
    `确认删除「${row.storeName}」${row.effectiveFrom} 的价格政策？`,
    '提示',
    { type: 'warning' },
  )
  await deletePartPricePolicy(row.id)
  ElMessage.success('价格政策已删除')
  policyDialog.rows = await listPartPricePolicies(policyDialog.partId)
  await reloadDetail()
  await load()
}

watch([page, size], () => load())

onMounted(() => {
  load()
  loadOptions()
})
</script>

<style scoped>
.archive-toolbar {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

.archive-toolbar.advanced {
  background: #f8fafc;
  border: 1px dashed #e4e7ed;
  border-radius: 6px;
  padding: 8px 10px;
  margin-bottom: 8px;
}

.filter-label {
  color: #909399;
  font-size: 12px;
  margin-left: 4px;
}

.spacer {
  flex: 1;
}

.row-thumb {
  width: 34px;
  height: 34px;
  border-radius: 4px;
  display: block;
  margin: 0 auto;
}

.row-thumb-empty {
  background: #f5f7fa;
  color: #c0c4cc;
  display: flex;
  align-items: center;
  justify-content: center;
}

.name-cell {
  display: flex;
  flex-direction: column;
  line-height: 1.35;
}

.name-main {
  font-weight: 600;
}

.name-alias {
  color: #909399;
  font-size: 12px;
}

.code-cell {
  display: flex;
  align-items: center;
  gap: 4px;
  flex-wrap: wrap;
  font-size: 12px;
}

.ellipsis-2 {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  font-size: 12px;
  line-height: 1.35;
}

.detail-wrap {
  padding: 0 4px 24px;
}

.detail-head {
  display: flex;
  gap: 14px;
  padding: 4px 0 14px;
  border-bottom: 1px solid #ebeef5;
}

.detail-cover {
  width: 96px;
  height: 96px;
  border-radius: 8px;
  flex-shrink: 0;
}

.detail-cover-empty {
  background: #f5f7fa;
  color: #c0c4cc;
  display: flex;
  align-items: center;
  justify-content: center;
}

.detail-title {
  flex: 1;
  min-width: 0;
}

.detail-name {
  font-size: 18px;
  font-weight: 700;
  display: flex;
  align-items: center;
  gap: 8px;
}

.detail-sub {
  margin-top: 6px;
  color: #606266;
  font-size: 12px;
  display: flex;
  flex-wrap: wrap;
  gap: 4px 14px;
}

.detail-actions {
  margin-top: 10px;
  display: flex;
  gap: 8px;
}

.detail-desc {
  margin-top: 14px;
}

.detail-section {
  margin-top: 18px;
}

.section-title {
  font-weight: 600;
  font-size: 13px;
  margin-bottom: 8px;
  display: flex;
  align-items: center;
  gap: 10px;
}

.section-title .pf-muted {
  font-weight: 400;
  font-size: 12px;
}

.code-list {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.code-chip {
  cursor: pointer;
}

.code-type {
  color: #909399;
  font-size: 11px;
  margin-left: 4px;
}

.image-list {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
}

.image-item {
  width: 120px;
}

.image-thumb {
  width: 120px;
  height: 90px;
  border-radius: 6px;
  border: 1px solid #ebeef5;
}

.image-ops {
  margin-top: 4px;
  display: flex;
  align-items: center;
  gap: 6px;
}

.tab-actions {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-bottom: 10px;
}

.import-desc {
  font-size: 12px;
  line-height: 1.7;
  color: #606266;
}

.import-toolbar {
  display: flex;
  align-items: center;
  gap: 10px;
  margin: 12px 0 8px;
}

.import-upload {
  margin-top: 4px;
}

.import-result {
  margin-top: 14px;
}

.import-summary {
  font-size: 13px;
  margin-bottom: 8px;
}

.import-summary .ok {
  color: #67c23a;
}

.import-summary .fail {
  color: #f56c6c;
}

.category-form {
  margin-top: 14px;
  border-top: 1px dashed #ebeef5;
  padding-top: 12px;
}

.category-form-actions {
  text-align: right;
}

.policy-form {
  margin-top: 14px;
  border-top: 1px dashed #ebeef5;
  padding-top: 12px;
}

.upload-inline {
  display: inline-block;
}

.zero {
  color: #f56c6c;
}
</style>
