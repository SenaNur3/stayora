<script setup lang="ts">
import { facilities } from '@shared/contracts'
const model = defineModel<string[]>({ required: true })
</script>

<template>
  <fieldset><legend>Olanaklar</legend><div class="row"><label v-for="item in facilities" :key="item" style="display:flex"><input v-model="model" type="checkbox" :value="item"> {{ item }}</label></div></fieldset>
</template>
