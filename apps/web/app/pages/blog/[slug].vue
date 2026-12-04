<script setup lang="ts">
import { date, type BlogDetail } from '@shared/contracts'
definePageMeta({ key: route => route.path })
const config = useRuntimeConfig()
const slug = String(useRoute().params.slug)
const apiBase = import.meta.server ? config.internalApiBase : config.public.apiBase
const { data, error } = await useAsyncData(`travel-blog:${slug}`, () =>
  $fetch<BlogDetail>(`/blog/${encodeURIComponent(slug)}`, { baseURL: apiBase }))
if (!data.value) {
  const notFound = error.value?.statusCode === 404
  throw createError({ statusCode: notFound ? 404 : 503, statusMessage: notFound ? 'Yazı bulunamadı' : 'Blog geçici olarak kullanılamıyor', fatal: true })
}

const post = data.value
const url = new URL(`/blog/${post.slug}`, config.public.siteUrl).href
const description = post.seoDescription || post.excerpt.slice(0, 160)
const title = post.seoTitle || post.title
useSeoMeta({
  title, description, ogTitle: title, ogDescription: description, ogType: 'article', ogLocale: 'tr_TR', ogUrl: url,
  articlePublishedTime: post.publishedAt, articleModifiedTime: post.updatedAt,
  twitterCard: 'summary', twitterTitle: title, twitterDescription: description,
})
useHead({
  link: [{ rel: 'canonical', href: url }],
  script: [{
    type: 'application/ld+json',
    innerHTML: JSON.stringify({
      '@context': 'https://schema.org', '@type': 'BlogPosting', headline: post.title, description,
      mainEntityOfPage: url, datePublished: post.publishedAt, dateModified: post.updatedAt, inLanguage: 'tr-TR',
      author: { '@type': 'Organization', name: 'Stayora', url: new URL('/', config.public.siteUrl).href },
    }).replace(/</g, '\\u003c'),
  }],
})
const blocks = post.body.split(/\r?\n\s*\r?\n/).flatMap(block => {
  const lines = block.trim().split(/\r?\n/)
  const lead = lines[0]
  if (!lead) return []
  if (!lead.startsWith('## ')) return [{ heading: false, value: lines.join('\n') }]
  return [{ heading: true, value: lead.slice(3) }, ...(lines.length > 1 ? [{ heading: false, value: lines.slice(1).join('\n') }] : [])]
})
</script>

<template>
  <div class="shell page">
    <article class="blog-article">
      <NuxtLink class="text-link" to="/blog">← Tüm yazılar</NuxtLink>
      <header class="stack">
        <time class="muted" :datetime="post.publishedAt">{{ date(post.publishedAt) }}</time>
        <h1>{{ post.title }}</h1>
        <p class="lead">{{ post.excerpt }}</p>
      </header>
      <div class="surface stack">
        <template v-for="(block, index) in blocks" :key="index">
          <h2 v-if="block.heading">{{ block.value }}</h2>
          <p v-else>{{ block.value }}</p>
        </template>
      </div>
      <NuxtLink class="button" to="/hotels">Konaklama seçeneklerini incele</NuxtLink>
    </article>
  </div>
</template>

<style scoped>
.blog-article { max-width: 760px; display: grid; justify-items: start; gap: 22px; margin-inline: auto; }
.blog-article header, .blog-article .surface { width: 100%; }
.blog-article h2 { font-size: clamp(22px, 3vw, 30px); }
.blog-article .surface p { line-height: 1.75; white-space: pre-line; }
.blog-article .button { white-space: normal; text-align: center; }
</style>
