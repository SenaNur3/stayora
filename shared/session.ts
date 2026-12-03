import { defineStore } from 'pinia'
import { ref } from 'vue'
import { $fetch, type FetchOptions } from 'ofetch'
import type { Session, User } from './contracts'

export const useSession = defineStore('session', () => {
  const user = ref<User | null>(null)
  const token = ref('')
  let pending: Promise<boolean> | undefined

  function accept(session: Session) {
    user.value = session.user
    token.value = session.accessToken
  }

  function clear() {
    user.value = null
    token.value = ''
  }

  function restore(base: string, client: string) {
    const refresh = () => $fetch<Session>('/auth/refresh', {
      baseURL: base, credentials: 'include', method: 'POST', headers: { 'X-Stayora-Client': client }, retry: 0,
    })
    const locks = typeof navigator === 'undefined' ? undefined : navigator.locks
    const refreshWithLock = async (): Promise<Session> =>
      locks ? await locks.request(`stayora-refresh-${client}`, refresh) : await refresh()
    pending ??= refreshWithLock()
      .then((value) => { accept(value); return true })
      .catch(() => { clear(); return false })
      .finally(() => { pending = undefined })
    return pending
  }

  return { user, token, accept, clear, restore }
})

export function clientApi(base: string, store: ReturnType<typeof useSession>, client: string) {
  return async function api<T>(path: string, options: FetchOptions<'json'> = {}, auth = true): Promise<T> {
    const request = () => {
      const headers = new Headers(options.headers)
      headers.set('X-Stayora-Client', client)
      if (auth && store.token) headers.set('Authorization', `Bearer ${store.token}`)
      return $fetch<T>(path, { ...options, baseURL: base, credentials: 'include', headers, retry: 0 })
    }
    if (auth && !store.token) await store.restore(base, client)
    try { return await request() }
    catch (error) {
      if (auth && (error as { status?: number }).status === 401 && await store.restore(base, client)) return request()
      throw error
    }
  }
}

export function message(error: unknown) {
  const err = error as { status?: number, data?: { title?: string, errors?: Record<string, string[]> } }
  if (err.status === 401) return err.data?.title === 'E-posta veya şifre hatalı.' ? err.data.title : 'Devam etmek için giriş yapın.'
  if (err.status === 403) return 'Bu işlem için yetkiniz yok.'
  if (err.status === 429) return 'Çok fazla istek gönderildi. Bir dakika sonra tekrar deneyin.'
  if (err.data?.errors) return 'Lütfen zorunlu alanları, e-posta adresini, tarihleri ve karakter sınırlarını kontrol edin.'
  return err.data?.title || 'İşlem tamamlanamadı. Lütfen tekrar deneyin.'
}
