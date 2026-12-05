// Starts the .NET runtime and runs the program's Main. pge.js (the canvas, the input and the sound) is loaded first because the
// program calls its functions by name.
//
// The splash shows the download of the .NET runtime, then asks for the MP3 files: the program waits for them (see WebHost.vb),
// and the splash goes away when the program draws its first frame.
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

// Ready: ask for the files, with a button or by dropping them on the page
say('Ready', 1)
document.getElementById('pick').hidden = false
document.getElementById('note').hidden = false
const offer = files => {
  const mp3 = [...files].filter(f => /\.mp3$/i.test(f.name))
  if (mp3.length) pge.offerFiles(mp3)
}
document.getElementById('files').addEventListener('change', e => offer(e.target.files))
window.addEventListener('dragover', e => e.preventDefault())
window.addEventListener('drop', e => { e.preventDefault(); offer(e.dataTransfer.files) })

// runMain runs Main and leaves the runtime going: the browser calls the program back for each frame
await runMain()
