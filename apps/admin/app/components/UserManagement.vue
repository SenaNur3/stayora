<script setup lang="ts">
import { date, labels, money, type Booking, type Page, type Role, type User } from '@shared/contracts'
import { message, useSession } from '@shared/session'
const props = defineProps<{ staffOnly?: boolean }>()
const session = useSession()
const { api, toast, warning, working, act } = useManagement()
const page = ref(1)
const form = reactive({ search: '', role: props.staffOnly ? 'HotelManager' : '', active: '', from: '', to: '' })
const query = ref({ ...form })
const details = ref<{ user: User, bookings: Page<Booking>, totalSpend: number }>()
const editing = ref<User>()
const creating = ref(false)
const staff = reactive({ name: '', email: '', password: '', role: 'HotelManager' as Role })
const roles: Role[] = ['Customer', 'HotelManager', 'Admin', 'SuperAdmin']
const { data, status, error, refresh } = useAsyncData(props.staffOnly ? 'staff-users' : 'users', () =>
  api<Page<{ user: User, reservations: number }>>('/admin/users', {
    query: { page: page.value, ...Object.fromEntries(Object.entries(query.value).filter(([, value]) => value !== '')) },
  }), { server: false, watch: [query, page] })
const canEdit = (u: User) => session.user?.role === 'SuperAdmin' || u.role === 'Customer'
async function open(id: string, page = 1) {
  await act(async () => { details.value = await api(`/admin/users/${id}`, { query: { page } }) })
}
async function save() {
  const user = editing.value
  if (!user) return
  if (await act(async () => { await api(`/admin/users/${user.id}`, { method: 'PUT', body: user }); await refresh() }, 'Kullanıcı güncellendi.')) editing.value = undefined
}
async function create() {
  if (await act(async () => {
    await api('/admin/staff', { method: 'POST', body: staff })
    form.role = staff.role
    query.value = { ...form }
    page.value = 1
    await refresh()
  }, 'Personel hesabı oluşturuldu.')) {
    creating.value = false
    Object.assign(staff, { name: '', email: '', password: '', role: 'HotelManager' })
  }
}
</script>

<template>
  <div class="heading"><div><h1>{{ staffOnly ? 'Personel ve Roller' : 'Kullanıcılar' }}</h1><p>{{ staffOnly ? 'Admin ve tesis yöneticisi hesaplarını yönetin.' : 'Müşteri ve personel hesaplarını inceleyin.' }}</p></div><button v-if="staffOnly && session.user?.role === 'SuperAdmin'" class="button" @click="creating = true">+ Personel oluştur</button></div>
  <div class="stack">
    <form class="box row" @submit.prevent="page = 1; query = { ...form }">
      <label class="field">Ara<input v-model.trim="form.search" placeholder="Ad veya e-posta"></label>
      <label class="field">Rol<select v-model="form.role"><option v-if="!staffOnly" value="">Tümü</option><option v-for="role in roles.filter(r => !staffOnly || r !== 'Customer')" :key="role" :value="role">{{ role }}</option></select></label>
      <label class="field">Durum<select v-model="form.active"><option value="">Tümü</option><option value="true">Aktif</option><option value="false">Pasif</option></select></label>
      <label class="field">Kayıt başlangıcı<input v-model="form.from" type="date"></label><label class="field">Kayıt bitişi<input v-model="form.to" type="date"></label>
      <button class="button" style="align-self:end">Uygula</button>
    </form>
    <AdminFeedback :warning="warning" :toast="toast" @dismiss="toast = ''" />
    <div v-if="status === 'pending'" class="skeleton" /><p v-else-if="error" class="notice error">{{ message(error) }}</p><p v-else-if="!data?.items.length" class="box muted">Kullanıcı bulunamadı.</p>
    <div v-else class="table-scroll"><table><thead><tr><th>Kimlik</th><th>Ad soyad</th><th>E-posta</th><th>Telefon</th><th>Rol</th><th>Kayıt</th><th>Rezervasyon</th><th>Durum</th><th>İşlemler</th></tr></thead><tbody>
      <tr v-for="{ user, reservations } in data.items" :key="user.id"><td><code :title="user.id">{{ user.id.slice(0, 8) }}</code></td><td><strong>{{ user.name }}</strong></td><td>{{ user.email }}</td><td>{{ user.phone || '—' }}</td><td><span class="tag">{{ user.role }}</span></td><td>{{ date(user.createdAt) }}</td><td>{{ reservations }}</td><td>{{ user.active ? 'Aktif' : 'Pasif' }}</td>
      <td class="actions"><div class="row"><button class="quiet small" @click="open(user.id)">Detay</button><button v-if="canEdit(user)" class="quiet small" @click="editing = { ...user }">Düzenle</button></div></td></tr>
    </tbody></table></div>
    <AdminPager :value="data" @change="page = $event" />
  </div>
  <AdminModal v-if="details" :title="details.user.name" @close="details = undefined">
    <p>{{ details.user.email }} · {{ details.user.role }} · {{ details.user.active ? 'Aktif' : 'Pasif' }}</p><p class="muted">Kayıt · {{ date(details.user.createdAt) }} · {{ details.user.id }}</p><p>Telefon · {{ details.user.phone || '—' }}</p><strong>Tamamlanan konaklamalar · {{ money(details.totalSpend) }}</strong>
    <h3>Rezervasyon geçmişi</h3><p v-if="!details.bookings.items.length" class="muted">Rezervasyon bulunmuyor.</p>
    <div v-else class="table-scroll"><table><thead><tr><th>Numara</th><th>Otel</th><th>Durum</th><th>Toplam</th></tr></thead><tbody><tr v-for="b in details.bookings.items" :key="b.id"><td>{{ b.number }}</td><td>{{ b.hotel }}</td><td>{{ labels[b.status] }}</td><td>{{ money(b.totalPrice) }}</td></tr></tbody></table></div>
    <AdminPager :value="details.bookings" @change="open(details!.user.id, $event)" />
  </AdminModal>
  <AdminModal v-if="editing" title="Kullanıcıyı düzenle" @close="editing = undefined"><form class="form" @submit.prevent="save">
    <label>Ad soyad<input v-model.trim="editing.name" maxlength="100" required></label><label>Telefon<input v-model.trim="editing.phone" maxlength="30" type="tel"></label>
    <label v-if="session.user?.role === 'SuperAdmin' && editing.role !== 'SuperAdmin'">Rol<select v-model="editing.role"><option v-for="role in roles.filter(r => r !== 'SuperAdmin')" :key="role">{{ role }}</option></select></label>
    <label style="display:flex"><input v-model="editing.active" type="checkbox" :disabled="editing.role === 'SuperAdmin'"> Hesap aktif</label><p v-if="warning" class="notice error">{{ warning }}</p><button class="button" :disabled="working">Kaydet</button>
  </form></AdminModal>
  <AdminModal v-if="creating" title="Personel oluştur" @close="creating = false"><form class="form" @submit.prevent="create">
    <label>Ad soyad<input v-model.trim="staff.name" maxlength="100" required></label><label>E-posta<input v-model.trim="staff.email" type="email" maxlength="254" required></label>
    <label>Geçici şifre<input v-model="staff.password" type="password" minlength="10" maxlength="128" autocomplete="new-password" required></label>
    <label>Rol<select v-model="staff.role"><option>HotelManager</option><option>Admin</option></select></label>
    <p v-if="warning" class="notice error">{{ warning }}</p><button class="button" :disabled="working">Oluştur</button>
  </form></AdminModal>
</template>
