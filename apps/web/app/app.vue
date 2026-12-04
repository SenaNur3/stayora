<script setup lang="ts">
import { useSession } from '@shared/session'
const session = useSession()
const config = useRuntimeConfig()
const menu = ref(false)
const route = useRoute()
watch(() => route.fullPath, () => { menu.value = false })
onMounted(() => { if (!session.token) void session.restore(config.public.apiBase, 'web') })
useHead({ titleTemplate: (title) => title ? `${title} | Stayora` : 'Stayora — Türkiye’de seçkin konaklamalar' })
</script>

<template>
  <header class="site-header">
    <div class="shell nav">
      <NuxtLink class="brand" to="/" aria-label="Stayora ana sayfa"><span class="brand-mark">✧</span>stayora<span>.</span></NuxtLink>
      <button class="mobile-menu quiet" type="button" :aria-expanded="menu" @click="menu = !menu">{{ menu ? 'Kapat' : 'Menü' }}</button>
      <nav :class="{ open: menu }" aria-label="Ana gezinme">
        <NuxtLink to="/hotels">Otelleri keşfet</NuxtLink><NuxtLink to="/#destinations">Destinasyonlar</NuxtLink><NuxtLink to="/blog">Blog</NuxtLink>
        <NuxtLink to="/account?tab=favorites">Favorilerim</NuxtLink>
        <NuxtLink class="button small nav-account" :to="session.user ? '/account' : '/login'">{{ session.user ? 'Hesabım' : 'Giriş yap' }} <span aria-hidden="true">↗</span></NuxtLink>
      </nav>
    </div>
  </header>
  <main><NuxtPage /></main>
  <footer class="site-footer">
    <div class="shell footer-grid">
      <div><NuxtLink class="brand" to="/"><span class="brand-mark">✧</span>stayora<span>.</span></NuxtLink><p>Türkiye’de özenle seçilmiş konaklamalar.</p></div>
      <div><strong>Keşfet</strong><NuxtLink to="/hotels">Tüm oteller</NuxtLink><NuxtLink to="/#destinations">Destinasyonlar</NuxtLink><NuxtLink to="/blog">Blog</NuxtLink></div>
      <div><strong>Rezervasyon</strong><NuxtLink to="/account">Hesabım</NuxtLink><NuxtLink to="/account?tab=bookings">Rezervasyonlarım</NuxtLink></div>
    </div>
    <div class="shell footer-bottom">© {{ new Date().getFullYear() }} Stayora <span>Teknik mülakat projesi · Tesis kayıtları örnektir.</span></div>
  </footer>
</template>
