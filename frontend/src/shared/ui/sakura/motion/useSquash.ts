import { useMotionValue, useSpring } from 'motion/react'
import { springs } from './springs'

interface SquashOptions {
  pressX?: number
  pressY?: number
  pressShift?: number
}

export function useSquash({
  pressX = 1.13,
  pressY = 0.885,
  pressShift = 3,
}: SquashOptions = {}) {
  const scaleXSource = useMotionValue(1)
  const scaleYSource = useMotionValue(1)
  const shiftSource = useMotionValue(0)

  const scaleX = useSpring(scaleXSource, springs.press)
  const scaleY = useSpring(scaleYSource, springs.press)
  const y = useSpring(shiftSource, springs.shift)

  const press = () => {
    scaleXSource.set(pressX)
    scaleYSource.set(pressY)
    shiftSource.set(pressShift)
  }

  const release = () => {
    scaleXSource.set(1)
    scaleYSource.set(1)
    shiftSource.set(0)
  }

  return { scaleX, scaleY, y, press, release }
}
