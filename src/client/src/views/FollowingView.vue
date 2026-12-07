<script setup lang="ts">
import { RouterLink } from 'vue-router'
import CursorFeed from '../components/CursorFeed.vue'
import { useAuthStore } from '../stores/auth'

const authStore = useAuthStore()
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Following
    </p>
    <h1>追蹤中</h1>
    <p
      v-if="!authStore.isAuthenticated"
      class="muted-text"
    >
      你需要登入才能查看追蹤中的內容。<RouterLink to="/login">前往登入</RouterLink>
    </p>
    <CursorFeed
      v-else
      endpoint="/api/feed/following"
      empty-text="你追蹤的作者目前還沒有公開內容。"
    />
  </section>
</template>
