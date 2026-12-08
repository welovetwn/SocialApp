<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import PostList from '../components/PostList.vue'
import { apiFetch, ApiError, jsonRequest } from '../lib/api'
import { useAuthStore } from '../stores/auth'
import type { FollowState } from '../types/social'

interface PublicProfile {
  userId: string
  handle: string
  displayName: string
  bio: string | null
  avatarUrl: string | null
  followerCount: number
  followingCount: number
  postCount: number
}

const route = useRoute()
const authStore = useAuthStore()
const profile = ref<PublicProfile | null>(null)
const followState = ref<FollowState | null>(null)
const isFollowSubmitting = ref(false)
const isLoading = ref(true)
const errorMessage = ref('')
const handle = computed(() => String(route.params.handle ?? ''))

async function loadProfile(): Promise<void> {
  isLoading.value = true
  errorMessage.value = ''

  try {
    profile.value = await apiFetch<PublicProfile>(`/api/profiles/${encodeURIComponent(handle.value)}`)
    followState.value = await apiFetch<FollowState>(`/api/users/${encodeURIComponent(handle.value)}/follow-state`)
  } catch (error) {
    profile.value = null
    errorMessage.value = error instanceof ApiError && error.status === 404
      ? '找不到這個使用者。'
      : '讀取個人資料失敗。'
  } finally {
    isLoading.value = false
  }
}

onMounted(loadProfile)
watch(handle, loadProfile)

const canFollow = computed(() =>
  authStore.isAuthenticated && profile.value && authStore.user?.id !== profile.value.userId,
)

async function toggleFollow(): Promise<void> {
  if (!followState.value) return
  isFollowSubmitting.value = true
  try {
    followState.value = await apiFetch<FollowState>(
      `/api/users/${encodeURIComponent(handle.value)}/follow`,
      jsonRequest(followState.value.isFollowing ? 'DELETE' : 'POST'),
    )
    if (profile.value) {
      profile.value = {
        ...profile.value,
        followerCount: followState.value.followerCount,
        followingCount: followState.value.followingCount,
      }
    }
  } finally {
    isFollowSubmitting.value = false
  }
}
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Profile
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
    <template v-else-if="profile">
      <div class="profile-header">
        <img
          v-if="profile.avatarUrl"
          class="avatar-image"
          :src="profile.avatarUrl"
          :alt="`${profile.displayName} 的 avatar`"
        >
        <div>
          <h1>{{ profile.displayName }}</h1>
          <p class="muted-text">
            @{{ profile.handle }}
          </p>
        </div>
      </div>
      <p v-if="profile.bio">
        {{ profile.bio }}
      </p>
      <dl class="profile-stats">
        <div>
          <dt>內容</dt>
          <dd>{{ profile.postCount }}</dd>
        </div>
        <div>
          <dt>追蹤者</dt>
          <dd>{{ profile.followerCount }}</dd>
        </div>
        <div>
          <dt>追蹤中</dt>
          <dd>{{ profile.followingCount }}</dd>
        </div>
      </dl>
      <button
        v-if="canFollow"
        class="button button-primary follow-button"
        type="button"
        :disabled="isFollowSubmitting"
        @click="toggleFollow"
      >
        {{ followState?.isFollowing ? '取消追蹤' : '追蹤' }}
      </button>
      <h2 class="profile-posts-heading">
        內容
      </h2>
      <PostList
        :endpoint="`/api/posts?author=${encodeURIComponent(handle)}`"
        empty-text="這個使用者目前沒有公開內容。"
        paged
      />
    </template>
  </section>
</template>
