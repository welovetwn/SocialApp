<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { apiFetch, ApiError } from '../lib/api'
import type { TagSummary } from '../types/posts'

const tags = ref<TagSummary[]>([])
const isLoading = ref(true)
const errorMessage = ref('')

onMounted(async () => {
  try {
    tags.value = await apiFetch<TagSummary[]>('/api/tags')
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '讀取標籤失敗。'
  } finally {
    isLoading.value = false
  }
})
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Hashtags
    </p>
    <h1>標籤分類</h1>
    <p class="muted-text">
      依 hashtag 瀏覽已發佈的內容。
    </p>

    <p
      v-if="isLoading"
      class="muted-text"
    >
      載入中…
    </p>
    <p
      v-else-if="errorMessage"
      class="form-error"
      role="alert"
    >
      {{ errorMessage }}
    </p>
    <p
      v-else-if="tags.length === 0"
      class="muted-text"
    >
      目前還沒有已使用的標籤。
    </p>
    <div
      v-else
      class="tag-cloud"
    >
      <RouterLink
        v-for="tag in tags"
        :key="tag.slug"
        class="tag-cloud-item"
        :to="`/tags/${encodeURIComponent(tag.slug)}`"
      >
        <span>#{{ tag.name }}</span>
        <small>{{ tag.postCount }} 篇內容</small>
      </RouterLink>
    </div>
  </section>
</template>
