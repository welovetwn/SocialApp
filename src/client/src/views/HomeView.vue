<script setup lang="ts">
import { onMounted, ref } from 'vue'
import CursorFeed from '../components/CursorFeed.vue'
import { apiFetch } from '../lib/api'
import type { TagSummary } from '../types/posts'

const hotTags = ref<TagSummary[]>([])

onMounted(async () => {
  try {
    hotTags.value = await apiFetch<TagSummary[]>('/api/tags?take=8')
  } catch {
    hotTags.value = []
  }
})
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Latest Feed
    </p>
    <h1>最新動態</h1>
    <nav
      v-if="hotTags.length > 0"
      class="hot-tags"
      aria-label="熱門標籤"
    >
      <span class="hot-tags-label">熱門標籤</span>
      <span class="tag-list">
        <RouterLink
          v-for="tag in hotTags"
          :key="tag.slug"
          :to="`/tags/${encodeURIComponent(tag.slug)}`"
        >
          #{{ tag.name }} {{ tag.postCount }}
        </RouterLink>
      </span>
    </nav>
    <CursorFeed
      endpoint="/api/feed/latest"
      empty-text="目前還沒有公開內容。"
    />
  </section>
</template>
