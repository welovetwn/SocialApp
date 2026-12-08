<script setup lang="ts">
import PostList from '../components/PostList.vue'
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Articles
    </p>
    <h1>文章</h1>
    <PostList
      kind="Article"
      empty-text="目前還沒有公開文章。"
      paged
    />
  </section>
</template>
