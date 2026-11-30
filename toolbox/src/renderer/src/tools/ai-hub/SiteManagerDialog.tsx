import { Eraser, Plus, RotateCcw, Trash2 } from 'lucide-react'
import { useEffect, useState } from 'react'
import { toast } from 'sonner'
import {
  AI_SITE_COLORS,
  createDefaultAiSites,
  normalizeAiSites,
  normalizeAiSiteUrl
} from '@shared/ai-sites'
import { makeId } from '@shared/defaults'
import type { AiSiteConfig } from '@shared/types'
import { Button, inputClass } from '../../components/Button'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Modal } from '../../components/Modal'
import { useAppStore } from '../../store/useAppStore'

interface SiteManagerDialogProps {
  open: boolean
  onClose: () => void
  onClearSiteData: (site: AiSiteConfig) => Promise<void>
}

function createSite(index: number): AiSiteConfig {
  return {
    id: makeId('ai'),
    name: '',
    url: '',
    color: AI_SITE_COLORS[index % AI_SITE_COLORS.length],
    enabled: true
  }
}

export function SiteManagerDialog({ open, onClose, onClearSiteData }: SiteManagerDialogProps) {
  const sites = useAppStore((state) => state.workspace.aiSites)
  const setAiSites = useAppStore((state) => state.setAiSites)
  const [draft, setDraft] = useState<AiSiteConfig[]>([])
  const [clearTarget, setClearTarget] = useState<AiSiteConfig | null>(null)
  const [clearing, setClearing] = useState(false)

  useEffect(() => {
    if (!open) {
      setClearTarget(null)
      return
    }
    setDraft(sites.map((site) => ({ ...site })))
  }, [open, sites])

  const existingIds = new Set(sites.map((site) => site.id))

  const updateSite = (id: string, patch: Partial<AiSiteConfig>): void => {
    setDraft((previous) =>
      previous.map((site) => (site.id === id ? { ...site, ...patch } : site))
    )
  }

  const addSite = (): void => {
    setDraft((previous) => [...previous, createSite(previous.length)])
  }

  const removeSite = (id: string): void => {
    setDraft((previous) => previous.filter((site) => site.id !== id))
  }

  const resetDefaults = (): void => {
    setDraft(createDefaultAiSites())
  }

  const save = (): void => {
    const missingUrl = draft.find((site) => !site.url.trim())
    if (missingUrl) {
      toast.error('站点地址不能为空', {
        description: missingUrl.name.trim() || '未命名站点'
      })
      return
    }

    const invalid = draft.find((site) => !normalizeAiSiteUrl(site.url))
    if (invalid) {
      toast.error('站点地址无效', {
        description: `${invalid.name.trim() || '未命名站点'} 必须使用以 https:// 开头的完整地址`
      })
      return
    }

    const normalized = normalizeAiSites(draft)
    setAiSites(normalized)
    onClose()
    toast.success('AI 站点已保存', { description: `共 ${normalized.length} 个站点` })
  }

  const confirmClear = async (): Promise<void> => {
    if (!clearTarget || clearing) return
    const target = clearTarget
    setClearing(true)
    try {
      await onClearSiteData(target)
      setClearTarget(null)
      toast.success('登录数据已清除', {
        description: target.name.trim() || '站点'
      })
    } catch (error) {
      toast.error('清除失败', { description: (error as Error).message })
    } finally {
      setClearing(false)
    }
  }

  return (
    <>
      <Modal
        open={open}
        onClose={onClose}
        title="管理 AI 站点"
        description="每个站点使用独立的持久化登录态；切换站点时最多保留 3 个页面实例。"
        width="lg"
        footer={
          <>
            <Button
              variant="ghost"
              size="sm"
              icon={<RotateCcw size={13} />}
              className="mr-auto"
              onClick={resetDefaults}
            >
              恢复默认站点
            </Button>
            <Button variant="ghost" onClick={onClose}>
              取消
            </Button>
            <Button variant="primary" onClick={save}>
              保存
            </Button>
          </>
        }
      >
        <div className="mb-3 flex items-center justify-between gap-3">
          <div className="text-[11px] text-faint">
            共 {draft.length} 个站点，已启用 {draft.filter((site) => site.enabled).length} 个
          </div>
          <Button variant="secondary" size="sm" icon={<Plus size={13} />} onClick={addSite}>
            添加自定义站点
          </Button>
        </div>

        {draft.length === 0 ? (
          <div className="rounded-xl border border-dashed border-line bg-panel-2/40 px-4 py-10 text-center">
            <div className="text-[13px] font-medium text-ink">还没有站点</div>
            <div className="mt-1 text-[11px] text-faint">
              添加一个网页 AI 地址，或点击「恢复默认站点」
            </div>
          </div>
        ) : (
          <div className="space-y-2.5">
            {draft.map((site) => (
              <div
                key={site.id}
                className="rounded-xl border border-line bg-panel-2/35 p-3"
              >
                <div className="flex items-start gap-2.5">
                  <input
                    type="color"
                    value={site.color}
                    onChange={(event) => updateSite(site.id, { color: event.target.value })}
                    title="站点主题色"
                    className="mt-0.5 size-8 shrink-0 cursor-pointer rounded-md border border-line bg-panel-2 p-0.5"
                  />

                  <div className="grid min-w-0 flex-1 gap-2 md:grid-cols-[minmax(0,0.75fr)_minmax(0,1.6fr)]">
                    <input
                      value={site.name}
                      onChange={(event) => updateSite(site.id, { name: event.target.value })}
                      placeholder="站点名称（留空使用域名）"
                      className={inputClass}
                      aria-label="站点名称"
                    />
                    <input
                      value={site.url}
                      onChange={(event) => updateSite(site.id, { url: event.target.value })}
                      placeholder="https://example.com/"
                      className={inputClass}
                      aria-label="站点地址"
                      spellCheck={false}
                    />
                  </div>

                  <label className="mt-2 flex shrink-0 cursor-pointer items-center gap-1.5 text-[11px] text-muted">
                    <input
                      type="checkbox"
                      checked={site.enabled}
                      onChange={(event) =>
                        updateSite(site.id, { enabled: event.target.checked })
                      }
                      className="accent-accent"
                    />
                    启用
                  </label>

                  <Button
                    variant="ghost"
                    size="icon-sm"
                    title="清除该站点的登录数据"
                    aria-label="清除该站点的登录数据"
                    disabled={!existingIds.has(site.id)}
                    onClick={() => setClearTarget(site)}
                  >
                    <Eraser size={14} />
                  </Button>
                  <Button
                    variant="ghost"
                    size="icon-sm"
                    title="删除站点"
                    aria-label="删除站点"
                    onClick={() => removeSite(site.id)}
                  >
                    <Trash2 size={14} />
                  </Button>
                </div>
              </div>
            ))}
          </div>
        )}

        <p className="mt-4 text-[11px] leading-5 text-faint">
          删除站点不会自动删除已保存的 Cookie，可先用行尾的清除按钮清理。部分站点（例如使用 Google
          账号登录的 Gemini）可能不允许在嵌入式页面中登录，请使用页签工具栏的「在浏览器打开」。
        </p>
      </Modal>

      <ConfirmDialog
        open={open && Boolean(clearTarget)}
        title="清除登录数据"
        message={
          clearTarget
            ? `确定要清除「${clearTarget.name.trim() || clearTarget.url}」的 Cookie 与本地存储吗？该站点会退出登录。`
            : ''
        }
        confirmLabel={clearing ? '清除中...' : '清除'}
        onCancel={() => setClearTarget(null)}
        onConfirm={() => void confirmClear()}
      />
    </>
  )
}
