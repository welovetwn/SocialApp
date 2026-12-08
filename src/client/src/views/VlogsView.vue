<script setup lang="ts">
import PostList from '../components/PostList.vue'
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Vlogs
    </p>
    <h1>Vlog</h1>
    <PostList
      kind="Vlog"
      empty-text="目前還沒有公開 Vlog。"
      paged
    />
  </section>
</template>
