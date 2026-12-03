<script setup lang="ts">
const model = defineModel<string[]>({ required: true })
const api = useApi()
const { act, warning, working } = useManagement()
const url = ref('')
function add() {
  if (!url.value || model.value.length >= 12) return
  if (!model.value.includes(url.value)) model.value = [...model.value, url.value]
  url.value = ''
}
async function upload(event: Event) {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file || model.value.length >= 12) return
  await act(async () => {
    const body = new FormData()
    body.append('file', file)
    const result = await api<{ url: string }>('/admin/images', { method: 'POST', body })
    model.value = [...model.value, result.url]
  })
  input.value = ''
}
</script>

<template>
  <fieldset class="stack"><legend>Görseller ({{ model.length }}/12)</legend>
    <label>JPEG, PNG veya WebP yükle<input type="file" accept="image/jpeg,image/png,image/webp" :disabled="working || model.length >= 12" @change="upload"></label>
    <div class="row"><label style="flex:1">Görsel bağlantısı<input v-model.trim="url" type="url" maxlength="1024" placeholder="https://"></label><button type="button" class="quiet" style="align-self:end" :disabled="!url || model.length >= 12" @click="add">Ekle</button></div>
    <p v-if="warning" class="notice error">{{ warning }}</p>
    <div class="image-list"><div v-for="(item, i) in model" :key="item"><img :src="item" :alt="`Görsel ${i + 1}`"><button type="button" class="quiet small" @click="model = model.filter(image => image !== item)">Kaldır</button></div></div>
  </fieldset>
</template>
