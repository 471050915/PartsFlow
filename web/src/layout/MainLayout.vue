<template>
  <el-container class="layout">
    <el-aside width="212px" class="aside">
      <div class="logo">
        <span class="logo-mark">PF</span>
        <div>
          <div class="logo-text">PartsFlow</div>
          <div class="logo-sub">汽修管理系统</div>
        </div>
      </div>
      <el-menu
        :default-active="activeMenu"
        router
        class="menu"
        background-color="transparent"
        text-color="#b7c6dd"
        active-text-color="#223963"
      >
        <el-menu-item index="/">
          <el-icon><Odometer /></el-icon>
          <span>工作台</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('intake:view')" index="/intake">
          <el-icon><Van /></el-icon>
          <span>接车开单</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('wo:view')" index="/work-orders">
          <el-icon><Tickets /></el-icon>
          <span>工单管理</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('quotation:view')" index="/quotations">
          <el-icon><Document /></el-icon>
          <span>报价单</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('settle:view')" index="/settlements">
          <el-icon><Money /></el-icon>
          <span>结算单</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('settle:daily-close') || user.hasPerm('settle:view')" index="/daily-close">
          <el-icon><Calendar /></el-icon>
          <span>每日日结</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('insurance:view')" index="/insurance">
          <el-icon><Umbrella /></el-icon>
          <span>理赔中心</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('approval:view')" index="/approvals">
          <el-icon><Stamp /></el-icon>
          <span>审批中心</span>
          <el-badge
            v-if="pendingCount > 0"
            :value="pendingCount"
            :max="99"
            class="menu-badge"
          />
        </el-menu-item>
        <el-menu-item v-if="reportMenu" index="/reports">
          <el-icon><TrendCharts /></el-icon>
          <span>报表分析</span>
        </el-menu-item>
        <el-menu-item
          v-if="user.hasPerm('commission:self') || user.hasPerm('commission:view')"
          index="/commissions"
        >
          <el-icon><Coin /></el-icon>
          <span>员工提成</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('audit:view')" index="/audit">
          <el-icon><DocumentChecked /></el-icon>
          <span>审计日志</span>
        </el-menu-item>
        <div v-if="hasBizMenu" class="menu-group">业务模块</div>
        <el-menu-item v-if="user.hasPerm('card:view')" index="/cards">
          <el-icon><CreditCard /></el-icon>
          <span>会员卡</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('stock:view')" index="/inventory">
          <el-icon><Box /></el-icon>
          <span>库存管理</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('purchase:view')" index="/purchase">
          <el-icon><ShoppingCart /></el-icon>
          <span>采购管理</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('sales:view')" index="/sales">
          <el-icon><Sell /></el-icon>
          <span>销售单</span>
        </el-menu-item>
        <el-menu-item v-if="user.hasPerm('master:view')" index="/master">
          <el-icon><Collection /></el-icon>
          <span>基础资料</span>
        </el-menu-item>
      </el-menu>
    </el-aside>

    <el-container>
      <el-header class="header" height="52px">
        <div class="header-left">
          <el-tooltip content="切换门店（全站数据与单据归属随门店变化）" placement="bottom">
            <el-dropdown trigger="click" @command="switchStore">
              <span class="store-chip">
                <el-icon><Shop /></el-icon>
                <span class="store">{{ store.current?.name ?? '成都高新店' }}</span>
                <el-tag v-if="!store.canWrite" size="small" type="warning" effect="plain">跨店只读</el-tag>
                <el-icon><ArrowDown /></el-icon>
              </span>
              <template #dropdown>
                <el-dropdown-menu>
                  <el-dropdown-item
                    v-for="s in store.list"
                    :key="s.id"
                    :command="s.id"
                    :disabled="s.id === store.currentId"
                  >
                    {{ s.name }}
                    <el-tag
                      size="small"
                      :type="s.access === 'read' ? 'warning' : 'success'"
                      effect="plain"
                      class="store-access"
                    >
                      {{ s.access === 'read' ? '只读' : '可写' }}
                    </el-tag>
                  </el-dropdown-item>
                </el-dropdown-menu>
              </template>
            </el-dropdown>
          </el-tooltip>
          <el-tag size="small" effect="plain" type="info">演示环境</el-tag>
        </div>
        <div class="header-right">
          <el-tooltip content="切换演示身份（决定权限与字段脱敏）" placement="bottom">
            <el-dropdown trigger="click" @command="switchUser">
              <span class="user-chip">
                <el-avatar :size="26" class="user-avatar">{{ user.current.roleName.slice(0, 1) }}</el-avatar>
                <span class="user-name">{{ user.current.username }}</span>
                <el-tag size="small" effect="dark">{{ user.current.roleName }}</el-tag>
                <el-icon><ArrowDown /></el-icon>
              </span>
              <template #dropdown>
                <el-dropdown-menu>
                  <el-dropdown-item
                    v-for="u in users"
                    :key="u.id"
                    :command="u.id"
                    :disabled="u.id === user.currentId"
                  >
                    {{ u.username }}（{{ u.roleName }}）
                  </el-dropdown-item>
                </el-dropdown-menu>
              </template>
            </el-dropdown>
          </el-tooltip>
        </div>
      </el-header>

      <el-main class="main">
        <router-view />
      </el-main>
    </el-container>
  </el-container>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessageBox } from 'element-plus'
import { DEMO_USERS, useUserStore } from '@/stores/user'
import { useStoreStore } from '@/stores/store'
import { listPending } from '@/api/approval'

const route = useRoute()
const user = useUserStore()
const store = useStoreStore()
const users = DEMO_USERS
const pendingCount = ref(0)
const hasBizMenu = computed(() =>
  ['card:view', 'stock:view', 'purchase:view', 'sales:view', 'master:view'].some((c) =>
    user.hasPerm(c),
  ),
)
const reportMenu = computed(() =>
  ['report:revenue', 'report:tech', 'report:slow-moving', 'report:customer'].some((c) =>
    user.hasPerm(c),
  ),
)

const activeMenu = computed(
  () => (route.meta?.activeMenu as string) ?? route.path,
)

function switchUser(id: number) {
  user.setUser(id)
}

async function switchStore(id: number) {
  const target = store.list.find((s) => s.id === id)
  try {
    await ElMessageBox.confirm(
      `切换后全站数据与单据归属为「${target?.name ?? ''}」，确认切换？`,
      '切换门店',
      { type: 'warning', confirmButtonText: '确认切换', cancelButtonText: '取消' },
    )
  } catch {
    return
  }
  store.setStore(id)
}

onMounted(async () => {
  try {
    await store.load()
  } catch {
    /* 门店列表不可用时保留默认门店 */
  }
  if (user.hasPerm('approval:view')) {
    try {
      pendingCount.value = (await listPending()).length
    } catch {
      pendingCount.value = 0
    }
  }
})
</script>

<style scoped>
.layout {
  height: 100%;
}

.aside {
  background: linear-gradient(180deg, #2a446f 0%, #1d3156 100%);
  display: flex;
  flex-direction: column;
  overflow-y: auto;
}

.logo {
  height: 56px;
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 0 16px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.08);
}

.logo-mark {
  width: 32px;
  height: 32px;
  border-radius: 10px;
  background: #f6f9ff;
  color: #223963;
  font-weight: 700;
  font-size: 14px;
  display: flex;
  align-items: center;
  justify-content: center;
  letter-spacing: 0.5px;
}

.logo-text {
  color: #fff;
  font-weight: 700;
  font-size: 15px;
  line-height: 1.1;
}

.logo-sub {
  color: #9fb0cd;
  font-size: 11px;
  margin-top: 2px;
}

.menu {
  border-right: none;
  flex: 1;
  padding-top: 8px;
}

.menu :deep(.el-menu-item) {
  height: 42px;
  line-height: 42px;
  margin: 3px 10px;
  border-radius: 10px;
  color: #b7c6dd;
}

.menu :deep(.el-menu-item:hover) {
  background: rgba(255, 255, 255, 0.08) !important;
  color: #fff;
}

.menu :deep(.el-menu-item.is-active) {
  background: #fff !important;
  color: #223963 !important;
  font-weight: 600;
  box-shadow: 0 2px 8px rgba(9, 20, 40, 0.25);
}

.menu :deep(.el-menu-item.is-active .el-icon) {
  color: #223963;
}

.menu :deep(.el-menu-item.is-active:hover) {
  background: #fff !important;
  color: #223963;
}

.menu :deep(.el-menu-item.is-disabled) {
  opacity: 0.35;
}

.menu-group {
  color: #7f93b5;
  font-size: 11px;
  padding: 14px 20px 6px;
}

.menu-badge {
  margin-left: auto;
}

.menu-badge :deep(.el-badge__content) {
  border: none;
}

.header {
  background: #fff;
  border-bottom: 1px solid #e4e7ed;
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 0 16px;
}

.header-left {
  display: flex;
  align-items: center;
  gap: 10px;
}

.store {
  font-weight: 600;
  font-size: 14px;
}

.store-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  cursor: pointer;
  padding: 4px 8px;
  border-radius: 6px;
}

.store-chip:hover {
  background: #f5f7fa;
}

.store-access {
  margin-left: 8px;
}

.user-chip {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  cursor: pointer;
  padding: 4px 8px;
  border-radius: 6px;
}

.user-chip:hover {
  background: #f5f7fa;
}

.user-avatar {
  background: var(--el-color-primary);
  font-size: 12px;
}

.user-name {
  font-size: 13px;
  color: #303133;
}

.main {
  padding: 0;
  overflow-y: auto;
}
</style>
