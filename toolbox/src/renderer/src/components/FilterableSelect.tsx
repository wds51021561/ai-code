import { Check, ChevronDown, Search } from 'lucide-react'
import {
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent,
  type ReactNode
} from 'react'
import { createPortal } from 'react-dom'
import { cn } from '../lib/utils'

export interface FilterableSelectOption {
  value: string
  label: string
  description?: string
  keywords?: string
  color?: string
  mono?: boolean
}

interface FilterableSelectProps {
  value: string
  options: FilterableSelectOption[]
  onChange: (value: string) => void
  placeholder?: string
  searchable?: boolean
  searchPlaceholder?: string
  emptyText?: string
  title?: string
  ariaLabel?: string
  className?: string
  menuClassName?: string
  menuMinWidth?: number
  leading?: ReactNode
  size?: 'sm' | 'md'
  disabled?: boolean
}

interface MenuPosition {
  left: number
  width: number
  top?: number
  bottom?: number
}

const sizeClass: Record<'sm' | 'md', string> = {
  sm: 'h-8',
  md: 'h-9'
}

const menuGap = 4
const viewportPadding = 8
const minSpaceBelow = 180
const menuMaxHeight = 300

export function FilterableSelect({
  value,
  options,
  onChange,
  placeholder = '请选择',
  searchable = true,
  searchPlaceholder = '搜索...',
  emptyText = '没有匹配的选项',
  title,
  ariaLabel,
  className,
  menuClassName,
  menuMinWidth = 0,
  leading,
  size = 'md',
  disabled = false
}: FilterableSelectProps) {
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState('')
  const [activeIndex, setActiveIndex] = useState(0)
  const [position, setPosition] = useState<MenuPosition | null>(null)
  const triggerRef = useRef<HTMLButtonElement>(null)
  const menuRef = useRef<HTMLDivElement>(null)
  const searchRef = useRef<HTMLInputElement>(null)
  const optionRefs = useRef<Array<HTMLButtonElement | null>>([])
  const menuId = useId()

  const selected = options.find((option) => option.value === value)
  const selectedLabel = selected?.label ?? (value ? value : '')
  const normalizedQuery = query.trim().toLowerCase()
  const filtered = useMemo(() => {
    if (!searchable || !normalizedQuery) return options
    const terms = normalizedQuery.split(/\s+/)
    return options.filter((option) => {
      const haystack =
        `${option.label} ${option.value} ${option.description ?? ''} ${option.keywords ?? ''}`.toLowerCase()
      return terms.every((term) => haystack.includes(term))
    })
  }, [options, normalizedQuery, searchable])

  const activeOptionIndex = filtered.length
    ? Math.min(activeIndex, filtered.length - 1)
    : -1

  const updatePosition = (): void => {
    const rect = triggerRef.current?.getBoundingClientRect()
    if (!rect) return
    const width = Math.max(rect.width, menuMinWidth)
    const left = Math.min(
      Math.max(rect.left, viewportPadding),
      Math.max(window.innerWidth - width - viewportPadding, viewportPadding)
    )
    const spaceBelow = window.innerHeight - rect.bottom - menuGap - viewportPadding
    const spaceAbove = rect.top - menuGap - viewportPadding
    if (spaceBelow < minSpaceBelow && spaceAbove > spaceBelow) {
      setPosition({ left, width, bottom: window.innerHeight - rect.top + menuGap })
    } else {
      setPosition({ left, width, top: rect.bottom + menuGap })
    }
  }

  const openMenu = (): void => {
    const selectedIndex = options.findIndex((option) => option.value === value)
    updatePosition()
    setQuery('')
    setActiveIndex(selectedIndex < 0 ? 0 : selectedIndex)
    setOpen(true)
  }

  const closeMenu = (focusTrigger = false): void => {
    setOpen(false)
    setQuery('')
    if (focusTrigger) {
      window.setTimeout(() => triggerRef.current?.focus(), 0)
    }
  }

  const choose = (option: FilterableSelectOption): void => {
    onChange(option.value)
    closeMenu(true)
  }

  useEffect(() => {
    if (!open) return
    const focusTimer = searchable
      ? window.setTimeout(() => searchRef.current?.focus(), 0)
      : undefined
    const onPointerDown = (event: PointerEvent): void => {
      const target = event.target as Node
      if (triggerRef.current?.contains(target) || menuRef.current?.contains(target)) return
      setOpen(false)
      setQuery('')
    }
    const onViewportChange = (): void => updatePosition()
    document.addEventListener('pointerdown', onPointerDown, true)
    window.addEventListener('resize', onViewportChange)
    window.addEventListener('scroll', onViewportChange, true)
    return () => {
      if (focusTimer !== undefined) window.clearTimeout(focusTimer)
      document.removeEventListener('pointerdown', onPointerDown, true)
      window.removeEventListener('resize', onViewportChange)
      window.removeEventListener('scroll', onViewportChange, true)
    }
  }, [open, menuMinWidth, searchable])

  useEffect(() => {
    if (!open || activeOptionIndex < 0) return
    optionRefs.current[activeOptionIndex]?.scrollIntoView({ block: 'nearest' })
  }, [open, activeOptionIndex])

  const handleTriggerKeyDown = (event: KeyboardEvent<HTMLButtonElement>): void => {
    if (disabled) return
    if (event.key === 'Escape' && open) {
      event.preventDefault()
      closeMenu(true)
      return
    }
    const isNavigation = event.key === 'ArrowDown' || event.key === 'ArrowUp'
    const isCommit = event.key === 'Enter' || event.key === ' '

    if (!open) {
      if (isNavigation || isCommit) {
        event.preventDefault()
        openMenu()
      }
      return
    }

    if (!searchable) {
      if (isNavigation) {
        event.preventDefault()
        setActiveIndex(() =>
          filtered.length
            ? (Math.max(activeOptionIndex, 0) +
                (event.key === 'ArrowDown' ? 1 : filtered.length - 1)) %
              filtered.length
            : 0
        )
        return
      }
      if (isCommit) {
        event.preventDefault()
        const option = filtered[activeOptionIndex]
        if (option) choose(option)
        return
      }
      if (event.key === 'Tab') closeMenu()
      return
    }

    if (isNavigation || isCommit) {
      event.preventDefault()
      searchRef.current?.focus()
    }
  }

  const handleSearchKeyDown = (event: KeyboardEvent<HTMLInputElement>): void => {
    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setActiveIndex(() =>
        filtered.length ? (Math.max(activeOptionIndex, 0) + 1) % filtered.length : 0
      )
      return
    }
    if (event.key === 'ArrowUp') {
      event.preventDefault()
      setActiveIndex(() =>
        filtered.length
          ? (Math.max(activeOptionIndex, 0) + filtered.length - 1) % filtered.length
          : 0
      )
      return
    }
    if (event.key === 'Enter') {
      event.preventDefault()
      const option = filtered[activeOptionIndex]
      if (option) choose(option)
      return
    }
    if (event.key === 'Escape') {
      event.preventDefault()
      closeMenu(true)
      return
    }
    if (event.key === 'Tab') {
      closeMenu()
    }
  }

  return (
    <>
      <button
        ref={triggerRef}
        type="button"
        role="combobox"
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        aria-activedescendant={
          open && !searchable && activeOptionIndex >= 0
            ? `${menuId}-option-${activeOptionIndex}`
            : undefined
        }
        aria-label={ariaLabel}
        title={title}
        disabled={disabled}
        onClick={() => (open ? closeMenu() : openMenu())}
        onKeyDown={handleTriggerKeyDown}
        className={cn(
          'relative inline-flex items-center gap-2 rounded-lg border border-line bg-panel-2 text-left text-ink outline-none transition focus:border-accent/50 focus:ring-2 focus:ring-accent/10 disabled:cursor-not-allowed disabled:opacity-50',
          sizeClass[size],
          leading ? 'pl-7 pr-2.5' : 'px-3',
          className
        )}
      >
        {leading ? (
          <span className="pointer-events-none absolute left-2.5 top-1/2 -translate-y-1/2 text-faint">
            {leading}
          </span>
        ) : null}
        <span
          className={cn('min-w-0 flex-1 truncate', !selectedLabel && 'text-faint')}
          style={selected?.color ? { color: selected.color } : undefined}
        >
          {selectedLabel || placeholder}
        </span>
        <ChevronDown
          size={13}
          className={cn(
            'shrink-0 text-faint transition-transform duration-150',
            open && 'rotate-180'
          )}
        />
      </button>

      {open && position
        ? createPortal(
            <div
              ref={menuRef}
              className={cn(
                'fixed z-[60] flex animate-fade-in flex-col overflow-hidden rounded-lg border border-line bg-panel shadow-[var(--shadow)]',
                menuClassName
              )}
              style={{
                left: position.left,
                width: position.width,
                ...(position.top !== undefined ? { top: position.top } : { bottom: position.bottom })
              }}
            >
              {searchable ? (
                <div className="border-b border-line p-1.5">
                  <div className="relative">
                    <Search
                      size={12}
                      className="pointer-events-none absolute left-2 top-1/2 -translate-y-1/2 text-faint"
                    />
                    <input
                      ref={searchRef}
                      value={query}
                      onChange={(event) => {
                        setQuery(event.target.value)
                        setActiveIndex(0)
                      }}
                      onKeyDown={handleSearchKeyDown}
                      placeholder={searchPlaceholder}
                      aria-label={searchPlaceholder}
                      aria-controls={menuId}
                      aria-activedescendant={
                        activeOptionIndex >= 0
                          ? `${menuId}-option-${activeOptionIndex}`
                          : undefined
                      }
                      spellCheck={false}
                      className="h-8 w-full rounded-md border border-line bg-panel-2 pl-7 pr-2 text-[12px] text-ink outline-none transition placeholder:text-faint focus:border-accent/50 focus:ring-2 focus:ring-accent/10"
                    />
                  </div>
                </div>
              ) : null}
              <div
                id={menuId}
                role="listbox"
                aria-label={ariaLabel}
                className="overflow-auto p-1"
                style={{ maxHeight: menuMaxHeight }}
              >
                {filtered.length ? (
                  filtered.map((option, index) => {
                    const active = index === activeOptionIndex
                    const isSelected = option.value === value
                    return (
                      <button
                        key={option.value || '__empty'}
                        ref={(node) => {
                          optionRefs.current[index] = node
                        }}
                        id={`${menuId}-option-${index}`}
                        type="button"
                        role="option"
                        aria-selected={isSelected}
                        onMouseEnter={() => setActiveIndex(index)}
                        onClick={() => choose(option)}
                        className={cn(
                          'flex w-full items-center gap-2 rounded-md px-2 py-1.5 text-left text-[12px] outline-none transition-colors',
                          active
                            ? 'bg-elevated text-ink'
                            : 'text-muted hover:bg-panel-2 hover:text-ink'
                        )}
                        style={
                          option.color
                            ? {
                                color: option.color,
                                ...(active
                                  ? {
                                      backgroundColor: `color-mix(in srgb, ${option.color} 14%, transparent)`
                                    }
                                  : {})
                              }
                            : undefined
                        }
                      >
                        <span
                          className={cn(
                            'min-w-0 flex-1 truncate',
                            option.mono && 'font-mono font-semibold'
                          )}
                        >
                          {option.label}
                        </span>
                        {option.description ? (
                          <span className="max-w-[45%] shrink-0 truncate font-mono text-[10.5px] text-faint">
                            {option.description}
                          </span>
                        ) : null}
                        <Check
                          size={13}
                          className={cn(
                            'shrink-0 text-accent',
                            isSelected ? 'opacity-100' : 'opacity-0'
                          )}
                          style={option.color ? { color: option.color } : undefined}
                        />
                      </button>
                    )
                  })
                ) : (
                  <div className="px-2 py-6 text-center text-[11.5px] text-faint">{emptyText}</div>
                )}
              </div>
            </div>,
            document.body
          )
        : null}
    </>
  )
}
