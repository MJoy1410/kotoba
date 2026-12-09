let measuringContext: CanvasRenderingContext2D | null = null

// Native email inputs do not expose selectionStart. Locate their edit by diffing
// the value before/after input; text/password inputs use the native caret.
export function inputCaretPoint(
  input: HTMLInputElement,
  previousValue: string,
) {
  const value = input.value
  let position = input.selectionStart
  if (position === null) {
    let prefix = 0
    while (
      prefix < previousValue.length &&
      prefix < value.length &&
      previousValue[prefix] === value[prefix]
    )
      prefix++
    let suffix = 0
    while (
      suffix < previousValue.length - prefix &&
      suffix < value.length - prefix &&
      previousValue[previousValue.length - 1 - suffix] ===
        value[value.length - 1 - suffix]
    )
      suffix++
    position = value.length - suffix
  }
  const styles = getComputedStyle(input)
  const masked = input.type === 'password'
  const text = masked ? '•'.repeat(position) : value.slice(0, position)
  measuringContext ??= document.createElement('canvas').getContext('2d')
  const context = measuringContext
  if (!context) return null
  context.font = `${styles.fontWeight} ${styles.fontSize} ${styles.fontFamily}`
  const spacing = Number.parseFloat(styles.letterSpacing) || 0
  const width =
    context.measureText(text).width + Math.max(0, text.length - 1) * spacing
  const left =
    Number.parseFloat(styles.paddingLeft) +
    Number.parseFloat(styles.borderLeftWidth)
  const right =
    Number.parseFloat(styles.paddingRight) +
    Number.parseFloat(styles.borderRightWidth)
  const rect = input.getBoundingClientRect()
  const scale = rect.width / input.offsetWidth
  const x = Math.max(
    left,
    Math.min(input.offsetWidth - right, left + width - input.scrollLeft),
  )
  return {
    x: rect.left + x * scale,
    y:
      rect.top +
      rect.height / 2 +
      Number.parseFloat(styles.fontSize) * 0.35 * scale,
  }
}
