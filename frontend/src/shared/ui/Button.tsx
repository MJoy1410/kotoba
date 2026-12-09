import type { ButtonHTMLAttributes, Ref } from 'react'

type Props = ButtonHTMLAttributes<HTMLButtonElement> & {
  variant?: 'primary' | 'secondary' | 'quiet' | 'custom'
  busy?: boolean
  ref?: Ref<HTMLButtonElement>
}

export function Button({
  variant = 'quiet',
  busy = false,
  disabled,
  className = '',
  type = 'button',
  ...props
}: Props) {
  return (
    <button
      {...props}
      type={type}
      disabled={disabled || busy}
      aria-busy={busy || undefined}
      className={`button ${variant === 'custom' ? '' : variant} ${className}`.trim()}
    />
  )
}
