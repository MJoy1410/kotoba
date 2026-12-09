import { readPalette, type FxPalette } from './palette'
import type { FxSpawn } from './types'

type ParticleType =
  'puff' | 'wedge' | 'chip' | 'ring' | 'streak' | 'dust' | 'sfx'

interface Particle {
  type: ParticleType
  x: number
  y: number
  vx: number
  vy: number
  ay: number
  drag: number
  life: number
  maxLife: number
  size: number
  rot: number
  vr: number
  color: string
  ink: string
  paper: string
  text?: string
}

const TAU = Math.PI * 2
const MAX_PARTICLES = 560
const JP_FONT =
  '"Noto Sans CJK JP", "Noto Sans JP", "Hiragino Sans", "Yu Gothic", sans-serif'

const rand = (min: number, max: number) => min + Math.random() * (max - min)
const easeOutBack = (t: number) => {
  const c1 = 1.70158
  const c3 = c1 + 1
  return 1 + c3 * Math.pow(t - 1, 3) + c1 * Math.pow(t - 1, 2)
}

export class FXEngine {
  private canvas: HTMLCanvasElement | null = null
  private ctx: CanvasRenderingContext2D | null = null
  private particles: Particle[] = []
  private raf = 0
  private last = 0
  private dpr = 1
  private reduced = false
  private running = false
  private resizeObserver: ResizeObserver | null = null

  mount(canvas: HTMLCanvasElement) {
    this.canvas = canvas
    this.ctx = canvas.getContext('2d')
    if (!this.ctx) return

    this.resize()
    if (typeof ResizeObserver !== 'undefined') {
      this.resizeObserver = new ResizeObserver(() => this.resize())
      this.resizeObserver.observe(document.documentElement)
    } else {
      window.addEventListener('resize', this.resize)
    }
    document.addEventListener('visibilitychange', this.onVisibility)
  }

  unmount() {
    this.stop()
    this.resizeObserver?.disconnect()
    this.resizeObserver = null
    window.removeEventListener('resize', this.resize)
    document.removeEventListener('visibilitychange', this.onVisibility)
    this.particles = []
    this.ctx = null
    this.canvas = null
  }

  setReducedMotion(reduced: boolean) {
    this.reduced = reduced
    if (reduced) this.clear()
  }

  clear() {
    this.particles = []
    this.stop()
    if (this.ctx && this.canvas) {
      this.ctx.clearRect(0, 0, this.canvas.width, this.canvas.height)
    }
  }

  spawnFrom(el: Element | null, options: Omit<FxSpawn, 'x' | 'y'>) {
    if (!el) return
    const rect = el.getBoundingClientRect()
    this.spawn({
      ...options,
      x: rect.left + rect.width / 2 + (options.offsetX ?? 0),
      y: rect.top + rect.height / 2 + (options.offsetY ?? 0),
    })
  }

  spawn(options: FxSpawn) {
    if (this.reduced || !this.ctx) return
    const palette = readPalette()
    const { x, y, kind } = options

    switch (kind) {
      case 'burst':
        this.burst(x, y, palette, options)
        break
      case 'puff':
        this.puff(x, y, palette, options)
        break
      case 'splash':
        this.splash(x, y, palette, options)
        break
      case 'slash':
        this.slash(x, y, palette, options)
        break
      case 'ring':
        this.ring(x, y, palette, options)
        break
      case 'chips':
        this.chips(x, y, palette, options)
        break
      case 'dust':
        this.dust(x, y, palette, options)
        break
      case 'sfx':
        this.sfx(x, y, palette, options)
        break
    }

    this.start()
  }

  private push(particle: Particle) {
    if (this.particles.length >= MAX_PARTICLES) this.particles.shift()
    this.particles.push(particle)
  }

  private base(palette: FxPalette): Pick<Particle, 'ink' | 'paper'> {
    return { ink: palette.ink, paper: palette.paper }
  }

  private colorOf(options: FxSpawn, palette: FxPalette, fallback: string) {
    if (options.color) return options.color
    if (options.tone) return palette[options.tone]
    return fallback
  }

  private burst(x: number, y: number, palette: FxPalette, options: FxSpawn) {
    const count = options.count ?? 14
    const power = options.power ?? 1
    const color = this.colorOf(options, palette, palette.accent)
    const base = this.base(palette)

    for (let i = 0; i < count; i += 1) {
      const angle = (i / count) * TAU + rand(-0.14, 0.14)
      const speed = rand(260, 560) * power
      const life = rand(0.32, 0.56)
      this.push({
        type: 'wedge',
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed,
        ay: 420,
        drag: 0.9,
        life,
        maxLife: life,
        size: rand(6, 13),
        rot: angle,
        vr: rand(-9, 9),
        color: i % 4 === 0 ? palette.gold : color,
        ...base,
      })
    }

    const puffs = Math.max(4, Math.round(count / 2))
    for (let i = 0; i < puffs; i += 1) {
      const angle = rand(0, TAU)
      const speed = rand(60, 220) * power
      const life = rand(0.45, 0.9)
      this.push({
        type: 'puff',
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed - 24,
        ay: -50,
        drag: 0.9,
        life,
        maxLife: life,
        size: rand(8, 20),
        rot: 0,
        vr: rand(-2, 2),
        color: palette.lavender,
        ...base,
      })
    }

    this.ring(x, y, palette, { kind: 'ring', x, y, power })
  }

  private puff(x: number, y: number, palette: FxPalette, options: FxSpawn) {
    const count = options.count ?? 10
    const base = this.base(palette)
    for (let i = 0; i < count; i += 1) {
      const angle = rand(0, TAU)
      const speed = rand(40, 190)
      const life = rand(0.5, 1)
      this.push({
        type: 'puff',
        x: x + rand(-6, 6),
        y: y + rand(-6, 6),
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed - 30,
        ay: -70,
        drag: 0.92,
        life,
        maxLife: life,
        size: rand(9, 24),
        rot: 0,
        vr: rand(-1.5, 1.5),
        color: this.colorOf(options, palette, palette.lavender),
        ...base,
      })
    }
  }

  private splash(x: number, y: number, palette: FxPalette, options: FxSpawn) {
    const count = options.count ?? 12
    const baseAngle = options.angle ?? -Math.PI / 2
    const color = this.colorOf(options, palette, palette.accent)
    const base = this.base(palette)
    for (let i = 0; i < count; i += 1) {
      const angle = baseAngle + rand(-0.7, 0.7)
      const speed = rand(120, 400) * (options.power ?? 1)
      const life = rand(0.3, 0.65)
      this.push({
        type: 'dust',
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed,
        ay: 640,
        drag: 0.98,
        life,
        maxLife: life,
        size: rand(2.5, 6),
        rot: 0,
        vr: 0,
        color,
        ...base,
      })
    }
  }

  private slash(x: number, y: number, palette: FxPalette, options: FxSpawn) {
    const angle = options.angle ?? rand(-0.6, 0.6)
    const life = 0.3
    this.push({
      type: 'streak',
      x,
      y,
      vx: Math.cos(angle) * 180,
      vy: Math.sin(angle) * 180,
      ay: 0,
      drag: 0.94,
      life,
      maxLife: life,
      size: 120 * (options.power ?? 1),
      rot: angle,
      vr: 0,
      color: this.colorOf(options, palette, palette.accent),
      ...this.base(palette),
    })
  }

  private ring(x: number, y: number, palette: FxPalette, options: FxSpawn) {
    const life = 0.45
    this.push({
      type: 'ring',
      x,
      y,
      vx: 0,
      vy: 0,
      ay: 0,
      drag: 1,
      life,
      maxLife: life,
      size: 8,
      rot: 0,
      vr: 0,
      color: this.colorOf(options, palette, palette.ink),
      ...this.base(palette),
    })
  }

  private chips(x: number, y: number, palette: FxPalette, options: FxSpawn) {
    const count = options.count ?? 8
    const power = options.power ?? 1
    const colors = [palette.accent, palette.lavender, palette.gold]
    for (let i = 0; i < count; i += 1) {
      const angle = rand(0, TAU)
      const speed = rand(160, 440) * power
      const life = rand(0.35, 0.7)
      this.push({
        type: 'chip',
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed - 80,
        ay: 520,
        drag: 0.97,
        life,
        maxLife: life,
        size: rand(4, 9),
        rot: rand(0, TAU),
        vr: rand(-10, 10),
        color: this.colorOf(options, palette, colors[i % colors.length]),
        ...this.base(palette),
      })
    }
  }

  private dust(x: number, y: number, palette: FxPalette, options: FxSpawn) {
    const count = options.count ?? 8
    const base = this.base(palette)
    for (let i = 0; i < count; i += 1) {
      const life = rand(0.3, 0.65)
      this.push({
        type: 'dust',
        x: x + rand(-10, 10),
        y: y + rand(-4, 4),
        vx: rand(-70, 70),
        vy: rand(-110, -20),
        ay: 300,
        drag: 0.96,
        life,
        maxLife: life,
        size: rand(2, 5),
        rot: 0,
        vr: 0,
        color: this.colorOf(options, palette, palette.ink),
        ...base,
      })
    }
  }

  private sfx(x: number, y: number, palette: FxPalette, options: FxSpawn) {
    const life = 0.85
    this.push({
      type: 'sfx',
      x,
      y,
      vx: 0,
      vy: -22,
      ay: -8,
      drag: 0.98,
      life,
      maxLife: life,
      size: 34 * (options.scale ?? 1),
      rot: rand(-0.14, 0.08),
      vr: 0,
      color: this.colorOf(options, palette, palette.accent),
      text: options.text ?? 'ドン',
      ...this.base(palette),
    })
  }

  private draw(particle: Particle) {
    const ctx = this.ctx
    if (!ctx) return

    const progress = 1 - particle.life / particle.maxLife
    const alpha = Math.min(1, particle.life / (particle.maxLife * 0.45))

    ctx.save()
    ctx.globalAlpha = Math.max(0, alpha)
    ctx.translate(particle.x, particle.y)
    ctx.rotate(particle.rot)
    ctx.lineJoin = 'round'

    switch (particle.type) {
      case 'puff': {
        const radius = particle.size * (0.8 + progress * 0.7)
        ctx.fillStyle = particle.paper
        ctx.strokeStyle = particle.ink
        ctx.lineWidth = 2
        ctx.beginPath()
        ctx.arc(0, 0, radius, 0, TAU)
        ctx.fill()
        ctx.stroke()
        ctx.globalAlpha *= 0.45
        ctx.fillStyle = particle.color
        ctx.beginPath()
        ctx.arc(-radius * 0.28, -radius * 0.28, radius * 0.36, 0, TAU)
        ctx.fill()
        break
      }
      case 'wedge': {
        const size = particle.size * (1 - progress * 0.35)
        ctx.fillStyle = particle.color
        ctx.strokeStyle = particle.ink
        ctx.lineWidth = 2
        ctx.beginPath()
        ctx.moveTo(size, 0)
        ctx.lineTo(-size * 0.6, size * 0.58)
        ctx.lineTo(-size * 0.6, -size * 0.58)
        ctx.closePath()
        ctx.fill()
        ctx.stroke()
        break
      }
      case 'chip': {
        const size = particle.size
        ctx.fillStyle = particle.color
        ctx.strokeStyle = particle.ink
        ctx.lineWidth = 1.5
        ctx.beginPath()
        ctx.moveTo(0, -size)
        ctx.lineTo(size * 0.7, 0)
        ctx.lineTo(0, size)
        ctx.lineTo(-size * 0.7, 0)
        ctx.closePath()
        ctx.fill()
        ctx.stroke()
        break
      }
      case 'ring': {
        const radius = particle.size + progress * 74
        ctx.strokeStyle = particle.color
        ctx.lineWidth = Math.max(0.5, 3 * (1 - progress))
        ctx.beginPath()
        ctx.arc(0, 0, radius, 0, TAU)
        ctx.stroke()
        break
      }
      case 'streak': {
        const half = particle.size / 2
        ctx.lineCap = 'round'
        ctx.strokeStyle = particle.ink
        ctx.lineWidth = 10
        ctx.beginPath()
        ctx.moveTo(-half, 0)
        ctx.lineTo(half, 0)
        ctx.stroke()
        ctx.strokeStyle = particle.paper
        ctx.lineWidth = 6
        ctx.beginPath()
        ctx.moveTo(-half, 0)
        ctx.lineTo(half, 0)
        ctx.stroke()
        ctx.strokeStyle = particle.color
        ctx.lineWidth = 2
        ctx.beginPath()
        ctx.moveTo(-half, 0)
        ctx.lineTo(half, 0)
        ctx.stroke()
        break
      }
      case 'dust': {
        ctx.fillStyle = particle.color
        ctx.beginPath()
        ctx.arc(0, 0, particle.size * (1 - progress * 0.5), 0, TAU)
        ctx.fill()
        break
      }
      case 'sfx': {
        const pop = easeOutBack(Math.min(1, progress * 3.4))
        ctx.scale(pop, pop)
        const text = particle.text ?? ''
        ctx.font = `900 ${particle.size}px ${JP_FONT}`
        ctx.textAlign = 'center'
        ctx.textBaseline = 'middle'
        ctx.strokeStyle = particle.ink
        ctx.lineWidth = Math.max(4, particle.size * 0.17)
        ctx.strokeText(text, 0, 0)
        ctx.fillStyle = particle.paper
        ctx.fillText(text, 0, 0)

        ctx.fillStyle = particle.color
        ctx.fillRect(
          -particle.size * 0.72,
          particle.size * 0.62,
          particle.size * 1.44,
          Math.max(2, particle.size * 0.09),
        )
        break
      }
    }

    ctx.restore()
  }

  private start() {
    if (this.running || !this.ctx) return
    this.running = true
    this.last = performance.now()
    this.raf = requestAnimationFrame(this.tick)
  }

  private stop() {
    if (this.raf) cancelAnimationFrame(this.raf)
    this.raf = 0
    this.running = false
  }

  private tick = (now: number) => {
    if (!this.ctx || !this.canvas) return

    const dt = Math.min(0.05, (now - this.last) / 1000 || 0.016)
    this.last = now

    this.ctx.clearRect(0, 0, this.canvas.width, this.canvas.height)
    this.ctx.save()
    this.ctx.scale(this.dpr, this.dpr)

    const alive: Particle[] = []
    for (const particle of this.particles) {
      particle.life -= dt
      if (particle.life <= 0) continue

      const damping = Math.pow(particle.drag, dt * 60)
      particle.vx *= damping
      particle.vy = particle.vy * damping + particle.ay * dt
      particle.x += particle.vx * dt
      particle.y += particle.vy * dt
      particle.rot += particle.vr * dt

      this.draw(particle)
      alive.push(particle)
    }

    this.particles = alive
    this.ctx.restore()

    if (this.particles.length > 0) {
      this.raf = requestAnimationFrame(this.tick)
    } else {
      this.running = false
      this.raf = 0
      this.ctx.clearRect(0, 0, this.canvas.width, this.canvas.height)
    }
  }

  private resize = () => {
    if (!this.canvas) return
    const width = window.innerWidth
    const height = window.innerHeight
    this.dpr = Math.min(2, window.devicePixelRatio || 1)
    this.canvas.width = Math.floor(width * this.dpr)
    this.canvas.height = Math.floor(height * this.dpr)
    this.canvas.style.width = `${width}px`
    this.canvas.style.height = `${height}px`
  }

  private onVisibility = () => {
    if (document.hidden) {
      this.stop()
    } else if (this.particles.length > 0) {
      this.start()
    }
  }
}
