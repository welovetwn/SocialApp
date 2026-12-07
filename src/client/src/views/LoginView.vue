<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { apiFetch, ApiError } from '../lib/api'
import { useAuthStore } from '../stores/auth'

interface ExternalProvider {
  name: string
  displayName: string | null
}

const authStore = useAuthStore()
const route = useRoute()
const router = useRouter()
const email = ref('')
const password = ref('')
const rememberMe = ref(true)
const isSubmitting = ref(false)
const errorMessage = ref('')
const externalProviders = ref<ExternalProvider[]>([])

onMounted(async () => {
  try {
    externalProviders.value = await apiFetch<ExternalProvider[]>('/api/auth/external-providers')
  } catch {
    externalProviders.value = []
  }
})

async function submit(): Promise<void> {
  errorMessage.value = ''
  isSubmitting.value = true

  try {
    await authStore.login({
      email: email.value,
      password: password.value,
      rememberMe: rememberMe.value,
    })
    await router.push(getRedirectTarget())
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '登入失敗，請稍後再試。'
  } finally {
    isSubmitting.value = false
  }
}

function getRedirectTarget(): string {
  const redirect = route.query.redirect
  return typeof redirect === 'string' && redirect.startsWith('/') && !redirect.startsWith('//') ? redirect : '/'
}

function externalLoginUrl(provider: ExternalProvider): string {
  return `/api/auth/external/${encodeURIComponent(provider.name)}?returnUrl=${encodeURIComponent(getRedirectTarget())}`
}
</script>

<template>
  <section class="page-card narrow-card">
    <p class="eyebrow">
      Sign in
    </p>
    <h1>登入</h1>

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
          autocomplete="current-password"
          required
          type="password"
        >
      </label>

      <label class="checkbox-label">
        <input
          v-model="rememberMe"
          type="checkbox"
        >
        保持登入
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
        {{ isSubmitting ? '登入中…' : '登入' }}
      </button>
    </form>

    <div
      v-if="externalProviders.length > 0"
      class="external-login-section"
    >
      <p class="muted-text">
        或使用第三方登入
      </p>
      <a
        v-for="provider in externalProviders"
        :key="provider.name"
        class="button button-secondary"
        :href="externalLoginUrl(provider)"
      >使用 {{ provider.displayName || provider.name }} 登入</a>
    </div>

    <p class="muted-text">
      還沒有帳號？
      <RouterLink to="/register">建立帳號</RouterLink>
    </p>
  </section>
</template>
