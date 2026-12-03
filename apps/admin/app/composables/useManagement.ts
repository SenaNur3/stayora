import { message } from '@shared/session'

export function useManagement() {
  const api = useApi()
  const toast = ref('')
  const warning = ref('')
  const working = ref(false)
  let timer: ReturnType<typeof setTimeout> | undefined
  onBeforeUnmount(() => { if (timer) clearTimeout(timer) })

  async function act(task: () => Promise<void>, success?: string) {
    warning.value = ''
    working.value = true
    try {
      await task()
      if (success) {
        toast.value = success
        if (timer) clearTimeout(timer)
        timer = setTimeout(() => { toast.value = '' }, 5000)
      }
      return true
    } catch (e) {
      warning.value = message(e)
      return false
    } finally { working.value = false }
  }

  return { api, toast, warning, working, act }
}
