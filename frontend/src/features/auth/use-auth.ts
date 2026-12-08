import { useSyncExternalStore } from 'react'
import { authSession } from './auth-session'

export function useAuth() {
  return useSyncExternalStore(authSession.subscribe, authSession.getSnapshot)
}
