const rate = 16000
const frameSize = 400
const stride = 320
const fftSize = 512
const bands = 24
const mel = (hz: number) => 2595 * Math.log10(1 + hz / 700)
const edges = Array.from({ length: bands + 2 }, (_, i) =>
  700 * (10 ** ((mel(80) + (mel(7600) - mel(80)) * i / (bands + 1)) / 2595) - 1) * fftSize / rate)
const windowWeights = Array.from({ length: frameSize }, (_, i) => .54 - .46 * Math.cos(2 * Math.PI * i / (frameSize - 1)))

function spectrum(samples: Float32Array, start: number) {
  const re = new Float64Array(fftSize)
  const im = new Float64Array(fftSize)
  for (let i = 0, j = 0; i < fftSize; i++) {
    if (i < frameSize)
      re[j] = (samples[start + i] - .97 * (samples[start + i - 1] ?? 0)) * windowWeights[i]
    let bit = fftSize >> 1
    for (; j & bit; bit >>= 1) j ^= bit
    j ^= bit
  }
  for (let span = 2; span <= fftSize; span *= 2) {
    for (let k = 0; k < span / 2; k++) {
      const angle = -2 * Math.PI * k / span
      const c = Math.cos(angle), s = Math.sin(angle)
      for (let a = k; a < fftSize; a += span) {
        const b = a + span / 2
        const x = re[b] * c - im[b] * s, y = re[b] * s + im[b] * c
        re[b] = re[a] - x
        im[b] = im[a] - y
        re[a] += x
        im[a] += y
      }
    }
  }
  return re.subarray(0, fftSize / 2 + 1).map((value, i) => value ** 2 + im[i] ** 2)
}

export async function pronunciationFeatures(audio: Blob): Promise<number[][] | null> {
  const decoder = new OfflineAudioContext(1, 1, rate)
  const decoded = await decoder.decodeAudioData(await audio.arrayBuffer())
  if (decoded.duration > 10.1) return null
  const channels = Array.from({ length: decoded.numberOfChannels }, (_, i) => decoded.getChannelData(i))
  const samples = channels[0].map((_, i) => channels.reduce((sum, channel) => sum + channel[i], 0) / channels.length)
  const starts = Array.from({ length: Math.max(0, Math.floor((samples.length - frameSize) / stride) + 1) }, (_, i) => i * stride)
  const levels = starts.map(start => Math.sqrt(samples.subarray(start, start + frameSize)
    .reduce((sum, value) => sum + value ** 2, 0) / frameSize))
  const peak = Math.max(...levels)
  if (peak < .003) return null
  const threshold = Math.max(.002, peak * .08)
  const first = levels.findIndex(value => value >= threshold)
  let last = levels.length - 1
  while (last >= 0 && levels[last] < threshold) last--
  if (last - first < 5) return null
  const frames = starts.slice(first, last + 1).map(start => {
    const power = spectrum(samples, start)
    const logs = edges.slice(0, bands).map((left, i) => {
      const center = edges[i + 1], right = edges[i + 2]
      let sum = 0
      for (let k = Math.ceil(left); k < right; k++)
        sum += power[k] * (k <= center ? (k - left) / (center - left) : (right - k) / (right - center))
      return Math.log(Math.max(1e-10, sum))
    })
    return Array.from({ length: 12 }, (_, k) => logs.reduce((sum, value, i) =>
      sum + value * Math.cos(Math.PI * (k + 1) * (i + .5) / bands), 0) / bands)
  })
  const means = frames[0].map((_, k) => frames.reduce((sum, frame) => sum + frame[k], 0) / frames.length)
  return frames.map(frame => frame.map((value, k) => Math.round((value - means[k]) * 1000) / 1000))
}
