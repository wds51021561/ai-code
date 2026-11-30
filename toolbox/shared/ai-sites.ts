import type { AiSiteConfig } from './types'

export const AI_SITE_PARTITION_PREFIX = 'persist:ai-site-'

/** 新站点的可选主题色 */
export const AI_SITE_COLORS = [
  '#7c9cff',
  '#10a37f',
  '#d97757',
  '#4d6bfe',
  '#00b2ff',
  '#c49bff',
  '#f4bd68',
  '#ff7086'
] as const

/**
 * 内置站点预设。id 会参与持久化分区命名，保持稳定可让删除后恢复默认时仍保留登录态。
 * 默认只启用最常用的 5 个，其余在「管理站点」中按需开启。
 */
export const DEFAULT_AI_SITES: ReadonlyArray<AiSiteConfig> = [
  {
    id: 'chatgpt',
    name: 'ChatGPT',
    url: 'https://chatgpt.com/',
    color: '#10a37f',
    enabled: true
  },
  {
    id: 'claude',
    name: 'Claude',
    url: 'https://claude.ai/',
    color: '#d97757',
    enabled: true
  },
  {
    id: 'deepseek',
    name: 'DeepSeek',
    url: 'https://chat.deepseek.com/',
    color: '#4d6bfe',
    enabled: true
  },
  {
    id: 'kimi',
    name: 'Kimi',
    url: 'https://kimi.moonshot.cn/',
    color: '#7c5cff',
    enabled: true
  },
  {
    id: 'doubao',
    name: '豆包',
    url: 'https://www.doubao.com/chat/',
    color: '#00b2ff',
    enabled: true
  },
  {
    id: 'gemini',
    name: 'Gemini',
    url: 'https://gemini.google.com/app',
    color: '#4285f4',
    enabled: false
  },
  {
    id: 'tongyi',
    name: '通义千问',
    url: 'https://tongyi.aliyun.com/qianwen/',
    color: '#615ced',
    enabled: false
  },
  {
    id: 'yuanbao',
    name: '腾讯元宝',
    url: 'https://yuanbao.tencent.com/chat/',
    color: '#2e7cf6',
    enabled: false
  },
  {
    id: 'zhipu',
    name: '智谱清言',
    url: 'https://chatglm.cn/',
    color: '#3b82f6',
    enabled: false
  },
  {
    id: 'perplexity',
    name: 'Perplexity',
    url: 'https://www.perplexity.ai/',
    color: '#20b8cd',
    enabled: false
  }
]

export function createDefaultAiSites(): AiSiteConfig[] {
  return DEFAULT_AI_SITES.map((site) => ({ ...site }))
}

export function aiSitePartition(siteId: string): string {
  return `${AI_SITE_PARTITION_PREFIX}${siteId}`
}

/** 只接受完整的 https 地址，返回规范化后的 URL；非法时返回 null */
export function normalizeAiSiteUrl(value: string): string | null {
  const trimmed = value.trim()
  if (!trimmed) return null
  try {
    const parsed = new URL(trimmed)
    if (parsed.protocol !== 'https:') return null
    if (!parsed.hostname) return null
    return parsed.toString()
  } catch {
    return null
  }
}

function normalizeSiteId(value: unknown): string {
  if (typeof value !== 'string') return ''
  return value.trim().replace(/[^A-Za-z0-9_-]/g, '_')
}

/**
 * 容错归一化站点列表：过滤非法 URL、重复 id，并补齐名称/颜色。
 * 返回 [] 表示确实没有站点；调用方若要区分「旧数据缺失」应在调用前判断。
 */
export function normalizeAiSites(value: unknown, limit = 50): AiSiteConfig[] {
  if (!Array.isArray(value)) return []
  const seen = new Set<string>()
  const sites: AiSiteConfig[] = []

  for (const item of value) {
    if (sites.length >= limit) break
    if (!item || typeof item !== 'object') continue
    const record = item as Record<string, unknown>
    if (typeof record.url !== 'string') continue

    const url = normalizeAiSiteUrl(record.url)
    if (!url) continue

    const id = normalizeSiteId(record.id)
    if (!id || seen.has(id)) continue

    const fallbackName = new URL(url).hostname
    const name =
      typeof record.name === 'string' && record.name.trim()
        ? record.name.trim()
        : fallbackName
    const color =
      typeof record.color === 'string' && /^#[0-9a-fA-F]{6}$/.test(record.color)
        ? record.color
        : AI_SITE_COLORS[sites.length % AI_SITE_COLORS.length]

    seen.add(id)
    sites.push({
      id,
      name,
      url,
      color,
      enabled: record.enabled !== false
    })
  }

  return sites
}
