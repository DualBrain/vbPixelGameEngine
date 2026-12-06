// Starts the .NET runtime and runs the program's Main. pge.js (the canvas and the input) is loaded first because the
// program calls its functions by name.
//
// The splash screen shows one progress bar for both stages: downloading the .NET runtime (the first 40%) and the game
// loading its pictures (the rest). The game reports the second stage with 'pge-progress' events (see ShadowOfTheBeast
// .LoadProgress in SotB/Program.vb); the page, which has data-hold-splash on its body, keeps the splash up until the game
// reports that it has finished.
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
const paint = () => new Promise(resolve => requestAnimationFrame(() => setTimeout(resolve, 0)))

window.addEventListener('pge-progress', e => {
  const { what, fraction } = e.detail
  say(what, 0.4 + fraction * 0.6)
  if (fraction >= 1) document.body.classList.add('running')
})

say('Downloading .NET...', 0)
const { runMain } = await dotnet
  .withModuleConfig({
    onDownloadResourceProgress: (loaded, total) => say(`Downloading .NET... ${loaded} of ${total} files`, total ? loaded / total * 0.38 : 0)
  })
  .create()

say('Starting the game...', 0.39)
await paint()   // lets the browser show the message before the (synchronous) start-up work

// runMain runs Main and leaves the runtime going (dotnet.run() would shut it down as soon as Main returns, but the game
// goes on after that: the browser calls it back for each frame)
await runMain()
