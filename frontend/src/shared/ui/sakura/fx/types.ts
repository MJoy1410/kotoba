export type FxKind =
  'burst' | 'puff' | 'splash' | 'slash' | 'ring' | 'chips' | 'dust' | 'sfx'

export type FxTone =
  'accent' | 'sakura' | 'beni' | 'gold' | 'lavender' | 'ink' | 'paper'

export interface FxSpawn {
  kind: FxKind
  x: number
  y: number
  count?: number
  color?: string
  tone?: FxTone
  text?: string
  angle?: number
  power?: number
  scale?: number
  offsetX?: number
  offsetY?: number
}

export interface FxApi {
  spawn: (options: FxSpawn) => void
  spawnFrom: (el: Element | null, options: Omit<FxSpawn, 'x' | 'y'>) => void
}
