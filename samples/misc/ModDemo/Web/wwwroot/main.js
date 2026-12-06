// Starts the .NET runtime and runs the program's Main. pge.js (the canvas, the input and the sound) is loaded first because the
// program calls its functions by name.
//
// The splash shows the download of the .NET runtime; the program starts at once and draws its first frame, which takes the
// splash away. Modules reach it as dropped files (pge.js reads them and the program is told), either dropped on the page or
// chosen with the picker that the ADD button opens.
import './pge.js'
import { dotnet } from './_framework/dotnet.js'

const fill = document.getElementById('fill')
const pct = document.getElementById('pct')
const status = document.getElementById('status')
const say = (text, fraction) => {
  status.textContent = text
  fill.style.width = Math.round(fraction * 100) + '%'
  pct.textContent = Math.round(fraction * 100) + '%'
}

say('Downloading .NET...', 0)
const { runMain } = await dotnet
  .withModuleConfig({
    onDownloadResourceProgress: (loaded, total) => say(`Downloading .NET... ${loaded} of ${total} files`, total ? loaded / total * 0.95 : 0)
  })
  .create()

// The ADD button (and the A key) choose files. The player draws its own buttons, so the page works out whether the click landed
// on ADD; the numbers are the program's: a canvas of 280 x 264 with the button at 6, 243, 28 x 11 (see ModDemo in Program.vb).
const picker = document.getElementById('files')
const canvas = document.getElementById('pge')
canvas.addEventListener('click', e => {
  const r = canvas.getBoundingClientRect()
  const x = (e.clientX - r.left) / r.width * 280, y = (e.clientY - r.top) / r.height * 264
  if (x >= 6 && x < 34 && y >= 243 && y < 254) picker.click()
})
window.addEventListener('keydown', e => { if (e.key === 'a' || e.key === 'A' || e.key === 'Insert') picker.click() })
picker.addEventListener('change', () => { pge.dropFiles(picker.files); picker.value = '' })

// A frame around the page while files are dragged over it
let depth = 0
window.addEventListener('dragenter', () => { if (depth++ === 0) document.body.classList.add('dragging') })
window.addEventListener('dragleave', () => { if (--depth <= 0) { depth = 0; document.body.classList.remove('dragging') } })
window.addEventListener('drop', () => { depth = 0; document.body.classList.remove('dragging') })

say('Starting...', 1)

// runMain runs Main and leaves the runtime going: the browser calls the program back for each frame
await runMain()
