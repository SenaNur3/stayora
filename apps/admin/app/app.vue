<script setup lang="ts">
import { message, useSession } from '@shared/session'
const session = useSession()
const config = useRuntimeConfig()
const api = useApi()
const route = useRouter().currentRoute
const drawer = ref(false)
const ready = ref(false)
const warning = ref('')
const sections = [
  { title: 'Genel', items: [{ label: 'Dashboard', to: '/', glyph: '▦' }, { label: 'Rezervasyonlar', to: '/bookings', glyph: '▤' }, { label: 'Raporlar', to: '/reports', glyph: '▥' }] },
  { title: 'Yönetim', items: [{ label: 'Oteller', to: '/hotels', glyph: '⌂' }, { label: 'Odalar', to: '/rooms', glyph: '▣' }, { label: 'Yorumlar', to: '/reviews', glyph: '☆' },
    { label: 'Blog yazıları', to: '/blog', glyph: '▤', admins: true }, { label: 'Kullanıcılar', to: '/users', glyph: '♙', admins: true }, { label: 'Personel ve Roller', to: '/staff', glyph: '♧', supers: true }] },
  { title: 'Sistem', items: [{ label: 'Bildirimler', to: '/notifications', glyph: '◇', admins: true }, { label: 'Sistem Logları', to: '/audit', glyph: '☷', admins: true }, { label: 'Ayarlar', to: '/settings', glyph: '⚙' }] },
]
const staff = computed(() => session.user && session.user.role !== 'Customer')
const title = computed(() => sections.flatMap(s => s.items).find(i => i.to === route.value.path)?.label ?? 'Stayora Yönetim')
useHead({ title: computed(() => `${title.value} | Stayora Yönetim`) })
watch(() => route.value.fullPath, () => { drawer.value = false })
watch([ready, staff, () => route.value.path], () => {
  if (ready.value && !staff.value && route.value.path !== '/login') void navigateTo('/login', { replace: true })
  if (ready.value && staff.value && route.value.path === '/login') void navigateTo('/', { replace: true })
})
onMounted(async () => {
  if (!session.token) await session.restore(config.public.apiBase, 'admin')
  ready.value = true
})
async function logout() {
  try { await api('/auth/logout', { method: 'POST' }, false); session.clear(); await navigateTo('/login') }
  catch (e) { warning.value = message(e) }
}
</script>

<template>
  <div v-if="!ready" class="login-wrap"><div class="skeleton" style="width:min(440px,90vw)" /></div>
  <NuxtPage v-else-if="route.path === '/login'" />
  <div v-else-if="staff" class="admin-frame">
    <button v-if="drawer" class="shade" aria-label="Menüyü kapat" @click="drawer = false" />
    <aside class="sidebar" :class="{ open: drawer }">
      <NuxtLink to="/" class="brand"><span>✧</span><div>stayora<small>YÖNETİM</small></div></NuxtLink>
      <nav aria-label="Yönetim gezinmesi">
        <section v-for="section in sections" :key="section.title">
          <p>{{ section.title }}</p>
          <template v-for="item in section.items" :key="item.to">
            <NuxtLink v-if="(!item.admins || session.user?.role !== 'HotelManager') && (!item.supers || session.user?.role === 'SuperAdmin')" :to="item.to" :class="{ selected: route.path === item.to }"><span aria-hidden="true">{{ item.glyph }}</span>{{ item.label }}</NuxtLink>
          </template>
        </section>
      </nav>
      <div class="sidebar-footer">Stayora · Yönetim paneli</div>
    </aside>
    <div class="main-column">
      <header class="topbar"><div><button class="quiet menu-button" :aria-expanded="drawer" @click="drawer = !drawer">☰ Menü</button><strong>{{ title }}</strong></div><div class="operator"><span class="avatar">{{ session.user?.name.slice(0, 1) }}</span><span>{{ session.user?.name }}<small>{{ session.user?.role }}</small></span><button class="quiet small" @click="logout">Çıkış</button></div></header>
      <main class="main-content"><p v-if="warning" class="notice error" role="alert">{{ warning }}</p><NuxtPage /></main>
    </div>
  </div>
</template>
