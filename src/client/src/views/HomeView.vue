<script setup lang="ts">
import CursorFeed from '../components/CursorFeed.vue'
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Latest Feed
    </p>
    <h1>最新動態</h1>
    <CursorFeed
      endpoint="/api/feed/latest"
      empty-text="目前還沒有公開內容。"
    />
  </section>
</template>
