import { expect, test, type Page } from '@playwright/test'

const suffix = `${Date.now().toString(36)}${Math.floor(Math.random() * 1e6).toString(36)}`

function newUser() {
  const unique = `${suffix}${Math.floor(Math.random() * 1e6).toString(36)}`
  return {
    email: `e2e-${unique}@example.com`,
    password: 'Password123',
    handle: `e2e${unique}`.slice(0, 20),
    displayName: `E2E ${unique}`,
  }
}

async function waitForApi(page: Page): Promise<void> {
  for (let attempt = 0; attempt < 60; attempt++) {
    const response = await page.request.get('/api/tags').catch(() => null)
    if (response?.ok()) return
    await new Promise(resolve => setTimeout(resolve, 1000))
  }
  throw new Error('API 未在 60 秒內就緒。')
}

async function registerViaApi(page: Page): Promise<{ handle: string }> {
  await waitForApi(page)
  const user = newUser()
  const response = await page.request.post('/api/auth/register', {
    data: {
      email: user.email,
      password: user.password,
      handle: user.handle,
      displayName: user.displayName,
    },
  })
  expect(response.status()).toBe(201)
  return user
}

test.describe.serial('browser smoke test', () => {
  test('home page shows latest feed', async ({ page }) => {
    await page.goto('/')
    await expect(page.getByRole('heading', { name: '最新動態' })).toBeVisible()
  })

  test('register, create tagged post, browse by tag', async ({ page }) => {
    const user = await registerViaApi(page)
    await page.goto('/')

    await page.goto('/posts/new')
    await page.getByLabel('標題').fill(`E2E 測試文章 ${suffix}`)
    await page.getByLabel('Markdown 內容').fill('**hello** e2e')
    await page.locator('.tag-chip-list input').fill(`e2etag${suffix}`)
    await page.locator('.tag-chip-list input').press('Enter')
    await page.getByLabel('狀態').selectOption('Published')
    await page.getByRole('button', { name: '建立內容' }).click()

    await expect(page).toHaveURL(new RegExp(`/@${user.handle}/`))
    await expect(page.locator('.tag-list a').first()).toContainText(`e2etag${suffix}`)

    await page.goto('/tags')
    await expect(page.getByText(`e2etag${suffix}`)).toBeVisible()
    await page.goto(`/tags/e2etag${suffix}`)
    await expect(page.getByText(`E2E 測試文章 ${suffix}`)).toBeVisible()
  })

  test('like toggle on detail page', async ({ page }) => {
    await registerViaApi(page)
    await page.goto('/')

    const firstCard = page.locator('.post-card').first()
    await expect(firstCard).toBeVisible()
    await firstCard.locator('a.post-card-title').click()

    const likeButton = page.getByRole('button', { name: '按讚' })
    await expect(likeButton).toBeVisible()
    await likeButton.click()
    await expect(page.getByRole('button', { name: '收回讚' })).toBeVisible()
    await page.getByRole('button', { name: '收回讚' }).click()
    await expect(likeButton).toBeVisible()
  })
})
