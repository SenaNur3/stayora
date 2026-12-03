<script setup lang="ts">
import type { Page } from '@shared/contracts'
defineProps<{ value?: Page<unknown> }>()
defineEmits<{ change: [number] }>()
</script>

<template>
  <div v-if="value && (value.total > value.size || value.number > 1)" class="row pagination">
    <button class="quiet small" :disabled="value.number <= 1" @click="$emit('change', value.number - 1)">Önceki</button>
    <span>{{ value.number }} / {{ Math.max(1, Math.ceil(value.total / value.size)) }}</span>
    <button class="quiet small" :disabled="value.number * value.size >= value.total" @click="$emit('change', value.number + 1)">Sonraki</button>
  </div>
</template>
