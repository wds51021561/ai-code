import { AI_SITE_PARTITION_PREFIX } from '@shared/ai-sites'

const AI_PARTITION_PATTERN = /^persist:ai-site-[A-Za-z0-9_-]+$/

const ALLOWED_AI_PERMISSIONS = new Set(['media', 'fullscreen', 'clipboard-sanitized-write'])

export function isAiSitePartition(value: unknown): value is string {
  return (
    typeof value === 'string' &&
    value.startsWith(AI_SITE_PARTITION_PREFIX) &&
    AI_PARTITION_PATTERN.test(value)
  )
}

export function isHttpUrl(value: unknown): value is string {
  if (typeof value !== 'string') return false
  try {
    const url = new URL(value)
    return url.protocol === 'https:' || url.protocol === 'http:'
  } catch {
    return false
  }
}

export function isHttpsUrl(value: unknown): value is string {
  if (typeof value !== 'string') return false
  try {
    return new URL(value).protocol === 'https:'
  } catch {
    return false
  }
}

export function isAllowedNavigationUrl(value: unknown): boolean {
  return value === 'about:blank' || isHttpsUrl(value)
}

export function isAllowedAiPermission(permission: string): boolean {
  return ALLOWED_AI_PERMISSIONS.has(permission)
}

/** 生成不含 Electron 标识的 Chrome UA，降低站点对嵌入式浏览器的识别概率 */
export function buildChromeUserAgent(
  platform: NodeJS.Platform = process.platform,
  chromeVersion: string = process.versions.chrome ?? ''
): string {
  const os =
    platform === 'win32'
      ? 'Windows NT 10.0; Win64; x64'
      : platform === 'darwin'
        ? 'Macintosh; Intel Mac OS X 10_15_7'
        : 'X11; Linux x86_64'
  return `Mozilla/5.0 (${os}) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/${chromeVersion || '120.0.0.0'} Safari/537.36`
}
