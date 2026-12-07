import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { apiFetch, ApiError, jsonRequest } from '../lib/api'

export interface CurrentUser {
  id: string
  email: string
  handle: string
  displayName: string
  bio: string | null
  avatarUrl: string | null
}

export interface RegisterInput {
  email: string
  password: string
  handle: string
  displayName: string
}

export interface LoginInput {
  email: string
  password: string
  rememberMe: boolean
}

export const useAuthStore = defineStore('auth', () => {
  const user = ref<CurrentUser | null>(null)
  const isReady = ref(false)
  const isAuthenticated = computed(() => user.value !== null)

  async function refresh(): Promise<void> {
    try {
      user.value = await apiFetch<CurrentUser>('/api/auth/me')
    } catch (error) {
      if (error instanceof ApiError && (error.status === 401 || error.status === 403)) {
        user.value = null
      } else {
        user.value = null
      }
    } finally {
      isReady.value = true
    }
  }

  async function register(input: RegisterInput): Promise<void> {
    user.value = await apiFetch<CurrentUser>('/api/auth/register', jsonRequest('POST', input))
  }

  async function login(input: LoginInput): Promise<void> {
    user.value = await apiFetch<CurrentUser>('/api/auth/login', jsonRequest('POST', input))
  }

  async function logout(): Promise<void> {
    try {
      await apiFetch<void>('/api/auth/logout', jsonRequest('POST'))
    } finally {
      user.value = null
    }
  }

  function updateProfileFields(fields: {
    handle: string
    displayName: string
    bio: string | null
    avatarUrl: string | null
  }): void {
    if (!user.value) return
    user.value = { ...user.value, ...fields }
  }

  return {
    user,
    isReady,
    isAuthenticated,
    refresh,
    register,
    login,
    logout,
    updateProfileFields,
  }
})
