import { useUserStore } from '@/stores/user'
import { useStoreStore } from '@/stores/store'

/** 页面内权限判定：has=仅操作码；can=操作码且当前门店可写（跨店只读时全部写按钮隐藏） */
export function usePerm() {
  const user = useUserStore()
  const store = useStoreStore()
  const has = (code: string) => user.hasPerm(code)
  const can = (code: string) => user.hasPerm(code) && store.canWrite
  return { user, store, has, can }
}
