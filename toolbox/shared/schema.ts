import { z } from 'zod'
import { createDefaultAiSites, normalizeAiSites } from './ai-sites'
import { PLUGIN_DEFINITIONS } from './plugins'
import type { Workspace } from './types'

const keyValueSchema = z.object({
  id: z.string(),
  enabled: z.boolean(),
  key: z.string(),
  value: z.string(),
  description: z.string().optional()
})

const variableSchema = z.object({
  id: z.string(),
  enabled: z.boolean(),
  key: z.string(),
  value: z.string(),
  secret: z.boolean(),
  service: z.boolean().default(false)
})

const pluginSchema = z.object({
  id: z.string(),
  enabled: z.boolean(),
  config: z.record(z.string(), z.unknown())
})

const headerTemplateSchema = z.object({
  id: z.string(),
  name: z.string(),
  headers: z.array(keyValueSchema)
})

const requestSchema = z.object({
  method: z.enum(['GET', 'POST', 'PUT', 'PATCH', 'DELETE', 'HEAD', 'OPTIONS']),
  urlPrefix: z.string().default(''),
  url: z.string(),
  params: z.array(keyValueSchema),
  headers: z.array(keyValueSchema),
  headerTemplateIds: z.array(z.string()).default([]),
  body: z.object({
    mode: z.enum(['none', 'json', 'text', 'form-urlencoded', 'form-data']),
    raw: z.string(),
    form: z.array(keyValueSchema)
  }),
  auth: z.object({
    type: z.enum(['none', 'bearer', 'basic', 'api-key']),
    token: z.string(),
    username: z.string(),
    password: z.string(),
    key: z.string(),
    value: z.string(),
    addTo: z.enum(['header', 'query'])
  }),
  plugins: z.array(pluginSchema),
  settings: z.object({
    timeoutMs: z.number(),
    rejectUnauthorized: z.boolean(),
    proxyUrl: z.string()
  })
})

const environmentSchema = z.object({
  id: z.string(),
  name: z.string(),
  variables: z.array(variableSchema)
})

const historySchema = z.object({
  id: z.string(),
  at: z.number(),
  request: requestSchema,
  status: z.number().optional(),
  duration: z.number().optional(),
  error: z.string().optional()
})

const folderSchema = z.object({
  id: z.string(),
  name: z.string(),
  parentId: z.string().nullable().default(null),
  createdAt: z.number().default(0)
})

const exampleSchema = z.object({
  id: z.string(),
  name: z.string(),
  request: requestSchema,
  createdAt: z.number(),
  updatedAt: z.number()
})

const savedSchema = z.object({
  id: z.string(),
  name: z.string(),
  folderId: z.string().nullable().default(null),
  request: requestSchema,
  examples: z.array(exampleSchema).default([]),
  updatedAt: z.number()
})

const aiSiteSchema = z.object({
  id: z.string(),
  name: z.string(),
  url: z.string(),
  color: z.string().default('#7c9cff'),
  enabled: z.boolean().default(true)
})

export const workspaceSchema = z.object({
  version: z.literal(1),
  draft: requestSchema,
  environments: z.array(environmentSchema),
  activeEnvId: z.string().nullable(),
  globalVariables: z.array(variableSchema),
  headerTemplates: z.array(headerTemplateSchema).default([]),
  history: z.array(historySchema),
  folders: z.array(folderSchema).default([]),
  saved: z.array(savedSchema),
  aiSites: z.array(aiSiteSchema).default(() => createDefaultAiSites()),
  theme: z.enum(['dark', 'light'])
})

function normalizeWorkspaceRelations(workspace: Workspace): Workspace {
  const existing = workspace.draft.plugins
  const seen = new Set<string>()
  const ordered: Workspace['draft']['plugins'] = []

  for (const plugin of existing) {
    if (seen.has(plugin.id)) continue
    if (!PLUGIN_DEFINITIONS.some((definition) => definition.id === plugin.id)) continue
    seen.add(plugin.id)
    ordered.push(plugin)
  }

  for (const definition of PLUGIN_DEFINITIONS) {
    if (seen.has(definition.id)) continue
    ordered.push({
      id: definition.id,
      enabled: false,
      config: JSON.parse(JSON.stringify(definition.configTemplate)) as Record<string, unknown>
    })
  }

  const headerTemplates: Workspace['headerTemplates'] = []
  const templateIds = new Set<string>()
  for (const template of workspace.headerTemplates) {
    if (templateIds.has(template.id)) continue
    templateIds.add(template.id)
    headerTemplates.push(template)
  }

  const normalizeRequest = (request: Workspace['draft']): Workspace['draft'] => {
    const current = request.headerTemplateIds ?? []
    const next: string[] = []
    const seenIds = new Set<string>()
    for (const id of current) {
      if (seenIds.has(id) || !templateIds.has(id)) continue
      seenIds.add(id)
      next.push(id)
    }
    if (next.length === current.length && next.every((id, index) => id === current[index])) {
      return request
    }
    return { ...request, headerTemplateIds: next }
  }

  const normalizeEntry = <T extends { request: Workspace['draft'] }>(entry: T): T => {
    const request = normalizeRequest(entry.request)
    return request === entry.request ? entry : { ...entry, request }
  }

  const folderIds = new Set<string>()
  const folders: Workspace['folders'] = []
  for (const folder of workspace.folders) {
    if (folderIds.has(folder.id)) continue
    folderIds.add(folder.id)
    folders.push(folder)
  }

  const parentOf = new Map(
    folders.map((folder) => [
      folder.id,
      folder.parentId && folderIds.has(folder.parentId) && folder.parentId !== folder.id
        ? folder.parentId
        : null
    ])
  )
  const safeFolders = folders.map((folder) => {
    const parentId = parentOf.get(folder.id) ?? null
    let cursor = parentId
    let guard = folderIds.size + 1
    while (cursor && guard-- > 0) {
      if (cursor === folder.id) return { ...folder, parentId: null }
      cursor = parentOf.get(cursor) ?? null
    }
    if (guard <= 0) return { ...folder, parentId: null }
    return parentId === folder.parentId ? folder : { ...folder, parentId }
  })
  const safeFolderIds = new Set(safeFolders.map((folder) => folder.id))

  const saved = workspace.saved.map((entry) => {
    const normalized = normalizeEntry(entry)
    const exampleIds = new Set<string>()
    const examples: Workspace['saved'][number]['examples'] = []
    for (const example of normalized.examples) {
      if (exampleIds.has(example.id)) continue
      exampleIds.add(example.id)
      examples.push({ ...example, request: normalizeRequest(example.request) })
    }
    const folderId =
      normalized.folderId && safeFolderIds.has(normalized.folderId)
        ? normalized.folderId
        : null
    return { ...normalized, folderId, examples }
  })

  return {
    ...workspace,
    headerTemplates,
    draft: normalizeRequest({
      ...workspace.draft,
      plugins: ordered
    }),
    folders: safeFolders,
    saved,
    aiSites: normalizeAiSites(workspace.aiSites),
    activeEnvId:
      workspace.activeEnvId === null ||
      workspace.environments.some((env) => env.id === workspace.activeEnvId)
        ? workspace.activeEnvId
        : (workspace.environments[0]?.id ?? null),
    history: workspace.history.slice(0, 100).map(normalizeEntry)
  }
}

export function normalizeWorkspace(value: unknown): Workspace | null {
  const parsed = workspaceSchema.safeParse(value)
  if (!parsed.success) {
    return null
  }
  return normalizeWorkspaceRelations(parsed.data as Workspace)
}
