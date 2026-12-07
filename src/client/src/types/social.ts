export interface CommentAuthor {
  userId: string
  handle: string
  displayName: string
  avatarUrl: string | null
}

export interface PostComment {
  id: string
  postId: string
  parentCommentId: string | null
  body: string
  createdAt: string
  author: CommentAuthor
  replies: PostComment[]
}

export interface FollowState {
  handle: string
  isFollowing: boolean
  followerCount: number
  followingCount: number
}
