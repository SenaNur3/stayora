<script setup lang="ts">
import type { Session } from '@shared/contracts'
import { message, useSession } from '@shared/session'
const api = useApi()
const session = useSession()
const email = ref('')
const password = ref('')
const warning = ref('')
const busy = ref(false)
async function login() {
  warning.value = ''
  busy.value = true
  try {
    const result = await api<Session>('/auth/login', { method: 'POST', body: { email: email.value, password: password.value } }, false)
    if (result.user.role === 'Customer') {
      await api('/auth/logout', { method: 'POST' }, false)
      warning.value = 'Yönetim paneline personel hesabıyla giriş yapın.'
      return
    }
    session.accept(result)
    await navigateTo('/')
  } catch (e) { warning.value = message(e) } finally { busy.value = false }
}
</script>

<template>
  <div class="login-wrap"><article class="box login-card stack"><div class="brand"><span>✧</span><div>stayora<small>YÖNETİM</small></div></div>
    <div><h1>Yönetim paneline giriş</h1><p class="muted">Stayora personel hesabınızı kullanın.</p></div>
    <form class="form" @submit.prevent="login">
      <label>E-posta<input v-model.trim="email" type="email" autocomplete="username" required></label>
      <label>Şifre<input v-model="password" type="password" autocomplete="current-password" required></label>
      <p v-if="warning" class="notice error" role="alert">{{ warning }}</p><button class="button" :disabled="busy">{{ busy ? 'Giriş yapılıyor…' : 'Giriş yap' }}</button>
    </form>
  </article></div>
</template>
