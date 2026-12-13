# Decals and Layers

A *decal* is a picture drawn as a shape rather than as pixels: it can be turned, scaled by any amount (also less than one), warped to any four corners, tinted, blended with what is behind it in several ways, and placed between whole pixels. A *layer* is a screen sized picture of its own that is drawn behind the canvas, and decals can be drawn over any layer. This is olcPixelGameEngine 2.x's model, and its names are kept.

Decals and layers work on every backend, in two ways. A renderer that can draw on a GPU (`IDecalRenderer`: the built-in Direct3D 11, OpenGL 3.3 and fixed-function OpenGL renderers) is handed the layers and their `GPUTask`s and draws them at the window's resolution, so a decal is as sharp as the window, not as the canvas's pixels. Every other renderer (GDI, XRender, the headless and the sample backends) shows the layers the engine has put together on the CPU, at the canvas's resolution, with the same blend formulas. `HardwareDecals = False` forces the software path on any backend, for comparing the two or for a game that must look the same everywhere. Which one is running: `IsHardwareDecalsActive`. The two agree on blending, tint, layer offset and scale; they differ only where the GPU's rules differ from the engine's (the exact pixels a one pixel line touches, and the smoothing of a filtered decal at an odd size).

To draw decals yourself in a renderer, implement `IDecalRenderer` (one method, `DisplayLayers`); the contract is in the remarks of `Platform/IDecalRenderer.vb`, and `BackendGl33` and `BackendD3d11` are the plain frame renderers the built-in ones grew from.

Every decal call queues a `GPUTask` on the layer that is the draw target. At the end of the frame the layers are put together, the last one first and the canvas (layer 0) on top, each followed by its decals in the order they were drawn, and the result is shown. A program that never uses a decal or a layer costs nothing extra: the canvas is shown as it is. The pieces the engine queues are kept when the frame is done with them and used again, so drawing a decal does not make garbage once a frame or two has run; a renderer must therefore not keep a `GPUTask` it was given beyond the call that gave it (copy what it needs). A task a program creates and adds to a layer itself is never reused.

```vb
Dim badge As New Decal(New Sprite("badge.png"), filter:=True)

' in OnUserUpdate
DrawRotatedDecal(New Vf2d(100, 80), badge, angle, New Vf2d(16, 16), New Vf2d(2, 2))
SetDecalMode(DecalMode.Additive)
FillRectDecal(New Vf2d(0, 0), New Vf2d(64, 64), New Pixel(255, 128, 0, 160))
SetDecalMode(DecalMode.Normal)
```

`DecalDemo` shows decals, a warped quad, text at odd sizes and a background layer.

## Decal

```vb
Public Sub New(sprite As Sprite, Optional filter As Boolean = False, Optional clamp As Boolean = True)
Public ReadOnly Property Sprite As Sprite
Public ReadOnly Property Width, Height As Integer
Public ReadOnly Property UVScale As Vf2d
Public Sub Update()
```
A sprite made ready to draw. `filter` smooths it between pixels (otherwise it shows as blocks). `clamp` uses the edge pixels outside the picture (otherwise it repeats). Change the sprite's pixels and call `Update` to have the decal follow. A decal reads the sprite's own pixels, so the sprite must stay alive.

`Renderable` keeps a `Sprite` and a `Decal` of it together: `Load(file)`, `Create(width, height)`, `Sprite()`, `Decal()`.

## Drawing

Positions and sizes are `Vf2d` in canvas pixels, and may be fractions. A decal given as `Nothing` is plain colors. Where a tint or scale is left out it is white or (1, 1).

| Call | Draws |
|---|---|
| `DrawDecal(pos, decal[, scale[, tint]])` | the whole decal |
| `DrawPartialDecal(pos, decal, sourcePos, sourceSize[, scale[, tint]])` | a part of it |
| `DrawPartialDecal(pos, size, decal, sourcePos, sourceSize[, tint])` | a part, stretched to a size |
| `DrawRotatedDecal(pos, decal, angle[, center[, scale[, tint]]])` | turned by `angle` (radians) about `center`, a point in the picture |
| `DrawPartialRotatedDecal(pos, decal, angle, center, sourcePos, sourceSize[, scale[, tint]])` | a part of it, turned |
| `DrawWarpedDecal(decal, corners[, tint])` | on four corners (top left, bottom left, bottom right, top right) of any shape, with perspective |
| `DrawPartialWarpedDecal(decal, corners, sourcePos, sourceSize[, tint])` | a part of it, warped |
| `DrawExplicitDecal(decal, pos, uv, colors[, elements])` | any shape, with texture coordinates (0 to 1) and a color per corner |
| `DrawPolygonDecal(decal, pos, uv[, tint])` and variants | a convex shape with a picture (colors per corner, perspective factors) |
| `FillRectDecal(pos, size[, color])`, `GradientFillRectDecal(pos, size, tl, bl, br, tr)` | a rectangle, flat or with a color at each corner |
| `FillTriangleDecal(p0, p1, p2[, color])`, `GradientTriangleDecal(...)` | a triangle |
| `DrawRectDecal(pos, size[, color])`, `DrawLineDecal(p1, p2[, color])` | an outline, and a line |
| `DrawStringDecal(pos, text[, color[, scale]])`, `DrawStringPropDecal(...)` | text with the built in font, scaled by any amount |
| `DrawRotatedStringDecal(pos, text, angle[, center[, color[, scale]]])`, `DrawRotatedStringPropDecal(...)` | turned text |

As in 2.x, the form with a scale rounds the decal's corners to the window's pixel grid (the canvas's, when the engine draws the decals itself), so parts of a sheet of tiles or letters land on whole pixels; `DrawStringDecal` and its relatives go through it. The form with a size does not round.

`SetDecalMode(mode)` chooses how the decals drawn after are blended with what is behind: `Normal` (the alpha says how much shows), `Additive` (light), `Multiplicative` (shadow, tinted glass), `Stencil` (scales what is behind by the alpha), `Illuminate` (the opposite of Normal) and `Wireframe` (the outline only). `SetDecalStructure(layout)` chooses how the corners make triangles: `Fan` (the default), `Strip`, `List` or `Line`.

## Patches

`decal.Patch(pos, size)` (in the decal's pixels) or `decal.Patch(pBL, pTL, pTR, pBR)` (texture coordinates, 0 to 1) names a part of a decal, and a `Decal` converts to a patch of the whole of it. `DrawDecal(pos, patch[, size])` draws it with its top left at `pos`; as in 2.30 the last argument is the size in pixels (default 1 by 1), not a factor. `Sprite.Patch(...)` and `DrawSprite(pos, spritePatch[, size])` do the same with the sprite's pixels.

## Textured fills on the canvas

`FillTexturedTriangle(points, tex, colors, sprite)` and `FillTexturedPolygon(points, tex, colors, sprite[, layout])` are not decals: they fill the draw target's own pixels with a sprite's, a color per corner multiplied in, and they honor the pixel mode. Texture coordinates run 0 to 1 across the sprite, and `sprite` may be `Nothing`.

## Layers

```vb
Public Function CreateLayer() As Integer
Public Sub SetDrawTarget(layer As Byte, dirty As Boolean)
Public Sub SetDrawLayer(layer As Byte)
Public Sub EnableLayer(layer As Byte, show As Boolean)
Public Sub SetLayerOffset(layer As Byte, offset As Vf2d)
Public Sub SetLayerScale(layer As Byte, scale As Vf2d)
Public Sub SetLayerTint(layer As Byte, tint As Pixel)
Public Sub SetLayerCustomRenderFunction(layer As Byte, hook As Action)
Public Function GetLayers() As List(Of LayerDesc)
```
Layer 0 is the canvas, always shown, and the front. `CreateLayer` adds one behind the others, hidden, with an opaque black picture (clear it to `Presets.Blank` to see through it). While a layer is the draw target, every drawing call (pixels and decals) goes to it; `SetDrawTarget(Nothing)` goes back to layer 0. `SetDrawTarget(layer, dirty)` needs both arguments in VB, because `SetDrawTarget(Nothing)` could not be told from a one argument layer number; `SetDrawLayer(layer)` is the short form.

`SetLayerOffset` and `SetLayerScale` choose which part of the layer's picture the screen shows (as fractions of it; the picture's edge pixels repeat beyond it), so a layer can be scrolled or zoomed without drawing it again. `SetLayerTint` multiplies it by a color, and its alpha makes the layer see-through.

## Hardware 3D

Lightweight 3D drawing, the `HW3D_` calls of olcPixelGameEngine 2.30 with .NET names: meshes with a projection matrix, a depth buffer and face culling. Each call queues a 3D `GPUTask` on the draw target's layer, like a decal, and the end of the frame draws them.

| Call | What it does |
|---|---|
| `SetProjection3D(matrix)` | The projection matrix for what is queued from now on (each piece of drawing keeps the one set when it was queued). The identity until set |
| `DepthTest3D` | True (the default) hides what is behind what is nearer |
| `CullMode3D` | Which faces are drawn: `CullMode.None` (all, the default), `CW` (only clockwise triangles on the screen), `CCW` (only counterclockwise ones) |
| `DrawMesh3D(modelView, decal, layout, vertices [, tint])` | A shape: `GPUVertex`es (X, Y, Z in model space, U and V, a color; W is ignored) made into triangles by `layout` (`Fan`, `Strip`, `List`, or `Line`), moved by `modelView`, then projected. `decal` may be Nothing for plain colors. An overload takes the positions, texture coordinates and colors as separate lists, as 2.30 does |
| `DrawLine3D(modelView, p1, p2, color)` | A line between two points (each `{x, y, z}`) |
| `DrawBox3D(modelView, pos, size, color)` | The edges of a box; `pos` is its corner with the smallest x, y and z |

Matrices are 16 `Single`s, column by column, as OpenGL takes them (the translation is the last four numbers), so a matrix made for OpenGL or for the 2.30 engine works as it is; clip space is OpenGL's too, from -1 to 1 in x, y and z with +1 at the top and far away. The engine has no matrix type for this (the `Graphics3D` extension has its own `Mat4x4`, which is row by row), so a program brings its own: the `Hardware3DDemo` sample has a perspective, a translation, two rotations and a product in under thirty lines.

Where it is drawn: the renderers with `IHardware3DRenderer` (Direct3D 11, OpenGL 3.3 and fixed-function OpenGL) draw the 3D tasks on the GPU, with a depth buffer the size of the window. On any other backend the engine draws the whole frame in software, at the canvas's resolution, with a depth buffer of its own and the same rules, so a program works the same everywhere, only sharper on a GPU. The `Wireframe` decal mode draws a 3D shape's edges. A 3D task is drawn after its layer's picture, in queue order, and shares one depth buffer with every other layer's 3D tasks for the frame. There is no lighting and there are no normals; shade the vertex colors yourself.

## Manual rendering

The `adv_` calls of 2.30, with .NET names: the program draws the frame itself, a step at a time, instead of the engine drawing the layers when the frame ends. It is for a program that wants to draw parts of the window separately (split screen, a game view beside a toolbar) or to mix its own drawing with the engine's. It needs a renderer that can be driven by hand (`IManualRenderer`: the Direct3D 11, OpenGL 3.3 and OpenGL 1.x renderers); on any other, `ManualRendering` stays False, the calls below do nothing, and the engine draws the frame as usual, so a program can ask for it and still run. `IsManualRenderingSupported` says which.

| Call | What it does |
|---|---|
| `ManualRendering` | True to draw the frame yourself. The engine then skips the layers and the console when the frame ends and only shows what you drew. Each frame starts with the whole window as the viewport and nothing cleared |
| `SetRenderViewport(pos, size [, clear [, regionCoordinates]])` | Draws into a rectangle of the screen (in screen pixels, top left origin) from now on. `clear` first clears the whole window to black, depth buffer included. The decal mode goes back to normal. Decals queued afterward are laid out over the whole screen's coordinates, squeezed into the rectangle; with `regionCoordinates` they are laid out over the rectangle's own size, so (0, 0) is its corner |
| `DrawLayer(layer)` | Draws a layer now: its picture over the viewport, or its custom render function if it has one. A layer that is not shown is skipped |
| `FlushLayerDecals(layer)` | Draws the 2D decals queued on the layer now, in order, and removes them from it |
| `FlushLayerGPUTasks(layer)` | The same for the 3D shapes (`DrawMesh3D` and the others) |

Anything left queued when the frame ends is dropped. `ClearBuffer(color, depth)` clears the window to a color, and the depth buffer too when `depth` is True (the default), which is also how a program clears depth between two views. In 2.30 the first two flushes draw the decals and the GPU tasks of a layer from two lists, GPU tasks first; here there is one queue, so `FlushLayerDecals` takes the 2D tasks in it and `FlushLayerGPUTasks` the 3D ones. The `SplitScreenDemo` sample draws two views of a cube this way.

## Not here yet

`EnablePixelTransfer` exists and does nothing, since drawing here has no upload step. The `Hook` of a layer is called in place of drawing it: on a GPU renderer it can draw with that renderer's own calls (OpenGL ones on the OpenGL renderers), and the software path has nothing of its own to draw with.
