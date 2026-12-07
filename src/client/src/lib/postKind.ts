export const postKindLabels = {
  Article: '文章',
  Vlog: 'Vlog',
  Note: '短文',
} as const

export type PostKind = keyof typeof postKindLabels

export function getPostKindLabel(kind: PostKind): string {
  return postKindLabels[kind]
}
