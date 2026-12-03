<script setup lang="ts">
defineProps<{ warning?: string, toast?: string }>()
defineEmits<{ dismiss: [] }>()
</script>

<template>
  <p v-if="warning" class="notice error" role="alert">{{ warning }}</p>
  <Teleport to="body"><div v-if="toast" class="notice toast" role="status">{{ toast }}<button class="quiet small" @click="$emit('dismiss')">Kapat</button></div></Teleport>
</template>
