import assert from 'node:assert/strict'
import { test } from 'node:test'
import { createLessonSounds } from '../src/features/learning/lessonSounds.ts'

class TestAudioContext {
  static latest

  state = 'suspended'
  currentTime = 1
  destination = {}
  resumption = Promise.withResolvers()
  notes = []
  outputs = []

  constructor() {
    TestAudioContext.latest = this
  }

  async resume() {
    await this.resumption.promise
    this.state = 'running'
  }

  async close() {
    this.state = 'closed'
  }

  createGain() {
    const node = {
      gain: { setValueAtTime() {}, linearRampToValueAtTime() {}, exponentialRampToValueAtTime() {} },
      disconnected: false,
      connect: destination => {
        if (destination === this.destination) this.outputs.push(node)
      },
      disconnect() { this.disconnected = true },
    }
    return node
  }

  createOscillator() {
    const note = {}
    this.notes.push(note)
    return {
      frequency: { value: 0 },
      connect: envelope => envelope,
      start: time => { note.start = time },
      stop: time => { note.end = time },
    }
  }
}

globalThis.AudioContext = TestAudioContext

async function finishResuming(audio) {
  audio.resumption.resolve()
  await new Promise(resolve => setImmediate(resolve))
}

test('muting cancels feedback queued behind the browser audio unlock', async () => {
  const sounds = createLessonSounds(false)
  sounds.prepare()
  assert.equal(TestAudioContext.latest, undefined)

  sounds.setEnabled(true)
  sounds.prepare()
  const audio = TestAudioContext.latest
  sounds.play('correct')
  sounds.setEnabled(false)
  sounds.setEnabled(true)
  await finishResuming(audio)
  assert.equal(audio.notes.length, 0)

  sounds.play('correct')
  assert.notEqual(audio.notes.length, 0)
  sounds.dispose()
})

test('completion and trophy effects play without overlap and can be cut off together', async () => {
  const sounds = createLessonSounds(true)
  sounds.prepare()
  const audio = TestAudioContext.latest
  await finishResuming(audio)

  sounds.play('completed')
  const completionCount = audio.notes.length
  audio.notes.length = 0
  sounds.play('completed', 'trophy')

  assert.ok(audio.notes.length > completionCount)
  const completionNotes = audio.notes.slice(0, completionCount)
  assert.ok(audio.notes[completionCount].start >= Math.max(...completionNotes.map(note => note.end)))
  sounds.setEnabled(false)
  assert.ok(audio.outputs.at(-1).disconnected)
  sounds.dispose()
})
