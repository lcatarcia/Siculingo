type Melody = { wave: OscillatorType; notes: readonly number[]; step: number; duration: number }

const kit = {
  correct: { wave: 'sine', notes: [523.25, 783.99], step: .075, duration: .13 },
  incorrect: { wave: 'sine', notes: [329.63, 261.63], step: .09, duration: .15 },
  completed: { wave: 'triangle', notes: [392, 523.25, 659.25, 783.99], step: .09, duration: .17 },
  trophy: { wave: 'sine', notes: [659.25, 880, 1046.5], step: .075, duration: .16 },
  heartsEmpty: { wave: 'triangle', notes: [246.94, 196, 146.83], step: .12, duration: .19 },
} satisfies Record<string, Melody>

type Sound = keyof typeof kit
export type LessonSounds = ReturnType<typeof createLessonSounds>

export function createLessonSounds(enabled: boolean) {
  let context: AudioContext | undefined
  let resumed: Promise<void> | undefined
  let channel: GainNode | undefined
  let playback = 0

  function silence() {
    playback++
    channel?.disconnect()
    channel = undefined
  }

  function warn(error: unknown) {
    console.warn('Impossibile riprodurre gli effetti sonori.', error)
  }

  return {
    setEnabled(value: boolean) {
      enabled = value
      if (!enabled) silence()
    },
    prepare() {
      if (!enabled || typeof AudioContext === 'undefined') return
      try {
        context ??= new AudioContext()
        // Resume from a user gesture, before waiting for the lesson API.
        if (context.state !== 'running') resumed = context.resume().catch(warn)
      } catch (error) {
        warn(error)
      }
    },
    play(...sounds: Sound[]) {
      if (!enabled || !context || sounds.length === 0) return
      silence()
      const current = playback
      const audio = context

      function schedule() {
        if (current !== playback || audio.state !== 'running') return
        try {
          const output = audio.createGain()
          output.connect(audio.destination)
          channel = output
          let start = audio.currentTime
          for (const sound of sounds) {
            const { wave, notes, step, duration } = kit[sound]
            notes.forEach((frequency, index) => {
              const at = start + index * step
              const end = at + duration
              const tone = audio.createOscillator()
              const envelope = audio.createGain()
              tone.type = wave
              tone.frequency.value = frequency
              envelope.gain.setValueAtTime(0, at)
              envelope.gain.linearRampToValueAtTime(.12, at + .012)
              envelope.gain.exponentialRampToValueAtTime(.001, end)
              tone.connect(envelope).connect(output)
              tone.start(at)
              tone.stop(end)
            })
            start += (notes.length - 1) * step + duration + .075
          }
        } catch (error) {
          silence()
          warn(error)
        }
      }

      if (audio.state === 'running') schedule()
      else void resumed?.then(schedule)
    },
    dispose() {
      silence()
      if (context) void context.close().catch(warn)
      context = undefined
      resumed = undefined
    },
  }
}
