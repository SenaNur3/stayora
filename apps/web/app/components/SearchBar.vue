<script setup lang="ts">
import { today } from '@shared/contracts'
defineProps<{ cities?: string[] }>()
const route = useRoute()
const city = ref(String(route.query.city || ''))
const start = ref(String(route.query.start || ''))
const end = ref(String(route.query.end || ''))
const guests = ref(Number(route.query.guests || 2))
const warning = ref('')
async function submit() {
  if (Boolean(start.value) !== Boolean(end.value) || start.value && end.value <= start.value) {
    warning.value = 'Giriş ve çıkış tarihlerini kontrol edin.'
    return
  }
  warning.value = ''
  await navigateTo({ path: '/hotels', query: { city: city.value || undefined, start: start.value || undefined, end: end.value || undefined, guests: guests.value } })
}
</script>

<template>
  <form class="search" @submit.prevent="submit">
    <label><span>Destinasyon</span><input v-model.trim="city" list="stayora-cities" placeholder="Nereye gitmek istersiniz?" maxlength="80"><datalist id="stayora-cities"><option v-for="item in cities" :key="item" :value="item" /></datalist></label>
    <label><span>Giriş</span><input v-model="start" type="date" :min="today()"></label>
    <label><span>Çıkış</span><input v-model="end" type="date" :min="start || today()"></label>
    <label><span>Misafir</span><select v-model="guests"><option v-for="n in 12" :key="n" :value="n">{{ n }} misafir</option></select></label>
    <button class="button" type="submit"><span aria-hidden="true">⌕</span> Otel ara</button>
  </form>
  <p v-if="warning" class="status-note error" role="alert">{{ warning }}</p>
</template>
