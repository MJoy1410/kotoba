import { useContext } from 'react'
import { FxContext } from './context'
import type { FxApi } from './types'

export function useFx(): FxApi {
  const context = useContext(FxContext)
  if (!context) {
    throw new Error('useFx must be used inside <FxProvider>')
  }
  return context
}

export function useOptionalFx(): FxApi | null {
  return useContext(FxContext)
}
