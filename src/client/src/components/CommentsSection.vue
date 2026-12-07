<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { apiFetch, ApiError, jsonRequest } from '../lib/api'
import { useAuthStore } from '../stores/auth'
import type { PostComment } from '../types/social'

const props = defineProps<{
  postId: string
}>()

const authStore = useAuthStore()
const comments = ref<PostComment[]>([])
const newComment = ref('')
const replyTarget = ref<PostComment | null>(null)
const replyText = ref('')
const isLoading = ref(true)
const isSubmitting = ref(false)
const errorMessage = ref('')

async function loadComments(): Promise<void> {
  isLoading.value = true
  try {
    comments.value = await apiFetch<PostComment[]>(`/api/posts/${props.postId}/comments`)
  } catch {
    errorMessage.value = '讀取留言失敗。'
  } finally {
    isLoading.value = false
  }
}

async function submit(parentCommentId: string | null): Promise<void> {
  const body = parentCommentId ? replyText.value.trim() : newComment.value.trim()
  if (!body) return
  isSubmitting.value = true
  errorMessage.value = ''
  try {
    await apiFetch(`/api/posts/${props.postId}/comments`, jsonRequest('POST', { body, parentCommentId }))
    if (parentCommentId) {
      replyText.value = ''
      replyTarget.value = null
    } else {
      newComment.value = ''
    }
    await loadComments()
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '留言失敗。'
  } finally {
    isSubmitting.value = false
  }
}

onMounted(loadComments)
</script>

<template>
  <section class="comments-section">
    <h2>留言</h2>
    <form
      v-if="authStore.isAuthenticated"
      class="comment-form"
      @submit.prevent="submit(null)"
    >
      <textarea
        v-model="newComment"
        maxlength="2000"
        rows="3"
        placeholder="寫下你的留言…"
      />
      <button
        class="button button-primary"
        type="submit"
        :disabled="isSubmitting"
      >
        留言
      </button>
    </form>
    <p
      v-else
      class="muted-text"
    >
      <RouterLink to="/login">登入</RouterLink> 後即可留言。
    </p>
    <p
      v-if="errorMessage"
      class="form-error"
      role="alert"
    >
      {{ errorMessage }}
    </p>
    <p
      v-if="isLoading"
      class="muted-text"
    >
      載入留言中…
    </p>
    <p
      v-else-if="comments.length === 0"
      class="muted-text"
    >
      目前還沒有留言。
    </p>
    <div
      v-else
      class="comment-list"
    >
      <article
        v-for="comment in comments"
        :key="comment.id"
        class="comment-item"
      >
        <div class="post-card-meta">
          <RouterLink :to="`/@${comment.author.handle}`">@{{ comment.author.handle }}</RouterLink>
          <time>{{ new Date(comment.createdAt).toLocaleString('zh-TW') }}</time>
        </div>
        <p>{{ comment.body }}</p>
        <button
          v-if="authStore.isAuthenticated"
          class="reply-button"
          type="button"
          @click="replyTarget = replyTarget?.id === comment.id ? null : comment"
        >
          回覆
        </button>
        <form
          v-if="replyTarget?.id === comment.id"
          class="comment-form reply-form"
          @submit.prevent="submit(comment.id)"
        >
          <textarea
            v-model="replyText"
            maxlength="2000"
            rows="2"
            placeholder="回覆這則留言…"
          />
          <button
            class="button button-secondary"
            type="submit"
            :disabled="isSubmitting"
          >
            送出回覆
          </button>
        </form>
        <div
          v-if="comment.replies.length"
          class="reply-list"
        >
          <article
            v-for="reply in comment.replies"
            :key="reply.id"
            class="comment-item reply-item"
          >
            <div class="post-card-meta">
              <RouterLink :to="`/@${reply.author.handle}`">@{{ reply.author.handle }}</RouterLink>
              <time>{{ new Date(reply.createdAt).toLocaleString('zh-TW') }}</time>
            </div>
            <p>{{ reply.body }}</p>
          </article>
        </div>
      </article>
    </div>
  </section>
</template>
