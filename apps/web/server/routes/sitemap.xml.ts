import type { BlogSummary, Page } from '../../../../shared/contracts'

const escape = (value: string) => value.replace(/[&<>"']/g, char =>
  ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&apos;' })[char] ?? char)

export default defineEventHandler(async (event) => {
  const config = useRuntimeConfig(event)
  const values: { path: string, updated?: string }[] = [{ path: '/' }, { path: '/hotels' }, { path: '/blog' }]
  let page = 1
  let totalPages = 1
  do {
    const result = await $fetch<Page<BlogSummary>>('/blog', { baseURL: config.internalApiBase, query: { page } })
    for (const post of result.items) values.push({ path: `/blog/${post.slug}`, updated: post.updatedAt })
    totalPages = Math.min(10000, Math.ceil(result.total / result.size))
  } while (++page <= totalPages && values.length < 49_990)

  setHeader(event, 'Content-Type', 'application/xml; charset=utf-8')
  return '<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n' +
    values.map(({ path, updated }) => `<url><loc>${escape(new URL(path, config.public.siteUrl).href)}</loc>${updated ? `<lastmod>${escape(updated)}</lastmod>` : ''}</url>`).join('\n') +
    '\n</urlset>'
})
