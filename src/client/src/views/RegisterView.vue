<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { ApiError } from '../lib/api'
import { useAuthStore } from '../stores/auth'

const authStore = useAuthStore()
const route = useRoute()
const router = useRouter()
const email = ref('')
const password = ref('')
const handle = ref('')
const displayName = ref('')
const isSubmitting = ref(false)
const errorMessage = ref('')

async function submit(): Promise<void> {
  errorMessage.value = ''
  isSubmitting.value = true

  try {
    await authStore.register({
      email: email.value,
      password: password.value,
      handle: handle.value,
      displayName: displayName.value,
    })
    await router.push(getRedirectTarget())
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '註冊失敗，請稍後再試。'
  } finally {
    isSubmitting.value = false
  }
}

function getRedirectTarget(): string {
  const redirect = route.query.redirect
  return typeof redirect === 'string' && redirect.startsWith('/') && !redirect.startsWith('//') ? redirect : '/'
}
</script>

<template>
  <section class="page-card narrow-card">
    <p class="eyebrow">
      Register
    </p>
    <h1>建立帳號</h1>

    <form
      class="form-stack"
      @submit.prevent="submit"
    >
      <label>
        Email
        <input
          v-model="email"
          autocomplete="email"
          required
          type="email"
        >
      </label>

      <label>
        密碼
        <input
          v-model="password"
          autocomplete="new-password"
          minlength="8"
          required
          type="password"
        >
        <span class="field-help">至少 8 個字元，需包含數字與小寫字母。</span>
      </label>

      <label>
        Handle
        <input
          v-model="handle"
          autocomplete="username"
          maxlength="32"
          minlength="3"
          pattern="[a-z0-9_]+"
          required
          type="text"
        >
        <span class="field-help">3-32 個小寫英數字或底線，會顯示為 @handle。</span>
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

      <p
        v-if="errorMessage"
        class="form-error"
        role="alert"
      >
        {{ errorMessage }}
      </p>

      <button
        class="button button-primary"
        :disabled="isSubmitting"
        type="submit"
      >
        {{ isSubmitting ? '建立中…' : '建立帳號' }}
      </button>
    </form>

    <p class="muted-text">
      已經有帳號？
      <RouterLink to="/login">登入</RouterLink>
    </p>
  </section>
</template>
