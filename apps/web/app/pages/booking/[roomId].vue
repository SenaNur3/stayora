<script setup lang="ts">
import { money, today, type Room, type Booking } from '@shared/contracts'
import { message, useSession } from '@shared/session'
useHead({ title: 'Rezervasyon yap' })
const api = useApi()
const route = useRoute()
const session = useSession()
const customer = computed(() => session.user?.role === 'Customer')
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
  if (!customer.value) {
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
    <div v-else-if="data" class="booking-layout">
      <form class="surface form booking-form" @submit.prevent="reserve">
        <h3>Tarihler ve misafirler</h3>
        <div class="booking-dates"><label>Giriş<input v-model="start" type="date" :min="today()" required></label><label>Çıkış<input v-model="end" type="date" :min="start || today()" required></label></div>
        <label>Misafir sayısı<input v-model.number="count" type="number" min="1" :max="data.room.capacity" required></label>
        <label v-for="(_, i) in guests" :key="i">{{ i + 1 }}. misafir adı soyadı<input v-model.trim="guests[i]" maxlength="100" required autocomplete="off"></label>
        <p class="status-note">Ödeme simülasyonu. Kart bilgisi alınmaz ve tahsilat yapılmaz.</p>
        <p v-if="warning" class="status-note error" role="alert">{{ warning }}</p>
        <p v-if="session.user && !customer" class="muted">Rezervasyon yapmak için müşteri hesabıyla giriş yapın.</p>
        <NuxtLink v-if="!customer" class="button booking-action" :to="{ path: '/login', query: { next: route.fullPath } }">Giriş yap ve devam et</NuxtLink>
        <button v-else type="submit" class="button booking-action" :disabled="busy || quote > 30 || quote === 0">{{ busy ? 'Gönderiliyor…' : 'Rezervasyonu tamamla' }}</button>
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

<style scoped>
.booking-layout {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 340px);
  align-items: start;
  gap: 22px;
  margin-top: 22px;
}
.booking-layout > *, .booking-form label, .booking-dates { min-width: 0; }
.booking-dates { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 13px; }
.booking-form input { display: block; min-inline-size: 0; max-inline-size: 100%; }
.booking-form input[type='date']::-webkit-date-and-time-value { min-inline-size: 0; text-align: start; }
.booking-action { width: 100%; min-height: 48px; white-space: normal; text-align: center; }

@media (max-width: 850px) {
  .booking-layout { grid-template-columns: minmax(0, 1fr); }
}
@media (max-width: 400px) {
  .booking-dates { grid-template-columns: minmax(0, 1fr); }
}
</style>
