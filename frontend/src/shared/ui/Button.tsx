import { useImperativeHandle, useRef } from 'react'
import type { ReactNode, Ref } from 'react'
import { motion, useReducedMotion } from 'motion/react'
import type { HTMLMotionProps } from 'motion/react'
import { useSquash } from './sakura/motion/useSquash'
import { useFx } from './sakura/fx/useFx'

type Props = Omit<HTMLMotionProps<'button'>, 'children'> & {
  children?: ReactNode
  variant?: 'primary' | 'secondary' | 'quiet' | 'custom'
  busy?: boolean
  effects?: boolean
  ref?: Ref<HTMLButtonElement>
}

export function Button({
  variant = 'quiet',
  busy = false,
  disabled,
  className = '',
  type = 'button',
  children,
  effects = false,
  ref,
  onClick,
  ...props
}: Props) {
  const element = useRef<HTMLButtonElement>(null)
  useImperativeHandle(ref, () => element.current!, [])
  const reduced = useReducedMotion()
  const { scaleX, scaleY, y, press, release } = useSquash()
  const fx = useFx()
  const animated = effects && reduced === false && !disabled && !busy
  return (
    <motion.button
      {...props}
      ref={element}
      style={animated ? { ...props.style, scaleX, scaleY, y } : props.style}
      onPointerDown={(event) => {
        props.onPointerDown?.(event)
        if (animated && event.button === 0) press()
      }}
      onPointerUp={(event) => {
        props.onPointerUp?.(event)
        release()
      }}
      onPointerLeave={(event) => {
        props.onPointerLeave?.(event)
        release()
      }}
      onPointerCancel={(event) => {
        props.onPointerCancel?.(event)
        release()
      }}
      onKeyDown={(event) => {
        props.onKeyDown?.(event)
        if (
          animated &&
          !event.repeat &&
          (event.key === ' ' || event.key === 'Enter')
        )
          press()
      }}
      onKeyUp={(event) => {
        props.onKeyUp?.(event)
        release()
      }}
      onBlur={(event) => {
        props.onBlur?.(event)
        release()
      }}
      onClick={(event) => {
        if (animated) {
          fx.spawnFrom(element.current, {
            kind: 'burst',
            count: variant === 'primary' ? 16 : 10,
            tone: 'accent',
          })
          fx.spawnFrom(element.current, {
            kind: 'sfx',
            text: variant === 'primary' ? 'ドン' : 'カチッ',
            tone: 'accent',
            offsetX: 46,
            offsetY: -55,
            scale: 0.8,
          })
        }
        onClick?.(event)
      }}
      type={type}
      disabled={disabled || busy}
      aria-busy={busy || undefined}
      className={`button ${effects ? 'anime-button' : ''} ${variant === 'custom' ? '' : variant} ${className}`.trim()}
    >
      {busy && <span className="button-spinner" aria-hidden="true" />}
      {children}
    </motion.button>
  )
}
