import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { DatabaseSync } from 'node:sqlite'
import { afterEach, describe, expect, it } from 'vitest'
import { createDefaultWorkspace, createEmptyHeaderTemplate, createEmptyRequest, makeId } from '@shared/defaults'
import { UnsupportedSchemaVersionError, WorkspaceStore } from './workspace-db'

const directories: string[] = []
const stores: WorkspaceStore[] = []

function createStore(): WorkspaceStore {
  const directory = mkdtempSync(join(tmpdir(), 'toolbox-db-'))
  directories.push(directory)
  const store = new WorkspaceStore(join(directory, 'toolbox.db'))
  stores.push(store)
  return store
}

afterEach(() => {
  while (stores.length > 0) {
    stores.pop()?.close()
  }
  while (directories.length > 0) {
    const directory = directories.pop()
    if (directory) rmSync(directory, { recursive: true, force: true })
  }
})

describe('WorkspaceStore', () => {
  it('returns null when no workspace has been saved', () => {
    const store = createStore()
    expect(store.load()).toBeNull()
    store.close()
  })

  it('round-trips a complete workspace', () => {
    const store = createStore()
    const workspace = createDefaultWorkspace()

    workspace.draft.params.push({
      id: makeId('kv'),
      enabled: false,
      key: 'page',
      value: '2',
      description: '分页'
    })
    workspace.globalVariables.push({
      id: makeId('var'),
      enabled: true,
      key: 'globalToken',
      value: 'secret',
      secret: true,
      service: false
    })
    const headerTemplate = createEmptyHeaderTemplate('通用请求头')
    headerTemplate.headers = [
      {
        id: makeId('kv'),
        enabled: true,
        key: 'X-Tenant',
        value: '{{tenantId}}'
      }
    ]
    workspace.headerTemplates.push(headerTemplate)
    workspace.draft.headerTemplateIds = [headerTemplate.id]
    const folder = {
      id: makeId('folder'),
      name: '用户中心',
      parentId: null,
      createdAt: 1_700_000_000_000
    }
    const childFolder = {
      id: makeId('folder'),
      name: '账号',
      parentId: folder.id,
      createdAt: 1_700_000_000_001
    }
    workspace.folders.push(folder, childFolder)
    workspace.saved.push({
      id: makeId('saved'),
      name: '示例请求',
      folderId: childFolder.id,
      updatedAt: 1_700_000_000_000,
      request: createEmptyRequest({ url: 'https://example.com/saved' }),
      examples: [
        {
          id: makeId('example'),
          name: '正常响应',
          request: createEmptyRequest({ method: 'POST', url: 'https://example.com/example' }),
          createdAt: 1_700_000_000_002,
          updatedAt: 1_700_000_000_003
        }
      ]
    })
    workspace.history.push({
      id: makeId('history'),
      at: 1_700_000_000_001,
      status: 201,
      duration: 12.5,
      error: undefined,
      request: createEmptyRequest({ method: 'POST', url: 'https://example.com/history' })
    })

    store.save(workspace)
    expect(store.load()).toEqual(workspace)
    store.close()
  })

  it('replaces the previous snapshot on every save', () => {
    const store = createStore()
    const workspace = createDefaultWorkspace()

    store.save(workspace)

    const next = createDefaultWorkspace()
    next.theme = 'light'
    next.environments = []
    next.activeEnvId = null
    next.history = []
    next.folders = []
    next.saved = []
    store.save(next)

    const loaded = store.load()
    expect(loaded?.theme).toBe('light')
    expect(loaded?.environments).toEqual([])
    expect(loaded?.activeEnvId).toBeNull()
    expect(loaded?.history).toEqual([])
    expect(loaded?.folders).toEqual([])
    expect(loaded?.saved).toEqual([])
    store.close()
  })

  it('rejects a database created by a newer schema version', () => {
    const directory = mkdtempSync(join(tmpdir(), 'toolbox-db-'))
    directories.push(directory)
    const file = join(directory, 'toolbox.db')

    const db = new DatabaseSync(file)
    db.exec('PRAGMA user_version = 99')
    db.close()

    expect(() => new WorkspaceStore(file)).toThrow(UnsupportedSchemaVersionError)
  })

  it('migrates an old database by adding request prefixes and header templates', () => {
    const directory = mkdtempSync(join(tmpdir(), 'toolbox-db-'))
    directories.push(directory)
    const file = join(directory, 'toolbox.db')

    const db = new DatabaseSync(file)
    db.exec('CREATE TABLE requests (id TEXT PRIMARY KEY, url TEXT NOT NULL)')
    db.exec('CREATE TABLE variables (id TEXT PRIMARY KEY)')
    db.exec('PRAGMA user_version = 1')
    db.close()

    const store = new WorkspaceStore(file)
    stores.push(store)

    const check = new DatabaseSync(file)
    const columns = check.prepare('PRAGMA table_info(requests)').all()
    expect(columns.some((column) => column.name === 'url_prefix')).toBe(true)
    expect(columns.some((column) => column.name === 'header_template_ids')).toBe(true)
    const variableColumns = check.prepare('PRAGMA table_info(variables)').all()
    expect(variableColumns.some((column) => column.name === 'is_service')).toBe(true)
    const tables = check
      .prepare("SELECT name FROM sqlite_master WHERE type = 'table'")
      .all()
      .map((table) => String(table.name))
    expect(tables).toContain('header_templates')
    expect(tables).toContain('header_template_items')
    expect(tables).toContain('saved_folders')
    expect(tables).toContain('request_examples')
    const savedColumns = check.prepare('PRAGMA table_info(saved_requests)').all()
    expect(savedColumns.some((column) => column.name === 'folder_id')).toBe(true)
    const settingsColumns = check.prepare('PRAGMA table_info(workspace_settings)').all()
    expect(settingsColumns.some((column) => column.name === 'ai_sites_json')).toBe(true)
    expect(Number(check.prepare('PRAGMA user_version').get()?.user_version)).toBe(6)
    check.close()
  })

  it('round-trips AI site settings', () => {
    const store = createStore()
    const workspace = createDefaultWorkspace()
    workspace.aiSites = [
      {
        id: 'chatgpt',
        name: 'ChatGPT',
        url: 'https://chatgpt.com/',
        color: '#10a37f',
        enabled: false
      },
      {
        id: 'custom_ai',
        name: '自定义站点',
        url: 'https://ai.example.com/chat',
        color: '#7c9cff',
        enabled: true
      }
    ]

    store.save(workspace)
    expect(store.load()?.aiSites).toEqual(workspace.aiSites)
    store.close()
  })

  it('persists data across store instances', () => {
    const directory = mkdtempSync(join(tmpdir(), 'toolbox-db-'))
    directories.push(directory)
    const file = join(directory, 'toolbox.db')

    const first = new WorkspaceStore(file)
    const workspace = createDefaultWorkspace()
    workspace.theme = 'light'
    first.save(workspace)
    first.close()

    const second = new WorkspaceStore(file)
    stores.push(second)
    expect(second.load()?.theme).toBe('light')
    second.close()
  })
})
