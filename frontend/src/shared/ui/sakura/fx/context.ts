import { createContext } from 'react'
import type { FxApi } from './types'

export const FxContext = createContext<FxApi | null>(null)
