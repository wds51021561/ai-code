import { describe, expect, it } from 'vitest'
import {
  aiSitePartition,
  createDefaultAiSites,
  normalizeAiSiteUrl,
  normalizeAiSites
} from './ai-sites'

describe('normalizeAiSiteUrl', () => {
  it('accepts https URLs and normalizes them', () => {
    expect(normalizeAiSiteUrl(' https://Example.com/chat ')).toBe('https://example.com/chat')
  })

  it('rejects non-https and malformed URLs', () => {
    expect(normalizeAiSiteUrl('http://example.com')).toBeNull()
    expect(normalizeAiSiteUrl('javascript:alert(1)')).toBeNull()
    expect(normalizeAiSiteUrl('')).toBeNull()
    expect(normalizeAiSiteUrl('example.com')).toBeNull()
  })
})

describe('normalizeAiSites', () => {
  it('filters invalid URLs and duplicate ids', () => {
    const sites = normalizeAiSites([
      { id: 'one', name: 'One', url: 'https://one.example/', color: '#112233', enabled: true },
      { id: 'one', name: 'Duplicate', url: 'https://duplicate.example/', color: '#112233', enabled: true },
      { id: 'two', name: 'Two', url: 'http://insecure.example/', color: '#112233', enabled: true },
      { id: 'three', name: 'Three', url: 'https://three.example/', color: 'red', enabled: false }
    ])

    expect(sites).toHaveLength(2)
    expect(sites[0].id).toBe('one')
    expect(sites[1].id).toBe('three')
    expect(sites[1].enabled).toBe(false)
    expect(sites[1].color).toMatch(/^#[0-9a-fA-F]{6}$/)
  })

  it('fills the name from the host and sanitizes ids', () => {
    const sites = normalizeAiSites([
      { id: 'my site:one', name: '  ', url: 'https://chat.example.com/path', color: '#112233' }
    ])

    expect(sites).toHaveLength(1)
    expect(sites[0].id).toBe('my_site_one')
    expect(sites[0].name).toBe('chat.example.com')
    expect(sites[0].enabled).toBe(true)
  })

  it('returns an empty list for a non-array value', () => {
    expect(normalizeAiSites(null)).toEqual([])
    expect(normalizeAiSites({})).toEqual([])
  })
})

describe('default AI sites', () => {
  it('contains the preset list and only enables five sites by default', () => {
    const sites = createDefaultAiSites()
    expect(sites).toHaveLength(10)
    expect(sites.filter((site) => site.enabled)).toHaveLength(5)
  })

  it('returns a fresh copy so callers cannot mutate the presets', () => {
    const first = createDefaultAiSites()
    first[0].name = 'Changed'
    expect(createDefaultAiSites()[0].name).toBe('ChatGPT')
  })
})

describe('aiSitePartition', () => {
  it('uses a stable persistent partition prefix', () => {
    expect(aiSitePartition('chatgpt')).toBe('persist:ai-site-chatgpt')
  })
})
