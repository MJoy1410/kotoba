import type { ReactNode, Ref } from 'react'

export function Feedback({
  children,
  kind = 'info',
  focusable = false,
  ref,
}: {
  children: ReactNode
  kind?: 'info' | 'error'
  focusable?: boolean
  ref?: Ref<HTMLDivElement>
}) {
  return (
    <div
      className={kind === 'error' ? 'form-alert' : 'form-notice'}
      role={kind === 'error' ? 'alert' : 'status'}
      tabIndex={focusable ? -1 : undefined}
      ref={ref}
    >
      {children}
    </div>
  )
}

export function LoadingState({
  children = 'Đang tải…',
  className = '',
}: {
  children?: ReactNode
  className?: string
}) {
  return (
    <div className={`ui-loading ${className}`} role="status">
      <span className="loading-dot" aria-hidden="true" />
      {children}
    </div>
  )
}

export function EmptyState({
  title,
  children,
  illustration,
  action,
  className = '',
}: {
  title: string
  children: ReactNode
  illustration?: ReactNode
  action?: ReactNode
  className?: string
}) {
  return (
    <section className={`ui-empty ${className}`}>
      {illustration && (
        <div className="ui-empty-illustration" aria-hidden="true">
          {illustration}
        </div>
      )}
      <div>
        <h2>{title}</h2>
        <p>{children}</p>
        {action}
      </div>
    </section>
  )
}
