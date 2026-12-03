<script setup lang="ts">
import { date, money, today, type HotelDetail, type Room } from '@shared/contracts'
import { message, useSession } from '@shared/session'
const route = useRoute()
const api = useApi()
const session = useSession()
const favorite = useFavorites()
const start = ref(String(route.query.start || ''))
const end = ref(String(route.query.end || ''))
const guests = ref(Number(route.query.guests || 2))
const rooms = ref<Room[]>([])
const selected = ref('')
const roomWarning = ref('')
const feedback = ref('')
const rating = ref(5)
const body = ref('')
const busy = ref(false)
const { data, status, error, refresh } = useAsyncData(`hotel-${route.params.slug}`,
  () => api<HotelDetail>(`/hotels/slug/${encodeURIComponent(String(route.params.slug))}`, {}, false), { server: false })
useHead({ title: computed(() => data.value?.hotel.name ?? 'Otel detayları') })
watch(() => session.user?.id, () => { void favorite.load().catch(() => {}) }, { immediate: true })
watch(() => data.value?.hotel.id, () => { if (data.value) void availability() })

async function availability() {
  if (!data.value) return
  busy.value = true
  roomWarning.value = ''
  rooms.value = []
  try {
    rooms.value = await api<Room[]>(`/hotels/${data.value.hotel.id}/rooms`, {
      query: { start: start.value || undefined, end: end.value || undefined, guests: guests.value },
    }, false)
  } catch (e) { roomWarning.value = message(e) } finally { busy.value = false }
}
async function review() {
  if (!data.value) return
  feedback.value = ''
  try {
    await api(`/hotels/${data.value.hotel.id}/reviews`, { method: 'POST', body: { rating: rating.value, body: body.value } })
    body.value = ''
    await refresh()
    feedback.value = 'Yorumunuz yayımlandı.'
  } catch (e) { feedback.value = message(e) }
}
</script>

<template>
  <div class="shell page">
    <NuxtLink class="text-link" to="/hotels">← Oteller</NuxtLink>
    <div v-if="status === 'pending'" class="skeleton" style="margin-top:18px" />
    <div v-else-if="error" class="surface" style="margin-top:18px"><p class="status-note error">{{ message(error) }}</p><button class="quiet small" @click="refresh()">Tekrar dene</button></div>
    <template v-else-if="data">
      <div class="section-top" style="margin-top:18px">
        <div><div class="eyebrow">{{ data.hotel.city }} · {{ data.hotel.type }}</div><h1>{{ data.hotel.name }}</h1><p>{{ data.hotel.address }} <span class="stars">{{ '★'.repeat(data.hotel.stars) }}</span></p></div>
        <button class="quiet" :aria-pressed="favorite.favorites.value.includes(data.hotel.id)" @click="async () => { feedback = await favorite.toggle(data!.hotel.id) ?? '' }">{{ favorite.favorites.value.includes(data.hotel.id) ? '♥ Favoride' : '♡ Favoriye ekle' }}</button>
      </div>
      <p v-if="feedback" class="status-note" role="status">{{ feedback }}</p>
      <div v-if="data.hotel.images.length" class="gallery" :style="data.hotel.images.length === 1 ? { gridTemplateColumns: '1fr' } : undefined">
        <button v-for="(photo, i) in data.hotel.images.slice(0, 3)" :key="photo" :aria-label="`Fotoğraf ${i + 1} büyüt`" @click="selected = photo"><img :src="photo" :alt="`${data.hotel.name} · ${i + 1}`"></button>
      </div>
      <Teleport to="body"><div v-if="selected" class="overlay" role="dialog" aria-modal="true" aria-label="Tesis fotoğrafı" @click.self="selected = ''" @keydown.esc="selected = ''"><div><button v-focus class="quiet small" @click="selected = ''">Kapat</button><img :src="selected" :alt="data.hotel.name"></div></div></Teleport>
      <div class="columns">
        <article class="surface stack"><h2>Tesis hakkında</h2><p class="muted">{{ data.description }}</p><div class="chips"><span v-for="a in data.hotel.amenities" :key="a" class="chip">{{ a }}</span></div><h3>Konum</h3><p>{{ data.hotel.address }}</p><a class="text-link" :href="`https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(data.hotel.address)}`" target="_blank" rel="noopener noreferrer">Haritada aç ↗</a></article>
        <aside class="surface stack"><h3>Konaklama bilgileri</h3><p>Giriş · {{ data.checkIn.slice(0, 5) }}</p><p>Çıkış · {{ data.checkOut.slice(0, 5) }}</p><p v-if="data.hotel.rating" class="rating">Misafir puanı {{ data.hotel.rating.toFixed(1) }} / 5</p><p v-if="data.phone">{{ data.phone }}</p><p v-if="data.email">{{ data.email }}</p></aside>
      </div>
      <section class="section">
        <div class="section-top"><div><h2>Oda seçenekleri</h2><p>Müsaitliği kontrol etmek için seyahat tarihlerinizi seçin.</p></div></div>
        <form class="surface form" style="margin-bottom:15px" @submit.prevent="availability">
          <div class="field-grid"><label>Giriş<input v-model="start" type="date" :min="today()" required></label><label>Çıkış<input v-model="end" type="date" :min="start || today()" required></label></div>
          <label>Misafir sayısı<input v-model.number="guests" type="number" min="1" max="12" required></label>
          <button class="quiet" :disabled="busy">Müsaitliği kontrol et</button>
        </form>
        <div v-if="busy" class="skeleton" />
        <p v-else-if="roomWarning" class="status-note error" role="alert">{{ roomWarning }}</p>
        <p v-else-if="!rooms.length" class="muted">Listelenecek oda bulunamadı.</p>
        <div v-else class="stack">
          <article v-for="room in rooms" :key="room.id" class="surface room-row">
            <img v-if="room.images[0]" :src="room.images[0]" :alt="room.name" loading="lazy"><div v-else />
            <div><h3>{{ room.name }}</h3><p class="muted">{{ room.capacity }} misafir · {{ room.bed }}</p><p class="muted">{{ room.description }}</p></div>
            <div class="stack"><strong>{{ money(room.price) }} / gece</strong>
              <NuxtLink v-if="room.available" class="button small" :to="{ path: `/booking/${room.id}`, query: { start: start || undefined, end: end || undefined, guests } }">Odayı seç</NuxtLink>
              <span v-else class="status-note">Müsait değil</span>
            </div>
          </article>
        </div>
      </section>
      <section class="section">
        <div class="section-top"><h2>Misafir değerlendirmeleri</h2></div>
        <div v-if="data.reviews.length" class="hotel-grid"><article v-for="item in data.reviews" :key="item.id" class="surface stack"><div class="stars">{{ '★'.repeat(item.rating) }}</div><strong>{{ item.name }}</strong><p>{{ item.body }}</p><small class="muted">{{ date(item.createdAt) }}</small></article></div>
        <p v-else class="muted">Henüz değerlendirme yapılmadı.</p>
        <form v-if="session.user?.role === 'Customer'" class="surface form" style="margin-top:14px" @submit.prevent="review">
          <h3>Konaklamanızı değerlendirin</h3><p class="muted">Tamamlanmış konaklamalar için yorum bırakabilirsiniz.</p>
          <label>Puan<select v-model.number="rating"><option v-for="n in 5" :key="n" :value="n">{{ n }}</option></select></label>
          <label>Yorum<textarea v-model.trim="body" required maxlength="1500" /></label><button class="button">Yorumu gönder</button>
          <p v-if="feedback" class="status-note" role="status">{{ feedback }}</p>
        </form>
      </section>
    </template>
  </div>
</template>

<script lang="ts">
const vFocus = { mounted: (element: HTMLElement) => element.focus() }
</script>
