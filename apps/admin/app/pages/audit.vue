<script setup lang="ts">
import { date, type Audit, type Page } from '@shared/contracts'
import { message } from '@shared/session'
const api = useApi()
const page = ref(1)
const { data, status, error, refresh } = useAsyncData('audit-log', () => api<Page<Audit>>('/admin/audit-logs', { query: { page: page.value } }),
  { server: false, watch: [page] })
</script>

<template>
  <div class="heading"><div><h1>Sistem Logları</h1><p>Veri değişikliklerinin denetim geçmişi</p></div><button class="quiet" @click="refresh()">Yenile</button></div>
  <div v-if="status === 'pending'" class="skeleton" /><p v-else-if="error" class="notice error">{{ message(error) }}</p><p v-else-if="!data?.items.length" class="box muted">Henüz denetim kaydı yok.</p>
  <div v-else class="table-scroll"><table><thead><tr><th>Kullanıcı</th><th>İşlem</th><th>Varlık</th><th>IP</th><th>Açıklama</th><th>Tarih</th></tr></thead><tbody>
    <tr v-for="log in data.items" :key="log.id"><td>{{ log.actor || 'Sistem' }}</td><td>{{ log.action }}</td><td>{{ log.entity }}<small>{{ log.entityId }}</small></td><td>{{ log.ip || '—' }}</td><td>{{ log.detail || '—' }}</td><td>{{ date(log.createdAt) }}</td></tr>
  </tbody></table></div><AdminPager :value="data" @change="page = $event" />
</template>
