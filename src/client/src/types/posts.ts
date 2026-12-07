export type PostKind = 'Note' | 'Article' | 'Vlog'
export type PostStatus = 'Draft' | 'Published' | 'Archived'

export interface PostAuthor {
  userId: string
  handle: string
  displayName: string
  avatarUrl: string | null
}

export interface PostTag {
  name: string
  slug: string
}

export interface TagSummary {
  name: string
  slug: string
  postCount: number
}

export interface PostListItem {
  id: string
  kind: PostKind
  title: string | null
  slug: string
  summary: string | null
  coverImageUrl: string | null
  embedProvider: string | null
  embedUrl: string | null
  status: PostStatus
  publishedAt: string | null
  createdAt: string
  updatedAt: string
  author: PostAuthor
  tags: PostTag[]
  likeCount: number
  commentCount: number
}

export interface PostDetail extends Omit<PostListItem, never> {
  bodyMarkdown: string
  embedId: string | null
}

export interface UpsertPostInput {
  kind: PostKind
  title: string | null
  summary: string | null
  bodyMarkdown: string
  embedUrl: string | null
  coverImageUrl: string | null
  tags: string[]
  status: PostStatus
}

export interface FeedResponse {
  items: PostListItem[]
  nextCursor: number | null
}
