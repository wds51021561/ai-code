import { AlertTriangle, ExternalLink, Loader2, RefreshCw } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { aiSitePartition } from '@shared/ai-sites'
import type { AiSiteConfig } from '@shared/types'
import { Button } from '../../components/Button'
import { cn } from '../../lib/utils'

interface WebviewElement extends HTMLElement {
  getURL(): string
  reload(): void
  stop(): void
  loadURL(url: string): Promise<void>
  openDevTools(): void
}

interface DidFailLoadEvent extends Event {
  errorCode: number
  errorDescription: string
  validatedURL: string
  isMainFrame: boolean
}

interface RenderProcessGoneEvent extends Event {
  details?: { reason?: string }
}

export interface SiteWebviewHandle {
  reload: () => void
  getCurrentUrl: () => string
  openDevTools: () => void
}

interface SiteWebviewProps {
  site: AiSiteConfig
  onReady: (handle: SiteWebviewHandle | null) => void
}

export function SiteWebview({ site, onReady }: SiteWebviewProps) {
  const hostRef = useRef<HTMLDivElement>(null)
  const viewRef = useRef<WebviewElement | null>(null)
  const onReadyRef = useRef(onReady)
  const [ready, setReady] = useState(false)
  const [error, setError] = useState<{ code: number; description: string } | null>(null)

  useEffect(() => {
    onReadyRef.current = onReady
  }, [onReady])

  useEffect(() => {
    const host = hostRef.current
    if (!host) return

    let disposed = false
    setReady(false)
    setError(null)

    const view = document.createElement('webview') as WebviewElement
    viewRef.current = view
    view.setAttribute('src', site.url)
    view.setAttribute('partition', aiSitePartition(site.id))
    view.setAttribute('allowpopups', '')
    view.setAttribute('webpreferences', 'nodeIntegration=no, contextIsolation=yes, sandbox=yes')
    view.className = 'h-full w-full'
    view.style.display = 'flex'

    const handleDomReady = (): void => {
      if (disposed) return
      setReady(true)
      setError(null)
    }

    const handleFailLoad = (event: Event): void => {
      if (disposed) return
      const detail = event as DidFailLoadEvent
      // -3 是用户主动停止或页面跳转导致的取消，不作为错误展示
      if (!detail.isMainFrame || detail.errorCode === -3) return
      setReady(false)
      setError({
        code: detail.errorCode,
        description: detail.errorDescription || '无法打开该站点'
      })
    }

    const handleFinishLoad = (): void => {
      if (disposed) return
      setReady(true)
      setError(null)
    }

    const handleGone = (event: Event): void => {
      if (disposed) return
      const detail = event as RenderProcessGoneEvent
      setReady(false)
      setError({
        code: -1,
        description: detail.details?.reason ? `页面进程已退出（${detail.details.reason}）` : '页面进程已退出'
      })
    }

    view.addEventListener('dom-ready', handleDomReady)
    view.addEventListener('did-finish-load', handleFinishLoad)
    view.addEventListener('did-fail-load', handleFailLoad)
    view.addEventListener('render-process-gone', handleGone)
    host.appendChild(view)

    const handle: SiteWebviewHandle = {
      reload: () => {
        try {
          view.reload()
        } catch {
          // 页面尚未 attach 时忽略
        }
      },
      getCurrentUrl: () => {
        try {
          const current = view.getURL()
          return current.startsWith('https://') ? current : site.url
        } catch {
          return site.url
        }
      },
      openDevTools: () => {
        try {
          view.openDevTools()
        } catch {
          // 页面尚未 attach 时忽略
        }
      }
    }
    onReadyRef.current(handle)

    return () => {
      disposed = true
      onReadyRef.current(null)
      view.removeEventListener('dom-ready', handleDomReady)
      view.removeEventListener('did-finish-load', handleFinishLoad)
      view.removeEventListener('did-fail-load', handleFailLoad)
      view.removeEventListener('render-process-gone', handleGone)
      try {
        view.stop()
      } catch {
        // 忽略未 attach 时的 stop 调用
      }
      view.remove()
      viewRef.current = null
      host.replaceChildren()
    }
  }, [site.id, site.url])

  const retry = (): void => {
    const view = viewRef.current
    if (!view) return
    setError(null)
    setReady(false)
    void view.loadURL(site.url).catch(() => {
      setError({ code: -1, description: '重试失败，请检查网络或代理' })
    })
  }

  const openExternal = (): void => {
    void window.toolbox.ai.openExternal(site.url)
  }

  return (
    <div className="absolute inset-0 bg-canvas">
      <div
        ref={hostRef}
        className={cn('absolute inset-0 bg-panel', ready && !error ? 'visible' : 'invisible')}
      />

      {!ready && !error ? (
        <div className="absolute inset-0 flex flex-col items-center justify-center bg-canvas">
          <div
            className="flex size-12 items-center justify-center rounded-2xl text-[17px] font-semibold text-white shadow-lg"
            style={{ background: site.color }}
          >
            {site.name.slice(0, 1)}
          </div>
          <div className="mt-4 flex items-center gap-2 text-[12px] text-muted">
            <Loader2 size={14} className="animate-spin text-accent" />
            正在加载 {site.name}
          </div>
          <div className="mt-1.5 max-w-[380px] truncate text-[11px] text-faint">{site.url}</div>
        </div>
      ) : null}

      {error ? (
        <div className="absolute inset-0 flex flex-col items-center justify-center bg-canvas px-6">
          <div className="flex size-12 items-center justify-center rounded-2xl bg-danger/10 text-danger">
            <AlertTriangle size={22} />
          </div>
          <div className="mt-4 text-[13px] font-medium text-ink">页面加载失败</div>
          <div className="mt-1 max-w-[460px] text-center text-[12px] leading-5 text-muted">
            {error.description}
            {error.code > 0 ? `（错误码 ${error.code}）` : ''}
          </div>
          <div className="mt-4 flex items-center gap-2">
            <Button size="sm" icon={<RefreshCw size={13} />} onClick={retry}>
              重试
            </Button>
            <Button
              size="sm"
              variant="ghost"
              icon={<ExternalLink size={13} />}
              onClick={openExternal}
            >
              在浏览器打开
            </Button>
          </div>
          <p className="mt-4 max-w-[480px] text-center text-[11px] leading-5 text-faint">
            如果站点要求登录或启用了风控，内嵌页面可能无法完成验证，建议使用系统浏览器。
          </p>
        </div>
      ) : null}
    </div>
  )
}
