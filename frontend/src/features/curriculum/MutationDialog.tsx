import { useEffect, useRef, useState } from 'react'
import type { FormEvent, ReactNode } from 'react'
import { AuthError } from '../auth/types'
import { Button } from '../../shared/ui/Button'
import { Feedback } from '../../shared/ui/Feedback'

export function MutationDialog({ title, saveLabel = 'Lưu nội dung', children, onSave, onSaved, onClose, onUncertain }: {
  title: string; saveLabel?: string; children: ReactNode
  onSave: (data: FormData) => Promise<unknown>; onSaved: () => void; onClose: () => void; onUncertain: () => void
}) {
  const ref = useRef<HTMLDialogElement>(null)
  const alert = useRef<HTMLDivElement>(null)
  const [busy, setBusy] = useState(false)
  const [blocked, setBlocked] = useState(false)
  const [error, setError] = useState('')
  useEffect(() => {
    const dialog = ref.current; const previous = document.activeElement as HTMLElement | null
    dialog?.showModal()
    return () => { dialog?.close(); previous?.focus() }
  }, [])
  useEffect(() => { if (error) alert.current?.focus() }, [error])
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (busy || blocked) return
    const data = new FormData(event.currentTarget)
    setBusy(true); setError('')
    try { await onSave(data); onSaved() }
    catch (failure) {
      setError(failure instanceof Error ? failure.message : 'Chưa lưu được nội dung.')
      if (failure instanceof AuthError && (failure.status === 0 || failure.status === 401 || failure.status === 403 || failure.status === 409 && failure.code === 'curriculum.changed' || failure.status >= 500)) {
        setBlocked(true); onUncertain()
      }
    } finally { setBusy(false) }
  }
  return <dialog ref={ref} className="content-dialog lesson-editor-dialog" aria-labelledby="lesson-editor-heading" onCancel={event => { event.preventDefault(); if (!busy) onClose() }}>
    <form onSubmit={save} aria-busy={busy}>
      <h2 id="lesson-editor-heading">{title}</h2>
      {error && <Feedback ref={alert} kind="error" focusable>{error}</Feedback>}
      <fieldset disabled={busy || blocked}>{children}</fieldset>
      <div className="content-actions editor-dialog-footer"><Button type="button" disabled={busy} onClick={onClose}>Đóng</Button><Button type="submit" variant="primary" busy={busy} disabled={busy || blocked}>{saveLabel}</Button></div>
    </form>
  </dialog>
}

export function EditorField({ label, name, value = '', maxLength, multiline = false, required = true, number = false }: {
  label: string; name: string; value?: string | number; maxLength?: number; multiline?: boolean; required?: boolean; number?: boolean
}) {
  const id = `editor-${name}`
  return <div className="field"><label htmlFor={id}>{label}</label>{multiline
    ? <textarea id={id} name={name} defaultValue={value} maxLength={maxLength} rows={4} required={required} autoComplete="off" />
    : <input id={id} name={name} defaultValue={value} maxLength={maxLength} type={number ? 'number' : 'text'} min={number ? 0 : undefined} max={number ? 1000000 : undefined} step={number ? 1 : undefined} required={required} autoComplete="off" />}</div>
}
