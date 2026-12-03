<script setup lang="ts">
import { useSession } from '@shared/session'
import type { HotelCard, HotelDetail, Page } from '@shared/contracts'
const api = useApi()
const session = useSession()
const favorite = useFavorites()
watch(() => session.user?.id, () => { void favorite.load().catch(() => {}) })
const { data, status, refresh } = useAsyncData('home-catalog', async () => {
  const [popular, recommended, destinations] = await Promise.all([
    api<Page<HotelCard>>('/hotels/popular', {}, false),
    api<Page<HotelCard>>('/hotels', { query: { size: 6, sort: 'rating' } }, false),
    api<{ city: string, count: number, images: string[] }[]>('/hotels/destinations', {}, false),
  ])
  const first = popular.items[0]
  const reviews = first ? (await api<HotelDetail>(`/hotels/slug/${first.slug}`, {}, false)).reviews.slice(0, 3) : []
  return { popular: popular.items, recommended: recommended.items, destinations, reviews, reviewHotel: first?.name }
}, { server: false })
const hero = 'https://images.unsplash.com/photo-1540541338287-41700207dee6?auto=format&fit=crop&w=1920&q=86'
</script>

<template>
  <div class="shell">
    <section class="hero-wrap">
      <div class="hero">
        <img class="hero-photo" :src="hero" alt="" fetchpriority="high">
        <div class="hero-copy">
          <div class="eyebrow">Türkiye’de seçkin konaklamalar</div>
          <h1>Güzel bir yolculuk<br><em>burada başlar.</em></h1>
          <p>Ege’nin sakin koylarından Kapadokya’nın taş avlularına, size uygun konaklamayı keşfedin.</p>
        </div>
      </div>
      <div class="search-overlay"><SearchBar :cities="data?.destinations.map(d => d.city)" /></div>
    </section>
    <section id="destinations" class="section">
      <div class="section-top"><div><div class="eyebrow">Türkiye’yi keşfedin</div><h2>Öne çıkan destinasyonlar</h2><p>Bir sonraki seyahatiniz için ilham alın.</p></div><NuxtLink class="text-link" to="/hotels">Tüm oteller ↗</NuxtLink></div>
      <div v-if="status === 'pending'" class="destinations"><div v-for="n in 4" :key="n" class="skeleton" /></div>
      <div v-else-if="status === 'error'" class="surface"><p class="muted">Tesis verilerine şu anda ulaşılamıyor.</p><button class="quiet small" @click="refresh()">Tekrar dene</button></div>
      <div v-else-if="data?.destinations.length" class="destinations">
        <NuxtLink v-for="item in data.destinations" :key="item.city" class="destination" :to="{ path: '/hotels', query: { city: item.city } }">
          <img v-if="item.images[0]" :src="item.images[0]" alt="" loading="lazy"><div><h3>{{ item.city }}</h3><p>{{ item.count }} tesis</p></div>
        </NuxtLink>
      </div>
      <p v-else class="muted">Henüz destinasyon eklenmedi.</p>
    </section>
    <section v-if="data?.popular.length" class="section">
      <div class="section-top"><div><div class="eyebrow">Misafirlerin tercihi</div><h2>Popüler oteller</h2></div><NuxtLink class="text-link" to="/hotels?sort=popular">Popüler otelleri gör ↗</NuxtLink></div>
      <div class="hotel-grid"><HotelTile v-for="hotel in data.popular.slice(0, 3)" :key="hotel.id" :hotel="hotel" /></div>
    </section>
    <section v-if="data?.recommended.length" class="section">
      <div class="section-top"><div><div class="eyebrow">Yüksek misafir puanı</div><h2>Önerilen konaklamalar</h2></div></div>
      <div class="hotel-grid"><HotelTile v-for="hotel in data.recommended.filter(h => !data?.popular.slice(0, 3).some(p => p.id === h.id)).slice(0, 3)" :key="hotel.id" :hotel="hotel" /></div>
    </section>
    <section v-if="data?.reviews.length" class="section">
      <div class="section-top"><div><div class="eyebrow">{{ data.reviewHotel }}</div><h2>Misafir yorumları</h2></div></div>
      <div class="hotel-grid"><article v-for="review in data.reviews" :key="review.id" class="surface stack"><div class="stars">{{ '★'.repeat(review.rating) }}</div><p>“{{ review.body }}”</p><strong>{{ review.name }}</strong></article></div>
    </section>
    <section class="section">
      <div class="callout"><div><h2>Planlarınız değişebilir.</h2><p>Ücretsiz iptal seçeneği olan tesisleri keşfedin.</p></div><NuxtLink class="quiet" :to="{ path: '/hotels', query: { amenities: 'Ücretsiz iptal' } }">Esnek konaklamaları gör ↗</NuxtLink></div>
    </section>
  </div>
</template>
