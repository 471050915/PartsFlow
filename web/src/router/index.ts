import { createRouter, createWebHistory } from 'vue-router'
import { ElMessage } from 'element-plus'
import { useUserStore } from '@/stores/user'

const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: '/',
      component: () => import('@/layout/MainLayout.vue'),
      children: [
        {
          path: '',
          name: 'dashboard',
          component: () => import('@/views/dashboard/DashboardView.vue'),
          meta: { title: '工作台' },
        },
        {
          path: 'intake',
          name: 'intake',
          component: () => import('@/views/intake/IntakeCreateView.vue'),
          meta: { title: '接车开单', perm: 'intake:view' },
        },
        {
          path: 'work-orders',
          name: 'wo-list',
          component: () => import('@/views/wo/WorkOrderListView.vue'),
          meta: { title: '工单管理', perm: 'wo:view' },
        },
        {
          path: 'work-orders/:id(\\d+)',
          name: 'wo-detail',
          component: () => import('@/views/wo/WorkOrderDetailView.vue'),
          meta: { title: '工单详情', activeMenu: 'wo-list', perm: 'wo:view' },
        },
        {
          path: 'quotations',
          name: 'quotation-list',
          component: () => import('@/views/quotation/QuotationListView.vue'),
          meta: { title: '报价单', perm: 'quotation:view' },
        },
        {
          path: 'quotations/new',
          name: 'quotation-create',
          component: () => import('@/views/quotation/QuotationCreateView.vue'),
          meta: { title: '新建报价单', activeMenu: 'quotation-list', perm: 'quotation:manage' },
        },
        {
          path: 'quotations/:id(\\d+)',
          name: 'quotation-detail',
          component: () => import('@/views/quotation/QuotationDetailView.vue'),
          meta: { title: '报价单详情', activeMenu: 'quotation-list', perm: 'quotation:view' },
        },
        {
          path: 'settlements',
          name: 'settlement-list',
          component: () => import('@/views/settlement/SettlementListView.vue'),
          meta: { title: '结算单', perm: 'settle:view' },
        },
        {
          path: 'settlements/:id(\\d+)',
          name: 'settlement-detail',
          component: () => import('@/views/settlement/SettlementDetailView.vue'),
          meta: { title: '结算详情', activeMenu: 'settlement-list', perm: 'settle:view' },
        },
        {
          path: 'daily-close',
          name: 'daily-close',
          component: () => import('@/views/settlement/DailyCloseView.vue'),
          meta: {
            title: '每日日结',
            activeMenu: '/settlements',
            perm: ['settle:daily-close', 'settle:view'],
          },
        },
        {
          path: 'audit',
          name: 'audit-log',
          component: () => import('@/views/audit/AuditLogView.vue'),
          meta: { title: '审计日志', perm: 'audit:view' },
        },
        {
          path: 'insurance',
          name: 'insurance',
          component: () => import('@/views/insurance/InsuranceCenterView.vue'),
          meta: { title: '理赔中心', perm: 'insurance:view' },
        },
        {
          path: 'approvals',
          name: 'approvals',
          component: () => import('@/views/approval/ApprovalCenterView.vue'),
          meta: { title: '审批中心', perm: 'approval:view' },
        },
        {
          path: 'reports',
          name: 'reports',
          component: () => import('@/views/report/ReportsView.vue'),
          meta: {
            title: '报表分析',
            perm: ['report:revenue', 'report:tech', 'report:slow-moving', 'report:customer'],
          },
        },
        {
          path: 'commissions',
          name: 'commissions',
          component: () => import('@/views/commission/CommissionView.vue'),
          meta: { title: '员工提成', perm: ['commission:self', 'commission:view'] },
        },
        {
          path: 'cards',
          name: 'cards',
          component: () => import('@/views/card/CardListView.vue'),
          meta: { title: '会员卡', perm: 'card:view' },
        },
        {
          path: 'inventory',
          name: 'inventory',
          component: () => import('@/views/inventory/InventoryView.vue'),
          meta: { title: '库存管理', perm: 'stock:view' },
        },
        {
          path: 'purchase',
          name: 'purchase',
          component: () => import('@/views/purchase/PurchaseListView.vue'),
          meta: { title: '采购管理', perm: 'purchase:view' },
        },
        {
          path: 'sales',
          name: 'sales',
          component: () => import('@/views/sales/SalesListView.vue'),
          meta: { title: '销售单', perm: 'sales:view' },
        },
        {
          path: 'master',
          name: 'master',
          component: () => import('@/views/master/MasterDataView.vue'),
          meta: { title: '基础资料', perm: 'master:view' },
        },
        {
          path: ':pathMatch(.*)*',
          name: 'not-found',
          component: () => import('@/views/misc/NotFoundView.vue'),
          meta: { title: '页面不存在' },
        },
      ],
    },
  ],
})

router.beforeEach(async (to) => {
  const user = useUserStore()
  try {
    await user.loadPermissions()
  } catch {
    /* 身份/网络异常时按无权限处理 */
  }
  const perm = to.meta?.perm as string | string[] | undefined
  const allowed = Array.isArray(perm)
    ? perm.some((c) => user.hasPerm(c))
    : !perm || user.hasPerm(perm)
  if (!allowed) {
    ElMessage.warning(`当前身份（${user.current.roleName}）无权访问「${to.meta?.title ?? ''}」`)
    return to.path === '/' ? false : { path: '/' }
  }
  return true
})

router.afterEach((to) => {
  const title = (to.meta?.title as string) ?? ''
  document.title = title ? `${title} · PartsFlow` : 'PartsFlow 汽修管理'
})

export default router
