<script setup lang="ts">
import { hotelTypes, type HotelForm, type Page, type User } from '@shared/contracts'
import { message, useSession } from '@shared/session'
const { api, toast, warning, working, act } = useManagement()
const session = useSession()
const managerOnly = computed(() => session.user?.role === 'HotelManager')
const page = ref(1)
const search = ref('')
const term = ref('')
const editing = ref<HotelForm>()
const assigning = ref<HotelForm>()
const deactivate = ref<HotelForm>()
const manager = ref('')
const managers = ref<User[]>([])
const { data, status, error, refresh } = useAsyncData('managed-hotels', () =>
  api<Page<HotelForm>>('/admin/hotels', { query: { page: page.value, search: term.value || undefined } }), { server: false, watch: [page, term] })
function create() {
  editing.value = { id: '', name: '', slug: '', city: '', address: '', description: '', type: 'Otel', phone: '', email: '', checkIn: '14:00', checkOut: '12:00', stars: 4, active: true, amenities: [], images: [] }
}
async function save() {
  const hotel = editing.value
  if (!hotel) return
  if (await act(async () => {
    await api(hotel.id ? `/hotels/${hotel.id}` : '/hotels', { method: hotel.id ? 'PUT' : 'POST', body: hotel })
    await refresh()
  }, 'Tesis kaydedildi.')) editing.value = undefined
}
async function openManager(hotel: HotelForm) {
  await act(async () => {
    const result = await api<Page<{ user: User }>>('/admin/users', { query: { role: 'HotelManager', active: true, size: 100 } })
    managers.value = result.items.map(x => x.user)
    for (let page = 2; page <= Math.ceil(result.total / result.size); page++) {
      const batch = await api<Page<{ user: User }>>('/admin/users', { query: { role: 'HotelManager', active: true, size: 100, page } })
      managers.value.push(...batch.items.map(x => x.user))
    }
    manager.value = hotel.managerId ?? ''
    assigning.value = hotel
  })
}
async function assign() {
  if (!assigning.value || !manager.value) return
  if (await act(async () => {
    await api(`/hotels/${assigning.value!.id}/manager`, { method: 'PUT', body: { userId: manager.value } })
    await refresh()
  }, 'Tesis yöneticisi atandı.')) assigning.value = undefined
}
async function remove() {
  if (!deactivate.value) return
  if (await act(async () => { await api(`/hotels/${deactivate.value!.id}`, { method: 'DELETE' }); await refresh() }, 'Tesis pasife alındı.')) deactivate.value = undefined
}
</script>

<template>
  <div class="heading"><div><h1>Oteller</h1><p>Tesis bilgileri, görseller ve yönetici atamaları</p></div><button v-if="!managerOnly" class="button" @click="create">+ Tesis ekle</button></div>
  <div class="stack">
    <form class="box row" @submit.prevent="page = 1; term = search"><label class="field">Tesis ara<input v-model.trim="search" placeholder="Tesis adı veya şehir"></label><button class="button" style="align-self:end">Ara</button></form>
    <AdminFeedback :warning="warning" :toast="toast" @dismiss="toast = ''" />
    <div v-if="status === 'pending'" class="skeleton" /><p v-else-if="error" class="notice error">{{ message(error) }}</p><p v-else-if="!data?.items.length" class="box muted">Tesis bulunamadı.</p>
    <div v-else class="table-scroll"><table><thead><tr><th>Tesis</th><th>Şehir / Adres</th><th>Tür</th><th>Yıldız</th><th>Durum</th><th>İşlemler</th></tr></thead><tbody>
      <tr v-for="hotel in data.items" :key="hotel.id"><td><strong>{{ hotel.name }}</strong><small>{{ hotel.slug }}</small></td><td>{{ hotel.city }}<small>{{ hotel.address }}</small></td><td>{{ hotel.type }}</td><td>{{ hotel.stars }} ★</td><td><span class="tag">{{ hotel.active ? 'Aktif' : 'Pasif' }}</span></td><td class="actions"><div class="row">
        <button class="quiet small" @click="editing = { ...hotel, checkIn: hotel.checkIn.slice(0, 5), checkOut: hotel.checkOut.slice(0, 5) }">Düzenle</button>
        <NuxtLink class="quiet small" :to="{ path: '/rooms', query: { hotelId: hotel.id } }">Odalar</NuxtLink>
        <button v-if="!managerOnly" class="quiet small" @click="openManager(hotel)">Yönetici</button>
        <button v-if="hotel.active" class="quiet small danger" @click="deactivate = hotel">Pasife al</button>
      </div></td></tr>
    </tbody></table></div>
    <AdminPager :value="data" @change="page = $event" />
  </div>
  <AdminModal v-if="editing" :title="editing.id ? 'Tesisi düzenle' : 'Yeni tesis'" @close="editing = undefined">
    <form class="form" @submit.prevent="save">
      <div class="form-grid"><label>Tesis adı<input v-model.trim="editing.name" maxlength="120" required></label><label>Bağlantı adı<input v-model.trim="editing.slug" pattern="[a-z0-9]+(-[a-z0-9]+)*" maxlength="120" placeholder="tesis-adi" required></label>
        <label>Şehir<input v-model.trim="editing.city" maxlength="80" required></label><label>Adres<input v-model.trim="editing.address" maxlength="240" required></label>
        <label>Tesis türü<select v-model="editing.type"><option v-for="type in hotelTypes" :key="type">{{ type }}</option></select></label><label>Yıldız<input v-model.number="editing.stars" type="number" min="1" max="5" required></label>
        <label>Telefon<input v-model.trim="editing.phone" type="tel" maxlength="40"></label><label>E-posta<input v-model.trim="editing.email" type="email" maxlength="254"></label>
        <label>Giriş saati<input v-model="editing.checkIn" type="time" required></label><label>Çıkış saati<input v-model="editing.checkOut" type="time" required></label>
      </div>
      <label>Açıklama<textarea v-model.trim="editing.description" maxlength="4000" required /></label><FacilityEditor v-model="editing.amenities" /><ImageEditor v-model="editing.images" />
      <label style="display:flex"><input v-model="editing.active" type="checkbox"> Tesis aktif</label><p v-if="warning" class="notice error">{{ warning }}</p><button class="button" :disabled="working">Tesisi kaydet</button>
    </form>
  </AdminModal>
  <AdminModal v-if="assigning" :title="`${assigning.name} · Yönetici`" @close="assigning = undefined">
    <form class="form" @submit.prevent="assign"><label>Tesis yöneticisi<select v-model="manager" required><option disabled value="">Yönetici seçin</option><option v-for="user in managers" :key="user.id" :value="user.id">{{ user.name }} · {{ user.email }}</option></select></label>
      <p v-if="!managers.length" class="muted">Etkin tesis yöneticisi bulunamadı.</p><p v-if="warning" class="notice error">{{ warning }}</p><button class="button" :disabled="working || !manager">Yöneticiyi ata</button>
    </form>
  </AdminModal>
  <AdminModal v-if="deactivate" title="Tesisi pasife al" @close="deactivate = undefined"><p>{{ deactivate.name }} müşteri listesinden kaldırılsın mı?</p><p v-if="warning" class="notice error">{{ warning }}</p><button class="button" :disabled="working" @click="remove">Pasife almayı onayla</button></AdminModal>
</template>
