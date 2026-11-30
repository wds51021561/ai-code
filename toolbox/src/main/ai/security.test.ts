import { describe, expect, it } from 'vitest'
import {
  buildChromeUserAgent,
  isAiSitePartition,
  isAllowedAiPermission,
  isAllowedNavigationUrl,
  isHttpUrl,
  isHttpsUrl
} from './security'

describe('AI session security helpers', () => {
  it('accepts only managed persistent partitions', () => {
    expect(isAiSitePartition('persist:ai-site-chatgpt')).toBe(true)
    expect(isAiSitePartition('persist:ai-site-ai_1234-abcd')).toBe(true)
    expect(isAiSitePartition('persist:default')).toBe(false)
    expect(isAiSitePartition('persist:ai-site-../../evil')).toBe(false)
    expect(isAiSitePartition('')).toBe(false)
  })

  it('validates web URLs by protocol', () => {
    expect(isHttpUrl('https://example.com/')).toBe(true)
    expect(isHttpUrl('http://example.com/')).toBe(true)
    expect(isHttpUrl('file:///C:/secret.txt')).toBe(false)
    expect(isHttpUrl('javascript:alert(1)')).toBe(false)
    expect(isHttpsUrl('https://example.com/')).toBe(true)
    expect(isHttpsUrl('http://example.com/')).toBe(false)
    expect(isAllowedNavigationUrl('about:blank')).toBe(true)
    expect(isAllowedNavigationUrl('https://example.com/')).toBe(true)
    expect(isAllowedNavigationUrl('http://example.com/')).toBe(false)
    expect(isAllowedNavigationUrl('mailto:test@example.com')).toBe(false)
  })

  it('grants only the permissions needed by chat pages', () => {
    expect(isAllowedAiPermission('media')).toBe(true)
    expect(isAllowedAiPermission('fullscreen')).toBe(true)
    expect(isAllowedAiPermission('clipboard-sanitized-write')).toBe(true)
    expect(isAllowedAiPermission('clipboard-read')).toBe(false)
    expect(isAllowedAiPermission('geolocation')).toBe(false)
  })

  it('builds a Chrome user agent without Electron tokens', () => {
    const ua = buildChromeUserAgent('win32', '131.0.0.0')
    expect(ua).toBe(
      'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36'
    )
    expect(ua).not.toContain('Electron')
    expect(buildChromeUserAgent('darwin', '131.0.0.0')).toContain('Macintosh')
    expect(buildChromeUserAgent('linux', '131.0.0.0')).toContain('X11; Linux x86_64')
  })
})
