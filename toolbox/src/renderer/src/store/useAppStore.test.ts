import { beforeEach, describe, expect, it } from 'vitest'
import { createDefaultWorkspace } from '@shared/defaults'
import { useAppStore } from './useAppStore'

function resetStore(): void {
  useAppStore.getState().hydrate(createDefaultWorkspace())
}

describe('collection folders', () => {
  beforeEach(resetStore)

  it('creates nested folders and removes duplicate parents', () => {
    const root = useAppStore.getState().addFolder('用户中心')
    const child = useAppStore.getState().addFolder('账号', root)

    const folders = useAppStore.getState().workspace.folders
    expect(folders).toHaveLength(2)
    expect(folders.find((folder) => folder.id === child)?.parentId).toBe(root)
  })

  it('prevents moving a folder into itself or its descendants', () => {
    const root = useAppStore.getState().addFolder('用户中心')
    const child = useAppStore.getState().addFolder('账号', root)

    useAppStore.getState().moveFolder(child, child)
    expect(
      useAppStore.getState().workspace.folders.find((folder) => folder.id === child)?.parentId
    ).toBe(root)

    useAppStore.getState().moveFolder(root, child)
    expect(
      useAppStore.getState().workspace.folders.find((folder) => folder.id === root)?.parentId
    ).toBeNull()
  })

  it('deletes a folder together with descendants and their saved requests', () => {
    const root = useAppStore.getState().addFolder('用户中心')
    const child = useAppStore.getState().addFolder('账号', root)
    useAppStore.getState().updateDraft({ url: '/users' })
    useAppStore.getState().saveRequest('获取用户', null, child)

    useAppStore.getState().deleteFolder(root)

    expect(useAppStore.getState().workspace.folders).toEqual([])
    expect(useAppStore.getState().workspace.saved).toEqual([])
  })
})

describe('saved requests and examples', () => {
  beforeEach(resetStore)

  it('stores a request under the selected folder and keeps it in place on update', () => {
    const folder = useAppStore.getState().addFolder('用户中心')
    useAppStore.getState().updateDraft({ url: '/before' })
    const id = useAppStore.getState().saveRequest('获取用户', null, folder)
    useAppStore.getState().saveRequest('其他请求', null, folder)

    useAppStore.getState().updateDraft({ url: '/after' })
    useAppStore.getState().saveRequest('获取用户（更新）', id, folder)

    const saved = useAppStore.getState().workspace.saved
    expect(saved.map((item) => item.id)).toEqual([
      id,
      saved.find((item) => item.name === '其他请求')?.id
    ])
    expect(saved[0].folderId).toBe(folder)
    expect(saved[0].request.url).toBe('/after')
  })

  it('saves and removes independent request examples', () => {
    useAppStore.getState().updateDraft({ url: '/first' })
    const id = useAppStore.getState().saveRequest('获取用户')
    useAppStore.getState().addExample(id, '正常响应')

    useAppStore.getState().updateDraft({ url: '/second' })
    const exampleId = useAppStore.getState().addExample(id, '异常响应')
    if (!exampleId) throw new Error('样例保存失败')

    const saved = useAppStore.getState().workspace.saved[0]
    expect(saved.examples.map((example) => example.name)).toEqual(['正常响应', '异常响应'])
    expect(saved.examples[0].request.url).toBe('/first')
    expect(saved.examples[1].request.url).toBe('/second')

    useAppStore.getState().removeExample(id, exampleId)
    expect(useAppStore.getState().workspace.saved[0].examples).toHaveLength(1)
  })

  it('moves a saved request between folders and back to the root', () => {
    const folder = useAppStore.getState().addFolder('用户中心')
    const id = useAppStore.getState().saveRequest('获取用户')

    useAppStore.getState().moveSaved(id, folder)
    expect(useAppStore.getState().workspace.saved[0].folderId).toBe(folder)

    useAppStore.getState().moveSaved(id, null)
    expect(useAppStore.getState().workspace.saved[0].folderId).toBeNull()
  })
})

describe('AI sites', () => {
  beforeEach(resetStore)

  it('replaces the AI site list', () => {
    useAppStore.getState().setAiSites([
      {
        id: 'custom',
        name: '自定义 AI',
        url: 'https://ai.example.com/',
        color: '#7c9cff',
        enabled: true
      }
    ])

    expect(useAppStore.getState().workspace.aiSites).toEqual([
      {
        id: 'custom',
        name: '自定义 AI',
        url: 'https://ai.example.com/',
        color: '#7c9cff',
        enabled: true
      }
    ])
  })
})
