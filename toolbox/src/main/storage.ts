import { app, dialog, type BrowserWindow } from 'electron'
import { copyFileSync, existsSync, mkdirSync, renameSync } from 'node:fs'
import { readFile, writeFile } from 'node:fs/promises'
import { dirname, join } from 'node:path'
import type { ExportResult, ImportResult, Workspace } from '@shared/types'
import { UnsupportedSchemaVersionError, WorkspaceStore } from './workspace-db'

let store: WorkspaceStore | null = null

function dataDirectory(): string {
  // 打包后与可执行文件同级（<安装目录>/data），开发模式下放在项目根目录。
  const base = app.isPackaged ? dirname(process.execPath) : app.getAppPath()
  return join(base, 'data')
}

function databasePath(): string {
  return join(dataDirectory(), 'toolbox.db')
}

function legacyDatabasePath(): string {
  return join(app.getPath('userData'), 'toolbox.db')
}

function migrateLegacyDatabase(file: string): void {
  if (existsSync(file)) return
  const legacy = legacyDatabasePath()
  if (!existsSync(legacy)) return
  mkdirSync(dirname(file), { recursive: true })
  try {
    copyFileSync(legacy, file)
  } catch {
    // 迁移失败时忽略，直接使用新数据库。
    return
  }
  for (const suffix of ['-wal', '-shm']) {
    try {
      copyFileSync(`${legacy}${suffix}`, `${file}${suffix}`)
    } catch {
      // WAL 伴随文件可选，缺失时由 SQLite 自行恢复。
    }
  }
}

function backupDatabase(file: string): void {
  const suffix = `.corrupt-${Date.now()}`
  for (const candidate of [file, `${file}-wal`, `${file}-shm`]) {
    try {
      renameSync(candidate, `${candidate}${suffix}`)
    } catch {
      // Ignore missing or locked files; a fresh database will be created.
    }
  }
}

function getStore(): WorkspaceStore {
  if (store) return store

  const file = databasePath()
  migrateLegacyDatabase(file)
  mkdirSync(dirname(file), { recursive: true })
  try {
    store = new WorkspaceStore(file)
  } catch (error) {
    if (error instanceof UnsupportedSchemaVersionError) throw error
    backupDatabase(file)
    store = new WorkspaceStore(file)
  }
  return store
}

function resetStore(): void {
  try {
    store?.close()
  } catch {
    // Ignore close failures while recovering from a corrupt database.
  }
  store = null
  backupDatabase(databasePath())
}

export async function loadWorkspace(): Promise<Workspace | null> {
  try {
    return getStore().load()
  } catch (error) {
    if (error instanceof UnsupportedSchemaVersionError) throw error
    resetStore()
    return null
  }
}

export async function saveWorkspace(workspace: Workspace): Promise<boolean> {
  getStore().save(workspace)
  return true
}

export async function exportWorkspace(
  workspace: Workspace,
  window?: BrowserWindow
): Promise<ExportResult> {
  const options = {
    title: '导出 Toolbox 工作区',
    defaultPath: `toolbox-workspace-${new Date().toISOString().slice(0, 10)}.json`,
    filters: [{ name: 'JSON', extensions: ['json'] }]
  }
  const result = window
    ? await dialog.showSaveDialog(window, options)
    : await dialog.showSaveDialog(options)
  if (result.canceled || !result.filePath) {
    return { ok: false, canceled: true }
  }
  try {
    await writeFile(result.filePath, JSON.stringify(workspace, null, 2), 'utf8')
    return { ok: true, path: result.filePath }
  } catch (error) {
    return { ok: false, error: (error as Error).message }
  }
}

export async function importWorkspace(window?: BrowserWindow): Promise<ImportResult> {
  const options = {
    title: '导入 Toolbox 工作区',
    filters: [{ name: 'JSON', extensions: ['json'] }],
    properties: ['openFile' as const]
  }
  const result = window
    ? await dialog.showOpenDialog(window, options)
    : await dialog.showOpenDialog(options)
  if (result.canceled || !result.filePaths[0]) {
    return { ok: false, canceled: true }
  }
  try {
    const raw = await readFile(result.filePaths[0], 'utf8')
    return { ok: true, path: result.filePaths[0], data: JSON.parse(raw) }
  } catch (error) {
    return { ok: false, error: `读取文件失败：${(error as Error).message}` }
  }
}
