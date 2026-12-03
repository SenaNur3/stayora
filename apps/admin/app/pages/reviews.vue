<script setup lang="ts">
import { date, type Page, type Review } from '@shared/contracts'
import { message } from '@shared/session'
type AdminReview = Omit<Review, 'name'> & { author: string, visible: boolean, hotelId: string }
const { api, toast, warning, working, act } = useManagement()
const page = ref(1)
const selected = ref<AdminReview>()
const { data, status, error, refresh } = useAsyncData('review-moderation', () =>
  api<Page<AdminReview>>('/admin/reviews', { query: { page: page.value } }), { server: false, watch: [page] })
async function change() {
  if (!selected.value) return
  const item = selected.value
  if (await act(async () => {
    await api(`/admin/reviews/${item.id}/visibility`, { method: 'PATCH', query: { visible: !item.visible } })
    await refresh()
  }, 'Yorum görünürlüğü güncellendi.')) selected.value = undefined
}
</script>

<template>
  <div class="heading"><div><h1>Yorumlar</h1><p>Misafir değerlendirmelerini inceleyin.</p></div><button class="quiet" @click="refresh()">Yenile</button></div>
  <div class="stack"><AdminFeedback :warning="warning" :toast="toast" @dismiss="toast = ''" />
    <div v-if="status === 'pending'" class="skeleton" /><p v-else-if="error" class="notice error">{{ message(error) }}</p><p v-else-if="!data?.items.length" class="box muted">Yorum bulunamadı.</p>
    <div v-else class="table-scroll"><table><thead><tr><th>Misafir</th><th>Puan</th><th>Yorum</th><th>Tarih</th><th>Durum</th><th>İşlem</th></tr></thead><tbody>
      <tr v-for="r in data.items" :key="r.id"><td>{{ r.author }}</td><td>{{ r.rating }}/5</td><td>{{ r.body }}</td><td>{{ date(r.createdAt) }}</td><td><span class="tag">{{ r.visible ? 'Yayında' : 'Gizli' }}</span></td><td><button class="quiet small" @click="selected = r">{{ r.visible ? 'Gizle' : 'Yayımla' }}</button></td></tr>
    </tbody></table></div><AdminPager :value="data" @change="page = $event" />
  </div>
  <AdminModal v-if="selected" title="Yorum görünürlüğü" @close="selected = undefined"><p>{{ selected.author }} adlı misafirin yorumu {{ selected.visible ? 'gizlensin' : 'yayımlansın' }} mı?</p><p v-if="warning" class="notice error">{{ warning }}</p><button class="button" :disabled="working" @click="change">Onayla</button></AdminModal>
</template>
