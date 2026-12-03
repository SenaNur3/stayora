<script setup lang="ts">
import type { Session } from '@shared/contracts'
import { message, useSession } from '@shared/session'
const props = defineProps<{ mode: 'login' | 'register' | 'forgot-password' | 'reset-password' }>()
const titles = { login: 'Giriş yap', register: 'Hesap oluştur', 'forgot-password': 'Şifremi unuttum', 'reset-password': 'Yeni şifre belirle' }
const title = computed(() => titles[props.mode])
useHead({ title })
const api = useApi()
const route = useRoute()
const session = useSession()
const name = ref('')
const email = ref(String(props.mode === 'reset-password' ? route.query.email || '' : ''))
const password = ref('')
const pending = ref(false)
const error = ref('')
const success = ref('')
async function submit() {
  error.value = ''
  success.value = ''
  pending.value = true
  try {
    if (props.mode === 'forgot-password') {
      await api('/auth/forgot-password', { method: 'POST', body: { email: email.value } }, false)
      success.value = 'Hesap kayıtlıysa şifre yenileme bağlantısı gönderilir.'
    } else if (props.mode === 'reset-password') {
      await api('/auth/reset-password', { method: 'POST', body: { email: email.value, password: password.value, token: String(route.query.token || '') } }, false)
      session.clear()
      success.value = 'Şifreniz yenilendi. Yeni şifrenizle giriş yapabilirsiniz.'
    } else {
      const result = await api<Session>(`/auth/${props.mode}`, { method: 'POST', body: { name: name.value, email: email.value, password: password.value } }, false)
      session.accept(result)
      const target = typeof route.query.next === 'string' && /^\/(?![\/\\])/.test(route.query.next) ? route.query.next : '/account'
      await navigateTo(target)
    }
  } catch (e) { error.value = message(e) } finally { pending.value = false }
}
</script>

<template>
  <div class="shell page"><div class="surface auth-box">
    <h1>{{ title }}</h1>
    <form class="form" @submit.prevent="submit">
      <label v-if="mode === 'register'">Ad soyad<input v-model.trim="name" required maxlength="100" autocomplete="name"></label>
      <label>E-posta<input v-model.trim="email" type="email" required maxlength="254" autocomplete="email"></label>
      <label v-if="mode !== 'forgot-password'">Şifre<input v-model="password" type="password" required :minlength="mode === 'login' ? 1 : 10" maxlength="128" :autocomplete="mode === 'login' ? 'current-password' : 'new-password'"></label>
      <p v-if="mode === 'register' || mode === 'reset-password'" class="muted">En az 10 karakter kullanın.</p>
      <p v-if="error" class="status-note error" role="alert">{{ error }}</p>
      <p v-if="success" class="status-note" role="status">{{ success }}</p>
      <button class="button" :disabled="pending || (mode === 'reset-password' && Boolean(success))">{{ pending ? 'Gönderiliyor…' : title }}</button>
      <div v-if="mode === 'login'" class="row-between"><NuxtLink to="/register" class="text-link">Hesap oluştur</NuxtLink><NuxtLink to="/forgot-password" class="text-link">Şifremi unuttum</NuxtLink></div>
      <NuxtLink v-else to="/login" class="text-link">Giriş sayfasına dön</NuxtLink>
    </form>
  </div></div>
</template>
