import { describe, expect, it } from 'vitest'
import { getPostKindLabel } from './postKind'

describe('getPostKindLabel', () => {
  it('returns zh-Hant labels', () => {
    expect(getPostKindLabel('Article')).toBe('文章')
    expect(getPostKindLabel('Vlog')).toBe('Vlog')
    expect(getPostKindLabel('Note')).toBe('短文')
  })
})
