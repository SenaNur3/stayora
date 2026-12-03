<script setup lang="ts">
import { facilities, hotelTypes, type HotelCard, type Page } from '@shared/contracts'
import { message, useSession } from '@shared/session'
useHead({ title: 'Otelleri keşfet' })
const route = useRoute()
const api = useApi()
const favorites = useFavorites()
const session = useSession()
watch(() => session.user?.id, () => { void favorites.load().catch(() => {}) }, { immediate: true })
const options = reactive({ city: '', min: '', max: '', stars: '', rating: '', type: '', amenities: [] as string[], sort: '', guests: '', start: '', end: '' })
watch(() => route.query, q => {
  options.city = String(q.city ?? '')
  options.min = String(q.min ?? '')
  options.max = String(q.max ?? '')
  options.stars = String(q.stars ?? '')
  options.rating = String(q.rating ?? '')
  options.type = String(q.type ?? '')
  options.sort = String(q.sort ?? '')
  options.guests = String(q.guests ?? '')
  options.start = String(q.start ?? '')
  options.end = String(q.end ?? '')
  options.amenities = String(q.amenities ?? '').split(',').filter(Boolean)
}, { immediate: true })

const { data, status, error, refresh } = useAsyncData('hotel-search', () => api<Page<HotelCard>>('/hotels', { query: route.query }, false),
  { server: false, watch: [() => route.fullPath] })
const { data: destinations } = useAsyncData('search-destinations', () => api<{ city: string }[]>('/hotels/destinations', {}, false), { server: false })
async function apply(page = 1) {
  const values = { ...options, amenities: options.amenities.join(',') }
  const query = Object.fromEntries(Object.entries(values).filter(([, value]) => value !== ''))
  await navigateTo({ path: '/hotels', query: { ...query, page } })
}
</script>

<template>
  <div class="shell page">
    <div class="eyebrow">Konaklama rehberi</div><h1>{{ route.query.city ? `${route.query.city} otelleri` : 'Otelleri keşfet' }}</h1>
    <p class="lead">{{ data ? `${data.total} tesis bulundu` : 'Destinasyon, tarih ve konaklama tercihlerinizi seçin.' }}</p>
    <div class="split">
      <form class="surface form" @submit.prevent="apply()">
        <div class="row-between"><h3>Filtreler</h3><NuxtLink class="text-link" to="/hotels">Temizle</NuxtLink></div>
        <label>Şehir<input v-model.trim="options.city" list="filter-cities" maxlength="80" placeholder="Tüm şehirler"><datalist id="filter-cities"><option v-for="d in destinations" :key="d.city" :value="d.city" /></datalist></label>
        <label>Giriş tarihi<input v-model="options.start" type="date"></label>
        <label>Çıkış tarihi<input v-model="options.end" type="date"></label>
        <label>Misafir sayısı<input v-model="options.guests" type="number" min="1" max="12"></label>
        <div class="field-grid"><label>En az ₺<input v-model="options.min" type="number" min="0"></label><label>En çok ₺<input v-model="options.max" type="number" min="0"></label></div>
        <label>Yıldız<select v-model="options.stars"><option value="">Tümü</option><option v-for="n in 5" :key="n" :value="String(n)">{{ n }} yıldız</option></select></label>
        <label>Misafir puanı<select v-model="options.rating"><option value="">Tümü</option><option value="4">4 ve üzeri</option><option value="4.5">4,5 ve üzeri</option><option value="5">5</option></select></label>
        <label>Tesis türü<select v-model="options.type"><option value="">Tümü</option><option v-for="kind in hotelTypes" :key="kind">{{ kind }}</option></select></label>
        <fieldset><legend>Olanaklar</legend><label v-for="item in facilities" :key="item" style="display:flex"><input v-model="options.amenities" type="checkbox" :value="item"> {{ item }}</label></fieldset>
        <label>Sıralama<select v-model="options.sort"><option value="">Önerilen</option><option value="price-asc">En düşük fiyat</option><option value="price-desc">En yüksek fiyat</option><option value="rating">En yüksek puan</option><option value="popular">En popüler</option></select></label>
        <button class="button">Filtreleri uygula</button>
      </form>
      <div>
        <div v-if="status === 'pending'" class="hotel-grid"><div v-for="n in 4" :key="n" class="skeleton" /></div>
        <div v-else-if="status === 'error'" class="surface stack"><p class="status-note error">{{ message(error) }}</p><button class="quiet" @click="refresh()">Tekrar dene</button></div>
        <div v-else-if="!data?.items.length" class="surface stack"><h3>Aramanıza uygun tesis bulunamadı.</h3><p class="muted">Tarihlerinizi veya filtrelerinizi değiştirerek yeniden arayın.</p></div>
        <template v-else>
          <div class="hotel-grid"><HotelTile v-for="hotel in data.items" :key="hotel.id" :hotel="hotel" /></div>
          <div v-if="data.total > data.size" class="pagination">
            <button class="quiet small" :disabled="data.number <= 1" @click="apply(data.number - 1)">Önceki</button>
            <span>{{ data.number }} / {{ Math.ceil(data.total / data.size) }}</span>
            <button class="quiet small" :disabled="data.number * data.size >= data.total" @click="apply(data.number + 1)">Sonraki</button>
          </div>
        </template>
      </div>
    </div>
  </div>
</template>
