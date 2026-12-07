<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { PostListItem } from '../types/posts'

const props = defineProps<{
  post: PostListItem
  showStatus?: boolean
  showEdit?: boolean
}>()

const detailPath = computed(() => `/@${props.post.author.handle}/${props.post.slug}`)
const kindLabel = computed(() => ({ Note: '短文', Article: '文章', Vlog: 'Vlog' })[props.post.kind])
</script>

<template>
  <article class="post-card">
    <div class="post-card-meta">
      <RouterLink :to="`/@${post.author.handle}`">@{{ post.author.handle }}</RouterLink>
      <span>{{ kindLabel }}</span>
      <span v-if="showStatus">{{ post.status }}</span>
      <time v-if="post.publishedAt">{{ new Date(post.publishedAt).toLocaleString('zh-TW') }}</time>
    </div>
    <RouterLink
      class="post-card-title"
      :to="detailPath"
    >
      {{ post.title || post.summary || '未命名內容' }}
    </RouterLink>
    <p v-if="post.summary">
      {{ post.summary }}
    </p>
    <div
      v-if="post.tags.length"
      class="tag-list"
    >
      <RouterLink
        v-for="tag in post.tags"
        :key="tag.slug"
        :to="`/tags/${encodeURIComponent(tag.slug)}`"
      >#{{ tag.name }}</RouterLink>
    </div>
    <div class="post-card-stats">
      <span>{{ post.likeCount }} 個讚</span>
      <span>{{ post.commentCount }} 則留言</span>
      <RouterLink
        v-if="showEdit"
        :to="`/posts/${post.id}/edit`"
      >編輯</RouterLink>
    </div>
  </article>
</template>
