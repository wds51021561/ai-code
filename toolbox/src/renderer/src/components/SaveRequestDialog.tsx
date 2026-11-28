import { useEffect, useMemo, useRef, useState } from 'react'
import type { SavedFolder } from '@shared/types'
import { Button, inputClass } from './Button'
import { FilterableSelect } from './FilterableSelect'
import { Modal } from './Modal'

interface SaveRequestDialogProps {
  open: boolean
  initialName: string
  initialFolderId: string | null
  folders: SavedFolder[]
  updating: boolean
  onCancel: () => void
  onSave: (name: string, folderId: string | null) => void
}

function buildFolderOptions(
  folders: SavedFolder[]
): Array<{ value: string; label: string }> {
  const children = new Map<string | null, SavedFolder[]>()
  for (const folder of folders) {
    const key = folder.parentId ?? null
    children.set(key, [...(children.get(key) ?? []), folder])
  }

  const options: Array<{ value: string; label: string }> = [{ value: '', label: '根级（无目录）' }]
  const walk = (parentId: string | null, prefix: string, visited: Set<string>): void => {
    for (const folder of children.get(parentId) ?? []) {
      if (visited.has(folder.id)) continue
      const label = prefix ? `${prefix} / ${folder.name}` : folder.name
      options.push({ value: folder.id, label })
      walk(folder.id, label, new Set([...visited, folder.id]))
    }
  }
  walk(null, '', new Set())
  return options
}

export function SaveRequestDialog({
  open,
  initialName,
  initialFolderId,
  folders,
  updating,
  onCancel,
  onSave
}: SaveRequestDialogProps) {
  const [name, setName] = useState(initialName)
  const [folderId, setFolderId] = useState(initialFolderId ?? '')
  const inputRef = useRef<HTMLInputElement>(null)
  const folderOptions = useMemo(() => buildFolderOptions(folders), [folders])

  useEffect(() => {
    if (!open) return
    setName(initialName)
    setFolderId(initialFolderId ?? '')
    const timer = window.setTimeout(() => {
      inputRef.current?.focus()
      inputRef.current?.select()
    }, 40)
    return () => window.clearTimeout(timer)
  }, [open, initialName, initialFolderId])

  const submit = (): void => {
    const trimmed = name.trim()
    if (!trimmed) return
    onSave(trimmed, folderId || null)
  }

  return (
    <Modal
      open={open}
      onClose={onCancel}
      title={updating ? '更新收藏' : '保存请求'}
      description={
        updating
          ? '将覆盖当前收藏的请求内容，名称和目录也可以一并修改。'
          : '保存到左侧收藏目录，方便下次快速打开。'
      }
      width="sm"
      footer={
        <>
          <Button variant="ghost" onClick={onCancel}>
            取消
          </Button>
          <Button variant="primary" onClick={submit} disabled={!name.trim()}>
            {updating ? '更新' : '保存'}
          </Button>
        </>
      }
    >
      <label className="mb-1.5 block text-[11px] font-medium text-muted">请求名称</label>
      <input
        ref={inputRef}
        value={name}
        onChange={(event) => setName(event.target.value)}
        onKeyDown={(event) => {
          if (event.key === 'Enter') {
            event.preventDefault()
            submit()
          }
        }}
        placeholder="例如：获取用户详情"
        className={inputClass}
      />

      <label className="mb-1.5 mt-4 block text-[11px] font-medium text-muted">保存到目录</label>
      <FilterableSelect
        value={folderId}
        onChange={setFolderId}
        options={folderOptions}
        searchPlaceholder="搜索目录..."
        emptyText="没有匹配的目录"
        ariaLabel="保存到目录"
        className="w-full text-[12px]"
        menuMinWidth={260}
      />
      <p className="mt-1.5 text-[10.5px] leading-4 text-faint">
        选择根级或任意层级的文件夹；保存后也可以在收藏列表中拖动调整。
      </p>
    </Modal>
  )
}
