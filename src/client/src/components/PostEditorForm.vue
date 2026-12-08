<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { apiFetch, ApiError, jsonRequest } from '../lib/api'
import { parseVideoEmbed } from '../lib/videoEmbed'
import type { PostDetail, PostKind, PostStatus, TagSummary, UpsertPostInput } from '../types/posts'
import MarkdownContent from './MarkdownContent.vue'

const props = defineProps<{
  initialPost?: PostDetail
}>()

const router = useRouter()
const kind = ref<PostKind>(props.initialPost?.kind ?? 'Article')
const title = ref(props.initialPost?.title ?? '')
const summary = ref(props.initialPost?.summary ?? '')
const bodyMarkdown = ref(props.initialPost?.bodyMarkdown ?? '')
const embedUrl = ref(props.initialPost?.embedUrl ?? '')
const coverImageUrl = ref(props.initialPost?.coverImageUrl ?? '')
const tagsText = ref((props.initialPost?.tags ?? []).map(tag => tag.name).join(', '))
const status = ref<PostStatus>(props.initialPost?.status ?? 'Draft')
const isSubmitting = ref(false)
const errorMessage = ref('')

const tagSuggestions = ref<TagSummary[]>([])
const tagFragment = computed(() => tagsText.value.split(',').pop()?.trim() ?? '')
let suggestionTimer: number | undefined

watch(tagFragment, fragment => {
  globalThis.clearTimeout(suggestionTimer)
  if (fragment.length === 0) {
    tagSuggestions.value = []
    return
  }

  suggestionTimer = globalThis.setTimeout(async () => {
    try {
      tagSuggestions.value = await apiFetch<TagSummary[]>(`/api/tags?q=${encodeURIComponent(fragment)}&take=8`)
    } catch {
      tagSuggestions.value = []
    }
  }, 200)
})

function applyTagSuggestion(tag: TagSummary): void {
  const segments = tagsText.value.split(',')
  segments[segments.length - 1] = ` ${tag.name}`
  tagsText.value = segments.join(',').replace(/^ /, '') + ', '
  tagSuggestions.value = []
}

const isEditing = computed(() => Boolean(props.initialPost))
const embedInfo = computed(() => kind.value === 'Vlog' && embedUrl.value ? parseVideoEmbed(embedUrl.value) : null)
const embedInputInvalid = computed(() => kind.value === 'Vlog' && embedUrl.value.trim().length > 0 && !embedInfo.value)

async function submit(): Promise<void> {
  errorMessage.value = ''

  if (kind.value !== 'Note' && !title.value.trim()) {
    errorMessage.value = kind.value === 'Vlog' ? 'Vlog 需要標題。' : '文章需要標題。'
    return
  }

  if (!bodyMarkdown.value.trim()) {
    errorMessage.value = '內容不得為空。'
    return
  }

  if (kind.value === 'Vlog' && !embedInfo.value) {
    errorMessage.value = '請輸入有效的 YouTube 或 Vimeo URL。'
    return
  }

  const payload: UpsertPostInput = {
    kind: kind.value,
    title: title.value.trim() || null,
    summary: summary.value.trim() || null,
    bodyMarkdown: bodyMarkdown.value,
    embedUrl: kind.value === 'Vlog' ? embedUrl.value.trim() : null,
    coverImageUrl: coverImageUrl.value.trim() || null,
    tags: tagsText.value.split(',').map(tag => tag.trim()).filter(Boolean).slice(0, 10),
    status: status.value,
  }

  isSubmitting.value = true
  try {
    const response = await apiFetch<PostDetail>(
      isEditing.value ? `/api/posts/${props.initialPost!.id}` : '/api/posts',
      jsonRequest(isEditing.value ? 'PUT' : 'POST', payload),
    )

    if (response.status === 'Published') {
      await router.push(`/@${response.author.handle}/${response.slug}`)
    } else {
      await router.push(`/posts/${response.id}/edit`)
    }
  } catch (error) {
    errorMessage.value = error instanceof ApiError ? error.message : '儲存失敗，請稍後再試。'
  } finally {
    isSubmitting.value = false
  }
}
</script>

<template>
  <form
    class="form-stack post-editor"
    @submit.prevent="submit"
  >
    <label>
      類型
      <select v-model="kind">
        <option value="Article">文章</option>
        <option value="Vlog">Vlog</option>
        <option value="Note">短文</option>
      </select>
    </label>

    <label>
      標題
      <input
        v-model="title"
        maxlength="160"
        :required="kind !== 'Note'"
        type="text"
      >
    </label>

    <label>
      摘要
      <textarea
        v-model="summary"
        maxlength="500"
        rows="2"
      />
    </label>

    <label v-if="kind === 'Vlog'">
      YouTube / Vimeo URL
      <input
        v-model="embedUrl"
        maxlength="1000"
        required
        type="url"
      >
      <span
        v-if="embedInputInvalid"
        class="form-error"
      >目前只支援 YouTube 或 Vimeo URL。</span>
    </label>

    <div
      v-if="embedInfo"
      class="video-preview"
    >
      <iframe
        :src="embedInfo.embedUrl"
        title="影片預覽"
        allowfullscreen
        referrerpolicy="strict-origin-when-cross-origin"
      />
    </div>

    <label>
      封面圖 URL（選填）
      <input
        v-model="coverImageUrl"
        maxlength="1000"
        type="url"
      >
    </label>

    <label>
      Markdown 內容
      <textarea
        v-model="bodyMarkdown"
        class="markdown-editor"
        maxlength="50000"
        required
        rows="12"
      />
    </label>

    <section class="markdown-preview">
      <h2>預覽</h2>
      <MarkdownContent :source="bodyMarkdown || '還沒有內容。'" />
    </section>

    <label>
      標籤（以逗號分隔，最多 10 個）
      <input
        v-model="tagsText"
        type="text"
        autocomplete="off"
      >
    </label>
    <ul
      v-if="tagSuggestions.length > 0"
      class="tag-suggestions"
    >
      <li
        v-for="tag in tagSuggestions"
        :key="tag.slug"
      >
        <button
          type="button"
          @click="applyTagSuggestion(tag)"
        >
          #{{ tag.name }} <small>{{ tag.postCount }} 篇內容</small>
        </button>
      </li>
    </ul>

    <label>
      狀態
      <select v-model="status">
        <option value="Draft">草稿</option>
        <option value="Published">發佈</option>
        <option value="Archived">封存</option>
      </select>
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
      {{ isSubmitting ? '儲存中…' : isEditing ? '儲存變更' : '建立內容' }}
    </button>
  </form>
</template>
