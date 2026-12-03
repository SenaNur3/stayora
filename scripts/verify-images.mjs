import { readFile } from 'node:fs/promises'

const source = await readFile(new URL('../backend/Stayora.API/DemoData.cs', import.meta.url), 'utf8')
const ids = [...new Set(source.match(/(?<=")\d{13}-[\da-f]{12}(?=")/g))]
await Promise.all(ids.map(async id => {
  const url = `https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=250&q=70`
  const response = await fetch(url, { method: 'HEAD', signal: AbortSignal.timeout(15000) })
  if (!response.ok || !response.headers.get('content-type')?.startsWith('image/')) throw new Error(`${id}: HTTP ${response.status}`)
}))
console.log(`${ids.length} seed görseli doğrulandı.`)
