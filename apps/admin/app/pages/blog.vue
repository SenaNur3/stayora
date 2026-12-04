<script setup lang="ts">
import { date, type BlogAdminRow, type BlogEditor, type Page } from '@shared/contracts'
import { message, useSession } from '@shared/session'

const { api, toast, warning, working, act } = useManagement()
const config = useRuntimeConfig()
const session = useSession()
const allowed = computed(() => session.user?.role === 'Admin' || session.user?.role === 'SuperAdmin')
const publicLink = (slug: string) => new URL(`/blog/${slug}`, config.public.siteUrl).href
const page = ref(1)
const editor = ref<BlogEditor>()
const publication = ref<BlogAdminRow>()
const { data, status, error, refresh } = useAsyncData('managed-blog', () =>
  allowed.value ? api<Page<BlogAdminRow>>('/admin/blog', { query: { page: page.value } }) : Promise.resolve(null),
{ server: false, watch: [page, allowed] })

function create() {
  warning.value = ''
  editor.value = { id: '', slug: '', title: '', excerpt: '', body: '', seoTitle: '', seoDescription: '', publishedAt: null, updatedAt: '' }
}

async function edit(id: string) {
  await act(async () => { editor.value = await api<BlogEditor>(`/admin/blog/${id}`) })
}

async function save() {
  const post = editor.value
  if (!post) return
  if (await act(async () => {
    await api(post.id ? `/admin/blog/${post.id}` : '/admin/blog', { method: post.id ? 'PUT' : 'POST', body: post })
    page.value = 1
    await refresh()
  }, post.publishedAt ? 'Yayındaki yazı güncellendi.' : 'Taslak kaydedildi.')) editor.value = undefined
}

async function changePublication() {
  const post = publication.value
  if (!post) return
  const published = !post.publishedAt
  if (await act(async () => {
    await api(`/admin/blog/${post.id}/publication`, { method: 'PATCH', query: { published } })
    await refresh()
  }, published ? 'Yazı yayımlandı.' : 'Yazı taslağa alındı.')) publication.value = undefined
}

function makeSlug() {
  if (!editor.value || editor.value.id || editor.value.slug) return
  editor.value.slug = editor.value.title.toLocaleLowerCase('tr-TR').replace(/ı/g, 'i')
    .normalize('NFKD').replace(/\p{M}/gu, '').replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '')
}
</script>

<template>
  <div class="heading">
    <div><h1>Blog yazıları</h1><p>Seyahat rehberlerini, taslakları ve arama sonuçlarında kullanılacak bilgileri yönet.</p></div>
    <button v-if="allowed" type="button" class="button" @click="create">+ Yeni yazı</button>
  </div>
  <p v-if="!allowed" class="notice error">Blog yazılarını yönetmek için Admin veya SuperAdmin hesabıyla giriş yapın.</p>
  <div v-else class="stack">
    <AdminFeedback :warning="editor || publication ? '' : warning" :toast="toast" @dismiss="toast = ''" />
    <div v-if="status === 'pending'" class="skeleton" />
    <p v-else-if="error" class="notice error">{{ message(error) }}</p>
    <p v-else-if="!data?.items.length" class="box muted">Henüz blog yazısı yok.</p>
    <div v-else class="table-scroll"><table>
      <thead><tr><th>Yazı</th><th>Durum</th><th>Son değişiklik</th><th>İşlemler</th></tr></thead>
      <tbody><tr v-for="post in data.items" :key="post.id">
        <td><strong>{{ post.title }}</strong><small>{{ post.slug }}</small></td>
        <td><span class="tag" :class="post.publishedAt ? 'Confirmed' : 'Pending'">{{ post.publishedAt ? 'Yayında' : 'Taslak' }}</span></td>
        <td>{{ date(post.updatedAt) }}</td>
        <td class="actions"><div class="row">
          <button class="quiet small" type="button" :disabled="working" @click="edit(post.id)">Düzenle</button>
          <button :class="post.publishedAt ? 'quiet small' : 'button small'" type="button" @click="warning = ''; publication = post">{{ post.publishedAt ? 'Yayından kaldır' : 'Yayımla' }}</button>
          <a v-if="post.publishedAt" :href="publicLink(post.slug)" class="quiet small" target="_blank" rel="noopener">Yazıyı aç ↗</a>
        </div></td>
      </tr></tbody>
    </table></div>
    <AdminPager :value="data ?? undefined" @change="page = $event" />
  </div>

  <AdminModal v-if="editor" :title="editor.id ? 'Yazıyı düzenle' : 'Yeni blog yazısı'" @close="editor = undefined">
    <form class="form" @submit.prevent="save">
      <label>Başlık<input v-model.trim="editor.title" required maxlength="120" @blur="makeSlug"></label>
      <label>Bağlantı adı<input v-model.trim="editor.slug" :readonly="!!editor.id" required maxlength="120"
        pattern="[a-z0-9]+(-[a-z0-9]+)*" placeholder="ornek-yazi"></label>
      <label>Özet<textarea v-model.trim="editor.excerpt" required maxlength="200" rows="2" /></label>
      <label>Yazı içeriği<textarea v-model.trim="editor.body" required maxlength="20000" rows="9" /></label>
      <p class="muted">Paragraflar arasında boş satır bırak. Ara başlık için satır başında ## kullan.</p>
      <div class="form-grid">
        <label>SEO başlığı ({{ editor.seoTitle.length }}/65)<input v-model.trim="editor.seoTitle" maxlength="65" :placeholder="editor.title || 'Yazı başlığı'"></label>
        <label>SEO açıklaması ({{ editor.seoDescription.length }}/160)<textarea v-model.trim="editor.seoDescription" maxlength="160" rows="2" :placeholder="editor.excerpt.slice(0, 160) || 'Yazı özeti'" /></label>
      </div>
      <p v-if="warning" class="notice error" role="alert">{{ warning }}</p>
      <button class="button" :disabled="working" type="submit">{{ editor.publishedAt ? 'Değişiklikleri kaydet' : 'Taslağı kaydet' }}</button>
    </form>
  </AdminModal>

  <AdminModal v-if="publication" :title="publication.publishedAt ? 'Yayından kaldır' : 'Yazıyı yayımla'" @close="publication = undefined">
    <p v-if="publication.publishedAt">“{{ publication.title }}” taslağa alınacak ve blogdan kaldırılacak.</p>
    <p v-else>“{{ publication.title }}” blog sayfasında ve site haritasında görünecek.</p>
    <p v-if="warning" class="notice error" role="alert">{{ warning }}</p>
    <button class="button" :disabled="working" type="button" @click="changePublication">{{ publication.publishedAt ? 'Yayından kaldır' : 'Yayımla' }}</button>
  </AdminModal>
</template>
