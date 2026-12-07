<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { apiFetch, ApiError, jsonRequest } from '../lib/api'
import { useAuthStore } from '../stores/auth'

interface ProfileResponse {
  handle: string
  displayName: string
  bio: string | null
  avatarUrl: string | null
}

const authStore = useAuthStore()
const handle = ref(authStore.user?.handle ?? '')
const displayName = ref(authStore.user?.displayName ?? '')
const bio = ref(authStore.user?.bio ?? '')
const avatarUrl = ref(authStore.user?.avatarUrl ?? '')
const isSubmitting = ref(false)
const errorMessage = ref('')
const successMessage = ref('')

async function submit(): Promise<void> {
  errorMessage.value = ''
  successMessage.value = ''
  isSubmitting.value = true

  try {
    const response = await apiFetch<ProfileResponse>(
      '/api/profiles/me',
      jsonRequest('PUT', {
        handle: handle.value,
        displayName: displayName.value,
        bio: bio.value || null,
        avatarUrl: avatarUrl.value || null,
      }),
    )
    authStore.updateProfileFields(response)
    successMessage.value = '個人資料已更新。'
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '更新失敗，請稍後再試。'
  } finally {
    isSubmitting.value = false
  }
}
</script>

<template>
  <section
    v-if="authStore.isAuthenticated"
    class="page-card narrow-card"
  >
    <p class="eyebrow">
      Settings
    </p>
    <h1>個人資料設定</h1>

    <form
      class="form-stack"
      @submit.prevent="submit"
    >
      <label>
        Handle
        <input
          v-model="handle"
          maxlength="32"
          minlength="3"
          pattern="[a-z0-9_]+"
          required
          type="text"
        >
      </label>

      <label>
        顯示名稱
        <input
          v-model="displayName"
          maxlength="80"
          required
          type="text"
        >
      </label>

      <label>
        Bio
        <textarea
          v-model="bio"
          maxlength="500"
          rows="4"
        />
      </label>

      <label>
        Avatar URL
        <input
          v-model="avatarUrl"
          maxlength="1000"
          type="url"
        >
      </label>

      <p
        v-if="errorMessage"
        class="form-error"
        role="alert"
      >
        {{ errorMessage }}
      </p>
      <p
        v-if="successMessage"
        class="form-success"
        role="status"
      >
        {{ successMessage }}
      </p>

      <button
        class="button button-primary"
        :disabled="isSubmitting"
        type="submit"
      >
        {{ isSubmitting ? '儲存中…' : '儲存' }}
      </button>
    </form>
  </section>

  <section
    v-else
    class="page-card narrow-card"
  >
    <p class="eyebrow">
      Settings
    </p>
    <h1>請先登入</h1>
    <p class="muted-text">
      你需要登入才能編輯個人資料。
      <RouterLink to="/login">前往登入</RouterLink>
    </p>
  </section>
</template>
