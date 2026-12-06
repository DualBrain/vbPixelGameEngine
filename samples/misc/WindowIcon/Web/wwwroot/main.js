// Starts the .NET runtime and runs the program's Main. pge.js (the canvas, the input and the sound) is loaded first because the
// program calls its functions by name.
//
// The splash shows the download of the .NET runtime; the program starts at once and draws its first frame, which takes the
// splash away.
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

say('Starting...', 1)

// runMain runs Main and leaves the runtime going: the browser calls the program back for each frame
await runMain()
