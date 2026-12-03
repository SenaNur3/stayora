<script setup lang="ts">
import { money, type HotelCard } from '@shared/contracts'
const props = defineProps<{ hotel: HotelCard }>()
const route = useRoute()
const favorite = useFavorites()
const warning = ref('')
const busy = ref(false)
const detail = computed(() => ({
  path: `/hotels/${props.hotel.slug}`,
  query: { start: route.query.start || undefined, end: route.query.end || undefined, guests: route.query.guests || undefined },
}))
async function toggle() {
  busy.value = true
  try { warning.value = await favorite.toggle(props.hotel.id) ?? '' } finally { busy.value = false }
}
</script>

<template>
  <article class="hotel-card">
    <div class="hotel-cover">
      <NuxtLink :to="detail" :aria-label="hotel.name"><img v-if="hotel.images[0]" class="hotel-photo" :src="hotel.images[0]" :alt="hotel.name" loading="lazy"></NuxtLink>
      <button class="heart" type="button" :aria-pressed="favorite.favorites.value.includes(hotel.id)" :aria-label="favorite.favorites.value.includes(hotel.id) ? 'Favoriden çıkar' : 'Favoriye ekle'" :disabled="busy" @click="toggle">{{ favorite.favorites.value.includes(hotel.id) ? '♥' : '♡' }}</button>
    </div>
    <div class="hotel-body">
      <div class="hotel-meta"><span>{{ hotel.city }} · {{ hotel.type }}</span><span v-if="hotel.rating" class="rating">{{ hotel.rating.toFixed(1) }}</span></div>
      <div class="stars" :aria-label="`${hotel.stars} yıldız`">{{ '★'.repeat(hotel.stars) }}</div>
      <h3><NuxtLink :to="detail">{{ hotel.name }}</NuxtLink></h3>
      <div class="chips"><span v-for="item in hotel.amenities.slice(0, 3)" :key="item" class="chip">{{ item }}</span></div>
      <div class="row-between hotel-price"><div v-if="hotel.price"><strong>{{ money(hotel.price) }}</strong> / gece</div><NuxtLink :to="detail" class="text-link">İncele ↗</NuxtLink></div>
      <p v-if="warning" class="status-note error" role="alert">{{ warning }}</p>
    </div>
  </article>
</template>
