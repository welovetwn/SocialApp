<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import CommentsSection from '../components/CommentsSection.vue'
import MarkdownContent from '../components/MarkdownContent.vue'
import { apiFetch, ApiError, jsonRequest } from '../lib/api'
import { useAuthStore } from '../stores/auth'
import type { PostDetail } from '../types/posts'

const route = useRoute()
const authStore = useAuthStore()
const post = ref<PostDetail | null>(null)
const isLoading = ref(true)
const errorMessage = ref('')
const handle = computed(() => String(route.params.handle ?? ''))
const slug = computed(() => String(route.params.slug ?? ''))
const canEdit = computed(() => Boolean(post.value && authStore.user?.id === post.value.author.userId))
const isLiked = ref(false)
const isLikeSubmitting = ref(false)

async function toggleLike(): Promise<void> {
  if (!post.value || !authStore.isAuthenticated) return
  isLikeSubmitting.value = true
  try {
    const response = await apiFetch<{ liked: boolean; likeCount: number }>(
      `/api/posts/${post.value.id}/like`,
      jsonRequest(isLiked.value ? 'DELETE' : 'POST'),
    )
    isLiked.value = response.liked
    post.value = { ...post.value, likeCount: response.likeCount }
  } finally {
    isLikeSubmitting.value = false
  }
}

async function loadPost(): Promise<void> {
  isLoading.value = true
  errorMessage.value = ''
  try {
    post.value = await apiFetch<PostDetail>(`/api/posts/by-handle/${encodeURIComponent(handle.value)}/${encodeURIComponent(slug.value)}`)
    const likeState = await apiFetch<{ liked: boolean; likeCount: number }>(`/api/posts/${post.value.id}/like-state`)
    isLiked.value = likeState.liked
    post.value = { ...post.value, likeCount: likeState.likeCount }
  } catch (error) {
    post.value = null
    errorMessage.value = error instanceof ApiError && error.status === 404 ? '找不到這篇內容。' : '讀取內容失敗。'
  } finally {
    isLoading.value = false
  }
}

onMounted(loadPost)
watch([handle, slug], loadPost)
</script>

<template>
  <section class="page-card">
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
    <article v-else-if="post">
      <p class="eyebrow">
        {{ post.kind }}
      </p>
      <h1>{{ post.title || '未命名內容' }}</h1>
      <div class="post-card-meta">
        <RouterLink :to="`/@${post.author.handle}`">@{{ post.author.handle }}</RouterLink>
        <time v-if="post.publishedAt">{{ new Date(post.publishedAt).toLocaleString('zh-TW') }}</time>
        <RouterLink
          v-if="canEdit"
          :to="`/posts/${post.id}/edit`"
        >編輯</RouterLink>
      </div>
      <img
        v-if="post.coverImageUrl"
        class="cover-image"
        :src="post.coverImageUrl"
        alt=""
      >
      <div
        v-if="post.kind === 'Vlog' && post.embedUrl"
        class="video-preview"
      >
        <iframe
          :src="post.embedUrl"
          title="影片嵌入"
          allowfullscreen
          referrerpolicy="strict-origin-when-cross-origin"
        />
      </div>
      <div
        v-if="post.tags.length"
        class="tag-list"
      >
        <RouterLink
          v-for="tag in post.tags"
          :key="tag.slug"
          :to="`/tags/${encodeURIComponent(tag.slug)}`"
        >#{{ tag.name }}</RouterLink>
      </div>
      <MarkdownContent :source="post.bodyMarkdown" />
      <div class="post-card-stats">
        <button
          v-if="authStore.isAuthenticated"
          class="button button-secondary"
          type="button"
          :disabled="isLikeSubmitting"
          @click="toggleLike"
        >
          {{ isLiked ? '收回讚' : '按讚' }}
        </button>
        <span>{{ post.likeCount }} 個讚</span>
        <span>{{ post.commentCount }} 則留言</span>
      </div>
      <CommentsSection :post-id="post.id" />
    </article>
  </section>
</template>
