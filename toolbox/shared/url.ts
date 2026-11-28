const absoluteUrlPattern = /^[a-z][a-z\d+.-]*:\/\//i

export function isAbsoluteUrl(value: string): boolean {
  return absoluteUrlPattern.test(value.trim())
}

/**
 * Joins a request prefix (base URL) with the path typed in the URL field.
 * Absolute URLs always win so a prefix can be kept while temporarily
 * requesting another host.
 */
export function joinUrlPrefix(prefix: string, path: string): string {
  const base = prefix.trim().replace(/\/+$/, '')
  const target = path.trim()
  if (!base) return target
  if (!target) return base
  if (isAbsoluteUrl(target)) return target
  if (target.startsWith('/') || target.startsWith('?') || target.startsWith('#')) {
    return `${base}${target}`
  }
  return `${base}/${target}`
}
