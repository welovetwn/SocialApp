<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { apiFetch, ApiError } from '../lib/api'
import type { FeedResponse, PostListItem } from '../types/posts'
import PostCard from './PostCard.vue'

const props = defineProps<{
  endpoint: string
  emptyText: string
}>()

const posts = ref<PostListItem[]>([])
const nextCursor = ref<string | null>(null)
const isLoading = ref(true)
const isLoadingMore = ref(false)
const errorMessage = ref('')

async function load(cursor?: string): Promise<void> {
  if (cursor === undefined) isLoading.value = true
  else isLoadingMore.value = true
  errorMessage.value = ''
  try {
    const suffix = cursor === undefined ? '' : `${props.endpoint.includes('?') ? '&' : '?'}cursor=${encodeURIComponent(cursor)}`
    const response = await apiFetch<FeedResponse>(`${props.endpoint}${suffix}`)
    posts.value = cursor === undefined ? response.items : [...posts.value, ...response.items]
    nextCursor.value = response.nextCursor
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '讀取動態失敗。'
  } finally {
    isLoading.value = false
    isLoadingMore.value = false
  }
}

onMounted(() => load())
</script>

<template>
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
    v-else-if="posts.length === 0"
    class="muted-text"
  >
    {{ emptyText }}
  </p>
  <div
    v-else
    class="post-list"
  >
    <PostCard
      v-for="post in posts"
      :key="post.id"
      :post="post"
    />
    <button
      v-if="nextCursor"
      class="button button-secondary"
      type="button"
      :disabled="isLoadingMore"
      @click="load(nextCursor)"
    >
      {{ isLoadingMore ? '載入中…' : '載入更多' }}
    </button>
  </div>
</template>
