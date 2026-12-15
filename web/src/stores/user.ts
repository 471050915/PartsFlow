import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import http from '@/api/http'

export interface DemoUser {
  id: number
  username: string
  roleCode: string
  roleName: string
}

export const DEMO_USERS: DemoUser[] = [
  { id: 1, username: 'sa001', roleCode: 'sa', roleName: '前台' },
  { id: 2, username: 'tech001', roleCode: 'tech', roleName: '技师' },
  { id: 3, username: 'foreman001', roleCode: 'foreman', roleName: '调度' },
  { id: 4, username: 'keeper001', roleCode: 'keeper', roleName: '库管' },
  { id: 5, username: 'qc001', roleCode: 'qc', roleName: '质检' },
  { id: 6, username: 'finance001', roleCode: 'finance', roleName: '财务' },
  { id: 7, username: 'manager001', roleCode: 'manager', roleName: '店长' },
]

export const useUserStore = defineStore('user', () => {
  const saved = Number(localStorage.getItem('pf-uid') ?? '1')
  const currentId = ref(DEMO_USERS.some((u) => u.id === saved) ? saved : 1)

  const current = computed(
    () => DEMO_USERS.find((u) => u.id === currentId.value) ?? DEMO_USERS[0],
  )

  const permissions = ref<string[]>([])
  let loaded = false
  let inflight: Promise<void> | null = null

  async function loadPermissions(force = false) {
    if (loaded && !force) return
    if (!inflight) {
      inflight = http
        .get<never, { permissions?: string[] }>('/me')
        .then((me) => {
          permissions.value = me?.permissions ?? []
          loaded = true
        })
        .finally(() => {
          inflight = null
        })
    }
    await inflight
  }

  function hasPerm(code: string) {
    return permissions.value.includes(code)
  }

  function setUser(id: number) {
    currentId.value = id
    localStorage.setItem('pf-uid', String(id))
    // 新身份未必有当前门店授权，回到默认门店（高新店）由后端按授权再校验
    localStorage.removeItem('pf-store')
    location.reload()
  }

  return { currentId, current, permissions, loadPermissions, hasPerm, setUser }
})
