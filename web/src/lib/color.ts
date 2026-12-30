/** Renkleri tona göre, renksizleri (gri, siyah, beyaz) sona koyulaşarak sıralar. */
export function byHue<T extends { hex: string }>(colors: T[]): T[] {
  const key = ({ hex }: T) => {
    const [r = 0, g = 0, b = 0] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255)
    const max = Math.max(r, g, b), delta = max - Math.min(r, g, b)
    if (delta < 0.12) return 1000 - max * 100
    const hue = max === r ? ((g - b) / delta + 6) % 6 : max === g ? (b - r) / delta + 2 : (r - g) / delta + 4
    return hue * 60
  }
  return [...colors].sort((a, b) => key(a) - key(b))
}
