import { fileURLToPath } from 'node:url'
import tailwindcss from '@tailwindcss/vite'

export default defineNuxtConfig({
  compatibilityDate: '2025-11-01',
  modules: ['@pinia/nuxt'],
  alias: { '@shared': fileURLToPath(new URL('../../shared', import.meta.url)) },
  css: ['~/assets/main.css'],
  vite: { plugins: [tailwindcss()], ssr: { noExternal: ["unctx"] } },
  runtimeConfig: {
    internalApiBase: 'http://localhost:8080/api/v1',
    public: { apiBase: 'http://localhost:8080/api/v1', siteUrl: 'http://localhost:3000' },
  },
  app: { head: { htmlAttrs: { lang: 'tr' }, meta: [{ name: 'referrer', content: 'no-referrer' }] } },
  devServer: { port: 3000 },
})
