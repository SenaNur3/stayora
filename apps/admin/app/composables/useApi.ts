import { clientApi, useSession } from '@shared/session'

export function useApi() {
  return clientApi(useRuntimeConfig().public.apiBase, useSession(), 'admin')
}
