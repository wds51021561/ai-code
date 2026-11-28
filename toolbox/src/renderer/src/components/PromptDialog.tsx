import { useEffect, useRef, useState } from 'react'
import { Button, inputClass } from './Button'
import { Modal } from './Modal'

interface PromptDialogProps {
  open: boolean
  title: string
  description?: string
  label: string
  initialValue?: string
  placeholder?: string
  submitLabel?: string
  onCancel: () => void
  onSubmit: (value: string) => void
}

export function PromptDialog({
  open,
  title,
  description,
  label,
  initialValue = '',
  placeholder,
  submitLabel = '确定',
  onCancel,
  onSubmit
}: PromptDialogProps) {
  const [value, setValue] = useState(initialValue)
  const inputRef = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (!open) return
    setValue(initialValue)
    const timer = window.setTimeout(() => {
      inputRef.current?.focus()
      inputRef.current?.select()
    }, 40)
    return () => window.clearTimeout(timer)
  }, [open, initialValue])

  const submit = (): void => {
    const trimmed = value.trim()
    if (!trimmed) return
    onSubmit(trimmed)
  }

  return (
    <Modal
      open={open}
      onClose={onCancel}
      title={title}
      description={description}
      width="sm"
      footer={
        <>
          <Button variant="ghost" onClick={onCancel}>
            取消
          </Button>
          <Button variant="primary" onClick={submit} disabled={!value.trim()}>
            {submitLabel}
          </Button>
        </>
      }
    >
      <label className="mb-1.5 block text-[11px] font-medium text-muted">{label}</label>
      <input
        ref={inputRef}
        value={value}
        onChange={(event) => setValue(event.target.value)}
        onKeyDown={(event) => {
          if (event.key === 'Enter') {
            event.preventDefault()
            submit()
          }
        }}
        placeholder={placeholder}
        className={inputClass}
      />
    </Modal>
  )
}
