import {
  BrowserWindow,
  ipcMain,
  session,
  shell,
  type BrowserWindowConstructorOptions,
  type Session,
  type WebContents
} from 'electron'
import {
  isAiSitePartition,
  isAllowedAiPermission,
  isAllowedNavigationUrl,
  isHttpUrl,
  isHttpsUrl,
  buildChromeUserAgent
} from './security'

type WindowOpenResult =
  | { action: 'allow'; overrideBrowserWindowOptions: BrowserWindowConstructorOptions }
  | { action: 'deny' }

const configuredSessions = new WeakSet<Session>()

function configureAiSession(aiSession: Session): void {
  if (configuredSessions.has(aiSession)) return
  configuredSessions.add(aiSession)

  aiSession.setUserAgent(buildChromeUserAgent())
  aiSession.setPermissionRequestHandler((_webContents, permission, callback) => {
    callback(isAllowedAiPermission(permission))
  })
  aiSession.setPermissionCheckHandler((_webContents, permission) => {
    return isAllowedAiPermission(permission)
  })
}

function guardNavigation(contents: WebContents): void {
  contents.on('will-navigate', (event, url) => {
    if (!isAllowedNavigationUrl(url)) event.preventDefault()
  })
  contents.on('will-redirect', (event, url) => {
    if (!isAllowedNavigationUrl(url)) event.preventDefault()
  })
  // 任何 guest 页面都不允许再嵌套 webview
  contents.on('will-attach-webview', (event) => {
    event.preventDefault()
  })
}

function allowChildWindow(
  url: string,
  parent: BrowserWindow,
  aiSession: Session
): WindowOpenResult {
  if (!isAllowedNavigationUrl(url)) {
    return { action: 'deny' }
  }

  return {
    action: 'allow',
    overrideBrowserWindowOptions: {
      parent,
      width: 520,
      height: 760,
      minWidth: 380,
      minHeight: 480,
      autoHideMenuBar: true,
      backgroundColor: '#0a0c10',
      webPreferences: {
        session: aiSession,
        contextIsolation: true,
        nodeIntegration: false,
        sandbox: true,
        webSecurity: true,
        webviewTag: false
      }
    }
  }
}

function hardenGuest(guest: WebContents, mainWindow: BrowserWindow): void {
  guardNavigation(guest)

  guest.setWindowOpenHandler(({ url }) => allowChildWindow(url, mainWindow, guest.session))

  guest.on('did-create-window', (child) => {
    if (child.isDestroyed()) return
    child.setMenu(null)
    guardNavigation(child.webContents)
    child.webContents.setWindowOpenHandler(({ url }) =>
      allowChildWindow(url, child, guest.session)
    )
  })
}

/** 校验并加固主窗口里的每一个 AI <webview> */
export function registerAiWindow(mainWindow: BrowserWindow): void {
  mainWindow.webContents.on('will-attach-webview', (event, webPreferences, params) => {
    const partition = params.partition || webPreferences.partition || ''
    if (!isAiSitePartition(partition) || !isHttpsUrl(params.src)) {
      event.preventDefault()
      return
    }

    // 远程页面不得携带 preload，也不得自行放宽安全选项
    delete webPreferences.preload
    delete webPreferences.enableBlinkFeatures
    delete webPreferences.disableBlinkFeatures
    delete params.useragent
    webPreferences.nodeIntegration = false
    webPreferences.nodeIntegrationInSubFrames = false
    webPreferences.nodeIntegrationInWorker = false
    webPreferences.contextIsolation = true
    webPreferences.sandbox = true
    webPreferences.webSecurity = true
    webPreferences.allowRunningInsecureContent = false
    webPreferences.experimentalFeatures = false
    webPreferences.plugins = false
    webPreferences.safeDialogs = true
    webPreferences.navigateOnDragDrop = false
    webPreferences.webviewTag = false

    configureAiSession(session.fromPartition(partition))
  })

  mainWindow.webContents.on('did-attach-webview', (_event, guest) => {
    hardenGuest(guest, mainWindow)
  })
}

export function registerAiIpc(): void {
  ipcMain.handle('ai:open-external', async (_event, url: unknown) => {
    if (!isHttpUrl(url)) return false
    await shell.openExternal(url)
    return true
  })

  ipcMain.handle('ai:clear-site-data', async (_event, partition: unknown) => {
    if (!isAiSitePartition(partition)) {
      throw new Error('无效的 AI 站点分区')
    }
    const aiSession = session.fromPartition(partition)
    await aiSession.clearStorageData()
    await aiSession.clearCache()
    return true
  })
}
