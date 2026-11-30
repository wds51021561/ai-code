import { create } from 'zustand'
import {
  createDefaultWorkspace,
  createEmptyHeaderTemplate,
  createEmptyRequest,
  makeId
} from '@shared/defaults'
import type {
  AiSiteConfig,
  Environment,
  HeaderTemplate,
  HistoryEntry,
  RequestConfig,
  RequestExample,
  SavedFolder,
  SavedRequest,
  SendResult,
  ThemeMode,
  Variable,
  Workspace
} from '@shared/types'
import { cloneRequest } from '../lib/request'

function collectFolderIds(folders: SavedFolder[], rootId: string): Set<string> {
  const ids = new Set<string>([rootId])
  let changed = true
  while (changed) {
    changed = false
    for (const folder of folders) {
      if (folder.parentId && ids.has(folder.parentId) && !ids.has(folder.id)) {
        ids.add(folder.id)
        changed = true
      }
    }
  }
  return ids
}

interface AppState {
  workspace: Workspace
  hydrated: boolean
  response: SendResult | null
  sending: boolean
  activeRequestId: string | null
  envManagerOpen: boolean
  headerTemplateManagerOpen: boolean

  hydrate: (workspace: Workspace) => void
  replaceWorkspace: (workspace: Workspace) => void
  setTheme: (theme: ThemeMode) => void
  setActiveEnv: (environmentId: string | null) => void
  setEnvManagerOpen: (open: boolean) => void
  setHeaderTemplateManagerOpen: (open: boolean) => void

  updateDraft: (patch: Partial<RequestConfig>) => void
  replaceDraft: (draft: RequestConfig) => void
  resetDraft: () => void

  addEnvironment: () => string
  updateEnvironment: (id: string, patch: Partial<Pick<Environment, 'name' | 'variables'>>) => void
  deleteEnvironment: (id: string) => void
  setGlobalVariables: (variables: Variable[]) => void
  setAiSites: (sites: AiSiteConfig[]) => void

  addHeaderTemplate: () => string
  updateHeaderTemplate: (
    id: string,
    patch: Partial<Pick<HeaderTemplate, 'name' | 'headers'>>
  ) => void
  deleteHeaderTemplate: (id: string) => void

  addHistory: (entry: HistoryEntry) => void
  removeHistory: (id: string) => void
  clearHistory: () => void

  addFolder: (name?: string, parentId?: string | null) => string
  renameFolder: (id: string, name: string) => void
  deleteFolder: (id: string) => void
  moveFolder: (id: string, parentId: string | null) => void
  moveSaved: (id: string, folderId: string | null) => void

  saveRequest: (
    name: string,
    existingId?: string | null,
    folderId?: string | null
  ) => string
  removeSaved: (id: string) => void
  addExample: (savedId: string, name: string) => string | null
  removeExample: (savedId: string, exampleId: string) => void

  beginRequest: (requestId: string) => void
  finishRequest: (requestId: string, result: SendResult) => boolean
  cancelActiveRequest: () => void
  clearResponse: () => void
}

export const useAppStore = create<AppState>((set, get) => ({
  workspace: createDefaultWorkspace(),
  hydrated: false,
  response: null,
  sending: false,
  activeRequestId: null,
  envManagerOpen: false,
  headerTemplateManagerOpen: false,

  hydrate: (workspace) => set({ workspace, hydrated: true }),
  replaceWorkspace: (workspace) =>
    set({
      workspace,
      response: null,
      sending: false,
      activeRequestId: null
    }),
  setTheme: (theme) =>
    set((state) => ({
      workspace: { ...state.workspace, theme }
    })),
  setActiveEnv: (environmentId) =>
    set((state) => ({
      workspace: { ...state.workspace, activeEnvId: environmentId }
    })),
  setEnvManagerOpen: (open) => set({ envManagerOpen: open }),
  setHeaderTemplateManagerOpen: (open) => set({ headerTemplateManagerOpen: open }),

  updateDraft: (patch) =>
    set((state) => ({
      workspace: {
        ...state.workspace,
        draft: { ...state.workspace.draft, ...patch }
      }
    })),
  replaceDraft: (draft) =>
    set((state) => ({
      workspace: { ...state.workspace, draft: cloneRequest(draft) }
    })),
  resetDraft: () =>
    set((state) => ({
      workspace: { ...state.workspace, draft: createEmptyRequest() }
    })),

  addEnvironment: () => {
    const environment: Environment = {
      id: makeId('env'),
      name: `新环境 ${get().workspace.environments.length + 1}`,
      variables: []
    }
    set((state) => ({
      workspace: {
        ...state.workspace,
        environments: [...state.workspace.environments, environment],
        activeEnvId: state.workspace.activeEnvId ?? environment.id
      }
    }))
    return environment.id
  },
  updateEnvironment: (id, patch) =>
    set((state) => ({
      workspace: {
        ...state.workspace,
        environments: state.workspace.environments.map((environment) =>
          environment.id === id ? { ...environment, ...patch } : environment
        )
      }
    })),
  deleteEnvironment: (id) =>
    set((state) => {
      const environments = state.workspace.environments.filter((env) => env.id !== id)
      return {
        workspace: {
          ...state.workspace,
          environments,
          activeEnvId:
            state.workspace.activeEnvId === id
              ? (environments[0]?.id ?? null)
              : state.workspace.activeEnvId
        }
      }
    }),
  setGlobalVariables: (variables) =>
    set((state) => ({
      workspace: { ...state.workspace, globalVariables: variables }
    })),
  setAiSites: (sites) =>
    set((state) => ({
      workspace: { ...state.workspace, aiSites: sites }
    })),

  addHeaderTemplate: () => {
    const template = createEmptyHeaderTemplate(
      `请求头模板 ${get().workspace.headerTemplates.length + 1}`
    )
    set((state) => ({
      workspace: {
        ...state.workspace,
        headerTemplates: [...state.workspace.headerTemplates, template]
      }
    }))
    return template.id
  },
  updateHeaderTemplate: (id, patch) =>
    set((state) => ({
      workspace: {
        ...state.workspace,
        headerTemplates: state.workspace.headerTemplates.map((template) =>
          template.id === id ? { ...template, ...patch } : template
        )
      }
    })),
  deleteHeaderTemplate: (id) =>
    set((state) => {
      const stripBinding = (request: RequestConfig): RequestConfig =>
        request.headerTemplateIds.includes(id)
          ? {
              ...request,
              headerTemplateIds: request.headerTemplateIds.filter((item) => item !== id)
            }
          : request
      return {
        workspace: {
          ...state.workspace,
          headerTemplates: state.workspace.headerTemplates.filter(
            (template) => template.id !== id
          ),
          draft: stripBinding(state.workspace.draft),
          saved: state.workspace.saved.map((saved) => {
            const request = stripBinding(saved.request)
            const examples = saved.examples.map((example) => {
              const exampleRequest = stripBinding(example.request)
              return exampleRequest === example.request
                ? example
                : { ...example, request: exampleRequest }
            })
            return request === saved.request && examples.every((item, index) => item === saved.examples[index])
              ? saved
              : { ...saved, request, examples }
          }),
          history: state.workspace.history.map((entry) => {
            const request = stripBinding(entry.request)
            return request === entry.request ? entry : { ...entry, request }
          })
        }
      }
    }),

  addHistory: (entry) =>
    set((state) => ({
      workspace: {
        ...state.workspace,
        history: [entry, ...state.workspace.history].slice(0, 100)
      }
    })),
  removeHistory: (id) =>
    set((state) => ({
      workspace: {
        ...state.workspace,
        history: state.workspace.history.filter((item) => item.id !== id)
      }
    })),
  clearHistory: () =>
    set((state) => ({
      workspace: { ...state.workspace, history: [] }
    })),

  addFolder: (name, parentId = null) => {
    const workspace = get().workspace
    const parentValid = !parentId || workspace.folders.some((folder) => folder.id === parentId)
    const folder: SavedFolder = {
      id: makeId('folder'),
      name: name?.trim() || '新建文件夹',
      parentId: parentValid ? parentId : null,
      createdAt: Date.now()
    }
    set((state) => ({
      workspace: { ...state.workspace, folders: [...state.workspace.folders, folder] }
    }))
    return folder.id
  },
  renameFolder: (id, name) => {
    const trimmed = name.trim()
    if (!trimmed) return
    set((state) => ({
      workspace: {
        ...state.workspace,
        folders: state.workspace.folders.map((folder) =>
          folder.id === id ? { ...folder, name: trimmed } : folder
        )
      }
    }))
  },
  deleteFolder: (id) =>
    set((state) => {
      const ids = collectFolderIds(state.workspace.folders, id)
      return {
        workspace: {
          ...state.workspace,
          folders: state.workspace.folders.filter((folder) => !ids.has(folder.id)),
          saved: state.workspace.saved.filter(
            (item) => !item.folderId || !ids.has(item.folderId)
          )
        }
      }
    }),
  moveFolder: (id, parentId) =>
    set((state) => {
      const folders = state.workspace.folders
      const target = folders.find((folder) => folder.id === id)
      if (!target) return state
      if (parentId) {
        if (parentId === id || !folders.some((folder) => folder.id === parentId)) return state
        if (collectFolderIds(folders, id).has(parentId)) return state
      }
      if (target.parentId === parentId) return state
      return {
        workspace: {
          ...state.workspace,
          folders: folders.map((folder) =>
            folder.id === id ? { ...folder, parentId } : folder
          )
        }
      }
    }),
  moveSaved: (id, folderId) =>
    set((state) => {
      if (folderId && !state.workspace.folders.some((folder) => folder.id === folderId)) {
        return state
      }
      return {
        workspace: {
          ...state.workspace,
          saved: state.workspace.saved.map((item) =>
            item.id === id ? { ...item, folderId } : item
          )
        }
      }
    }),

  saveRequest: (name, existingId, folderId) => {
    const trimmedName = name.trim()
    const now = Date.now()
    const draft = cloneRequest(get().workspace.draft)

    if (existingId) {
      const existing = get().workspace.saved.find((item) => item.id === existingId)
      if (existing) {
        const saved: SavedRequest = {
          ...existing,
          name: trimmedName || existing.name,
          folderId: folderId === undefined ? existing.folderId : folderId,
          request: draft,
          updatedAt: now
        }
        set((state) => ({
          workspace: {
            ...state.workspace,
            saved: state.workspace.saved.map((item) =>
              item.id === existingId ? saved : item
            )
          }
        }))
        return existingId
      }
    }

    const saved: SavedRequest = {
      id: makeId('saved'),
      name: trimmedName || '未命名请求',
      folderId: folderId ?? null,
      request: draft,
      examples: [],
      updatedAt: now
    }
    set((state) => ({
      workspace: { ...state.workspace, saved: [...state.workspace.saved, saved] }
    }))
    return saved.id
  },
  removeSaved: (id) =>
    set((state) => ({
      workspace: {
        ...state.workspace,
        saved: state.workspace.saved.filter((item) => item.id !== id)
      }
    })),
  addExample: (savedId, name) => {
    const saved = get().workspace.saved.find((item) => item.id === savedId)
    if (!saved) return null
    const now = Date.now()
    const example: RequestExample = {
      id: makeId('example'),
      name: name.trim() || `样例 ${saved.examples.length + 1}`,
      request: cloneRequest(get().workspace.draft),
      createdAt: now,
      updatedAt: now
    }
    set((state) => ({
      workspace: {
        ...state.workspace,
        saved: state.workspace.saved.map((item) =>
          item.id === savedId ? { ...item, examples: [...item.examples, example] } : item
        )
      }
    }))
    return example.id
  },
  removeExample: (savedId, exampleId) =>
    set((state) => ({
      workspace: {
        ...state.workspace,
        saved: state.workspace.saved.map((item) =>
          item.id === savedId
            ? { ...item, examples: item.examples.filter((example) => example.id !== exampleId) }
            : item
        )
      }
    })),

  beginRequest: (requestId) =>
    set({
      activeRequestId: requestId,
      sending: true,
      response: null
    }),
  finishRequest: (requestId, result) => {
    if (get().activeRequestId !== requestId) {
      return false
    }
    set({
      activeRequestId: null,
      sending: false,
      response: result
    })
    return true
  },
  cancelActiveRequest: () => {
    const requestId = get().activeRequestId
    if (!requestId) return
    void window.toolbox.request.cancel(requestId)
    set({
      activeRequestId: null,
      sending: false,
      response: null
    })
  },
  clearResponse: () => set({ response: null })
}))
