import { message, useSession } from '@shared/session'
import type { HotelCard, Page } from '@shared/contracts'

export function useFavorites() {
  const favorites = useState<string[]>('favorites', () => [])
  const api = useApi()
  const session = useSession()
  const route = useRoute()

  async function load() {
    if (!session.user) { favorites.value = []; return }
    const first = await api<Page<HotelCard>>('/account/favorites', { query: { size: 100 } })
    const items = [...first.items]
    for (let page = 2; page <= Math.ceil(first.total / first.size); page++) {
      const batch = await api<Page<HotelCard>>('/account/favorites', { query: { size: 100, page } })
      items.push(...batch.items)
    }
    favorites.value = items.map(h => h.id)
    return items
  }
  async function toggle(id: string) {
    if (!session.user) {
      await navigateTo({ path: '/login', query: { next: route.fullPath } })
      return
    }
    const added = favorites.value.includes(id)
    try {
      await api(`/account/favorites/${id}`, { method: added ? 'DELETE' : 'PUT' })
      favorites.value = added ? favorites.value.filter(item => item !== id) : [...favorites.value, id]
    } catch (error) { return message(error) }
  }

  return { favorites, load, toggle }
}
