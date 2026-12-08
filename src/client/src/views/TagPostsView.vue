<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import PostList from '../components/PostList.vue'
import { apiFetch } from '../lib/api'
import type { PostKind, TagSummary } from '../types/posts'

const route = useRoute()
const tagName = ref('')
const tagSlug = computed(() => typeof route.params.slug === 'string' ? route.params.slug : '')
const kind = ref<PostKind | ''>('')
const sort = ref<'latest' | 'popular'>('latest')
const endpoint = computed(() => {
  const params = new URLSearchParams({ tag: tagSlug.value })
  if (kind.value) params.set('kind', kind.value)
  if (sort.value === 'popular') params.set('sort', 'popular')
  return `/api/posts?${params.toString()}`
})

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
    <div class="tag-filter-bar">
      <label>
        類型
        <select v-model="kind">
          <option value="">全部</option>
          <option value="Article">文章</option>
          <option value="Vlog">Vlog</option>
          <option value="Note">短文</option>
        </select>
      </label>
      <label>
        排序
        <select v-model="sort">
          <option value="latest">最新</option>
          <option value="popular">熱門</option>
        </select>
      </label>
    </div>
    <PostList
      :key="`${tagSlug}-${kind}-${sort}`"
      :endpoint="endpoint"
      empty-text="這個標籤目前沒有公開內容。"
      paged
    />
  </section>
</template>
