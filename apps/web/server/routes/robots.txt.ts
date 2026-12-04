export default defineEventHandler((event) => {
  setHeader(event, 'Content-Type', 'text/plain; charset=utf-8')
  const sitemap = new URL('/sitemap.xml', useRuntimeConfig(event).public.siteUrl).href
  return `User-agent: *\nDisallow: /account\nDisallow: /booking/\nDisallow: /login\nDisallow: /register\nDisallow: /forgot-password\nDisallow: /reset-password\nSitemap: ${sitemap}\n`
})
