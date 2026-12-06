// What the browser contributes to the game: a canvas to draw the frames on, and the keyboard, mouse and focus events.
// The program calls these functions by name (see BrowserInterop.vb). Events are queued here and the program collects them
// once per frame with drainEvents, so the page never has to call into .NET.

// Event types in the queue, three numbers each: type, a, b
const MOUSE_MOVE = 0     // x, y in page pixels, from the canvas's top left corner (the window's coordinates)
const MOUSE_BUTTON = 1   // button (0 left, 1 right, 2 middle), 1 pressed or 0 released
const MOUSE_WHEEL = 2    // 120 per notch forward, -120 back
const KEY = 3            // key code, 1 pressed or 0 released
const KEY_FOCUS = 4      // 1 gained, 0 lost
const MOUSE_FOCUS = 5    // 1 entered, 0 left
const FILES_DROPPED = 6  // files were dropped on the page and are ready to be taken (takeDropped)
const SIZE = 7           // the canvas as it is shown in the page: width, height in page pixels (the window's size)

const state = {
  canvas: null,
  context: null,
  frame: null,
  frameContext: null,
  events: []
}

// Keys whose default action (scrolling, leaving the canvas) would get in the game's way
const swallowed = new Set([8, 9, 32, 33, 34, 35, 36, 37, 38, 39, 40])

function fitCanvas() {
  const canvas = state.canvas
  const scale = Math.min(window.innerWidth / canvas.width, window.innerHeight / canvas.height)
  const width = Math.floor(canvas.width * scale), height = Math.floor(canvas.height * scale)
  canvas.style.width = width + 'px'
  canvas.style.height = height + 'px'
  post(SIZE, width, height)
}

// A small readout in the top right corner: frames shown per second, the time the game takes to make a frame, and the time
// the canvas takes to show it. It updates once a second.
const stats = { element: null, frames: 0, since: performance.now(), work: 0, workFrames: 0, show: 0, resolvedAt: 0 }

function startStats() {
  const element = document.createElement('div')
  element.style.cssText = 'position:fixed;top:6px;right:8px;padding:2px 8px;background:rgba(0,0,0,0.65);color:#7f7;' +
    'font:13px monospace;pointer-events:none;z-index:10;white-space:pre'
  document.body.appendChild(element)
  stats.element = element
  setInterval(() => {
    const now = performance.now()
    const seconds = (now - stats.since) / 1000
    const fps = stats.frames / seconds
    const work = stats.workFrames ? stats.work / stats.workFrames : 0
    const show = stats.frames ? stats.show / stats.frames : 0
    element.textContent = fps.toFixed(1) + ' fps   game ' + work.toFixed(1) + ' ms   canvas ' + show.toFixed(1) + ' ms'
    stats.frames = 0; stats.work = 0; stats.workFrames = 0; stats.show = 0; stats.since = now
  }, 1000)
}

function post(type, a, b) {
  state.events.push(type, a, b)
}

function position(e) {
  const rect = state.canvas.getBoundingClientRect()
  return [Math.floor(e.clientX - rect.left), Math.floor(e.clientY - rect.top)]
}

function black() {
  state.context.fillStyle = '#000'
  state.context.fillRect(0, 0, state.canvas.width, state.canvas.height)
}

// ---- Sound ----------------------------------------------------------------------------------------------------------
// The program's sound engine (BrowserAudioEngine.vb) hands the browser the files and the browser decodes and plays them: short
// sounds are decoded to memory and played through Web Audio, music is played by an <audio> element, which streams it.
// Browsers only start sound after the person has clicked or pressed a key; until then music waits, and starts at the first.
const sound = { context: null, items: [null], voices: [], waiting: new Set(), unlocked: false }

function soundContext() {
  if (!sound.context) sound.context = new (window.AudioContext || window.webkitAudioContext)()
  return sound.context
}

function unlockSound() {
  if (sound.unlocked) return
  sound.unlocked = true
  if (sound.context) sound.context.resume()
  for (const audio of sound.waiting) audio.play().catch(() => {})
  sound.waiting.clear()
}
for (const type of ['keydown', 'pointerdown', 'touchend']) window.addEventListener(type, unlockSound, { passive: true })

function startMusic(audio) {
  audio.play().catch(() => sound.waiting.add(audio))
}

function startSample(voice) {
  const item = sound.items[voice.id]
  const context = soundContext()
  const source = context.createBufferSource()
  const gain = context.createGain()
  source.buffer = item.buffer
  source.loop = voice.loop
  gain.gain.value = voice.volume
  source.connect(gain).connect(context.destination)
  source.onended = () => { sound.voices = sound.voices.filter(v => v !== voice) }
  voice.node = source
  source.start()
}

// A stream the program mixes itself (BrowserAudioOutput.vb): blocks of 16-bit samples are turned into buffers and scheduled
// one after another, and the program asks how much is queued so that it keeps about a third of a second ahead.
const picked = { list: [], waiters: [] }
const stream = { rate: 44100, channels: 2, next: 0 }

// Files dropped on the page, for a program that wants them (PixelGameEngine.OnUserFilesDropped). The files are read here, then the
// program is told with an event and takes them: takeDropped, then droppedName and droppedBytes for each.
const dropped = { pending: [], taken: [] }

// Reads the files and tells the program (from a drop, or from a page that lets the person choose files with a picker instead)
async function addDropped(files) {
  for (const file of files) dropped.pending.push({ name: file.name, bytes: new Uint8Array(await file.arrayBuffer()) })
  if (files.length) post(FILES_DROPPED, 0, 0)
}

function listenForDrops() {
  // Without a preventDefault on dragover the browser would open the file instead of dropping it
  window.addEventListener('dragover', e => { if (e.dataTransfer && [...e.dataTransfer.types].includes('Files')) e.preventDefault() })
  window.addEventListener('drop', e => {
    if (!e.dataTransfer || !e.dataTransfer.files.length) return
    e.preventDefault()
    addDropped([...e.dataTransfer.files])
  })
}

function stopVoice(voice) {
  if (voice.audio) { voice.audio.pause(); sound.waiting.delete(voice.audio) }
  if (voice.node) { voice.node.onended = null; try { voice.node.stop() } catch { } }
  sound.voices = sound.voices.filter(v => v !== voice)
}

globalThis.pge = {

  // Sizes the canvas (in pixels) and starts listening for input
  init(width, height) {
    const canvas = document.getElementById('pge')
    canvas.width = width
    canvas.height = height
    state.canvas = canvas
    state.context = canvas.getContext('2d', { alpha: false })
    state.context.imageSmoothingEnabled = false
    black()
    fitCanvas()
    window.addEventListener('resize', fitCanvas)

    canvas.addEventListener('mousemove', e => { const [x, y] = position(e); post(MOUSE_MOVE, x, y) })
    canvas.addEventListener('mousedown', e => {
      canvas.focus()
      post(MOUSE_BUTTON, e.button === 0 ? 0 : e.button === 2 ? 1 : 2, 1)
    })
    // A button released outside the canvas still counts
    window.addEventListener('mouseup', e => post(MOUSE_BUTTON, e.button === 0 ? 0 : e.button === 2 ? 1 : 2, 0))
    canvas.addEventListener('contextmenu', e => e.preventDefault())
    canvas.addEventListener('wheel', e => { e.preventDefault(); post(MOUSE_WHEEL, e.deltaY < 0 ? 120 : -120, 0) }, { passive: false })
    canvas.addEventListener('mouseenter', () => post(MOUSE_FOCUS, 1, 0))
    canvas.addEventListener('mouseleave', () => post(MOUSE_FOCUS, 0, 0))
    canvas.addEventListener('focus', () => post(KEY_FOCUS, 1, 0))
    canvas.addEventListener('blur', () => post(KEY_FOCUS, 0, 0))

    // The engine makes its own key repeats, so the browser's are dropped
    window.addEventListener('keydown', e => {
      if (swallowed.has(e.keyCode)) e.preventDefault()
      if (!e.repeat) post(KEY, e.keyCode, 1)
    })
    window.addEventListener('keyup', e => post(KEY, e.keyCode, 0))
    canvas.focus()
    post(KEY_FOCUS, 1, 0)
    listenForDrops()
    startStats()
  },

  // Gives the program files the person chose in a picker, as if they had been dropped
  dropFiles(files) { return addDropped([...files]) },

  // The files dropped since the last call: how many, then the name and the bytes of each (by number)
  takeDropped() {
    dropped.taken = dropped.pending
    dropped.pending = []
    return dropped.taken.length
  },
  droppedName(i) { return dropped.taken[i].name },
  droppedBytes(i) { return dropped.taken[i].bytes },

  // Shows a frame: width * height RGBA bytes, scaled into the rectangle (the rest of the canvas is black)
  present(bytes, width, height, viewX, viewY, viewWidth, viewHeight) {
    const began = performance.now()
    if (!document.body.hasAttribute('data-hold-splash')) document.body.classList.add('running')
    if (!state.frame || state.frame.width !== width || state.frame.height !== height) {
      state.frame = document.createElement('canvas')
      state.frame.width = width
      state.frame.height = height
      state.frameContext = state.frame.getContext('2d')
    }
    const pixels = new Uint8ClampedArray(bytes.buffer, bytes.byteOffset, width * height * 4)
    state.frameContext.putImageData(new ImageData(pixels, width, height), 0, 0)
    black()
    state.context.imageSmoothingEnabled = false
    // The canvas is shown at the picture's own proportions, so the picture fills it; the rectangle the engine works out is in
    // the page's pixels (the window's), not the canvas's own
    state.context.drawImage(state.frame, 0, 0, width, height, 0, 0, state.canvas.width, state.canvas.height)
    stats.frames++
    stats.show += performance.now() - began
  },

  clear() { black() },

  // The size of the page's visible area (the display, for a page), and whether the browser has the page full screen
  viewport() { return [window.innerWidth, window.innerHeight] },
  isFullscreen() { return document.fullscreenElement || (window.innerWidth >= screen.width && window.innerHeight >= screen.height) ? 1 : 0 },
  // The canvas as it is shown now (the window's size)
  canvasSize() { const r = state.canvas.getBoundingClientRect(); return [Math.floor(r.width), Math.floor(r.height)] },

  // The sound calls; ids are handed out in order, from 1
  loadSample(bytes) {
    const item = { kind: 'sample', buffer: null, waiting: [] }
    sound.items.push(item)
    soundContext().decodeAudioData(bytes.slice().buffer).then(buffer => {
      item.buffer = buffer
      for (const voice of item.waiting) startSample(voice)
      item.waiting = []
    }).catch(() => {})
    return sound.items.length - 1
  },

  audioOpen(rate, channels) {
    stream.rate = rate
    stream.channels = channels
    stream.next = 0
  },

  audioWrite(bytes) {
    const context = soundContext()
    const channels = stream.channels
    const frames = Math.floor(bytes.length / (2 * channels))
    if (frames === 0) return
    const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength)
    const buffer = context.createBuffer(channels, frames, stream.rate)
    for (let c = 0; c < channels; c++) {
      const data = buffer.getChannelData(c)
      for (let i = 0; i < frames; i++) data[i] = view.getInt16((i * channels + c) * 2, true) / 32768
    }
    const source = context.createBufferSource()
    source.buffer = buffer
    source.connect(context.destination)
    // Behind the clock means the sound ran dry: start again a moment ahead
    const at = Math.max(stream.next, context.currentTime + 0.02)
    source.start(at)
    stream.next = at + frames / stream.rate
  },

  audioQueued() {
    return sound.context ? Math.max(0, stream.next - sound.context.currentTime) : 0
  },

  // Files the person picked in the page, for a program that plays or opens them (see Mp3DemoWeb): the page hands them over
  // with offerFiles, the program waits for the first with waitForFiles and takes them by number
  async offerFiles(files) {
    for (const file of files) picked.list.push({ name: file.name, bytes: new Uint8Array(await file.arrayBuffer()) })
    for (const resume of picked.waiters.splice(0)) resume()
  },

  waitForFiles() { return picked.list.length ? Promise.resolve() : new Promise(resolve => picked.waiters.push(resolve)) },
  pickedCount() { return picked.list.length },
  pickedName(i) { return picked.list[i].name },
  pickedBytes(i) { return picked.list[i].bytes },

  loadMusic(bytes) {
    sound.items.push({ kind: 'music', url: URL.createObjectURL(new Blob([bytes.slice()])) })
    return sound.items.length - 1
  },

  play(id, loop, volume) {
    const item = sound.items[id]
    if (!item) return
    const voice = { id, loop, volume }
    sound.voices.push(voice)
    if (item.kind === 'music') {
      voice.audio = new Audio(item.url)
      voice.audio.loop = loop
      voice.audio.volume = Math.max(0, Math.min(1, volume))
      voice.audio.onended = () => { sound.voices = sound.voices.filter(v => v !== voice) }
      startMusic(voice.audio)
    } else if (item.buffer) {
      startSample(voice)
    } else {
      item.waiting.push(voice)
    }
  },

  stopSound(id) {
    const voice = sound.voices.find(v => v.id === id)
    if (voice) stopVoice(voice)
  },

  // For finding out what the sound is doing, from the browser's console: pge.soundState()
  soundState() {
    return {
      unlocked: sound.unlocked,
      loaded: sound.items.length - 1,
      voices: sound.voices.map(v => ({ id: v.id, loop: v.loop, volume: v.volume, paused: v.audio?.paused, time: v.audio?.currentTime, duration: v.audio?.duration, error: v.audio?.error?.message }))
    }
  },

  stopAllSounds() {
    for (const voice of [...sound.voices]) stopVoice(voice)
  },


  // A program tells the page how far its loading has got (0 to 1); the page shows it however it likes
  progress(what, fraction) {
    window.dispatchEvent(new CustomEvent('pge-progress', { detail: { what, fraction } }))
  },

  setTitle(title) { document.title = title },

  // The tab's icon: a square image of RGBA bytes, or none (an empty array) to go back to the page's own
  setIcon(rgba, size) {
    let link = document.querySelector("link[rel~='icon']")
    if (pge.pageIcon === undefined) pge.pageIcon = link ? link.href : null
    if (!rgba || rgba.length === 0) {
      if (link && pge.pageIcon) link.href = pge.pageIcon
      else if (link) link.remove()
      return
    }
    const c = document.createElement('canvas')
    c.width = c.height = size
    c.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(rgba), size, size), 0, 0)
    if (!link) { link = document.createElement('link'); link.rel = 'icon'; document.head.appendChild(link) }
    link.type = 'image/png'
    link.href = c.toDataURL('image/png')
  },

  // The events since the last call, as a flat list of (type, a, b)
  drainEvents() {
    const events = state.events
    state.events = []
    return events
  },

  // A promise that is kept at the browser's next frame
  nextFrame() {
    // The game's work on the last frame: from the browser calling it back until it asks for the next
    if (stats.resolvedAt) { stats.work += performance.now() - stats.resolvedAt; stats.workFrames++ }
    return new Promise(resolve => requestAnimationFrame(() => { stats.resolvedAt = performance.now(); resolve() }))
  }
}
