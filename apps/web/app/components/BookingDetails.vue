<script setup lang="ts">
import { date, labels, money, type Booking } from '@shared/contracts'

const props = defineProps<{ booking: Booking, guests: string[] }>()
defineEmits<{ close: [] }>()
const nights = computed(() => Math.round(
  (Date.parse(props.booking.checkOutDate) - Date.parse(props.booking.checkInDate)) / 86400000,
))
</script>

<template>
  <section :id="`booking-detail-${booking.id}`" class="booking-detail stack" :aria-labelledby="`booking-title-${booking.id}`">
    <div class="row-between">
      <h4 :id="`booking-title-${booking.id}`">Rezervasyon detayları</h4>
      <button class="quiet small" type="button" @click="$emit('close')">Detayı kapat</button>
    </div>
    <div class="detail-heading">
      <strong>{{ booking.hotel }}</strong>
      <p class="muted">{{ booking.room }}</p>
    </div>
    <dl class="detail-grid">
      <div><dt>Giriş</dt><dd><time :datetime="booking.checkInDate">{{ date(booking.checkInDate) }}</time></dd></div>
      <div><dt>Çıkış</dt><dd><time :datetime="booking.checkOutDate">{{ date(booking.checkOutDate) }}</time></dd></div>
      <div><dt>Konaklama süresi</dt><dd>{{ nights }} gece</dd></div>
      <div><dt>Rezervasyon durumu</dt><dd>{{ labels[booking.status] }}</dd></div>
      <div class="detail-wide"><dt>Misafirler ({{ booking.guestCount }})</dt><dd>{{ guests.length ? guests.join(', ') : 'İsim bilgisi bulunmuyor' }}</dd></div>
    </dl>
    <div class="detail-price">
      <h5>Fiyat dökümü</h5>
      <dl>
        <div><dt>Oda tutarı</dt><dd>{{ money(booking.totalPrice - booking.tax) }}</dd></div>
        <div><dt>Vergi</dt><dd>{{ money(booking.tax) }}</dd></div>
        <div class="detail-total"><dt>Genel toplam</dt><dd>{{ money(booking.totalPrice) }}</dd></div>
      </dl>
    </div>
    <p class="reference muted">Rezervasyon numarası <strong>{{ booking.number }}</strong></p>
  </section>
</template>

<style scoped>
.booking-detail { padding: clamp(15px, 3vw, 24px); background: #f4f7f3; border: 1px solid var(--line); border-radius: 12px; }
.booking-detail h4, .booking-detail h5 { font-weight: 700; }
.booking-detail h4, .detail-heading strong { font-size: 18px; }
.detail-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 6px 18px; }
.detail-grid > div { border-top: 1px solid var(--line); padding-block: 9px; }
.detail-wide { grid-column: 1 / -1; }
.detail-grid dt, .reference { font-size: 13px; color: var(--muted); }
.detail-grid dd { margin-top: 3px; font-weight: 600; overflow-wrap: anywhere; }
.detail-price { border: 1px solid var(--line); border-radius: 10px; background: white; padding: 12px 14px; }
.detail-price dl > div { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 4px 12px; padding-top: 8px; }
.detail-price .detail-total { margin-top: 8px; border-top: 1px solid var(--line); font-weight: 700; }
.reference strong { display: inline-block; margin-inline-start: 5px; }
</style>
