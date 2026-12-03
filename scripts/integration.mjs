import assert from 'node:assert/strict'
import { randomBytes } from 'node:crypto'
import { setTimeout as pause } from 'node:timers/promises'
import { execSync } from 'node:child_process'

const base = process.env.STAYORA_API || 'http://localhost:8080/api/v1'
const redis = process.env.STAYORA_REDIS_CLI
const tag = randomBytes(5).toString('hex')
const host = new URL(base).origin
const tests = []
const createAccount = async (person) => {
  const email = `integration-${randomBytes(4).toString("hex")}-${tag}@stayora.demo`
  const account = await request('/auth/register', { method: 'POST', body: { name: person, email, password: 'Integration123!' }, expected: 201 })
  assert.equal(account.data.user.role, 'Customer')
  assert.ok(account.cookie)
  return { ...account, email }
}
async function request(path, { method = 'GET', body, token, cookie, expected = 200 } = {}) {
  const url = path.startsWith('/health/') || path.startsWith('/swagger/') ? `${host}${path}` : `${base}${path}`
  const headers = {}
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (token) headers.Authorization = `Bearer ${token}`
  if (cookie) headers.Cookie = cookie
  const response = await fetch(url, { method, headers, body: JSON.stringify(body), signal: AbortSignal.timeout(15000) })
  const content = await response.text()
  const data = content && response.headers.get('content-type')?.includes('json') ? JSON.parse(content) : content
  if (expected !== null) assert.equal(response.status, expected, `${method} ${path}: ${content.slice(0, 500)}`)
  return { status: response.status, data, cookie: response.headers.get('set-cookie')?.split(';')[0] }
}
const login = async (email, password) => (await request('/auth/login', { method: 'POST', body: { email, password } })).data.accessToken
async function check(label, run) {
  const result = await run()
  tests.push(label)
  console.log(`✓ ${label}`)
  return result
}
await check('PostgreSQL, Redis, RabbitMQ ve Swagger', async () => {
  for (const path of ['/health/ready', '/health/redis', '/health/rabbitmq', '/swagger/v1/swagger.json']) await request(path)
})
const customer = await check('Yeni müşteri kaydı', () => createAccount('Müşteri'))
const other = await createAccount('Diğer')
const token = await check('Müşteri giriş yapabilir', () => login(customer.email, 'Integration123!'))
const admin = await login('admin@stayora.demo', 'Admin123!')
const manager = await login('hotelmanager@stayora.demo', 'Hotel123!')
await check('Yönetim API’si müşteri ve anonim kullanıcıya kapalı', async () => {
  await request('/admin/dashboard', { token, expected: 403 })
  await request('/admin/dashboard', { expected: 401 })
})
await check('Refresh token döndürülür ve yeniden kullanım oturumu iptal eder', async () => {
  const renewed = await request('/auth/refresh', { method: 'POST', cookie: customer.cookie })
  assert.notEqual(customer.cookie, renewed.cookie)
  await request('/account/profile', { token: renewed.data.accessToken })
  await request('/auth/refresh', { method: 'POST', cookie: customer.cookie, expected: 401 })
  await request('/account/profile', { token: renewed.data.accessToken, expected: 401 })
})
const catalog = await check('Seed ve gerçek katalog endpointleri', async () => {
  const items = (await request('/hotels?size=100')).data
  assert.ok(items.total >= 15)
  const popular = (await request('/hotels/popular')).data
  assert.ok(popular.items.length > 0)
  const destinations = (await request('/hotels/destinations')).data
  assert.ok(destinations.length >= 7)
  return items.items
})
const hotel = catalog.find(x => x.slug === 'mavi-koy-retreat')
assert.ok(hotel)
const room = (await request(`/hotels/${hotel.id}/rooms`)).data[0]
assert.ok(room.images[0])
function travel(days) {
  const d = new Date()
  d.setUTCDate(d.getUTCDate() + days)
  return new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Istanbul' }).format(d)
}
const offset = 45 + randomBytes(2).readUInt16BE() % 1000
const payload = { roomId: room.id, checkInDate: travel(offset), checkOutDate: travel(offset + 2), guests: ['Örnek Misafir'] }
const [first, second] = await check('Eşzamanlı çakışan rezervasyondan biri reddedilir', async () => {
  const results = await Promise.all([token, other.data.accessToken].map(token => request('/reservations', { method: 'POST', token, body: payload, expected: null })))
  assert.deepEqual(results.map(x => x.status).sort(), [201, 409])
  return results
})
const booking = first.status === 201 ? first.data : second.data
const owner = first.status === 201 ? token : other.data.accessToken
const stranger = first.status === 201 ? other.data.accessToken : token
await check('Rezervasyon detayına yalnızca sahibi erişebilir', async () => {
  await request(`/reservations/${booking.id}`, { token: stranger, expected: 404 })
  const { data } = await request(`/reservations/${booking.id}`, { token: owner })
  assert.deepEqual(data.guests, payload.guests)
  assert.equal(data.payment.status, 'Simulated')
})
await check('Admin onayı ve yetkisiz tesis yöneticisi denetimi', async () => {
  const managed = (await request('/admin/hotels?size=100', { token: manager })).data
  const outside = catalog.find(h => !managed.items.some(m => m.id === h.id))
  assert.ok(outside)
  await request(`/hotels/${outside.id}`, { method: 'DELETE', token: manager, expected: 404 })
  const { data } = await request(`/admin/reservations/${booking.id}/confirm`, { method: 'PATCH', token: admin })
  assert.equal(data.status, 'Confirmed')
  const dashboard = (await request('/admin/dashboard', { token: admin })).data
  assert.equal(dashboard.monthly.length, 12)
  assert.ok(dashboard.confirmed > 0)
  await request('/admin/dashboard', { token: manager })
})
await check('Worker, RabbitMQ mesajından müşteri bildirimi oluşturur', async () => {
  for (let attempt = 0; attempt < 25; attempt++) {
    const { data } = await request('/account/notifications', { token: owner })
    const notice = data.items.find(n => n.type === 'ReservationConfirmed' && n.message.includes(booking.number))
    if (notice) {
      await request(`/account/notifications/${notice.id}/read`, { method: 'PATCH', token: owner, expected: 204 })
      return
    }
    await pause(1000)
  }
  assert.fail('ReservationConfirmed bildirimi zamanında oluşmadı.')
})
await check('Müşteri iptali odayı serbest bırakır ve bitişik tarihler çakışmaz', async () => {
  const adjacent = { ...payload, checkInDate: payload.checkOutDate, checkOutDate: travel(offset + 3) }
  const adjacentBooking = (await request('/reservations', { method: 'POST', token: stranger, body: adjacent, expected: 201 })).data
  await request(`/reservations/${booking.id}/cancel`, { method: 'PATCH', token: owner })
  const recreated = (await request('/reservations', { method: 'POST', token: stranger, body: payload, expected: 201 })).data
  await request(`/admin/reservations/${recreated.id}/reject`, { method: 'PATCH', token: admin })
  await request(`/reservations/${adjacentBooking.id}/cancel`, { method: 'PATCH', token: stranger })
})
await check('Tesis CRUD ve Redis cache invalidation', async () => {
  const form = { name: 'Entegrasyon Oteli', slug: `entegrasyon-${tag}`, city: 'Bursa', address: 'Nilüfer', description: 'Test tesisi.',
    type: 'Otel', checkIn: '14:00', checkOut: '12:00', stars: 4, active: true, amenities: ['Wi-Fi'], images: [] }
  const created = (await request('/hotels', { method: 'POST', token: admin, body: form, expected: 201 })).data
  const path = `/hotels/${created.id}`
  try {
    assert.equal((await request(path)).data.hotel.name, form.name)
    if (redis) {
      function counters() {
        const stats = execSync(`${redis} INFO stats`, { encoding: 'utf8' })
        return {
          hits: Number(/^keyspace_hits:(\d+)/m.exec(stats)?.[1]),
          misses: Number(/^keyspace_misses:(\d+)/m.exec(stats)?.[1]),
        }
      }
      const before = counters()
      await request(path)
      const after = counters()
      assert.ok(after.hits >= before.hits + 2, 'Sürüm ve otel detayı anahtarlarına isabet edilmeli.')
      assert.equal(after.misses, before.misses, 'Isıtılmış otel detayı cache miss oluşturmamalı.')
    }
    form.name = 'Entegrasyon Oteli Güncel'
    await request(path, { method: 'PUT', token: admin, body: form, expected: 204 })
    assert.equal((await request(path)).data.hotel.name, form.name)
    const room = (await request(`${path}/rooms`, { method: 'POST', token: admin, expected: 201,
      body: { name: 'Test oda', bed: 'King', description: 'Test', price: 2000, active: true, capacity: 2, images: [], amenities: ['Wi-Fi'] } })).data
    await request(`/rooms/${room.id}`, { method: 'PUT', token: admin, expected: 204, body: { ...room, price: 2300, amenities: ['Havuz'] } })
    assert.equal((await request(`/rooms/${room.id}`)).data.room.price, 2300)
    await request(`/rooms/${room.id}`, { method: 'DELETE', token: admin, expected: 204 })
    await request(`/rooms/${room.id}`, { expected: 404 })
  } finally {
    await request(path, { method: 'DELETE', token: admin, expected: 204 })
    await request(path, { expected: 404 })
  }
})
if (process.env.STAYORA_MAILPIT) {
  await check('Mailpit üzerinden şifre sıfırlama', async () => {
    await request('/auth/forgot-password', { method: 'POST', body: { email: customer.email }, expected: 202 })
    const inbox = process.env.STAYORA_MAILPIT.replace(/\/$/, '')
    const list = await fetch(`${inbox}/api/v1/messages`).then(r => r.json())
    const reset = list.messages.find(mail => mail.To.some(to => to.Address === customer.email))
    assert.ok(reset, 'Şifre yenileme e-postası bulunamadı.')
    const mail = await fetch(`${inbox}/api/v1/message/${reset.ID}`).then(r => r.json())
    const link = new URL(mail.Text.trim())
    const body = { email: customer.email, token: link.searchParams.get('token'), password: 'ResetIntegration456!' }
    await request('/auth/reset-password', { method: 'POST', body, expected: 204 })
    await request('/auth/reset-password', { method: 'POST', body, expected: 400 })
    assert.ok(await login(customer.email, body.password))
  })
}
console.log(`${tests.length} entegrasyon kontrolü başarılı.`)
