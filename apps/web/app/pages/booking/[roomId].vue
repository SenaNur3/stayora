<script setup lang="ts">
import { money, today, type Room, type Booking } from '@shared/contracts'
import { message, useSession } from '@shared/session'
useHead({ title: 'Rezervasyon yap' })
const api = useApi()
const route = useRoute()
const session = useSession()
const start = ref(String(route.query.start || ''))
const end = ref(String(route.query.end || ''))
const count = ref(Math.min(12, Math.max(1, Number(route.query.guests) || 1)))
const guests = ref<string[]>(Array.from({ length: count.value }, () => ''))
const busy = ref(false)
const warning = ref('')
const quote = computed(() => Math.max(0, Math.round((Date.parse(end.value) - Date.parse(start.value)) / 86400000)) || 0)
const { data, status, error, refresh } = useAsyncData(`room-${route.params.roomId}`, () =>
  api<{ room: Room, hotel: string, slug: string, city: string }>(`/rooms/${route.params.roomId}`, {}, false), { server: false })
const subtotal = computed(() => (data.value?.room.price ?? 0) * quote.value)
const tax = computed(() => Math.round(subtotal.value * 10) / 100)
watch(count, (n) => { guests.value = Array.from({ length: Math.min(12, Math.max(1, n || 1)) }, (_, i) => guests.value[i] || '') })
watch(() => session.user?.name, (name) => { if (name && !guests.value[0]) guests.value[0] = name }, { immediate: true })
async function reserve() {
  if (!session.user) {
    await navigateTo({ path: '/login', query: { next: route.fullPath } })
    return
  }
  busy.value = true
  warning.value = ''
  try {
    const booking = await api<Booking>('/reservations', { method: 'POST', body: {
      roomId: route.params.roomId, checkInDate: start.value, checkOutDate: end.value, guests: guests.value.map(g => g.trim()),
    } })
    await navigateTo({ path: '/account', query: { tab: 'bookings', booking: booking.id, created: '1' } })
  } catch (e) { warning.value = message(e) } finally { busy.value = false }
}
</script>

<template>
  <div class="shell page">
    <div class="eyebrow">Konaklamanızı planlayın</div><h1>Rezervasyon yap</h1>
    <div v-if="status === 'pending'" class="skeleton" style="margin-top:20px" />
    <div v-else-if="error" class="surface"><p class="status-note error">{{ message(error) }}</p><button class="quiet small" @click="refresh()">Tekrar dene</button></div>
    <div v-else-if="data" class="columns" style="margin-top:22px">
      <form class="surface form" @submit.prevent="reserve">
        <h3>Tarihler ve misafirler</h3>
        <div class="field-grid"><label>Giriş<input v-model="start" type="date" :min="today()" required></label><label>Çıkış<input v-model="end" type="date" :min="start || today()" required></label></div>
        <label>Misafir sayısı<input v-model.number="count" type="number" min="1" :max="data.room.capacity" required></label>
        <label v-for="(_, i) in guests" :key="i">{{ i + 1 }}. misafir adı soyadı<input v-model.trim="guests[i]" maxlength="100" required autocomplete="off"></label>
        <p class="status-note">Ödeme simülasyonu. Kart bilgisi alınmaz ve tahsilat yapılmaz.</p>
        <p v-if="warning" class="status-note error" role="alert">{{ warning }}</p>
        <button class="button" :disabled="busy || quote > 30 || quote === 0">{{ busy ? 'Gönderiliyor…' : session.user ? 'Rezervasyonu tamamla' : 'Giriş yap ve devam et' }}</button>
      </form>
      <aside class="surface stack">
        <img v-if="data.room.images[0]" :src="data.room.images[0]" :alt="data.room.name" style="border-radius:10px">
        <NuxtLink class="text-link" :to="`/hotels/${data.slug}`">{{ data.hotel }} ↗</NuxtLink><h3>{{ data.room.name }}</h3><p class="muted">{{ data.city }} · {{ data.room.capacity }} misafir</p>
        <div class="row-between"><span>Gecelik ücret</span><strong>{{ money(data.room.price) }}</strong></div>
        <div class="row-between"><span>{{ quote }} gece</span><strong>{{ money(subtotal) }}</strong></div>
        <div class="row-between"><span>Demo vergisi (%10)</span><strong>{{ money(tax) }}</strong></div>
        <div class="rule" /><div class="row-between"><strong>Genel toplam</strong><strong>{{ money(subtotal + tax) }}</strong></div>
      </aside>
    </div>
  </div>
</template>
