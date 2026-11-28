import { DatabaseSync } from 'node:sqlite'
import type { SQLOutputValue } from 'node:sqlite'
import type {
  AuthType,
  BodyMode,
  Environment,
  HeaderTemplate,
  HistoryEntry,
  HttpMethod,
  KeyValueItem,
  RequestConfig,
  RequestPluginConfig,
  SavedRequest,
  Variable,
  Workspace
} from '@shared/types'

const SCHEMA_VERSION = 4

export class UnsupportedSchemaVersionError extends Error {
  constructor(version: number) {
    super(`不支持的数据库版本：${version}`)
    this.name = 'UnsupportedSchemaVersionError'
  }
}

type Row = Record<string, SQLOutputValue>

const SCHEMA_STATEMENTS = [
  `CREATE TABLE IF NOT EXISTS workspace_settings (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    version INTEGER NOT NULL,
    theme TEXT NOT NULL,
    active_env_id TEXT
  )`,
  `CREATE TABLE IF NOT EXISTS requests (
    id TEXT PRIMARY KEY,
    method TEXT NOT NULL,
    url_prefix TEXT NOT NULL DEFAULT '',
    header_template_ids TEXT NOT NULL DEFAULT '[]',
    url TEXT NOT NULL,
    body_mode TEXT NOT NULL,
    body_raw TEXT NOT NULL,
    auth_type TEXT NOT NULL,
    auth_token TEXT NOT NULL,
    auth_username TEXT NOT NULL,
    auth_password TEXT NOT NULL,
    auth_key TEXT NOT NULL,
    auth_value TEXT NOT NULL,
    auth_add_to TEXT NOT NULL,
    timeout_ms INTEGER NOT NULL,
    reject_unauthorized INTEGER NOT NULL,
    proxy_url TEXT NOT NULL
  )`,
  `CREATE TABLE IF NOT EXISTS request_items (
    request_id TEXT NOT NULL REFERENCES requests(id) ON DELETE CASCADE,
    section TEXT NOT NULL CHECK (section IN ('param', 'header', 'form')),
    position INTEGER NOT NULL,
    item_id TEXT NOT NULL,
    enabled INTEGER NOT NULL,
    item_key TEXT NOT NULL,
    item_value TEXT NOT NULL,
    description TEXT,
    PRIMARY KEY (request_id, section, position)
  )`,
  `CREATE TABLE IF NOT EXISTS request_plugins (
    request_id TEXT NOT NULL REFERENCES requests(id) ON DELETE CASCADE,
    position INTEGER NOT NULL,
    plugin_id TEXT NOT NULL,
    enabled INTEGER NOT NULL,
    config_json TEXT NOT NULL,
    PRIMARY KEY (request_id, position)
  )`,
  `CREATE TABLE IF NOT EXISTS draft (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    request_id TEXT NOT NULL REFERENCES requests(id) ON DELETE CASCADE
  )`,
  `CREATE TABLE IF NOT EXISTS environments (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    position INTEGER NOT NULL
  )`,
  `CREATE TABLE IF NOT EXISTS variables (
    id TEXT PRIMARY KEY,
    scope TEXT NOT NULL CHECK (scope IN ('global', 'environment')),
    environment_id TEXT REFERENCES environments(id) ON DELETE CASCADE,
    position INTEGER NOT NULL,
    enabled INTEGER NOT NULL,
    var_key TEXT NOT NULL,
    var_value TEXT NOT NULL,
    secret INTEGER NOT NULL,
    is_service INTEGER NOT NULL DEFAULT 0,
    CHECK (
      (scope = 'global' AND environment_id IS NULL) OR
      (scope = 'environment' AND environment_id IS NOT NULL)
    )
  )`,
  `CREATE TABLE IF NOT EXISTS header_templates (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    position INTEGER NOT NULL
  )`,
  `CREATE TABLE IF NOT EXISTS header_template_items (
    template_id TEXT NOT NULL REFERENCES header_templates(id) ON DELETE CASCADE,
    position INTEGER NOT NULL,
    item_id TEXT NOT NULL,
    enabled INTEGER NOT NULL,
    item_key TEXT NOT NULL,
    item_value TEXT NOT NULL,
    description TEXT,
    PRIMARY KEY (template_id, position)
  )`,
  `CREATE TABLE IF NOT EXISTS saved_requests (
    id TEXT PRIMARY KEY,
    request_id TEXT NOT NULL UNIQUE REFERENCES requests(id) ON DELETE CASCADE,
    name TEXT NOT NULL,
    position INTEGER NOT NULL,
    updated_at INTEGER NOT NULL
  )`,
  `CREATE TABLE IF NOT EXISTS history_entries (
    id TEXT PRIMARY KEY,
    request_id TEXT NOT NULL REFERENCES requests(id) ON DELETE CASCADE,
    position INTEGER NOT NULL,
    at INTEGER NOT NULL,
    status INTEGER,
    duration REAL,
    error TEXT
  )`,
  `CREATE INDEX IF NOT EXISTS idx_variables_scope ON variables(scope, environment_id, position)`,
  `CREATE INDEX IF NOT EXISTS idx_history_position ON history_entries(position)`,
  `CREATE INDEX IF NOT EXISTS idx_saved_position ON saved_requests(position)`
]

function initialize(db: DatabaseSync): void {
  db.prepare('PRAGMA journal_mode = WAL').get()
  db.exec('PRAGMA foreign_keys = ON')
  db.exec('PRAGMA synchronous = NORMAL')
  db.exec('PRAGMA busy_timeout = 5000')

  const row = db.prepare('PRAGMA user_version').get()
  const version = Number(row?.user_version ?? 0)

  if (version === 0) {
    for (const statement of SCHEMA_STATEMENTS) {
      db.exec(statement)
    }
    db.exec(`PRAGMA user_version = ${SCHEMA_VERSION}`)
    return
  }

  let currentVersion = version
  if (currentVersion === 1) {
    db.exec('BEGIN IMMEDIATE')
    try {
      db.exec("ALTER TABLE requests ADD COLUMN url_prefix TEXT NOT NULL DEFAULT ''")
      db.exec('PRAGMA user_version = 2')
      db.exec('COMMIT')
    } catch (error) {
      try {
        db.exec('ROLLBACK')
      } catch {
        // SQLite may already have rolled back the transaction.
      }
      throw error
    }
    currentVersion = 2
  }

  if (currentVersion === 2) {
    db.exec('BEGIN IMMEDIATE')
    try {
      db.exec("ALTER TABLE requests ADD COLUMN header_template_ids TEXT NOT NULL DEFAULT '[]'")
      db.exec(`CREATE TABLE IF NOT EXISTS header_templates (
        id TEXT PRIMARY KEY,
        name TEXT NOT NULL,
        position INTEGER NOT NULL
      )`)
      db.exec(`CREATE TABLE IF NOT EXISTS header_template_items (
        template_id TEXT NOT NULL REFERENCES header_templates(id) ON DELETE CASCADE,
        position INTEGER NOT NULL,
        item_id TEXT NOT NULL,
        enabled INTEGER NOT NULL,
        item_key TEXT NOT NULL,
        item_value TEXT NOT NULL,
        description TEXT,
        PRIMARY KEY (template_id, position)
      )`)
      db.exec('PRAGMA user_version = 3')
      db.exec('COMMIT')
    } catch (error) {
      try {
        db.exec('ROLLBACK')
      } catch {
        // SQLite may already have rolled back the transaction.
      }
      throw error
    }
    currentVersion = 3
  }

  if (currentVersion === 3) {
    db.exec('BEGIN IMMEDIATE')
    try {
      db.exec('ALTER TABLE variables ADD COLUMN is_service INTEGER NOT NULL DEFAULT 0')
      db.exec(`PRAGMA user_version = ${SCHEMA_VERSION}`)
      db.exec('COMMIT')
    } catch (error) {
      try {
        db.exec('ROLLBACK')
      } catch {
        // SQLite may already have rolled back the transaction.
      }
      throw error
    }
    currentVersion = SCHEMA_VERSION
  }

  if (currentVersion !== SCHEMA_VERSION) {
    throw new UnsupportedSchemaVersionError(currentVersion)
  }
}

function enabledFlag(value: boolean): number {
  return value ? 1 : 0
}

function rowBoolean(row: Row, column: string): boolean {
  return Number(row[column]) === 1
}

function rowString(row: Row, column: string): string {
  return String(row[column] ?? '')
}

function optionalString(row: Row, column: string): string | undefined {
  const value = row[column]
  return value === null || value === undefined ? undefined : String(value)
}

function stringArray(value: string): string[] {
  try {
    const parsed: unknown = JSON.parse(value)
    return Array.isArray(parsed)
      ? parsed.filter((item): item is string => typeof item === 'string')
      : []
  } catch {
    return []
  }
}

/**
 * SQLite-backed workspace store. The whole workspace is rewritten in a single
 * transaction so the relational tables always reflect one consistent snapshot.
 */
export class WorkspaceStore {
  private readonly db: DatabaseSync
  private closed = false

  constructor(file: string) {
    this.db = new DatabaseSync(file)
    try {
      initialize(this.db)
    } catch (error) {
      this.db.close()
      throw error
    }
  }

  load(): Workspace | null {
    const settings = this.db
      .prepare('SELECT version, theme, active_env_id FROM workspace_settings WHERE id = 1')
      .get()
    if (!settings) return null

    const draftRow = this.db.prepare('SELECT request_id FROM draft WHERE id = 1').get()
    if (!draftRow) return null

    const environments = this.db
      .prepare('SELECT id, name FROM environments ORDER BY position')
      .all()
      .map(
        (row): Environment => ({
          id: rowString(row, 'id'),
          name: rowString(row, 'name'),
          variables: this.readVariables('environment', rowString(row, 'id'))
        })
      )

    const saved = this.db
      .prepare('SELECT id, request_id, name, updated_at FROM saved_requests ORDER BY position')
      .all()
      .map(
        (row): SavedRequest => ({
          id: rowString(row, 'id'),
          name: rowString(row, 'name'),
          updatedAt: Number(row.updated_at),
          request: this.readRequest(rowString(row, 'request_id'))
        })
      )

    const history = this.db
      .prepare('SELECT id, request_id, at, status, duration, error FROM history_entries ORDER BY position')
      .all()
      .map((row): HistoryEntry => {
        const entry: HistoryEntry = {
          id: rowString(row, 'id'),
          at: Number(row.at),
          request: this.readRequest(rowString(row, 'request_id'))
        }
        if (row.status !== null) entry.status = Number(row.status)
        if (row.duration !== null) entry.duration = Number(row.duration)
        if (row.error !== null) entry.error = String(row.error)
        return entry
      })

    return {
      version: 1,
      draft: this.readRequest(rowString(draftRow, 'request_id')),
      environments,
      activeEnvId: settings.active_env_id === null ? null : String(settings.active_env_id),
      globalVariables: this.readVariables('global', null),
      headerTemplates: this.readHeaderTemplates(),
      history,
      saved,
      theme: settings.theme === 'light' ? 'light' : 'dark'
    }
  }

  save(workspace: Workspace): void {
    const db = this.db
    db.exec('BEGIN IMMEDIATE')
    try {
      for (const table of [
        'history_entries',
        'saved_requests',
        'draft',
        'variables',
        'environments',
        'header_template_items',
        'header_templates',
        'requests',
        'workspace_settings'
      ]) {
        db.exec(`DELETE FROM ${table}`)
      }

      const insertRequest = db.prepare(`
        INSERT INTO requests (
          id, method, url_prefix, header_template_ids, url, body_mode, body_raw,
          auth_type, auth_token, auth_username, auth_password, auth_key, auth_value, auth_add_to,
          timeout_ms, reject_unauthorized, proxy_url
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
      `)
      const insertItem = db.prepare(`
        INSERT INTO request_items (
          request_id, section, position, item_id, enabled, item_key, item_value, description
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?)
      `)
      const insertPlugin = db.prepare(`
        INSERT INTO request_plugins (request_id, position, plugin_id, enabled, config_json)
        VALUES (?, ?, ?, ?, ?)
      `)

      const insertRequestTree = (requestId: string, request: RequestConfig): void => {
        insertRequest.run(
          requestId,
          request.method,
          request.urlPrefix ?? '',
          JSON.stringify(request.headerTemplateIds ?? []),
          request.url,
          request.body.mode,
          request.body.raw,
          request.auth.type,
          request.auth.token,
          request.auth.username,
          request.auth.password,
          request.auth.key,
          request.auth.value,
          request.auth.addTo,
          request.settings.timeoutMs,
          enabledFlag(request.settings.rejectUnauthorized),
          request.settings.proxyUrl
        )

        const sections: Array<[string, KeyValueItem[]]> = [
          ['param', request.params],
          ['header', request.headers],
          ['form', request.body.form]
        ]
        for (const [section, items] of sections) {
          items.forEach((item, position) => {
            insertItem.run(
              requestId,
              section,
              position,
              item.id,
              enabledFlag(item.enabled),
              item.key,
              item.value,
              item.description ?? null
            )
          })
        }

        request.plugins.forEach((plugin, position) => {
          insertPlugin.run(
            requestId,
            position,
            plugin.id,
            enabledFlag(plugin.enabled),
            JSON.stringify(plugin.config)
          )
        })
      }

      insertRequestTree('draft', workspace.draft)
      db.prepare('INSERT INTO draft (id, request_id) VALUES (1, ?)').run('draft')

      const insertEnvironment = db.prepare(
        'INSERT INTO environments (id, name, position) VALUES (?, ?, ?)'
      )
      const insertVariable = db.prepare(`
        INSERT INTO variables (
          id, scope, environment_id, position, enabled, var_key, var_value, secret, is_service
        ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
      `)

      workspace.environments.forEach((environment, position) => {
        insertEnvironment.run(environment.id, environment.name, position)
        environment.variables.forEach((variable, variablePosition) => {
          insertVariable.run(
            variable.id,
            'environment',
            environment.id,
            variablePosition,
            enabledFlag(variable.enabled),
            variable.key,
            variable.value,
            enabledFlag(variable.secret),
            enabledFlag(variable.service)
          )
        })
      })

      workspace.globalVariables.forEach((variable, position) => {
        insertVariable.run(
          variable.id,
          'global',
          null,
          position,
          enabledFlag(variable.enabled),
          variable.key,
          variable.value,
          enabledFlag(variable.secret),
          enabledFlag(variable.service)
        )
      })

      const insertHeaderTemplate = db.prepare(
        'INSERT INTO header_templates (id, name, position) VALUES (?, ?, ?)'
      )
      const insertHeaderTemplateItem = db.prepare(`
        INSERT INTO header_template_items (
          template_id, position, item_id, enabled, item_key, item_value, description
        ) VALUES (?, ?, ?, ?, ?, ?, ?)
      `)

      workspace.headerTemplates.forEach((template, position) => {
        insertHeaderTemplate.run(template.id, template.name, position)
        template.headers.forEach((header, headerPosition) => {
          insertHeaderTemplateItem.run(
            template.id,
            headerPosition,
            header.id,
            enabledFlag(header.enabled),
            header.key,
            header.value,
            header.description ?? null
          )
        })
      })

      const insertSaved = db.prepare(
        'INSERT INTO saved_requests (id, request_id, name, position, updated_at) VALUES (?, ?, ?, ?, ?)'
      )
      workspace.saved.forEach((saved, position) => {
        const requestId = `saved:${saved.id}`
        insertRequestTree(requestId, saved.request)
        insertSaved.run(saved.id, requestId, saved.name, position, saved.updatedAt)
      })

      const insertHistory = db.prepare(`
        INSERT INTO history_entries (id, request_id, position, at, status, duration, error)
        VALUES (?, ?, ?, ?, ?, ?, ?)
      `)
      workspace.history.forEach((entry, position) => {
        const requestId = `history:${entry.id}`
        insertRequestTree(requestId, entry.request)
        insertHistory.run(
          entry.id,
          requestId,
          position,
          entry.at,
          entry.status ?? null,
          entry.duration ?? null,
          entry.error ?? null
        )
      })

      db.prepare(
        'INSERT INTO workspace_settings (id, version, theme, active_env_id) VALUES (1, ?, ?, ?)'
      ).run(workspace.version, workspace.theme, workspace.activeEnvId)

      db.exec('COMMIT')
    } catch (error) {
      try {
        db.exec('ROLLBACK')
      } catch {
        // SQLite may already have rolled back the transaction.
      }
      throw error
    }
  }

  close(): void {
    if (this.closed) return
    this.closed = true
    this.db.close()
  }

  private readVariables(scope: 'global' | 'environment', environmentId: string | null): Variable[] {
    const rows: Row[] =
      environmentId === null
        ? (this.db
            .prepare('SELECT * FROM variables WHERE scope = ? ORDER BY position')
            .all(scope) as Row[])
        : (this.db
            .prepare(
              'SELECT * FROM variables WHERE scope = ? AND environment_id = ? ORDER BY position'
            )
            .all(scope, environmentId) as Row[])

    return rows.map((row) => ({
      id: rowString(row, 'id'),
      enabled: rowBoolean(row, 'enabled'),
      key: rowString(row, 'var_key'),
      value: rowString(row, 'var_value'),
      secret: rowBoolean(row, 'secret'),
      service: rowBoolean(row, 'is_service')
    }))
  }

  private readHeaderTemplates(): HeaderTemplate[] {
    const readHeaders = this.db.prepare(
      'SELECT item_id, enabled, item_key, item_value, description FROM header_template_items WHERE template_id = ? ORDER BY position'
    )
    return this.db
      .prepare('SELECT id, name FROM header_templates ORDER BY position')
      .all()
      .map((row): HeaderTemplate => {
        const id = rowString(row, 'id')
        const headers = readHeaders.all(id).map((header): KeyValueItem => {
          const item: KeyValueItem = {
            id: rowString(header, 'item_id'),
            enabled: rowBoolean(header, 'enabled'),
            key: rowString(header, 'item_key'),
            value: rowString(header, 'item_value')
          }
          const description = optionalString(header, 'description')
          if (description !== undefined) item.description = description
          return item
        })
        return {
          id,
          name: rowString(row, 'name'),
          headers
        }
      })
  }

  private readRequest(id: string): RequestConfig {
    const row = this.db.prepare('SELECT * FROM requests WHERE id = ?').get(id)
    if (!row) {
      throw new Error(`请求数据不存在：${id}`)
    }

    const params: KeyValueItem[] = []
    const headers: KeyValueItem[] = []
    const form: KeyValueItem[] = []

    const items = this.db
      .prepare(
        'SELECT section, item_id, enabled, item_key, item_value, description FROM request_items WHERE request_id = ? ORDER BY section, position'
      )
      .all(id)
    for (const item of items) {
      const value: KeyValueItem = {
        id: rowString(item, 'item_id'),
        enabled: rowBoolean(item, 'enabled'),
        key: rowString(item, 'item_key'),
        value: rowString(item, 'item_value')
      }
      const description = optionalString(item, 'description')
      if (description !== undefined) value.description = description

      if (item.section === 'param') params.push(value)
      else if (item.section === 'header') headers.push(value)
      else if (item.section === 'form') form.push(value)
    }

    const plugins = this.db
      .prepare(
        'SELECT plugin_id, enabled, config_json FROM request_plugins WHERE request_id = ? ORDER BY position'
      )
      .all(id)
      .map(
        (plugin): RequestPluginConfig => ({
          id: rowString(plugin, 'plugin_id'),
          enabled: rowBoolean(plugin, 'enabled'),
          config: JSON.parse(rowString(plugin, 'config_json')) as Record<string, unknown>
        })
      )

    return {
      method: rowString(row, 'method') as HttpMethod,
      urlPrefix: rowString(row, 'url_prefix'),
      url: rowString(row, 'url'),
      params,
      headers,
      headerTemplateIds: stringArray(rowString(row, 'header_template_ids')),
      body: {
        mode: rowString(row, 'body_mode') as BodyMode,
        raw: rowString(row, 'body_raw'),
        form
      },
      auth: {
        type: rowString(row, 'auth_type') as AuthType,
        token: rowString(row, 'auth_token'),
        username: rowString(row, 'auth_username'),
        password: rowString(row, 'auth_password'),
        key: rowString(row, 'auth_key'),
        value: rowString(row, 'auth_value'),
        addTo: rowString(row, 'auth_add_to') === 'query' ? 'query' : 'header'
      },
      plugins,
      settings: {
        timeoutMs: Number(row.timeout_ms),
        rejectUnauthorized: rowBoolean(row, 'reject_unauthorized'),
        proxyUrl: rowString(row, 'proxy_url')
      }
    }
  }
}
