<script setup lang="ts">
import { date, labels, money, type Dashboard, type Status } from '@shared/contracts'
import { message } from '@shared/session'
const props = defineProps<{ report?: boolean }>()
const api = useApi()
const { data, status, error, refresh } = useAsyncData(props.report ? 'reports' : 'dashboard', () =>
  api<Dashboard>(props.report ? '/admin/reports' : '/admin/dashboard'), { server: false })
const metrics = computed(() => data.value ? ([
  ['Kullanıcılar', data.value.users], ['Oteller', data.value.hotels], ['Odalar', data.value.rooms], ['Rezervasyonlar', data.value.reservations],
  ['Bekleyen', data.value.pending], ['Onaylanan', data.value.confirmed], ['İptal edilen', data.value.cancelled], ['Rezervasyon tutarı', money(data.value.total)],
] satisfies [string, number | string | null][]).filter(([, value]) => value !== null) : [])
const series = [{ label: 'Son 12 ayda rezervasyon', field: 'count' }, { label: 'Son 12 ayda rezervasyon tutarı', field: 'total' }] as const
const month = (value: string) => new Intl.DateTimeFormat('tr-TR', { month: 'short', timeZone: 'UTC' }).format(new Date(`${value}-01T00:00:00Z`))
function exportReport() {
  if (!data.value) return
  const csv = ['Ay;Rezervasyon;Tutar (TRY)', ...data.value.monthly.map(m => `${m.label};${m.count};${m.total}`)].join('\r\n')
  const url = URL.createObjectURL(new Blob(['\ufeff', csv], { type: 'text/csv;charset=utf-8' }))
  const link = document.createElement('a')
  link.href = url
  link.download = 'stayora-aylik-rezervasyon.csv'
  link.click()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}
</script>

<template>
  <div class="heading"><div><h1>{{ report ? 'Raporlar' : 'Dashboard' }}</h1><p>{{ report ? 'Aylık rezervasyon ve konaklama raporları' : 'Tesisler, rezervasyonlar ve son işlemler' }}</p></div>
    <div class="row"><button v-if="report && data" class="quiet" @click="exportReport">CSV indir</button><button class="quiet" :disabled="status === 'pending'" @click="refresh()">Yenile</button></div>
  </div>
  <div v-if="status === 'pending'" class="skeleton" />
  <p v-else-if="error" class="notice error" role="alert">{{ message(error) }}</p>
  <template v-else-if="data">
    <div class="metrics"><article v-for="[label, value] in metrics" :key="label" class="box metric"><p>{{ label }}</p><strong>{{ value }}</strong></article></div>
    <div class="charts">
      <article v-for="chart in series" :key="chart.field" class="box">
        <h2>{{ chart.label }}</h2>
        <div class="chart-bars" role="img" :aria-label="data.monthly.map(m => `${month(m.label)} ${chart.field === 'total' ? money(m.total) : m.count}`).join(', ')">
          <div v-for="point in data.monthly" :key="point.label" class="bar" :title="`${month(point.label)} · ${chart.field === 'total' ? money(point.total) : point.count}`"
            :style="{ height: `${Math.max(2, 100 * point[chart.field] / Math.max(1, ...data.monthly.map(m => m[chart.field])))}%` }" />
        </div><div class="chart-months"><span v-for="point in data.monthly" :key="point.label">{{ month(point.label) }}</span></div>
      </article>
      <article v-for="ranking in [{ title: 'Rezervasyon durumları', items: data.statuses }, { title: 'En çok tercih edilen oteller', items: data.topHotels }, { title: 'Destinasyonlar', items: data.cities }]" :key="ranking.title" class="box">
        <h2>{{ ranking.title }}</h2><p v-if="!ranking.items.length" class="muted">Henüz veri yok.</p>
        <div class="ranking"><div v-for="item in ranking.items" :key="item.label"><div class="row between"><span>{{ labels[item.label as Status] || item.label }}</span><strong>{{ item.count }}</strong></div>
          <div class="track"><span :style="{ width: `${100 * item.count / Math.max(1, ...ranking.items.map(r => r.count))}%` }" /></div></div></div>
      </article>
    </div>
    <div v-if="!report" class="stack"><h2>Son aktiviteler</h2>
      <p v-if="!data.activity.length" class="box muted">Henüz aktivite yok.</p>
      <div v-else class="table-scroll"><table><thead><tr><th>İşlem</th><th>Kayıt</th><th>Açıklama</th><th>Tarih</th></tr></thead><tbody><tr v-for="row in data.activity" :key="row.id"><td>{{ row.action }}</td><td>{{ row.entity }}</td><td>{{ row.detail || '—' }}</td><td>{{ date(row.createdAt) }}</td></tr></tbody></table></div>
    </div>
  </template>
</template>
