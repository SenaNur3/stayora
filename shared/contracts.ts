export type Role = 'SuperAdmin' | 'Admin' | 'HotelManager' | 'Customer'
export type Status = 'Pending' | 'Confirmed' | 'Rejected' | 'Cancelled' | 'Completed'
export interface Page<T> { items: T[]; total: number; number: number; size: number }
export interface User { id: string; name: string; phone: string; email: string; role: Role; active: boolean; createdAt: string }
export interface Session { accessToken: string; user: User }
export interface HotelCard {
  id: string; slug: string; name: string; city: string; address: string; stars: number; rating: number;
  price: number | null; type: string; amenities: string[]; images: string[]
}
export interface HotelForm extends Omit<HotelCard, 'price' | 'rating'> {
  description: string; phone: string; email: string; checkIn: string; checkOut: string; active: boolean; managerId?: string
}
export interface Review { id: string; name: string; rating: number; body: string; createdAt: string }
export interface HotelDetail { hotel: HotelCard; description: string; phone: string; email: string; checkIn: string; checkOut: string; reviews: Review[] }
export interface Room {
  id: string; hotelId: string; name: string; bed: string; description: string; capacity: number;
  price: number; active: boolean; amenities: string[]; images: string[]; available: boolean
}
export interface Booking {
  id: string; number: string; userId: string; customer: string; hotel: string; room: string;
  checkInDate: string; checkOutDate: string; guestCount: number; totalPrice: number; tax: number;
  currency: string; status: Status; createdAt: string
}
export interface Notice { id: string; type: string; message: string; createdAt: string; readAt: string | null }
export interface Audit { id: string; actor?: string; action: string; entity: string; entityId: string; ip?: string; detail: string; createdAt: string }
export interface Chart { label: string; count: number; total: number }
export interface Dashboard {
  users: number | null; hotels: number; rooms: number; reservations: number; pending: number; confirmed: number;
  cancelled: number; total: number; monthly: Chart[]; statuses: Chart[]; topHotels: Chart[]; cities: Chart[]; activity: Audit[]
}
export const labels: Record<Status, string> = {
  Pending: 'Bekliyor', Confirmed: 'Onaylandı', Rejected: 'Reddedildi', Cancelled: 'İptal edildi', Completed: 'Tamamlandı'
}
export const money = (value: number) => new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY', maximumFractionDigits: 2 }).format(value)
export const date = (value: string) => new Intl.DateTimeFormat('tr-TR', { dateStyle: 'medium', timeZone: 'Europe/Istanbul' }).format(new Date(value))
export const today = () => new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Istanbul' }).format(new Date())
export const facilities = ['Wi-Fi', 'Havuz', 'Spa', 'Kahvaltı', 'Ücretsiz iptal', 'Otopark', 'Deniz manzarası']
export const hotelTypes = ['Otel', 'Butik otel', 'Resort']

export interface BlogSummary {
  slug: string; title: string; excerpt: string; publishedAt: string; updatedAt: string
}
export interface BlogDetail extends BlogSummary {
  body: string; seoTitle: string; seoDescription: string
}
export interface BlogEditor extends Omit<BlogDetail, 'publishedAt'> {
  id: string; publishedAt: string | null
}
export type BlogAdminRow = Pick<BlogEditor, 'id' | 'title' | 'slug' | 'publishedAt' | 'updatedAt'>
