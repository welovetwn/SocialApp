<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import PostEditorForm from '../components/PostEditorForm.vue'
import { apiFetch, ApiError } from '../lib/api'
import type { PostDetail } from '../types/posts'

const route = useRoute()
const post = ref<PostDetail | null>(null)
const isLoading = ref(true)
const errorMessage = ref('')

onMounted(async () => {
  try {
    post.value = await apiFetch<PostDetail>(`/api/posts/${route.params.id}`)
  } catch (error) {
    errorMessage.value = error instanceof ApiError && error.status === 404 ? '找不到這篇內容。' : '讀取內容失敗。'
  } finally {
    isLoading.value = false
  }
})
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Edit
    </p>
    <h1>編輯內容</h1>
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
    <PostEditorForm
      v-else-if="post"
      :key="post.id"
      :initial-post="post"
    />
  </section>
</template>
