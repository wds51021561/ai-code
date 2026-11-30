import { Bug, Eraser, ExternalLink, RefreshCw, Settings2, Sparkles } from 'lucide-react'
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { toast } from 'sonner'
import { aiSitePartition } from '@shared/ai-sites'
import type { AiSiteConfig } from '@shared/types'
import { Button } from '../../components/Button'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { cn } from '../../lib/utils'
import { useAppStore } from '../../store/useAppStore'
import { SiteManagerDialog } from './SiteManagerDialog'
import { SiteWebview, type SiteWebviewHandle } from './SiteWebview'

const MAX_LIVE_SITES = 3
const ACTIVE_SITE_KEY = 'toolbox.ai.activeSiteId'

function readActiveSiteId(): string | null {
  try {
    return window.localStorage.getItem(ACTIVE_SITE_KEY)
  } catch {
    return null
  }
}

function saveActiveSiteId(siteId: string | null): void {
  try {
    if (siteId) window.localStorage.setItem(ACTIVE_SITE_KEY, siteId)
    else window.localStorage.removeItem(ACTIVE_SITE_KEY)
  } catch {
    // localStorage 不可用时仅影响上次页签记忆
  }
}

export default function AiHub() {
  const sites = useAppStore((state) => state.workspace.aiSites)
  const enabledSites = useMemo(() => sites.filter((site) => site.enabled), [sites])
  const [activeSiteId, setActiveSiteId] = useState<string | null>(() => {
    const remembered = readActiveSiteId()
    if (remembered && sites.some((site) => site.enabled && site.id === remembered)) {
      return remembered
    }
    return sites.find((site) => site.enabled)?.id ?? null
  })
  const [liveIds, setLiveIds] = useState<string[]>([])
  const [managerOpen, setManagerOpen] = useState(false)
  const [clearTarget, setClearTarget] = useState<AiSiteConfig | null>(null)
  const [clearing, setClearing] = useState(false)
  const handlesRef = useRef(new Map<string, SiteWebviewHandle>())

  const activeSite = enabledSites.find((site) => site.id === activeSiteId) ?? null

  useEffect(() => {
    if (activeSiteId && enabledSites.some((site) => site.id === activeSiteId)) return
    setActiveSiteId(enabledSites[0]?.id ?? null)
  }, [activeSiteId, enabledSites])

  useEffect(() => {
    saveActiveSiteId(activeSiteId)
  }, [activeSiteId])

  useEffect(() => {
    if (!activeSite) {
      setLiveIds((previous) => (previous.length === 0 ? previous : []))
      return
    }
    setLiveIds((previous) => {
      if (previous[previous.length - 1] === activeSite.id) return previous
      const next = [...previous.filter((id) => id !== activeSite.id), activeSite.id]
      return next.length > MAX_LIVE_SITES ? next.slice(next.length - MAX_LIVE_SITES) : next
    })
  }, [activeSite])

  useEffect(() => {
    const enabledIds = new Set(enabledSites.map((site) => site.id))
    setLiveIds((previous) => {
      const next = previous.filter((id) => enabledIds.has(id))
      return next.length === previous.length ? previous : next
    })
  }, [enabledSites])

  const handleReady = useCallback(
    (siteId: string, handle: SiteWebviewHandle | null): void => {
      if (handle) handlesRef.current.set(siteId, handle)
      else handlesRef.current.delete(siteId)
    },
    []
  )

  const clearSiteData = useCallback(async (site: AiSiteConfig): Promise<void> => {
    await window.toolbox.ai.clearSiteData(aiSitePartition(site.id))
    handlesRef.current.get(site.id)?.reload()
  }, [])

  const reloadActive = (): void => {
    if (!activeSite) return
    handlesRef.current.get(activeSite.id)?.reload()
  }

  const openActiveInBrowser = async (): Promise<void> => {
    if (!activeSite) return
    const url = handlesRef.current.get(activeSite.id)?.getCurrentUrl() ?? activeSite.url
    try {
      const opened = await window.toolbox.ai.openExternal(url)
      if (!opened) {
        toast.error('无法打开浏览器', { description: '当前页面地址无效' })
      }
    } catch (error) {
      toast.error('无法打开浏览器', { description: (error as Error).message })
    }
  }

  const openDevTools = (): void => {
    if (!activeSite) return
    handlesRef.current.get(activeSite.id)?.openDevTools()
  }

  const confirmClear = async (): Promise<void> => {
    if (!clearTarget || clearing) return
    const target = clearTarget
    setClearing(true)
    try {
      await clearSiteData(target)
      setClearTarget(null)
      toast.success('登录数据已清除', { description: target.name || target.url })
    } catch (error) {
      toast.error('清除失败', { description: (error as Error).message })
    } finally {
      setClearing(false)
    }
  }

  const renderedIds =
    activeSite && !liveIds.includes(activeSite.id) ? [...liveIds, activeSite.id] : liveIds

  return (
    <div className="flex h-full min-h-0 flex-col">
      <div className="flex h-[42px] shrink-0 items-center gap-2 border-b border-line bg-panel/80 px-2.5">
        <div className="flex min-w-0 flex-1 items-center gap-1 overflow-x-auto py-1">
          {enabledSites.map((site) => {
            const active = site.id === activeSite?.id
            return (
              <button
                key={site.id}
                type="button"
                onClick={() => setActiveSiteId(site.id)}
                title={site.url}
                className={cn(
                  'flex max-w-[180px] shrink-0 items-center gap-2 rounded-lg px-2.5 py-1.5 text-[12px] font-medium outline-none transition-all focus-visible:ring-2 focus-visible:ring-accent/35',
                  active
                    ? 'bg-elevated text-ink shadow-sm ring-1 ring-line'
                    : 'text-muted hover:bg-panel-2 hover:text-ink'
                )}
              >
                <span
                  className="size-2 shrink-0 rounded-full"
                  style={{ background: site.color }}
                />
                <span className="truncate">{site.name}</span>
              </button>
            )
          })}
          {enabledSites.length === 0 ? (
            <span className="px-2 text-[11px] text-faint">尚未启用 AI 站点</span>
          ) : null}
        </div>

        <div className="flex shrink-0 items-center gap-0.5">
          {activeSite ? (
            <>
              <Button
                variant="ghost"
                size="icon-sm"
                title="刷新当前页面"
                aria-label="刷新当前页面"
                onClick={reloadActive}
              >
                <RefreshCw size={14} />
              </Button>
              <Button
                variant="ghost"
                size="icon-sm"
                title="在系统浏览器打开当前页面"
                aria-label="在系统浏览器打开当前页面"
                onClick={() => void openActiveInBrowser()}
              >
                <ExternalLink size={14} />
              </Button>
              <Button
                variant="ghost"
                size="icon-sm"
                title="打开站点开发者工具"
                aria-label="打开站点开发者工具"
                onClick={openDevTools}
              >
                <Bug size={14} />
              </Button>
              <Button
                variant="ghost"
                size="icon-sm"
                title="清除当前站点登录数据"
                aria-label="清除当前站点登录数据"
                onClick={() => setClearTarget(activeSite)}
              >
                <Eraser size={14} />
              </Button>
              <div className="mx-1 h-4 w-px bg-line" />
            </>
          ) : null}

          <Button
            variant="ghost"
            size="icon-sm"
            title="管理 AI 站点"
            aria-label="管理 AI 站点"
            onClick={() => setManagerOpen(true)}
          >
            <Settings2 size={14} />
          </Button>
        </div>
      </div>

      <div className="relative min-h-0 flex-1 overflow-hidden bg-canvas">
        {renderedIds.map((id) => {
          const site = sites.find((item) => item.id === id)
          if (!site || !site.enabled) return null
          const active = site.id === activeSite?.id
          return (
            <div
              key={site.id}
              className={cn(
                'absolute inset-0',
                active ? 'z-10' : 'pointer-events-none invisible'
              )}
              aria-hidden={!active}
            >
              <SiteWebview
                site={site}
                onReady={(handle) => handleReady(site.id, handle)}
              />
            </div>
          )
        })}

        {enabledSites.length === 0 ? (
          <div className="absolute inset-0 flex items-center justify-center px-6">
            <div className="max-w-md text-center">
              <div className="mx-auto flex size-12 items-center justify-center rounded-2xl bg-accent-soft text-accent">
                <Sparkles size={22} />
              </div>
              <h2 className="mt-4 text-[14px] font-semibold text-ink">还没有启用的 AI 站点</h2>
              <p className="mt-1.5 text-[12px] leading-5 text-muted">
                在「管理 AI 站点」中启用内置站点，或添加自己的网页 AI 地址。每个站点会使用独立的登录态。
              </p>
              <Button
                variant="primary"
                size="sm"
                className="mt-4"
                icon={<Settings2 size={13} />}
                onClick={() => setManagerOpen(true)}
              >
                管理站点
              </Button>
            </div>
          </div>
        ) : null}
      </div>

      <ConfirmDialog
        open={Boolean(clearTarget)}
        title="清除登录数据"
        message={
          clearTarget
            ? `确定要清除「${clearTarget.name || clearTarget.url}」的 Cookie 与本地存储吗？该站点会退出登录。`
            : ''
        }
        confirmLabel={clearing ? '清除中...' : '清除'}
        onCancel={() => setClearTarget(null)}
        onConfirm={() => void confirmClear()}
      />

      <SiteManagerDialog
        open={managerOpen}
        onClose={() => setManagerOpen(false)}
        onClearSiteData={clearSiteData}
      />
    </div>
  )
}
