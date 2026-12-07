<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { apiFetch, ApiError } from '../lib/api'
import type { PostKind, PostListItem } from '../types/posts'
import PostCard from './PostCard.vue'

const props = defineProps<{
  kind?: PostKind
  endpoint?: string
  emptyText: string
  showStatus?: boolean
  showEdit?: boolean
}>()

const posts = ref<PostListItem[]>([])
const isLoading = ref(true)
const errorMessage = ref('')

onMounted(async () => {
  try {
    const query = props.kind ? `?kind=${encodeURIComponent(props.kind)}` : ''
    posts.value = await apiFetch<PostListItem[]>(props.endpoint ?? `/api/posts${query}`)
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '讀取內容失敗。'
  } finally {
    isLoading.value = false
  }
})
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
  </div>
</template>
