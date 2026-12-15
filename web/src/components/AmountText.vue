<template>
  <span class="pf-amount">{{ text }}</span>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { fmtAmount } from '@/utils/format'

const props = withDefaults(
  defineProps<{ value?: number | null; prefix?: string; empty?: string }>(),
  { prefix: '¥', empty: '—' },
)

const text = computed(() => {
  if (props.value === null || props.value === undefined) return props.empty
  return `${props.prefix}${fmtAmount(props.value)}`
})
</script>
