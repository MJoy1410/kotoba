import { useEffect, useImperativeHandle, useRef, useState } from 'react'
import { motion, useAnimationControls, useReducedMotion } from 'motion/react'
import { useFx } from './sakura/fx/useFx'
import type { InputHTMLAttributes, ReactNode, Ref } from 'react'
import { Button } from './Button'
import { inputCaretPoint } from './input-caret'

type InputProps = InputHTMLAttributes<HTMLInputElement> & {
  id: string
  label: string
  hint?: ReactNode
  error?: string
  icon?: 'email' | 'user' | 'lock'
  ref?: Ref<HTMLInputElement>
  trailingAction?: ReactNode
}

function FieldIcon({ kind }: { kind: NonNullable<InputProps['icon']> }) {
  return (
    <svg
      viewBox="0 0 24 24"
      width="20"
      height="20"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {kind === 'email' ? (
        <>
          <rect x="3" y="5" width="18" height="14" rx="3" />
          <path d="m4 7 8 6 8-6" />
        </>
      ) : kind === 'user' ? (
        <>
          <circle cx="12" cy="8" r="4" />
          <path d="M4 21v-2a8 8 0 0 1 16 0v2" />
        </>
      ) : (
        <>
          <rect x="4" y="10" width="16" height="11" rx="3" />
          <path d="M8 10V7a4 4 0 0 1 8 0v3m-4 5v2" />
        </>
      )}
    </svg>
  )
}

export function Input({
  id,
  label,
  hint,
  error,
  icon,
  trailingAction,
  className = '',
  ref,
  'aria-describedby': describedBy,
  ...props
}: InputProps) {
  const input = useRef<HTMLInputElement>(null)
  useImperativeHandle(ref, () => input.current!, [])
  const controls = useAnimationControls()
  const reduced = useReducedMotion()
  const fx = useFx()
  const previousError = useRef(error)
  const previousValue = useRef('')
  useEffect(() => {
    const hadError = Boolean(previousError.current)
    previousError.current = error
    if (reduced !== false) {
      controls.stop()
      controls.set({ x: 0, scale: 1 })
      return
    }
    if (!error || hadError) return
    void controls.start({
      x: [0, -6, 6, -4, 4, 0],
      transition: { duration: 0.38 },
    })
    fx.spawnFrom(input.current, {
      kind: 'sfx',
      text: 'ドキッ',
      tone: 'beni',
      offsetY: -32,
      scale: 0.6,
    })
  }, [error, controls, fx, reduced])
  const descriptions = [
    error ? `${id}-error` : '',
    hint ? `${id}-help` : '',
    describedBy,
  ]
    .filter(Boolean)
    .join(' ')
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <motion.div
        animate={controls}
        initial={false}
        className={`input-control ${icon ? 'input-with-icon' : ''} ${trailingAction ? 'input-with-action' : ''}`}
      >
        {icon && (
          <span className="input-icon">
            <FieldIcon kind={icon} />
          </span>
        )}
        <input
          {...props}
          ref={input}
          id={id}
          className={className || undefined}
          aria-invalid={error ? true : props['aria-invalid']}
          aria-describedby={descriptions || undefined}
          onFocus={(event) => {
            previousValue.current = event.currentTarget.value
            props.onFocus?.(event)
            if (reduced === false)
              void controls.start({
                scale: 1.015,
                transition: { type: 'spring', stiffness: 520, damping: 22 },
              })
          }}
          onBlur={(event) => {
            props.onBlur?.(event)
            if (reduced === false)
              void controls.start({
                scale: 1,
                transition: { type: 'spring', stiffness: 520, damping: 22 },
              })
          }}
          onChange={(event) => {
            const before = previousValue.current
            previousValue.current = event.currentTarget.value
            props.onChange?.(event)
            if (
              reduced !== false ||
              ('isComposing' in event.nativeEvent &&
                event.nativeEvent.isComposing)
            )
              return
            const point = inputCaretPoint(event.currentTarget, before)
            if (!point) return
            fx.spawn({
              kind: 'dust',
              ...point,
              count: 3,
              tone: 'ink',
            })
          }}
        />
        {trailingAction}
      </motion.div>
      {hint && (
        <p className="field-hint" id={`${id}-help`}>
          {hint}
        </p>
      )}
      {error && (
        <p className="field-error" id={`${id}-error`}>
          {error}
        </p>
      )}
    </div>
  )
}

export function PasswordInput(
  props: Omit<InputProps, 'type' | 'icon' | 'trailingAction'>,
) {
  const [visible, setVisible] = useState(false)
  return (
    <Input
      {...props}
      type={visible ? 'text' : 'password'}
      icon="lock"
      trailingAction={
        <Button
          variant="custom"
          className="password-toggle"
          onClick={() => setVisible((value) => !value)}
          aria-pressed={visible}
          aria-label={visible ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
          aria-controls={props.id}
          disabled={props.disabled}
        >
          <svg
            viewBox="0 0 24 24"
            width="22"
            height="22"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.7"
            strokeLinecap="round"
            strokeLinejoin="round"
            aria-hidden="true"
          >
            <path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12Z" />
            <circle cx="12" cy="12" r="3" />
            {visible && <path d="m3 3 18 18" />}
          </svg>
        </Button>
      }
    />
  )
}
