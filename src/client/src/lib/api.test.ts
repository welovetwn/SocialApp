import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useAuthStore } from '../stores/auth'
import { apiFetch, jsonRequest } from './api'

describe('apiFetch', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  afterEach(() => {
    vi.unstubAllGlobals()
    vi.restoreAllMocks()
  })

  it('sends same-origin cookies and the anti-csrf header', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)

    await apiFetch('/api/auth/logout', jsonRequest('POST'))

    const [, request] = fetchMock.mock.calls[0] as [string, RequestInit & { headers: Record<string, string> }]
    expect(request.credentials).toBe('same-origin')
    expect(request.headers['X-Requested-With']).toBe('XMLHttpRequest')
  })

  it('stores the authenticated user after login', async () => {
    const user = {
      id: 'user-1',
      email: 'user@example.com',
      handle: 'testuser',
      displayName: '測試使用者',
      bio: null,
      avatarUrl: null,
    }
    const fetchMock = vi.fn().mockResolvedValue(Response.json(user))
    vi.stubGlobal('fetch', fetchMock)

    const authStore = useAuthStore()
    expect(authStore.isAuthenticated).toBe(false)

    await authStore.login({ email: user.email, password: 'Password123', rememberMe: true })

    expect(authStore.isAuthenticated).toBe(true)
    expect(authStore.user?.displayName).toBe('測試使用者')
  })
})
