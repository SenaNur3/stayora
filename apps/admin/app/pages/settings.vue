<script setup lang="ts">
import type { User } from '@shared/contracts'
import { useSession } from '@shared/session'
const { api, warning, toast, working, act } = useManagement()
const session = useSession()
const profile = reactive({ name: session.user?.name ?? '', phone: session.user?.phone ?? '' })
const passwords = reactive({ currentPassword: '', password: '' })
async function edit() {
  await act(async () => { session.user = await api<User>('/account/profile', { method: 'PUT', body: profile }) }, 'Profil güncellendi.')
}
async function changePassword() {
  await act(async () => {
    await api('/account/password', { method: 'PUT', body: passwords })
    session.clear()
    await navigateTo('/login')
  })
}
</script>

<template>
  <div class="heading"><div><h1>Ayarlar</h1><p>Personel profiliniz ve hesap güvenliğiniz</p></div></div>
  <AdminFeedback :warning="warning" :toast="toast" @dismiss="toast = ''" />
  <div class="charts">
    <form class="box form" @submit.prevent="edit"><h2>Profil</h2><p class="muted">{{ session.user?.email }}</p><label>Ad soyad<input v-model.trim="profile.name" maxlength="100" required></label><label>Telefon<input v-model.trim="profile.phone" type="tel" maxlength="30"></label><button class="button" :disabled="working">Kaydet</button></form>
    <form class="box form" @submit.prevent="changePassword"><h2>Şifre değiştir</h2><label>Mevcut şifre<input v-model="passwords.currentPassword" type="password" required autocomplete="current-password"></label>
      <label>Yeni şifre<input v-model="passwords.password" type="password" required minlength="10" maxlength="128" autocomplete="new-password"></label><button class="button" :disabled="working">Şifreyi değiştir</button></form>
  </div>
</template>
