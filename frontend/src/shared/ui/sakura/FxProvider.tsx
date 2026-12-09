// Adapted from @dylanzm/sakura-ui 0.2.0 (MIT); see LICENSE.
import { useEffect, useMemo, useRef } from 'react'
import type { ReactNode } from 'react'
import { useReducedMotion } from 'motion/react'
import { FxContext } from './fx/context'
import { FXEngine } from './fx/engine'
import type { FxApi } from './fx/types'

export function FxProvider({ children }: { children: ReactNode }) {
  const canvas = useRef<HTMLCanvasElement>(null)
  const engine = useRef<FXEngine | null>(null)
  const reduced = useReducedMotion()
  useEffect(() => {
    const instance = new FXEngine()
    engine.current = instance
    if (canvas.current) instance.mount(canvas.current)
    instance.setReducedMotion(
      window.matchMedia('(prefers-reduced-motion: reduce)').matches,
    )
    return () => {
      instance.unmount()
      engine.current = null
    }
  }, [])
  useEffect(() => {
    engine.current?.setReducedMotion(reduced ?? true)
  }, [reduced])
  const api = useMemo<FxApi>(
    () => ({
      spawn: (options) => engine.current?.spawn(options),
      spawnFrom: (element, options) =>
        engine.current?.spawnFrom(element, options),
    }),
    [],
  )
  return (
    <FxContext.Provider value={api}>
      {children}
      <canvas ref={canvas} aria-hidden="true" className="sakura-fx" />
    </FxContext.Provider>
  )
}
