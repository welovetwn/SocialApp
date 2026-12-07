export interface VideoEmbedInfo {
  provider: 'YouTube' | 'Vimeo'
  embedUrl: string
  embedId: string
}

export function parseVideoEmbed(input: string): VideoEmbedInfo | null {
  let url: URL
  try {
    url = new URL(input.trim())
  } catch {
    return null
  }

  if (url.protocol !== 'https:' && url.protocol !== 'http:') return null
  const host = url.hostname.toLowerCase()

  if (host === 'youtu.be') {
    return createYouTubeEmbed(url.pathname.split('/').filter(Boolean)[0])
  }

  if (['youtube.com', 'www.youtube.com', 'm.youtube.com'].includes(host)) {
    if (url.pathname === '/watch') return createYouTubeEmbed(url.searchParams.get('v'))
    const segments = url.pathname.split('/').filter(Boolean)
    if (segments.length >= 2 && ['embed', 'shorts', 'live'].includes(segments[0])) {
      return createYouTubeEmbed(segments[1])
    }
  }

  if (host === 'vimeo.com' || host === 'www.vimeo.com') {
    return createVimeoEmbed(url.pathname.split('/').filter(Boolean)[0])
  }

  if (host === 'player.vimeo.com') {
    const segments = url.pathname.split('/').filter(Boolean)
    if (segments[0] === 'video') return createVimeoEmbed(segments[1])
  }

  return null
}

function createYouTubeEmbed(id: string | null | undefined): VideoEmbedInfo | null {
  if (!id || !/^[A-Za-z0-9_-]{6,20}$/.test(id)) return null
  return {
    provider: 'YouTube',
    embedUrl: `https://www.youtube.com/embed/${id}`,
    embedId: id,
  }
}

function createVimeoEmbed(id: string | null | undefined): VideoEmbedInfo | null {
  if (!id || !/^[0-9]{5,20}$/.test(id)) return null
  return {
    provider: 'Vimeo',
    embedUrl: `https://player.vimeo.com/video/${id}`,
    embedId: id,
  }
}
