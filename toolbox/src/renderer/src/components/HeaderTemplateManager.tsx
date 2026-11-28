import { ListChecks, Plus, Trash2 } from 'lucide-react'
import { useEffect, useState } from 'react'
import { COMMON_HEADERS } from '@shared/header-suggestions'
import { cn } from '../lib/utils'
import { useAppStore } from '../store/useAppStore'
import { Button } from './Button'
import { ConfirmDialog } from './ConfirmDialog'
import { KeyValueEditor } from './KeyValueEditor'
import { Modal } from './Modal'

export function HeaderTemplateManager() {
  const open = useAppStore((state) => state.headerTemplateManagerOpen)
  const setOpen = useAppStore((state) => state.setHeaderTemplateManagerOpen)
  const workspace = useAppStore((state) => state.workspace)
  const addHeaderTemplate = useAppStore((state) => state.addHeaderTemplate)
  const updateHeaderTemplate = useAppStore((state) => state.updateHeaderTemplate)
  const deleteHeaderTemplate = useAppStore((state) => state.deleteHeaderTemplate)

  const [selectedId, setSelectedId] = useState(() => workspace.headerTemplates[0]?.id ?? '')
  const [deleteTarget, setDeleteTarget] = useState<string | null>(null)

  useEffect(() => {
    if (!open) return
    if (!workspace.headerTemplates.some((template) => template.id === selectedId)) {
      setSelectedId(workspace.headerTemplates[0]?.id ?? '')
    }
  }, [open, selectedId, workspace.headerTemplates])

  const selected =
    workspace.headerTemplates.find((template) => template.id === selectedId) ?? null
  const selectedHeaderCount = selected
    ? selected.headers.filter((header) => header.enabled && header.key.trim()).length
    : 0
  const deleteTargetTemplate =
    workspace.headerTemplates.find((template) => template.id === deleteTarget) ?? null

  const handleAdd = (): void => {
    setSelectedId(addHeaderTemplate())
  }

  const confirmDelete = (): void => {
    if (!deleteTarget) return
    deleteHeaderTemplate(deleteTarget)
    setDeleteTarget(null)
  }

  return (
    <>
      <Modal
        open={open}
        onClose={() => setOpen(false)}
        title="请求头模板"
        description="维护可复用的请求头模板。请求头名称和值均支持 {{变量}}，发送时按当前环境解析。"
        width="xl"
        noPadding
        footer={
          <div className="flex w-full items-center justify-between gap-3">
            <span className="text-[10.5px] text-faint">
              共 {workspace.headerTemplates.length} 个模板，随工作区一起导入 / 导出
            </span>
            <Button size="sm" onClick={() => setOpen(false)}>
              完成
            </Button>
          </div>
        }
      >
        <div className="flex h-[min(620px,calc(88vh-128px))] min-h-[420px]">
          <aside className="flex w-[238px] shrink-0 flex-col border-r border-line bg-panel-2/35">
            <div className="px-3 pb-2 pt-3 text-[10px] font-semibold uppercase tracking-wider text-faint">
              模板集合
            </div>
            <div className="min-h-0 flex-1 space-y-1 overflow-y-auto px-2 pb-2">
              {workspace.headerTemplates.map((template) => {
                const active = template.id === selectedId
                const count = template.headers.filter(
                  (header) => header.enabled && header.key.trim()
                ).length
                return (
                  <button
                    key={template.id}
                    type="button"
                    onClick={() => setSelectedId(template.id)}
                    className={cn(
                      'flex w-full items-center gap-2 rounded-lg border px-2.5 py-2 text-left outline-none transition',
                      active
                        ? 'border-accent/25 bg-accent-soft text-ink'
                        : 'border-transparent text-muted hover:bg-panel-2 hover:text-ink'
                    )}
                  >
                    <ListChecks size={14} className={active ? 'text-accent' : 'text-faint'} />
                    <span className="min-w-0 flex-1 truncate text-[12px] font-medium">
                      {template.name.trim() || '未命名模板'}
                    </span>
                    <span className="font-mono text-[9.5px] text-faint">{count}</span>
                  </button>
                )
              })}
              {workspace.headerTemplates.length === 0 ? (
                <div className="px-2 py-6 text-center text-[11px] text-faint">暂无模板</div>
              ) : null}
            </div>
            <div className="border-t border-line p-2">
              <Button
                size="sm"
                variant="ghost"
                className="w-full justify-start"
                icon={<Plus size={13} />}
                onClick={handleAdd}
              >
                新建模板
              </Button>
            </div>
          </aside>

          <section className="flex min-w-0 flex-1 flex-col">
            {selected ? (
              <>
                <div className="flex items-start justify-between gap-4 border-b border-line px-5 py-4">
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-3">
                      <input
                        value={selected.name}
                        onChange={(event) =>
                          updateHeaderTemplate(selected.id, { name: event.target.value })
                        }
                        className="h-8 w-full max-w-[320px] rounded-md border border-transparent bg-transparent px-1 text-[14px] font-semibold text-ink outline-none transition hover:border-line focus:border-accent/50 focus:bg-panel-2 focus:ring-2 focus:ring-accent/10"
                        placeholder="模板名称"
                      />
                      <span className="rounded-md bg-panel-2 px-1.5 py-0.5 font-mono text-[9.5px] text-muted">
                        {selectedHeaderCount} 个请求头
                      </span>
                    </div>
                    <p className="mt-1 text-[11.5px] leading-5 text-muted">
                      请求头名称和值都支持{' '}
                      <code className="rounded bg-panel-2 px-1 font-mono text-[10.5px] text-accent">
                        {'{{变量名}}'}
                      </code>
                      ，发送时按当前环境解析。
                    </p>
                  </div>
                  <Button
                    size="sm"
                    variant="ghost"
                    className="-mr-1 shrink-0 text-faint hover:text-danger"
                    aria-label="删除模板"
                    title="删除模板"
                    onClick={() => setDeleteTarget(selected.id)}
                  >
                    <Trash2 size={14} />
                  </Button>
                </div>

                <div className="min-h-0 flex-1 overflow-auto px-5 py-4">
                  <KeyValueEditor
                    items={selected.headers}
                    onChange={(headers) => updateHeaderTemplate(selected.id, { headers })}
                    keyPlaceholder="请求头"
                    valuePlaceholder="值，支持 {{变量}}"
                    keySuggestions={COMMON_HEADERS}
                  />
                </div>

                <div className="border-t border-line px-5 py-2.5 text-[10.5px] text-faint">
                  模板按列表顺序合并；与请求页手写请求头同名时，以手写值为准。
                </div>
              </>
            ) : (
              <div className="flex flex-1 flex-col items-center justify-center px-6 text-center">
                <div className="mb-3 flex size-12 items-center justify-center rounded-2xl border border-line bg-panel-2 text-faint">
                  <ListChecks size={22} />
                </div>
                <div className="text-[12.5px] font-medium text-muted">还没有请求头模板</div>
                <p className="mt-1.5 max-w-[320px] text-[10.5px] leading-5 text-faint">
                  创建模板后，可保存通用请求头，并在请求页面绑定多个模板。
                </p>
                <Button
                  size="sm"
                  variant="soft"
                  className="mt-4"
                  icon={<Plus size={13} />}
                  onClick={handleAdd}
                >
                  新建模板
                </Button>
              </div>
            )}
          </section>
        </div>
      </Modal>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        title="删除请求头模板"
        message={
          deleteTargetTemplate
            ? `删除「${deleteTargetTemplate.name.trim() || '未命名模板'}」后，所有请求中对该模板的绑定也会被移除。确定删除吗？`
            : '确定删除该模板吗？'
        }
        confirmLabel="删除模板"
        onCancel={() => setDeleteTarget(null)}
        onConfirm={confirmDelete}
      />
    </>
  )
}
