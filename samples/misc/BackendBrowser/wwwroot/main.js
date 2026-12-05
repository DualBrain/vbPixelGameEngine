// Starts the .NET runtime and runs the program's Main. pge.js (the canvas and the input) is loaded first because the
// program calls its functions by name.
import './pge.js'
import { dotnet } from './_framework/dotnet.js'

// runMain runs Main and leaves the runtime going (dotnet.run() would shut it down as soon as Main returns, but the game
// goes on after that: the browser calls it back for each frame)
const { runMain } = await dotnet.create()
document.getElementById('status').remove()
await runMain()
