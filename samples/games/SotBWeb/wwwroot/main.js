// Starts the .NET runtime and runs the program's Main. pge.js (the canvas and the input) is loaded first because the
// program calls its functions by name. The splash screen shows the download progress until the first frame is drawn.
import './pge.js'
import { dotnet } from './_framework/dotnet.js'

const fill = document.getElementById('fill')
const status = document.getElementById('status')
const say = (text, fraction) => {
  status.textContent = text
  if (fraction !== undefined) fill.style.width = Math.round(fraction * 100) + '%'
}
const paint = () => new Promise(resolve => requestAnimationFrame(() => setTimeout(resolve, 0)))

say('Downloading .NET...', 0)
const { runMain } = await dotnet
  .withModuleConfig({
    onDownloadResourceProgress: (loaded, total) => say(`Downloading .NET... ${loaded} of ${total} files`, total ? loaded / total * 0.9 : 0)
  })
  .create()

say('Starting the game...', 0.95)
await paint()   // lets the browser show the message before the (synchronous) start-up work

// runMain runs Main and leaves the runtime going (dotnet.run() would shut it down as soon as Main returns, but the game
// goes on after that: the browser calls it back for each frame)
await runMain()
