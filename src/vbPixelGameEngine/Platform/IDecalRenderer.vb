''' <summary>
''' Optional: a renderer that can draw layers and decals itself, on a GPU, at the window's resolution. When the renderer has
''' this interface the engine hands it the layers instead of putting them together on the CPU
''' (<see cref="PixelGameEngine.HardwareDecals"/> turns that off).
''' </summary>
''' <remarks>
''' <para>The engine calls <see cref="DisplayLayers"/> instead of <see cref="IRenderer.DisplayFrame"/> on frames that have a decal or
''' a second layer showing; other frames still go through <c>DisplayFrame</c>, so a renderer always implements both.</para>
''' <para>The renderer draws the shown layers from the last to layer 0 (layer 0, the front, always shows). For each it draws the
''' layer's picture (<c>DrawTarget.Sprite()</c>, which changed whenever <see cref="LayerDesc.Update"/> is True, and always for layer 0)
''' as a quad filling the view, read through <see cref="LayerDesc.Offset"/> and <see cref="LayerDesc.Scale"/> and multiplied by
''' <see cref="LayerDesc.Tint"/>, then each <see cref="GPUTask"/> in order. A layer with a <see cref="LayerDesc.Hook"/> is drawn
''' by calling it. The renderer then presents the frame. The engine clears the tasks afterward, and reuses the ones it made for the next frame, so a renderer must not keep a <see cref="GPUTask"/> beyond the call (copy what it needs).</para>
''' <para>A GPUTask's vertices are in clip space (-1 to 1, +1 at the top); a texture coordinate is given multiplied by the vertex's
''' W and is divided by it per pixel. Blending follows <see cref="DecalMode"/> (see <c>DecalRasterizer.Blend</c> for the exact
''' formulas) and the picture is a <see cref="Decal"/>'s sprite, read by its <see cref="Decal.Filter"/> and <see cref="Decal.Clamp"/>;
''' <see cref="Decal.Version"/> changes when its pixels must be sent again, and <see cref="Decal.RendererData"/> is a place to
''' keep the texture made for it.</para>
''' </remarks>
Public Interface IDecalRenderer

  Sub DisplayLayers(layers As IReadOnlyList(Of LayerDesc), view As RenderView)

End Interface
