<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { apiFetch, ApiError } from '../lib/api'
import type { FeedResponse, PostKind, PostListItem } from '../types/posts'
import PostCard from './PostCard.vue'

const props = defineProps<{
  kind?: PostKind
  endpoint?: string
  emptyText: string
  showStatus?: boolean
  showEdit?: boolean
  paged?: boolean
}>()

const posts = ref<PostListItem[]>([])
const nextCursor = ref<string | null>(null)
const isLoading = ref(true)
const isLoadingMore = ref(false)
const errorMessage = ref('')

function buildEndpoint(cursor?: string): string {
  const base = props.endpoint ?? `/api/posts${props.kind ? `?kind=${encodeURIComponent(props.kind)}` : ''}`
  if (cursor === undefined) return base
  return `${base}${base.includes('?') ? '&' : '?'}cursor=${encodeURIComponent(cursor)}`
}

async function load(cursor?: string): Promise<void> {
  if (cursor === undefined) isLoading.value = true
  else isLoadingMore.value = true
  errorMessage.value = ''
  try {
    if (props.paged) {
      const response = await apiFetch<FeedResponse>(buildEndpoint(cursor))
      posts.value = cursor === undefined ? response.items : [...posts.value, ...response.items]
      nextCursor.value = response.nextCursor
    } else {
      posts.value = await apiFetch<PostListItem[]>(buildEndpoint())
    }
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '讀取內容失敗。'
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
      :show-status="showStatus"
      :show-edit="showEdit"
    />
    <button
      v-if="paged && nextCursor"
      class="button button-secondary"
      type="button"
      :disabled="isLoadingMore"
      @click="load(nextCursor ?? undefined)"
    >
      {{ isLoadingMore ? '載入中…' : '載入更多' }}
    </button>
  </div>
</template>
