import {
  Bookmark,
  BookmarkPlus,
  ChevronDown,
  ChevronRight,
  Clock3,
  FileCode,
  Folder,
  FolderOpen,
  FolderPlus,
  History,
  Pencil,
  Plus,
  Trash2
} from 'lucide-react'
import {
  useMemo,
  useState,
  type DragEvent,
  type ReactNode
} from 'react'
import { toast } from 'sonner'
import type { RequestConfig, RequestExample, SavedFolder, SavedRequest } from '@shared/types'
import { cn, formatRelativeTime, requestDisplayUrl, statusColorVar } from '../lib/utils'
import { useAppStore } from '../store/useAppStore'
import { ConfirmDialog } from './ConfirmDialog'
import { MethodBadge } from './Badge'
import { PromptDialog } from './PromptDialog'

type SidebarTab = 'history' | 'saved'

type FolderPrompt =
  | { mode: 'create'; parentId: string | null }
  | { mode: 'rename'; folderId: string; name: string }

interface SidebarProps {
  activeSavedId: string | null
  activeExampleId: string | null
  onLoadRequest: (request: RequestConfig, savedId: string | null) => void
  onLoadExample: (example: RequestExample, savedId: string, exampleId: string) => void
  onNewRequest: () => void
}

const rowActionClass =
  'flex size-5 items-center justify-center rounded text-faint outline-none transition hover:bg-elevated hover:text-ink focus-visible:ring-2 focus-visible:ring-accent/35'

const rowDangerActionClass =
  'flex size-5 items-center justify-center rounded text-faint outline-none transition hover:bg-danger/10 hover:text-danger focus-visible:ring-2 focus-visible:ring-accent/35'

export function Sidebar({
  activeSavedId,
  activeExampleId,
  onLoadRequest,
  onLoadExample,
  onNewRequest
}: SidebarProps) {
  const workspace = useAppStore((state) => state.workspace)
  const removeHistory = useAppStore((state) => state.removeHistory)
  const clearHistory = useAppStore((state) => state.clearHistory)
  const removeSaved = useAppStore((state) => state.removeSaved)
  const addFolder = useAppStore((state) => state.addFolder)
  const renameFolder = useAppStore((state) => state.renameFolder)
  const deleteFolder = useAppStore((state) => state.deleteFolder)
  const moveSaved = useAppStore((state) => state.moveSaved)
  const addExample = useAppStore((state) => state.addExample)
  const removeExample = useAppStore((state) => state.removeExample)

  const [tab, setTab] = useState<SidebarTab>('history')
  const [clearOpen, setClearOpen] = useState(false)
  const [deleteSavedId, setDeleteSavedId] = useState<string | null>(null)
  const [deleteFolderId, setDeleteFolderId] = useState<string | null>(null)
  const [folderPrompt, setFolderPrompt] = useState<FolderPrompt | null>(null)
  const [exampleTarget, setExampleTarget] = useState<SavedRequest | null>(null)
  const [collapsedFolders, setCollapsedFolders] = useState<Set<string>>(new Set())
  const [expandedExamples, setExpandedExamples] = useState<Set<string>>(new Set())
  const [draggingSavedId, setDraggingSavedId] = useState<string | null>(null)
  const [dropTarget, setDropTarget] = useState<string | null>(null)

  const deleteTarget = workspace.saved.find((item) => item.id === deleteSavedId) ?? null
  const folderTarget = workspace.folders.find((folder) => folder.id === deleteFolderId) ?? null

  const folderChildren = useMemo(() => {
    const map = new Map<string | null, SavedFolder[]>()
    for (const folder of workspace.folders) {
      const key = folder.parentId ?? null
      map.set(key, [...(map.get(key) ?? []), folder])
    }
    return map
  }, [workspace.folders])

  const folderRequests = useMemo(() => {
    const map = new Map<string | null, SavedRequest[]>()
    for (const item of workspace.saved) {
      const key = item.folderId ?? null
      map.set(key, [...(map.get(key) ?? []), item])
    }
    return map
  }, [workspace.saved])

  const collectFolderIds = (rootId: string): Set<string> => {
    const ids = new Set<string>([rootId])
    let changed = true
    while (changed) {
      changed = false
      for (const folder of workspace.folders) {
        if (folder.parentId && ids.has(folder.parentId) && !ids.has(folder.id)) {
          ids.add(folder.id)
          changed = true
        }
      }
    }
    return ids
  }

  const countFolderRequests = (folderId: string): number => {
    const ids = collectFolderIds(folderId)
    return workspace.saved.filter((item) => item.folderId && ids.has(item.folderId)).length
  }

  const toggleFolder = (folderId: string): void => {
    setCollapsedFolders((current) => {
      const next = new Set(current)
      if (next.has(folderId)) next.delete(folderId)
      else next.add(folderId)
      return next
    })
  }

  const toggleExamples = (savedId: string): void => {
    setExpandedExamples((current) => {
      const next = new Set(current)
      if (next.has(savedId)) next.delete(savedId)
      else next.add(savedId)
      return next
    })
  }

  const openCreateFolder = (parentId: string | null): void => {
    if (parentId) {
      setCollapsedFolders((current) => {
        if (!current.has(parentId)) return current
        const next = new Set(current)
        next.delete(parentId)
        return next
      })
    }
    setFolderPrompt({ mode: 'create', parentId })
  }

  const submitFolderPrompt = (value: string): void => {
    if (!folderPrompt) return
    if (folderPrompt.mode === 'create') {
      addFolder(value, folderPrompt.parentId)
      toast.success('文件夹已创建', { description: value })
    } else {
      renameFolder(folderPrompt.folderId, value)
      toast.success('文件夹已重命名', { description: value })
    }
    setFolderPrompt(null)
  }

  const submitExample = (name: string): void => {
    if (!exampleTarget) return
    const id = addExample(exampleTarget.id, name)
    if (!id) {
      toast.error('样例保存失败，收藏可能已被删除')
      setExampleTarget(null)
      return
    }
    setExpandedExamples((current) => new Set(current).add(exampleTarget.id))
    toast.success('请求样例已保存', { description: name })
    setExampleTarget(null)
  }

  const handleDragStart = (event: DragEvent<HTMLDivElement>, item: SavedRequest): void => {
    event.dataTransfer.effectAllowed = 'move'
    event.dataTransfer.setData('text/plain', item.id)
    setDraggingSavedId(item.id)
  }

  const handleDragEnd = (): void => {
    setDraggingSavedId(null)
    setDropTarget(null)
  }

  const handleDropOnFolder = (event: DragEvent<HTMLDivElement>, folderId: string): void => {
    if (!draggingSavedId) return
    event.preventDefault()
    event.stopPropagation()
    moveSaved(draggingSavedId, folderId)
    setDraggingSavedId(null)
    setDropTarget(null)
    toast.success('已移动到目录')
  }

  const handleDropOnRoot = (event: DragEvent<HTMLDivElement>): void => {
    if (!draggingSavedId) return
    event.preventDefault()
    moveSaved(draggingSavedId, null)
    setDraggingSavedId(null)
    setDropTarget(null)
    toast.success('已移到根级')
  }

  const renderExample = (item: SavedRequest, example: RequestExample): ReactNode => (
    <div key={example.id} className="group/example relative pl-5">
      <button
        type="button"
        onClick={() => onLoadExample(example, item.id, example.id)}
        title={requestDisplayUrl(example.request)}
        className={cn(
          'flex w-full items-center gap-1.5 rounded-md py-1 pl-1.5 pr-6 text-left outline-none transition',
          example.id === activeExampleId
            ? 'bg-accent-soft text-accent'
            : 'text-muted hover:bg-panel-2 hover:text-ink'
        )}
      >
        <FileCode size={11} className="shrink-0 opacity-70" />
        <span className="min-w-0 flex-1 truncate text-[10.5px]">{example.name}</span>
        <span className="shrink-0 font-mono text-[9px] text-faint">
          {formatRelativeTime(example.updatedAt)}
        </span>
      </button>
      <button
        type="button"
        aria-label="删除样例"
        title="删除样例"
        onClick={() => {
          removeExample(item.id, example.id)
          toast.success('样例已删除')
        }}
        className={cn(
          rowDangerActionClass,
          'invisible absolute right-0.5 top-1/2 -translate-y-1/2 group-hover/example:visible focus-visible:visible'
        )}
      >
        <Trash2 size={11} />
      </button>
    </div>
  )

  const renderRequest = (item: SavedRequest, depth: number): ReactNode => {
    const active = item.id === activeSavedId
    const examplesOpen = expandedExamples.has(item.id)
    return (
      <div
        key={item.id}
        className={cn('group mt-1', draggingSavedId === item.id && 'opacity-40')}
        style={{ paddingLeft: Math.min(depth, 4) * 13 }}
      >
        <div className="flex items-start gap-0.5">
          <button
            type="button"
            aria-label={examplesOpen ? '收起请求样例' : '展开请求样例'}
            title={
              item.examples.length
                ? `${examplesOpen ? '收起' : '展开'} ${item.examples.length} 个请求样例`
                : '展开请求样例'
            }
            onClick={() => toggleExamples(item.id)}
            className="mt-2 flex size-5 shrink-0 items-center justify-center rounded text-faint outline-none transition hover:text-ink focus-visible:ring-2 focus-visible:ring-accent/35"
          >
            <ChevronRight
              size={12}
              className={cn('transition-transform', examplesOpen && 'rotate-90')}
            />
          </button>

          <div className="relative min-w-0 flex-1">
            <div
              draggable
              onDragStart={(event) => handleDragStart(event, item)}
              onDragEnd={handleDragEnd}
            >
              <button
                type="button"
                onClick={() => onLoadRequest(item.request, item.id)}
                title={requestDisplayUrl(item.request)}
                className={cn(
                  'w-full rounded-lg border px-2 py-1.5 pr-12 text-left outline-none transition',
                  active
                    ? 'border-accent/25 bg-accent-soft'
                    : 'border-transparent hover:border-line hover:bg-panel-2'
                )}
              >
                <div className="truncate text-[11.5px] font-medium text-ink">{item.name}</div>
                <div className="mt-1 flex min-w-0 items-center gap-1.5">
                  <MethodBadge
                    method={item.request.method}
                    className="min-w-[40px] px-1 py-px text-[9px]"
                  />
                  <span className="min-w-0 flex-1 truncate font-mono text-[10px] text-muted">
                    {requestDisplayUrl(item.request)}
                  </span>
                </div>
                <div className="mt-1 flex items-center gap-1.5 text-[9.5px] text-faint">
                  <span>更新于 {formatRelativeTime(item.updatedAt)}</span>
                  {item.examples.length ? (
                    <>
                      <span className="text-line-strong">·</span>
                      <span>{item.examples.length} 个样例</span>
                    </>
                  ) : null}
                </div>
              </button>
            </div>

            <div className="invisible absolute right-1 top-1 flex items-center gap-0.5 group-hover:visible group-focus-within:visible">
              <button
                type="button"
                aria-label="保存当前请求为样例"
                title="保存当前请求为样例"
                onClick={() => setExampleTarget(item)}
                className={rowActionClass}
              >
                <BookmarkPlus size={12} />
              </button>
              <button
                type="button"
                aria-label="删除收藏"
                title="删除收藏"
                onClick={() => setDeleteSavedId(item.id)}
                className={rowDangerActionClass}
              >
                <Trash2 size={12} />
              </button>
            </div>
          </div>
        </div>

        {examplesOpen ? (
          <div className="mt-0.5 space-y-0.5">
            {item.examples.length ? (
              item.examples.map((example) => renderExample(item, example))
            ) : (
              <div className="ml-5 rounded-md border border-dashed border-line px-2 py-1.5 text-[9.5px] leading-4 text-faint">
                暂无样例，点击请求右侧的样例按钮保存当前请求内容。
              </div>
            )}
          </div>
        ) : null}
      </div>
    )
  }

  const renderFolder = (folder: SavedFolder, depth: number): ReactNode => {
    const collapsed = collapsedFolders.has(folder.id)
    const children = folderChildren.get(folder.id) ?? []
    const requests = folderRequests.get(folder.id) ?? []
    const count = countFolderRequests(folder.id)
    return (
      <div key={folder.id}>
        <div
          onDragOver={(event) => {
            if (!draggingSavedId) return
            event.preventDefault()
            event.stopPropagation()
            event.dataTransfer.dropEffect = 'move'
            setDropTarget(folder.id)
          }}
          onDragLeave={(event) => {
            event.stopPropagation()
            const related = event.relatedTarget as Node | null
            if (related && event.currentTarget.contains(related)) return
            setDropTarget((current) => (current === folder.id ? null : current))
          }}
          onDrop={(event) => handleDropOnFolder(event, folder.id)}
          className={cn(
            'group/folder flex h-7 items-center gap-1 rounded-md pr-1 transition-colors',
            dropTarget === folder.id
              ? 'bg-accent-soft text-accent ring-1 ring-accent/30'
              : 'text-muted hover:bg-panel-2 hover:text-ink'
          )}
          style={{ paddingLeft: Math.min(depth, 4) * 13 + 2 }}
        >
          <button
            type="button"
            onClick={() => toggleFolder(folder.id)}
            aria-label={collapsed ? '展开文件夹' : '折叠文件夹'}
            className="flex size-5 shrink-0 items-center justify-center rounded text-faint outline-none transition hover:text-ink focus-visible:ring-2 focus-visible:ring-accent/35"
          >
            {collapsed ? <ChevronRight size={12} /> : <ChevronDown size={12} />}
          </button>
          {collapsed ? (
            <Folder size={13} className="shrink-0 opacity-80" />
          ) : (
            <FolderOpen size={13} className="shrink-0 opacity-80" />
          )}
          <button
            type="button"
            onClick={() => toggleFolder(folder.id)}
            title={folder.name}
            className="min-w-0 flex-1 truncate text-left text-[11.5px] font-medium outline-none focus-visible:text-accent"
          >
            {folder.name}
          </button>
          {count ? (
            <span className="shrink-0 font-mono text-[9px] text-faint">{count}</span>
          ) : null}
          <div className="invisible flex shrink-0 items-center gap-0.5 group-hover/folder:visible group-focus-within/folder:visible">
            <button
              type="button"
              aria-label="新建子文件夹"
              title="新建子文件夹"
              onClick={() => openCreateFolder(folder.id)}
              className={rowActionClass}
            >
              <FolderPlus size={12} />
            </button>
            <button
              type="button"
              aria-label="重命名文件夹"
              title="重命名文件夹"
              onClick={() =>
                setFolderPrompt({ mode: 'rename', folderId: folder.id, name: folder.name })
              }
              className={rowActionClass}
            >
              <Pencil size={11} />
            </button>
            <button
              type="button"
              aria-label="删除文件夹"
              title="删除文件夹"
              onClick={() => setDeleteFolderId(folder.id)}
              className={rowDangerActionClass}
            >
              <Trash2 size={11} />
            </button>
          </div>
        </div>

        {!collapsed ? (
          <div>
            {requests.map((item) => renderRequest(item, depth + 1))}
            {children.map((child) => renderFolder(child, depth + 1))}
          </div>
        ) : null}
      </div>
    )
  }

  const rootFolders = folderChildren.get(null) ?? []
  const rootRequests = folderRequests.get(null) ?? []
  const hasCollections = workspace.folders.length > 0 || workspace.saved.length > 0

  return (
    <aside className="flex w-[280px] shrink-0 flex-col border-r border-line bg-panel">
      <div className="flex h-[47px] shrink-0 items-center justify-between border-b border-line px-3">
        <span className="text-[11px] font-semibold uppercase tracking-wider text-faint">请求</span>
        <button
          type="button"
          onClick={onNewRequest}
          title="新建请求"
          aria-label="新建请求"
          className="flex size-7 items-center justify-center rounded-md text-muted outline-none transition hover:bg-panel-2 hover:text-ink focus-visible:ring-2 focus-visible:ring-accent/35"
        >
          <Plus size={15} />
        </button>
      </div>

      <div className="grid shrink-0 grid-cols-2 gap-1 border-b border-line px-2 py-2">
        <button
          type="button"
          onClick={() => setTab('history')}
          className={cn(
            'flex items-center justify-center gap-1.5 rounded-md px-2 py-1.5 text-[11.5px] font-medium outline-none transition',
            tab === 'history'
              ? 'bg-panel-2 text-ink shadow-sm'
              : 'text-muted hover:bg-panel-2/60 hover:text-ink'
          )}
        >
          <History size={13} />
          历史
          <span className="font-mono text-[9.5px] text-faint">{workspace.history.length}</span>
        </button>
        <button
          type="button"
          onClick={() => setTab('saved')}
          className={cn(
            'flex items-center justify-center gap-1.5 rounded-md px-2 py-1.5 text-[11.5px] font-medium outline-none transition',
            tab === 'saved'
              ? 'bg-panel-2 text-ink shadow-sm'
              : 'text-muted hover:bg-panel-2/60 hover:text-ink'
          )}
        >
          <Bookmark size={13} />
          收藏
          <span className="font-mono text-[9.5px] text-faint">{workspace.saved.length}</span>
        </button>
      </div>

      {tab === 'saved' ? (
        <div className="flex h-8 shrink-0 items-center justify-between border-b border-line px-3">
          <span className="text-[10px] font-medium text-faint">
            目录
            <span className="ml-1.5 font-mono text-[9px]">{workspace.folders.length}</span>
          </span>
          <button
            type="button"
            onClick={() => openCreateFolder(null)}
            title="新建文件夹"
            aria-label="新建文件夹"
            className="flex size-6 items-center justify-center rounded text-faint outline-none transition hover:bg-panel-2 hover:text-ink focus-visible:ring-2 focus-visible:ring-accent/35"
          >
            <FolderPlus size={13} />
          </button>
        </div>
      ) : null}

      <div
        className="min-h-0 flex-1 overflow-y-auto p-2"
        onDragOver={(event) => {
          if (!draggingSavedId) return
          event.preventDefault()
        }}
        onDrop={(event) => {
          if (!draggingSavedId) return
          if (event.target === event.currentTarget) handleDropOnRoot(event)
        }}
      >
        {tab === 'history' ? (
          workspace.history.length ? (
            <div className="space-y-1">
              {workspace.history.map((entry) => {
                const errored = Boolean(entry.error)
                const color = entry.status
                  ? errored
                    ? 'var(--warning)'
                    : statusColorVar(entry.status)
                  : 'var(--danger)'
                return (
                  <div key={entry.id} className="group relative">
                    <button
                      type="button"
                      onClick={() => onLoadRequest(entry.request, null)}
                      title={
                        entry.error
                          ? `${requestDisplayUrl(entry.request)}\n${entry.error}`
                          : requestDisplayUrl(entry.request)
                      }
                      className="w-full rounded-lg border border-transparent px-2 py-2 pr-7 text-left outline-none transition hover:border-line hover:bg-panel-2 focus-visible:border-accent/40 focus-visible:bg-panel-2"
                    >
                      <div className="flex min-w-0 items-center gap-2">
                        <MethodBadge method={entry.request.method} className="min-w-[44px]" />
                        <span className="min-w-0 flex-1 truncate font-mono text-[11px] text-ink">
                          {requestDisplayUrl(entry.request)}
                        </span>
                      </div>
                      <div className="mt-1.5 flex items-center gap-2 pl-0.5 text-[10px] text-faint">
                        <span>{formatRelativeTime(entry.at)}</span>
                        <span className="text-line-strong">·</span>
                        <span className="inline-flex items-center gap-1" style={{ color }}>
                          <span className="size-1.5 rounded-full" style={{ backgroundColor: color }} />
                          {entry.status || 'ERR'}
                        </span>
                        {typeof entry.duration === 'number' ? (
                          <>
                            <span className="text-line-strong">·</span>
                            <span>{Math.round(entry.duration)} ms</span>
                          </>
                        ) : null}
                      </div>
                    </button>
                    <button
                      type="button"
                      aria-label="删除历史"
                      title="删除历史"
                      onClick={() => removeHistory(entry.id)}
                      className="absolute right-1 top-1 flex size-6 items-center justify-center rounded text-faint opacity-0 outline-none transition hover:bg-danger/10 hover:text-danger focus-visible:opacity-100 focus-visible:ring-2 focus-visible:ring-accent/35 group-hover:opacity-100"
                    >
                      <Trash2 size={12} />
                    </button>
                  </div>
                )
              })}
            </div>
          ) : (
            <EmptyState
              icon={<Clock3 size={24} />}
              title="暂无历史记录"
              description="发送请求后会自动记录在这里"
            />
          )
        ) : hasCollections ? (
          <div className="space-y-0.5">
            {rootFolders.map((folder) => renderFolder(folder, 0))}
            {rootRequests.map((item) => renderRequest(item, 0))}
            {draggingSavedId ? (
              <div
                onDragOver={(event) => {
                  event.preventDefault()
                  event.stopPropagation()
                  event.dataTransfer.dropEffect = 'move'
                  setDropTarget('root')
                }}
                onDragLeave={(event) => {
                  event.stopPropagation()
                  setDropTarget((current) => (current === 'root' ? null : current))
                }}
                onDrop={(event) => {
                  event.stopPropagation()
                  handleDropOnRoot(event)
                }}
                className={cn(
                  'mt-2 rounded-lg border border-dashed px-2 py-2 text-center text-[10px] transition-colors',
                  dropTarget === 'root'
                    ? 'border-accent bg-accent-soft text-accent'
                    : 'border-line text-faint'
                )}
              >
                拖到这里移到根级
              </div>
            ) : null}
          </div>
        ) : (
          <EmptyState
            icon={<Bookmark size={24} />}
            title="暂无收藏"
            description="点击目录栏的 + 新建文件夹，保存请求后可拖动归入目录"
          />
        )}
      </div>

      <div className="flex h-9 shrink-0 items-center justify-between border-t border-line px-3">
        <span className="text-[10px] text-faint">Ctrl + Enter 发送</span>
        {tab === 'history' && workspace.history.length > 0 ? (
          <button
            type="button"
            onClick={() => setClearOpen(true)}
            className="text-[10px] text-faint outline-none transition hover:text-danger focus-visible:text-danger"
          >
            清空
          </button>
        ) : (
          <span className="text-[10px] text-faint">{workspace.saved.length} 条收藏</span>
        )}
      </div>

      <ConfirmDialog
        open={clearOpen}
        title="清空历史记录"
        message="所有历史请求记录将被删除，收藏和当前请求不受影响。确定清空吗？"
        confirmLabel="清空历史"
        onCancel={() => setClearOpen(false)}
        onConfirm={() => {
          clearHistory()
          setClearOpen(false)
          toast.success('历史记录已清空')
        }}
      />

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        title="删除收藏"
        message={`确定删除收藏「${deleteTarget?.name ?? ''}」吗？其中的请求样例也会一并删除，此操作无法恢复。`}
        confirmLabel="删除收藏"
        onCancel={() => setDeleteSavedId(null)}
        onConfirm={() => {
          if (deleteSavedId) removeSaved(deleteSavedId)
          setDeleteSavedId(null)
          toast.success('收藏已删除')
        }}
      />

      <ConfirmDialog
        open={Boolean(folderTarget)}
        title="删除文件夹"
        message={`确定删除文件夹「${folderTarget?.name ?? ''}」吗？其子文件夹和其中的 ${
          folderTarget ? countFolderRequests(folderTarget.id) : 0
        } 个收藏将一并删除，此操作无法恢复。`}
        confirmLabel="删除文件夹"
        onCancel={() => setDeleteFolderId(null)}
        onConfirm={() => {
          if (deleteFolderId) deleteFolder(deleteFolderId)
          setDeleteFolderId(null)
          toast.success('文件夹已删除')
        }}
      />

      <PromptDialog
        open={Boolean(folderPrompt)}
        title={folderPrompt?.mode === 'rename' ? '重命名文件夹' : '新建文件夹'}
        description={
          folderPrompt?.mode === 'rename'
            ? '修改后的名称会立即生效。'
            : folderPrompt?.parentId
              ? '将在所选文件夹下创建子文件夹。'
              : '将在收藏根级创建文件夹，可拖动收藏请求归入目录。'
        }
        label="文件夹名称"
        initialValue={folderPrompt?.mode === 'rename' ? folderPrompt.name : '新建文件夹'}
        placeholder="例如：用户中心"
        submitLabel={folderPrompt?.mode === 'rename' ? '保存' : '创建'}
        onCancel={() => setFolderPrompt(null)}
        onSubmit={submitFolderPrompt}
      />

      <PromptDialog
        open={Boolean(exampleTarget)}
        title="保存请求样例"
        description="保存当前请求栏中的内容作为该收藏的样例，之后可随时加载回请求栏。"
        label="样例名称"
        initialValue={
          exampleTarget
            ? `${exampleTarget.name} 样例 ${exampleTarget.examples.length + 1}`
            : ''
        }
        placeholder="例如：正常响应"
        submitLabel="保存样例"
        onCancel={() => setExampleTarget(null)}
        onSubmit={submitExample}
      />
    </aside>
  )
}

function EmptyState({
  icon,
  title,
  description
}: {
  icon: ReactNode
  title: string
  description: string
}) {
  return (
    <div className="flex h-full min-h-[220px] flex-col items-center justify-center px-5 text-center">
      <div className="mb-3 flex size-11 items-center justify-center rounded-xl border border-line bg-panel-2 text-faint">
        {icon}
      </div>
      <div className="text-[12px] font-medium text-muted">{title}</div>
      <p className="mt-1 max-w-[190px] text-[10.5px] leading-4 text-faint">{description}</p>
    </div>
  )
}
