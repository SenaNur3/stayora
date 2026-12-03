<script setup lang="ts">
import { date, labels, money, type HotelForm, type Page, type Room, type Status } from '@shared/contracts'
import { message } from '@shared/session'
const { api, toast, warning, working, act } = useManagement()
const route = useRoute()
const page = ref(1)
const hotelId = ref(String(route.query.hotelId || ''))
const editing = ref<Room>()
const deactivate = ref<Room>()
const calendar = ref<{ room: Room, items: { checkInDate: string, checkOutDate: string, status: Status }[] }>()
const { data: hotels, error: hotelError } = useAsyncData('room-hotel-options', async () => {
  const result = await api<Page<HotelForm>>('/admin/hotels', { query: { size: 100 } })
  const hotels = [...result.items]
  for (let page = 2; page <= Math.ceil(result.total / result.size); page++) {
    const batch = await api<Page<HotelForm>>('/admin/hotels', { query: { size: 100, page } })
    hotels.push(...batch.items)
  }
  return hotels
}, { server: false })
const { data, status, error, refresh } = useAsyncData('managed-rooms', () => api<Page<Room>>('/admin/rooms', {
  query: { page: page.value, hotelId: hotelId.value || undefined },
}), { server: false, watch: [page, hotelId] })
watch(hotelId, () => { page.value = 1 })
watch(() => route.query.hotelId, value => { hotelId.value = String(value || '') })
function create() {
  editing.value = { id: '', hotelId: hotelId.value, name: '', bed: '', description: '', capacity: 2, price: 2000, active: true, amenities: [], images: [], available: true }
}
async function save() {
  const room = editing.value
  if (!room) return
  if (await act(async () => {
    await api(room.id ? `/rooms/${room.id}` : `/hotels/${room.hotelId}/rooms`, { method: room.id ? 'PUT' : 'POST', body: room })
    await refresh()
  }, 'Oda kaydedildi.')) editing.value = undefined
}
async function remove() {
  if (!deactivate.value) return
  if (await act(async () => { await api(`/rooms/${deactivate.value!.id}`, { method: 'DELETE' }); await refresh() }, 'Oda pasife alındı.')) deactivate.value = undefined
}
async function openCalendar(room: Room) {
  await act(async () => { calendar.value = { room, items: await api(`/rooms/${room.id}/calendar`) } })
}
</script>

<template>
  <div class="heading"><div><h1>Odalar</h1><p>Oda envanteri, fiyatlar ve müsaitlik</p></div><button class="button" :disabled="!hotels?.length" @click="create">+ Oda ekle</button></div>
  <div class="stack">
    <div class="box row"><label class="field">Tesis<select v-model="hotelId"><option value="">Tüm tesisler</option><option v-for="hotel in hotels" :key="hotel.id" :value="hotel.id">{{ hotel.name }}</option></select></label></div>
    <AdminFeedback :warning="warning || (hotelError ? message(hotelError) : '')" :toast="toast" @dismiss="toast = ''" />
    <div v-if="status === 'pending'" class="skeleton" /><p v-else-if="error" class="notice error">{{ message(error) }}</p><p v-else-if="!data?.items.length" class="box muted">Oda bulunamadı.</p>
    <div v-else class="table-scroll"><table><thead><tr><th>Oda</th><th>Tesis</th><th>Kap.</th><th>Gecelik fiyat</th><th>Durum</th><th>İşlemler</th></tr></thead><tbody>
      <tr v-for="room in data.items" :key="room.id"><td><strong>{{ room.name }}</strong><small>{{ room.bed }}</small></td><td>{{ hotels?.find(h => h.id === room.hotelId)?.name }}</td><td>{{ room.capacity }}</td><td>{{ money(room.price) }}</td><td><span class="tag">{{ room.active ? 'Aktif' : 'Pasif' }}</span></td>
        <td class="actions"><div class="row"><button class="quiet small" @click="editing = { ...room }">Düzenle</button><button class="quiet small" @click="openCalendar(room)">Takvim</button><button v-if="room.active" class="quiet small danger" @click="deactivate = room">Pasife al</button></div></td></tr>
    </tbody></table></div>
    <AdminPager :value="data" @change="page = $event" />
  </div>
  <AdminModal v-if="editing" :title="editing.id ? 'Odayı düzenle' : 'Yeni oda'" @close="editing = undefined">
    <form class="form" @submit.prevent="save">
      <label>Tesis<select v-model="editing.hotelId" required :disabled="Boolean(editing.id)"><option disabled value="">Tesis seçin</option><option v-for="hotel in hotels" :key="hotel.id" :value="hotel.id">{{ hotel.name }}</option></select></label>
      <div class="form-grid"><label>Oda tipi<input v-model.trim="editing.name" maxlength="120" required></label><label>Yatak tipi<input v-model.trim="editing.bed" maxlength="100" required></label>
        <label>Kapasite<input v-model.number="editing.capacity" type="number" min="1" max="12" required></label><label>Gecelik fiyat (TRY)<input v-model.number="editing.price" type="number" min="0.01" max="1000000" step="0.01" required></label></div>
      <label>Açıklama<textarea v-model.trim="editing.description" maxlength="3000" required /></label><FacilityEditor v-model="editing.amenities" /><ImageEditor v-model="editing.images" />
      <label style="display:flex"><input v-model="editing.active" type="checkbox"> Oda aktif</label><p v-if="warning" class="notice error">{{ warning }}</p><button class="button" :disabled="working">Odayı kaydet</button>
    </form>
  </AdminModal>
  <AdminModal v-if="deactivate" title="Odayı pasife al" @close="deactivate = undefined"><p>{{ deactivate.name }} yeni rezervasyonlara kapatılsın mı?</p><p v-if="warning" class="notice error">{{ warning }}</p><button class="button" :disabled="working" @click="remove">Pasife almayı onayla</button></AdminModal>
  <AdminModal v-if="calendar" :title="`${calendar.room.name} · Müsaitlik`" @close="calendar = undefined">
    <p class="muted">Bekleyen ve onaylanan rezervasyonlarla dolan tarihler</p><p v-if="!calendar.items.length">Yaklaşan rezervasyon bulunmuyor.</p>
    <div v-else class="table-scroll"><table><thead><tr><th>Giriş</th><th>Çıkış</th><th>Durum</th></tr></thead><tbody><tr v-for="item in calendar.items" :key="item.checkInDate"><td>{{ date(item.checkInDate) }}</td><td>{{ date(item.checkOutDate) }}</td><td>{{ labels[item.status] }}</td></tr></tbody></table></div>
  </AdminModal>
</template>
