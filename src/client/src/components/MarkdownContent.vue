<script setup lang="ts">
import { computed, ref, watchEffect } from 'vue'
import { renderMarkdown } from '../lib/markdown'

const props = defineProps<{
  source: string
}>()

const contentElement = ref()
const html = computed(() => renderMarkdown(props.source))

watchEffect(() => {
  if (contentElement.value) {
    contentElement.value.innerHTML = html.value
  }
})
</script>

<template>
  <div
    ref="contentElement"
    class="markdown-content"
  />
</template>
