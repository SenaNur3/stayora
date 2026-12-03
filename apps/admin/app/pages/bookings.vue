<script setup lang="ts">
import { date, labels, money, today, type Booking, type Page, type Status } from '@shared/contracts'
import { message } from '@shared/session'
const { api, toast, warning, working, act } = useManagement()
const page = ref(1)
const search = ref('')
const term = ref('')
const filter = ref<Status | ''>('')
const detail = ref<{ booking: Booking, guests: string[] }>()
const confirmation = ref<{ booking: Booking, action: string, label: string }>()
const { data, status, error, refresh } = useAsyncData('managed-bookings', () => api<Page<Booking>>('/admin/reservations', {
  query: { page: page.value, search: term.value || undefined, status: filter.value || undefined },
}), { server: false, watch: [page, term, filter] })
watch(filter, () => { page.value = 1 })
const actions = (b: Booking) => b.status === 'Pending'
  ? [{ action: 'confirm', label: 'Onayla' }, { action: 'reject', label: 'Reddet' }, { action: 'cancel', label: 'İptal et' }].filter(a => a.action !== 'confirm' || b.checkOutDate > today())
  : b.status === 'Confirmed' && b.checkInDate > today()
    ? [{ action: 'cancel', label: 'İptal et' }]
    : b.status === 'Confirmed' && b.checkOutDate <= today() ? [{ action: 'complete', label: 'Tamamla' }] : []
async function open(id: string) {
  await act(async () => { detail.value = await api(`/admin/reservations/${id}`) })
}
async function transition() {
  const row = confirmation.value
  if (!row) return
  const ok = await act(async () => {
    const booking = await api<Booking>(`/admin/reservations/${row.booking.id}/${row.action}`, { method: 'PATCH' })
    if (detail.value?.booking.id === booking.id) detail.value = { ...detail.value, booking }
    await refresh()
  }, 'Rezervasyon durumu güncellendi.')
  if (ok) confirmation.value = undefined
}
</script>

<template>
  <div class="heading"><div><h1>Rezervasyonlar</h1><p>Misafir talepleri ve konaklama durumları</p></div><button class="quiet" @click="refresh()">Yenile</button></div>
  <div class="stack">
    <form class="box row" @submit.prevent="page = 1; term = search"><label class="field">Rezervasyon ara<input v-model.trim="search" placeholder="Numara, müşteri veya otel"></label><label class="field">Durum<select v-model="filter"><option value="">Tümü</option><option v-for="(label, value) in labels" :key="value" :value="value">{{ label }}</option></select></label><button class="button" style="align-self:end">Ara</button></form>
    <AdminFeedback :warning="warning" :toast="toast" @dismiss="toast = ''" />
    <div v-if="status === 'pending'" class="skeleton" /><p v-else-if="error" class="notice error">{{ message(error) }}</p><p v-else-if="!data?.items.length" class="box muted">Rezervasyon bulunamadı.</p>
    <div v-else class="table-scroll"><table><thead><tr><th>Rezervasyon</th><th>Müşteri</th><th>Otel ve oda</th><th>Konaklama</th><th>Misafir</th><th>Toplam</th><th>Oluşturuldu</th><th>Durum</th><th>İşlemler</th></tr></thead><tbody>
      <tr v-for="b in data.items" :key="b.id"><td><strong>{{ b.number }}</strong></td><td>{{ b.customer }}</td><td>{{ b.hotel }}<small>{{ b.room }}</small></td><td>{{ date(b.checkInDate) }}<small>{{ date(b.checkOutDate) }}</small></td><td>{{ b.guestCount }}</td><td>{{ money(b.totalPrice) }}</td><td>{{ date(b.createdAt) }}</td><td><span class="tag" :class="b.status">{{ labels[b.status] }}</span></td>
        <td class="actions"><div class="row"><button class="quiet small" @click="open(b.id)">Detay</button><button v-for="action in actions(b)" :key="action.action" class="quiet small" :class="{ danger: action.action === 'cancel' || action.action === 'reject' }" @click="confirmation = { booking: b, ...action }">{{ action.label }}</button></div></td></tr>
    </tbody></table></div>
    <AdminPager :value="data" @change="page = $event" />
  </div>
  <AdminModal v-if="detail && !confirmation" :title="detail.booking.number" @close="detail = undefined">
    <p>{{ detail.booking.customer }} · {{ detail.booking.hotel }} · {{ detail.booking.room }}</p>
    <p>{{ date(detail.booking.checkInDate) }} – {{ date(detail.booking.checkOutDate) }}</p><p>Misafirler · {{ detail.guests.join(', ') }}</p><p>Vergi · {{ money(detail.booking.tax) }}</p><strong>Toplam · {{ money(detail.booking.totalPrice) }}</strong>
    <div class="row"><button v-for="action in actions(detail.booking)" :key="action.action" class="quiet" @click="confirmation = { booking: detail.booking, ...action }">{{ action.label }}</button></div>
  </AdminModal>
  <AdminModal v-if="confirmation" :title="`Rezervasyon · ${confirmation.label}`" @close="confirmation = undefined"><p>{{ confirmation.booking.number }} numaralı rezervasyonun durumunu değiştirmek istiyor musunuz?</p><p v-if="warning" class="notice error">{{ warning }}</p><div class="row"><button class="quiet" @click="confirmation = undefined">Vazgeç</button><button class="button" :disabled="working" @click="transition">İşlemi onayla</button></div></AdminModal>
</template>
