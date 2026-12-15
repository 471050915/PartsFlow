<template>
  <el-tag :type="item.type" size="small" effect="light" class="pf-tag">{{ item.label }}</el-tag>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { dictLookup } from '@/utils/dict'

const props = defineProps<{ kind: string; value?: string | null }>()
const item = computed(() => dictLookup(props.kind, props.value))
</script>

<style scoped>
.pf-tag {
  font-weight: 500;
}
</style>
