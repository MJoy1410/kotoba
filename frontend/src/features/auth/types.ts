export interface AuthUser {
  id: string
  email: string
  displayName: string
  roles: string[]
  permissions: string[]
}

export interface AuthResponse {
  accessToken: string
  expiresAt: string
  user: AuthUser
}

export interface AuthSnapshot {
  status: 'checking' | 'anonymous' | 'authenticated' | 'unavailable' | 'oauth'
  user: AuthUser | null
  message?: string
}

export type FieldErrors = Partial<
  Record<'email' | 'password' | 'displayName' | 'slug' | 'title' | 'description' | 'summary' | 'jlptLevel' | 'sortOrder' | 'version', string>
>

export class AuthError extends Error {
  readonly status: number
  readonly code: string
  readonly fields: FieldErrors

  constructor(
    message: string,
    status = 0,
    code = 'network_error',
    fields: FieldErrors = {},
  ) {
    super(message)
    this.name = 'AuthError'
    this.status = status
    this.code = code
    this.fields = fields
  }
}
