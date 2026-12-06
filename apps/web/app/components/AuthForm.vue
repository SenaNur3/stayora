<script setup lang="ts">
import type { Session } from '@shared/contracts'
import { message, useSession } from '@shared/session'
const props = defineProps<{ mode: 'login' | 'register' }>()
const titles = { login: 'Giriş yap', register: 'Hesap oluştur' }
const title = computed(() => titles[props.mode])
useHead({ title })
const api = useApi()
const route = useRoute()
const session = useSession()
const name = ref('')
const email = ref('')
const password = ref('')
const pending = ref(false)
const error = ref('')
async function submit() {
  error.value = ''
  pending.value = true
  try {
    const result = await api<Session>(`/auth/${props.mode}`, { method: 'POST', body: { name: name.value, email: email.value, password: password.value } }, false)
    session.accept(result)
    const target = typeof route.query.next === 'string' && /^\/(?![\/\\])/.test(route.query.next) ? route.query.next : '/account'
    await navigateTo(target)
  } catch (e) { error.value = message(e) } finally { pending.value = false }
}
</script>

<template>
  <div class="shell page"><div class="surface auth-box">
    <h1>{{ title }}</h1>
    <form class="form" @submit.prevent="submit">
      <label v-if="mode === 'register'">Ad soyad<input v-model.trim="name" required maxlength="100" autocomplete="name"></label>
      <label>E-posta<input v-model.trim="email" type="email" required maxlength="254" autocomplete="email"></label>
      <label>Şifre<input v-model="password" type="password" required :minlength="mode === 'login' ? 1 : 10" maxlength="128" :autocomplete="mode === 'login' ? 'current-password' : 'new-password'"></label>
      <p v-if="mode === 'register'" class="muted">En az 10 karakter kullanın.</p>
      <p v-if="error" class="status-note error" role="alert">{{ error }}</p>
      <button class="button" :disabled="pending">{{ pending ? 'Gönderiliyor…' : title }}</button>
      <NuxtLink v-if="mode === 'login'" to="/register" class="text-link">Hesap oluştur</NuxtLink>
      <NuxtLink v-else to="/login" class="text-link">Giriş sayfasına dön</NuxtLink>
    </form>
  </div></div>
</template>
