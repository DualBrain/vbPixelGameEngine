// What the browser contributes to the game: a canvas to draw the frames on, and the keyboard, mouse and focus events.
// The program calls these functions by name (see BrowserInterop.vb). Events are queued here and the program collects them
// once per frame with drainEvents, so the page never has to call into .NET.

// Event types in the queue, three numbers each: type, a, b
const MOUSE_MOVE = 0     // x, y in canvas pixels
const MOUSE_BUTTON = 1   // button (0 left, 1 right, 2 middle), 1 pressed or 0 released
const MOUSE_WHEEL = 2    // 120 per notch forward, -120 back
const KEY = 3            // key code, 1 pressed or 0 released
const KEY_FOCUS = 4      // 1 gained, 0 lost
const MOUSE_FOCUS = 5    // 1 entered, 0 left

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
  canvas.style.width = Math.floor(canvas.width * scale) + 'px'
  canvas.style.height = Math.floor(canvas.height * scale) + 'px'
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
  return [Math.floor((e.clientX - rect.left) * state.canvas.width / rect.width),
          Math.floor((e.clientY - rect.top) * state.canvas.height / rect.height)]
}

function black() {
  state.context.fillStyle = '#000'
  state.context.fillRect(0, 0, state.canvas.width, state.canvas.height)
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
    startStats()
  },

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
    state.context.drawImage(state.frame, 0, 0, width, height, viewX, viewY, viewWidth, viewHeight)
    stats.frames++
    stats.show += performance.now() - began
  },

  clear() { black() },

  // A program tells the page how far its loading has got (0 to 1); the page shows it however it likes
  progress(what, fraction) {
    window.dispatchEvent(new CustomEvent('pge-progress', { detail: { what, fraction } }))
  },

  setTitle(title) { document.title = title },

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
