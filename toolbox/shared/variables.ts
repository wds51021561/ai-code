import type { Variable, Workspace } from './types'

/**
 * 收集所有环境中可用于请求前缀的服务变量名。
 * 顺序为“环境 → 全局”，同名只保留第一次出现的项；已禁用、未标记为服务或变量名为空的项会被忽略。
 */
export function collectServiceKeys(workspace: Workspace): string[] {
  const keys: string[] = []
  const seen = new Set<string>()

  const append = (variables: Variable[]): void => {
    for (const variable of variables) {
      const key = variable.key.trim()
      if (!variable.enabled || !variable.service || !key || seen.has(key)) continue
      seen.add(key)
      keys.push(key)
    }
  }

  for (const environment of workspace.environments) {
    append(environment.variables)
  }
  append(workspace.globalVariables)

  return keys
}
