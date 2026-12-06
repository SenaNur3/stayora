<script setup lang="ts">
import { date, labels, money, today, type Booking, type HotelCard, type Notice, type Page, type Status, type User } from '@shared/contracts'
import { message, useSession } from '@shared/session'
useHead({ title: 'Hesabım' })
const route = useRoute()
const api = useApi()
const session = useSession()
const config = useRuntimeConfig()
const favorite = useFavorites()
const tabs = { bookings: 'Rezervasyonlar', favorites: 'Favoriler', notifications: 'Bildirimler', profile: 'Profil', password: 'Şifre' }
type Tab = keyof typeof tabs
const tab = computed<Tab>(() => Object.hasOwn(tabs, String(route.query.tab)) ? route.query.tab as Tab : 'bookings')
const bookings = ref<Page<Booking>>()
const hotels = ref<HotelCard[]>([])
const notices = ref<Page<Notice>>()
const bookingDetail = ref<{ booking: Booking, guests: string[] }>()
const filter = ref<Status | ''>('')
const page = ref(1)
const profile = reactive({ name: '', phone: '' })
const password = reactive({ currentPassword: '', password: '' })
const working = ref(false)
const busy = ref(true)
const warning = ref('')
const feedback = ref('')
const cancellation = ref<Booking>()
let loadId = 0
async function load() {
  if (!session.user) { busy.value = false; return }
  const id = ++loadId
  busy.value = true
  warning.value = ''
  try {
    if (tab.value === 'bookings') {
      const result = await api<Page<Booking>>('/reservations/my', { query: { status: filter.value || undefined, page: page.value } })
      if (id === loadId) bookings.value = result
    } else if (tab.value === 'favorites') {
      const result = await favorite.load()
      if (id === loadId) hotels.value = result ?? []
    } else if (tab.value === 'notifications') {
      const result = await api<Page<Notice>>('/account/notifications', { query: { page: page.value } })
      if (id === loadId) notices.value = result
    } else if (tab.value === 'profile') {
      const result = await api<User>('/account/profile')
      if (id === loadId) Object.assign(profile, { name: result.name, phone: result.phone })
    }
  } catch (e) { if (id === loadId) warning.value = message(e) }
  finally { if (id === loadId) busy.value = false }
}
onMounted(async () => {
  if (!session.token) await session.restore(config.public.apiBase, 'web')
  if (!session.user) { await navigateTo({ path: '/login', query: { next: route.fullPath } }); return }
  if (route.query.created) feedback.value = 'Rezervasyon talebiniz alındı.'
  if (typeof route.query.booking === 'string') await detail(route.query.booking)
  await load()
})
watch(tab, () => { page.value = 1; bookingDetail.value = undefined; feedback.value = ''; void load() })
watch(filter, () => { page.value = 1; void load() })
async function move(next: number) { page.value = next; await load() }
watch(favorite.favorites, (ids) => { hotels.value = hotels.value.filter(h => ids.includes(h.id)) })
async function detail(id: string) {
  await action(async () => {
    const result = await api<{ booking: Booking, guests: string[] }>(`/reservations/${id}`)
    if (tab.value === 'bookings') bookingDetail.value = result
  })
}
async function action(task: () => Promise<void>) {
  working.value = true; warning.value = ''
  try { await task() } catch (e) { warning.value = message(e) } finally { working.value = false }
}
async function cancel() {
  const booking = cancellation.value
  cancellation.value = undefined
  if (!booking) return
  await action(async () => {
    await api(`/reservations/${booking.id}/cancel`, { method: 'PATCH' })
    bookingDetail.value = undefined
    feedback.value = 'Rezervasyon iptal edildi.'
    await load()
  })
}
async function editProfile() {
  await action(async () => {
    session.user = await api<User>('/account/profile', { method: 'PUT', body: profile })
    feedback.value = 'Profil güncellendi.'
  })
}
async function editPassword() {
  await action(async () => {
    await api('/account/password', { method: 'PUT', body: password })
    session.clear()
    await navigateTo('/login')
  })
}
async function signOut() {
  await action(async () => {
    await api('/auth/logout', { method: 'POST' }, false)
    session.clear()
    await navigateTo('/')
  })
}
async function read(id: string) {
  await action(async () => { await api(`/account/notifications/${id}/read`, { method: 'PATCH' }); await load() })
}
</script>

<template>
  <div class="shell page">
    <header class="account-header">
      <div class="account-identity">
        <span v-if="session.user" class="account-avatar" aria-hidden="true">{{ session.user.name.trim().slice(0, 1).toLocaleUpperCase('tr-TR') }}</span>
        <div>
          <h1>Hesabım</h1>
          <p v-if="session.user">{{ session.user.name }}</p>
        </div>
      </div>
      <button v-if="session.user" class="quiet small" :disabled="working" @click="signOut">Çıkış yap</button>
    </header>
    <nav v-if="session.user" class="account-nav" aria-label="Hesap bölümleri">
      <NuxtLink v-for="(label, value) in tabs" :key="value" :aria-current="tab === value ? 'page' : undefined"
        :to="{ path: '/account', query: { tab: value } }">{{ label }}</NuxtLink>
    </nav>
    <section class="account-content stack" aria-labelledby="account-section-title">
      <h2 id="account-section-title">{{ tabs[tab] === 'Şifre' ? 'Şifre güvenliği' : tabs[tab] }}</h2>
      <p v-if="feedback" class="status-note" role="status">{{ feedback }}</p><p v-if="warning" class="status-note error" role="alert">{{ warning }}</p>
      <div v-if="busy" class="skeleton" />
      <template v-else-if="session.user">
        <template v-if="tab === 'bookings'">
          <label class="field" style="max-width:240px">Rezervasyon durumu<select v-model="filter"><option value="">Tümü</option><option v-for="(label, value) in labels" :key="value" :value="value">{{ label }}</option></select></label>
          <BookingDetails v-if="bookingDetail && !bookings?.items.some(item => item.id === bookingDetail?.booking.id)"
            v-bind="bookingDetail" @close="bookingDetail = undefined" />
          <p v-if="!bookings?.items.length" class="muted">Bu durumda rezervasyon bulunmuyor.</p>
          <article v-for="b in bookings?.items" :key="b.id" class="surface stack"><div class="row-between"><h3>{{ b.hotel }}</h3><span class="chip">{{ labels[b.status] }}</span></div>
            <p class="muted">{{ b.number }} · {{ b.room }} · {{ date(b.checkInDate) }} – {{ date(b.checkOutDate) }}</p>
            <div class="row-between"><strong>{{ money(b.totalPrice) }}</strong><div class="tabs" style="margin:0"><button class="quiet small" :disabled="working"
              :aria-expanded="bookingDetail?.booking.id === b.id"
              :aria-controls="bookingDetail?.booking.id === b.id ? `booking-detail-${b.id}` : undefined"
              @click="bookingDetail?.booking.id === b.id ? bookingDetail = undefined : detail(b.id)">{{ bookingDetail?.booking.id === b.id ? 'Detayı gizle' : 'Detayı gör' }}</button><button v-if="b.status === 'Pending' || (b.status === 'Confirmed' && b.checkInDate > today())" class="quiet small danger" @click="cancellation = b">İptal et</button></div></div>
            <BookingDetails v-if="bookingDetail?.booking.id === b.id" v-bind="bookingDetail" @close="bookingDetail = undefined" />
          </article>
          <div v-if="bookings && bookings.total > bookings.size" class="pagination"><button class="quiet small" :disabled="page <= 1" @click="move(page - 1)">Önceki</button>{{ page }} / {{ Math.ceil(bookings.total / bookings.size) }}<button class="quiet small" :disabled="page * bookings.size >= bookings.total" @click="move(page + 1)">Sonraki</button></div>
        </template>
        <template v-else-if="tab === 'favorites'">
          <div v-if="hotels.length" class="hotel-grid"><HotelTile v-for="hotel in hotels" :key="hotel.id" :hotel="hotel" /></div><p v-else class="muted">Henüz favori oteliniz yok.</p>
        </template>
        <template v-else-if="tab === 'notifications'">
          <div><button class="quiet small" @click="load">Bildirimleri yenile</button></div>
          <p v-if="!notices?.items.length" class="muted">Henüz bildiriminiz yok.</p>
          <article v-for="notice in notices?.items" :key="notice.id" class="surface row-between notification">
            <div>
              <span v-if="!notice.readAt" class="notification-badge">Yeni</span>
              <p>{{ notice.message }}</p>
              <small class="muted">{{ date(notice.createdAt) }}</small>
            </div>
            <button v-if="!notice.readAt" type="button" :disabled="working" class="quiet small" @click="read(notice.id)">Okundu olarak işaretle</button>
          </article>
          <div v-if="notices && notices.total > notices.size" class="pagination"><button class="quiet small" :disabled="page <= 1" @click="move(page - 1)">Önceki</button>{{ page }} / {{ Math.ceil(notices.total / notices.size) }}<button class="quiet small" :disabled="page * notices.size >= notices.total" @click="move(page + 1)">Sonraki</button></div>
        </template>
        <form v-else-if="tab === 'profile'" class="surface form" @submit.prevent="editProfile"><h3>Profil bilgileri</h3><p class="muted">{{ session.user.email }}</p><label>Ad soyad<input v-model.trim="profile.name" required maxlength="100"></label><label>Telefon<input v-model.trim="profile.phone" type="tel" maxlength="30"></label><button class="button" :disabled="working">Kaydet</button></form>
        <form v-else class="surface form" @submit.prevent="editPassword"><h3>Şifre değiştir</h3><label>Mevcut şifre<input v-model="password.currentPassword" type="password" autocomplete="current-password" required></label><label>Yeni şifre<input v-model="password.password" type="password" autocomplete="new-password" minlength="10" maxlength="128" required></label><button class="button" :disabled="working">Şifreyi güncelle</button></form>
      </template>
    </section>
    <Teleport to="body"><div v-if="cancellation" class="overlay" role="dialog" aria-modal="true" aria-label="Rezervasyonu iptal et" @click.self="cancellation = undefined" @keydown.esc="cancellation = undefined"><div class="surface"><h3>{{ cancellation.number }} iptal edilsin mi?</h3><div class="row-between"><button class="quiet" @click="cancellation = undefined">Vazgeç</button><button class="button" @click="cancel">İptali onayla</button></div></div></div></Teleport>
  </div>
</template>

<style scoped>
.account-header {
  background: linear-gradient(120deg, #133b34, #236353);
  border-radius: 18px;
  color: #fff;
  padding: clamp(18px, 4vw, 34px);
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  align-items: center;
  gap: 16px;
}
.account-identity { display: flex; align-items: center; gap: clamp(12px, 3vw, 22px); min-width: 0; }
.account-avatar {
  flex: 0 0 auto; display: grid; place-items: center; width: clamp(46px, 8vw, 68px); aspect-ratio: 1;
  border-radius: 50%; background: #deefe7; color: #183e35; font-weight: 700; font-size: 24px;
}
.account-header h1 { font-size: clamp(32px, 5vw, 48px); }
.account-header p { margin-top: 6px; color: #dceee7; }
.account-nav {
  display: flex; flex-wrap: wrap; gap: 6px; margin-block: 16px 24px; padding: 7px;
  border-radius: 12px; border: 1px solid var(--line); background: white;
}
.account-nav a { padding: 9px 12px; border-radius: 8px; font-size: 14px; font-weight: 700; }
.account-nav a:hover { background: #edf5ef; }
.account-nav a[aria-current='page'] { background: var(--green); color: #fff; }
.account-content h2 { font-size: clamp(25px, 4vw, 35px); }

.notification { flex-wrap: wrap; }
.notification-badge {
  display: inline-block;
  margin-bottom: 5px;
  padding: 2px 8px;
  border-radius: 20px;
  background: #f5d880;
  color: #573a06;
  font-size: 12px;
  font-weight: 700;
}
</style>
