<script setup lang="ts">
import PostEditorForm from '../components/PostEditorForm.vue'
import PostList from '../components/PostList.vue'
</script>

<template>
  <section class="page-card">
    <p class="eyebrow">
      Create
    </p>
    <h1>發佈內容</h1>
    <PostEditorForm />
  </section>

  <section class="page-card">
    <p class="eyebrow">
      My Posts
    </p>
    <h1>我的內容</h1>
    <PostList
      endpoint="/api/posts/mine"
      empty-text="你還沒有建立內容。"
      show-status
      show-edit
    />
  </section>
</template>
