import { describe, expect, it } from 'vitest'
import { createDefaultWorkspace, createEmptyHeaderTemplate } from './defaults'
import { normalizeWorkspace } from './schema'

describe('normalizeWorkspace', () => {
  it('preserves an explicit no-environment selection', () => {
    const workspace = createDefaultWorkspace()
    workspace.activeEnvId = null
    const normalized = normalizeWorkspace(workspace)
    expect(normalized?.activeEnvId).toBeNull()
  })

  it('repairs plugins and caps history length', () => {
    const workspace = createDefaultWorkspace()
    workspace.draft.plugins = []
    workspace.history = Array.from({ length: 120 }, (_, index) => ({
      id: `history_${index}`,
      at: Date.now(),
      request: workspace.draft
    }))

    const normalized = normalizeWorkspace(workspace)
    expect(normalized).not.toBeNull()
    expect(normalized?.draft.plugins).toHaveLength(2)
    expect(normalized?.history).toHaveLength(100)
  })

  it('preserves the configured plugin execution order', () => {
    const workspace = createDefaultWorkspace()
    workspace.draft.plugins.reverse()
    const normalized = normalizeWorkspace(workspace)
    expect(normalized?.draft.plugins.map((plugin) => plugin.id)).toEqual([
      'aes-256-gcm',
      'hmac-sha256'
    ])
  })

  it('fills a missing request prefix for older workspaces', () => {
    const raw = JSON.parse(JSON.stringify(createDefaultWorkspace())) as {
      draft: Record<string, unknown>
    }
    delete raw.draft.urlPrefix
    const normalized = normalizeWorkspace(raw)
    expect(normalized).not.toBeNull()
    expect(normalized?.draft.urlPrefix).toBe('')
  })

  it('defaults header templates and bindings for older workspaces', () => {
    const raw = JSON.parse(JSON.stringify(createDefaultWorkspace())) as {
      draft: Record<string, unknown>
    } & Record<string, unknown>
    delete raw.headerTemplates
    delete raw.draft.headerTemplateIds

    const normalized = normalizeWorkspace(raw)
    expect(normalized).not.toBeNull()
    expect(normalized?.headerTemplates).toEqual([])
    expect(normalized?.draft.headerTemplateIds).toEqual([])
  })

  it('defaults the service flag for older variables', () => {
    const raw = JSON.parse(JSON.stringify(createDefaultWorkspace())) as {
      environments: Array<{ variables: Array<Record<string, unknown>> }>
    }
    delete raw.environments[0].variables[0].service

    const normalized = normalizeWorkspace(raw)
    expect(normalized).not.toBeNull()
    expect(normalized?.environments[0].variables[0].service).toBe(false)
  })

  it('fills default AI sites for older workspaces', () => {
    const raw = JSON.parse(JSON.stringify(createDefaultWorkspace())) as Record<string, unknown>
    delete raw.aiSites

    const normalized = normalizeWorkspace(raw)
    expect(normalized).not.toBeNull()
    expect(normalized?.aiSites).toHaveLength(10)
    expect(normalized?.aiSites.filter((site) => site.enabled)).toHaveLength(5)
  })

  it('removes invalid and duplicate AI sites', () => {
    const workspace = createDefaultWorkspace()
    workspace.aiSites = [
      {
        id: 'chatgpt',
        name: 'ChatGPT',
        url: 'https://chatgpt.com/',
        color: '#10a37f',
        enabled: true
      },
      {
        id: 'chatgpt',
        name: '重复站点',
        url: 'https://duplicate.example/',
        color: '#10a37f',
        enabled: true
      },
      {
        id: 'insecure',
        name: 'HTTP 站点',
        url: 'http://insecure.example/',
        color: '#10a37f',
        enabled: true
      }
    ]

    const normalized = normalizeWorkspace(workspace)
    expect(normalized?.aiSites).toHaveLength(1)
    expect(normalized?.aiSites[0].id).toBe('chatgpt')
  })

  it('keeps an intentionally empty AI site list', () => {
    const workspace = createDefaultWorkspace()
    workspace.aiSites = []

    expect(normalizeWorkspace(workspace)?.aiSites).toEqual([])
  })

  it('removes duplicate templates and stale template bindings', () => {
    const workspace = createDefaultWorkspace()
    const template = createEmptyHeaderTemplate('通用请求头')
    workspace.headerTemplates = [template, { ...template }]
    workspace.draft.headerTemplateIds = [template.id, 'missing', template.id]

    const normalized = normalizeWorkspace(workspace)
    expect(normalized?.headerTemplates).toHaveLength(1)
    expect(normalized?.draft.headerTemplateIds).toEqual([template.id])
  })

  it('rejects malformed workspaces', () => {
    expect(normalizeWorkspace({ version: 1 })).toBeNull()
    expect(normalizeWorkspace(null)).toBeNull()
  })
})
