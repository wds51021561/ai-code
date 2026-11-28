import { describe, expect, it } from 'vitest'
import { createDefaultWorkspace, createEmptyVariable } from './defaults'
import { collectServiceKeys } from './variables'

describe('collectServiceKeys', () => {
  it('collects only enabled service variables and dedupes across environments', () => {
    const workspace = createDefaultWorkspace()
    workspace.environments[0].variables[1].service = true
    workspace.environments[0].variables[2].service = true

    workspace.globalVariables.push(
      { ...createEmptyVariable(), key: 'baseUrl', service: true },
      { ...createEmptyVariable(), key: 'globalUrl', service: true },
      { ...createEmptyVariable(), key: 'token', service: false },
      { ...createEmptyVariable(), key: 'disabledUrl', service: true, enabled: false }
    )

    expect(collectServiceKeys(workspace)).toEqual([
      'baseUrl',
      'apiToken',
      'signSecret',
      'globalUrl'
    ])
  })

  it('trims variable names and ignores names that become empty', () => {
    const workspace = createDefaultWorkspace()
    workspace.environments[0].variables = [
      { ...createEmptyVariable(), key: '  baseUrl  ', service: true },
      { ...createEmptyVariable(), key: '   ', service: true }
    ]

    expect(collectServiceKeys(workspace)).toEqual(['baseUrl'])
  })
})
