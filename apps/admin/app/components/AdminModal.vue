<script setup lang="ts">
defineProps<{ title: string }>()
const emit = defineEmits<{ close: [] }>()
const close = ref<HTMLButtonElement>()
onMounted(() => close.value?.focus())
</script>

<template>
  <Teleport to="body"><div class="backdrop" role="dialog" aria-modal="true" :aria-label="title" @click.self="emit('close')" @keydown.esc="emit('close')">
    <section class="box stack modal"><div class="row between"><h2>{{ title }}</h2><button ref="close" class="quiet small" aria-label="Pencereyi kapat" @click="emit('close')">Kapat</button></div><slot /></section>
  </div></Teleport>
</template>
