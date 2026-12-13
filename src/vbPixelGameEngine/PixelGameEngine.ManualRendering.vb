' Manual rendering (olcPixelGameEngine 2.x, the adv_ calls): the program draws the layers itself, a step at a time, instead of the
' engine drawing them when the frame ends. Meant for a program that mixes its own drawing with the engine's, or draws parts of the
' window separately (split screen, a game view beside a toolbar). It needs a renderer that is an IManualRenderer: the built-in
' Direct3D 11, OpenGL 3.3 and fixed-function OpenGL ones. On any other, ManualRendering stays False and the engine draws the frame
' as always, so a program can ask for it and fall back.

Partial Public MustInherit Class PixelGameEngine

#Region "Manual rendering"

  Private m_manualRequested As Boolean
  Private m_manualBegun As Boolean
  Private m_manualView As RenderView
  ' When decal coordinates are relative to a region of the screen instead of the whole screen (see SetRenderViewport): its size
  Private m_regionWidth As Integer
  Private m_regionHeight As Integer

  ''' <summary>True when the renderer in use can be driven by the program (<see cref="IManualRenderer"/>), so that <see cref="ManualRendering"/> can be turned on.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
  Public ReadOnly Property IsManualRenderingSupported As Boolean
    Get
      Return TypeOf m_renderer Is IManualRenderer
    End Get
  End Property

  ''' <summary>
  ''' True to draw the frame yourself: the engine then does not draw the layers or the console when the frame ends (it only shows what was
  ''' drawn), and the program does it during its update with <see cref="SetRenderViewport"/>, <see cref="DrawLayer"/>,
  ''' <see cref="FlushLayerDecals"/> and <see cref="FlushLayerGPUTasks"/>. Each frame starts with the whole window as the viewport and nothing
  ''' cleared (<see cref="ClearBuffer"/> or <c>SetRenderViewport(..., clear:=True)</c> does that). Does nothing on a renderer that cannot
  ''' do it (see <see cref="IsManualRenderingSupported"/>).
  ''' </summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
  Public Property ManualRendering As Boolean
    Get
      Return m_manualRequested AndAlso IsManualRenderingSupported
    End Get
    Set(value As Boolean)
      m_manualRequested = value AndAlso IsManualRenderingSupported
      ' Turned on in the middle of a frame: begin it now
      If m_manualRequested AndAlso Not m_manualBegun AndAlso m_viewW > 0 Then BeginManualFrame()
    End Set
  End Property

  Private Function CurrentView() As RenderView
    Return New RenderView With {.WindowWidth = m_windowWidth, .WindowHeight = m_windowHeight,
                                .ViewX = m_viewX, .ViewY = m_viewY, .ViewWidth = m_viewW, .ViewHeight = m_viewH,
                                .SubPixelOffsetX = m_subPixelOffsetX, .SubPixelOffsetY = m_subPixelOffsetY}
  End Function

  ' At the start of a frame, before the program's update
  Private Sub BeginManualFrame()
    m_regionWidth = 0
    m_regionHeight = 0
    m_manualBegun = False
    If Not m_manualRequested Then Return
    Dim manual = TryCast(m_renderer, IManualRenderer)
    If manual Is Nothing Then Return
    m_manualView = CurrentView()
    manual.BeginManualFrame(m_manualView)
    StartMetricsRun()
    m_manualBegun = True
  End Sub

  ' At the end of a frame in which the program drew it: shows it. What the program left in the layers is dropped.
  Private Sub EndManualFrame()
    For Each layer In m_layers
      GPUTask.Recycle(layer.Tasks)
    Next
    CType(m_renderer, IManualRenderer).EndManualFrame()
    m_metrics.Frames += 1
    m_manualBegun = False
  End Sub

  ''' <summary>
  ''' Draws into a rectangle of the screen from now on (in the screen's pixels, the same ones everything else is given in). With
  ''' <paramref name="clear"/> the whole window is cleared to black first, depth buffer included. The decal mode goes back to normal.
  ''' Decals queued from now on are laid out over the screen's coordinates, which is squeezed into the rectangle; with
  ''' <paramref name="regionCoordinates"/> they are laid out over the rectangle's own size instead, so (0, 0) is its corner.
  ''' </summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
  Public Sub SetRenderViewport(pos As Vi2d, size As Vi2d, clear As Boolean, regionCoordinates As Boolean)
    If Not m_manualBegun Then Return
    Dim v = m_manualView
    Dim x = v.ViewX + CInt(CLng(pos.x) * v.ViewWidth \ m_screenWidth)
    Dim y = v.ViewY + CInt(CLng(pos.y) * v.ViewHeight \ m_screenHeight)
    Dim w = CInt(CLng(size.x) * v.ViewWidth \ m_screenWidth)
    Dim h = CInt(CLng(size.y) * v.ViewHeight \ m_screenHeight)
    CType(m_renderer, IManualRenderer).SetViewport(x, y, Math.Max(w, 1), Math.Max(h, 1), clear)
    m_decalMode = DecalMode.Normal
    m_regionWidth = If(regionCoordinates, size.x, 0)
    m_regionHeight = If(regionCoordinates, size.y, 0)
  End Sub

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
  Public Sub SetRenderViewport(pos As Vi2d, size As Vi2d, clear As Boolean)
    SetRenderViewport(pos, size, clear, False)
  End Sub

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
  Public Sub SetRenderViewport(pos As Vi2d, size As Vi2d)
    SetRenderViewport(pos, size, False, False)
  End Sub

  ''' <summary>Draws a layer now: its picture over the viewport, or, if it has a custom render function (<see cref="SetLayerCustomRenderFunction"/>), that. A layer that is not shown is not drawn. Its decals and 3D shapes are drawn by <see cref="FlushLayerDecals"/> and <see cref="FlushLayerGPUTasks"/>.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
  Public Sub DrawLayer(layer As Byte)
    If Not m_manualBegun OrElse layer >= m_layers.Count Then Return
    Dim l = m_layers(layer)
    If layer > 0 AndAlso Not l.Show Then Return
    Dim refresh = layer = 0 OrElse l.Update
    CType(m_renderer, IManualRenderer).DrawLayer(l, refresh)
    m_metrics.LayersDrawn += 1
    If refresh Then m_metrics.LayerUploads += 1
    l.Update = False
  End Sub

  ''' <summary>Draws the 2D decals queued on a layer now, in the order they were queued, and removes them from the layer.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
  Public Sub FlushLayerDecals(layer As Byte)
    FlushLayerTasks(layer, False)
  End Sub

  ''' <summary>Draws the 3D shapes queued on a layer (<see cref="DrawMesh3D"/> and the others) now, in the order they were queued, and removes them from the layer.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX004")>
  Public Sub FlushLayerGPUTasks(layer As Byte)
    FlushLayerTasks(layer, True)
  End Sub

  Private Sub FlushLayerTasks(layer As Byte, is3D As Boolean)
    If Not m_manualBegun OrElse layer >= m_layers.Count Then Return
    Dim l = m_layers(layer)
    Dim chosen As New List(Of GPUTask)
    For Each task In l.Tasks
      If task.Is3D = is3D Then chosen.Add(task)
    Next
    If chosen.Count = 0 Then Return
    CountTasks(chosen)
    CType(m_renderer, IManualRenderer).DrawTasks(chosen)
    l.Tasks.RemoveAll(Function(t) t.Is3D = is3D)
    GPUTask.Recycle(chosen)
  End Sub

#End Region

End Class
