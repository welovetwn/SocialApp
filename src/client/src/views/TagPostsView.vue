<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import PostList from '../components/PostList.vue'
import { apiFetch } from '../lib/api'
import type { TagSummary } from '../types/posts'

const route = useRoute()
const tagName = ref('')
const tagSlug = computed(() => typeof route.params.slug === 'string' ? route.params.slug : '')
const endpoint = computed(() => `/api/posts?tag=${encodeURIComponent(tagSlug.value)}`)

watch(tagSlug, async slug => {
  tagName.value = ''
  if (!slug) return

  try {
    const tags = await apiFetch<TagSummary[]>('/api/tags')
    tagName.value = tags.find(tag => tag.slug === slug)?.name ?? slug
  } catch {
    tagName.value = slug
  }
}, { immediate: true })
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Hashtag
    </p>
    <h1>#{{ tagName || tagSlug }}</h1>
    <p class="muted-text">
      使用這個標籤的公開內容。
    </p>
    <PostList
      :key="tagSlug"
      :endpoint="endpoint"
      empty-text="這個標籤目前沒有公開內容。"
      paged
    />
  </section>
</template>
