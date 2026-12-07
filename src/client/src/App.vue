<script setup lang="ts">
import { RouterLink, RouterView, useRouter } from 'vue-router'
import { useAuthStore } from './stores/auth'

const authStore = useAuthStore()
const router = useRouter()

async function signOut(): Promise<void> {
  await authStore.logout()
  await router.push('/')
}
</script>

<template>
  <div class="app-shell">
    <header class="site-header">
      <RouterLink
        class="brand"
        to="/"
      >SocialApp</RouterLink>
      <nav
        class="main-nav"
        aria-label="主要導覽"
      >
        <RouterLink to="/">動態</RouterLink>
        <RouterLink to="/articles">文章</RouterLink>
        <RouterLink to="/vlogs">Vlog</RouterLink>
        <RouterLink to="/tags">標籤</RouterLink>
        <RouterLink to="/following">追蹤中</RouterLink>
      </nav>
      <div class="header-actions">
        <template v-if="authStore.isAuthenticated">
          <RouterLink
            class="button button-primary"
            to="/posts/new"
          >發佈內容</RouterLink>
          <RouterLink
            class="profile-link"
            :to="`/@${authStore.user?.handle}`"
          >@{{ authStore.user?.handle }}</RouterLink>
          <RouterLink
            class="button button-secondary"
            to="/settings/profile"
          >設定</RouterLink>
          <button
            class="button button-secondary"
            type="button"
            @click="signOut"
          >
            登出
          </button>
        </template>
        <template v-else>
          <RouterLink
            class="button button-secondary"
            to="/login"
          >登入</RouterLink>
          <RouterLink
            class="button button-primary"
            to="/register"
          >註冊</RouterLink>
        </template>
      </div>
    </header>

    <main class="site-main">
      <RouterView />
    </main>
  </div>
</template>
