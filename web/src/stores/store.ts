import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import http from '@/api/http'

export interface StoreOption {
  id: number
  storeNo: string
  name: string
  access: string
}

export const useStoreStore = defineStore('store', () => {
  const saved = Number(localStorage.getItem('pf-store') ?? '1')
  const currentId = ref(saved > 0 ? saved : 1)
  const list = ref<StoreOption[]>([])
  const canWrite = ref(true)

  const current = computed(
    () => list.value.find((s) => s.id === currentId.value) ?? list.value[0] ?? null,
  )

  async function load() {
    const data = (await http.get('/stores')) as {
      currentStoreId: number
      canWrite: boolean
      stores: StoreOption[]
    }
    list.value = data.stores ?? []
    canWrite.value = data.canWrite
    if (list.value.length === 0) return
    if (!list.value.some((s) => s.id === currentId.value)) {
      currentId.value = data.currentStoreId ?? list.value[0].id
      localStorage.setItem('pf-store', String(currentId.value))
      location.reload()
    }
  }

  function setStore(id: number) {
    currentId.value = id
    localStorage.setItem('pf-store', String(id))
    location.reload()
  }

  return { currentId, list, canWrite, current, load, setStore }
})
