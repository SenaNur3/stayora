<script setup lang="ts">
import { date, type BlogSummary, type Page } from '@shared/contracts'
const route = useRoute()
const config = useRuntimeConfig()
const page = computed(() => /^\d+$/.test(String(route.query.page)) ? Math.min(10000, Math.max(1, Number(route.query.page))) : 1)
const apiBase = import.meta.server ? config.internalApiBase : config.public.apiBase
const { data, error, status, refresh } = await useAsyncData('travel-blog', () =>
  $fetch<Page<BlogSummary>>('/blog', { baseURL: apiBase, query: { page: page.value } }), { watch: [page] })
if (import.meta.server && error.value) throw createError({ statusCode: 503, statusMessage: 'Blog geçici olarak kullanılamıyor' })
const canonical = computed(() => new URL(page.value > 1 ? `/blog?page=${page.value}` : '/blog', config.public.siteUrl).href)
const description = 'Türkiye’de konaklama planı yapanlar için Stayora destinasyon rehberleri ve otel seçimi önerileri.'
useSeoMeta({ title: 'Seyahat rehberi', description, ogTitle: 'Stayora Seyahat Rehberi', ogDescription: description, ogUrl: canonical })
useHead(() => ({ link: [{ rel: 'canonical', href: canonical.value }] }))
</script>

<template>
  <div class="shell page">
    <div class="eyebrow">Stayora Blog</div><h1>Seyahat rehberi</h1>
    <p class="lead">Destinasyonlar, otel seçimi ve konaklama planı üzerine yazılar.</p>
    <section class="blog-grid" aria-label="Blog yazıları">
      <div v-if="status === 'pending' && !data" class="skeleton" />
      <div v-else-if="error" class="surface stack"><p>Yazılar yüklenemedi.</p><button class="quiet small" @click="refresh()">Tekrar dene</button></div>
      <p v-else-if="!data?.items.length" class="surface">Bu sayfada yazı bulunmuyor.</p>
      <article v-for="post in data?.items" :key="post.slug" class="surface stack">
        <time class="muted" :datetime="post.publishedAt">{{ date(post.publishedAt) }}</time>
        <h2><NuxtLink :to="`/blog/${post.slug}`">{{ post.title }}</NuxtLink></h2>
        <p class="muted">{{ post.excerpt }}</p>
        <NuxtLink class="text-link" :to="`/blog/${post.slug}`" :aria-label="`${post.title} yazısını oku`">Yazıyı oku ↗</NuxtLink>
      </article>
    </section>
    <nav v-if="data && (page > 1 || data.total > data.size)" class="pagination" aria-label="Blog sayfaları">
      <NuxtLink v-if="page > 1" class="quiet small" :to="{ path: '/blog', query: page > 2 ? { page: page - 1 } : {} }">Önceki</NuxtLink>
      <span>{{ page }}</span>
      <NuxtLink v-if="page * data.size < data.total" class="quiet small" :to="{ path: '/blog', query: { page: page + 1 } }">Sonraki</NuxtLink>
    </nav>
  </div>
</template>

<style scoped>
.blog-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 265px), 1fr)); gap: 16px; margin-top: 24px; }
.blog-grid article { align-content: start; }
.blog-grid h2 { font-size: clamp(24px, 3vw, 32px); }
.blog-grid time { font-size: 13px; }
</style>
