<script setup lang="ts">
import { date, type Notice, type Page } from '@shared/contracts'
import { message } from '@shared/session'
const api = useApi()
const page = ref(1)
const { data, status, error, refresh } = useAsyncData('delivery-history', () =>
  api<Page<Notice & { user: string | null, deliveryStatus: string }>>('/admin/notifications', { query: { page: page.value } }), { server: false, watch: [page] })
</script>

<template>
  <div class="heading"><div><h1>Bildirimler</h1><p>Worker tarafından işlenen uygulama içi bildirimler</p></div><button class="quiet" @click="refresh()">Yenile</button></div>
  <div v-if="status === 'pending'" class="skeleton" /><p v-else-if="error" class="notice error">{{ message(error) }}</p><p v-else-if="!data?.items.length" class="box muted">Henüz bildirim işlenmedi.</p>
  <div v-else class="table-scroll"><table><thead><tr><th>Tür</th><th>Kullanıcı</th><th>Bildirim</th><th>Tarih</th><th>Gönderim</th><th>Okunma</th></tr></thead><tbody>
    <tr v-for="n in data.items" :key="n.id"><td>{{ n.type }}</td><td>{{ n.user || 'Sistem' }}</td><td>{{ n.message }}</td><td>{{ date(n.createdAt) }}</td>
      <td><span class="tag">{{ n.deliveryStatus === 'Delivered' ? 'İletildi' : n.deliveryStatus }}</span></td><td>{{ n.readAt ? date(n.readAt) : '—' }}</td></tr>
  </tbody></table></div><AdminPager :value="data" @change="page = $event" />
</template>
