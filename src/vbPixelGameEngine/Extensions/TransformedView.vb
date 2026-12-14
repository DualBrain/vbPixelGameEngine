' Port of olcPGEX_TransformedView v1.10: a pannable, zoomable view of a world.
'
' You draw in world coordinates and the view turns them into screen coordinates: screen = (world - offset) * scale.
' Everything the engine draws has a version here (pixels, lines, shapes, sprites, text, and every decal call),
' plus HandlePanAndZoom, which gives a game a mouse-driven map or editor view in one line.
' TileTransformedView is the same with a world made of tiles (one world unit per tile).
'
' The overloads that draw through a Shade (the original's OLC_USING_PGEX_SHADER ones) are here too.
'
'   Dim tv As New TransformedView
'   tv.Initialise(New Vi2d(ScreenWidth, ScreenHeight))
'   ...
'   tv.HandlePanAndZoom()               ' middle mouse button pans, the wheel zooms
'   tv.FillRect(New Vf2d(10, 10), New Vf2d(5, 5), Presets.Red)

''' <summary>A view onto a world that can be panned and zoomed. Draw in world units; the view turns them into screen pixels.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public Class TransformedView
  Inherits PgeExtension
  Implements Wireframe.IWireRenderer

  Protected m_worldOffset As New Vf2d(0.0F, 0.0F)
  Protected m_worldScale As New Vf2d(1.0F, 1.0F)
  Protected m_recipPixel As New Vf2d(1.0F, 1.0F)
  Protected m_pixelScale As New Vf2d(1.0F, 1.0F)
  Protected m_panning As Boolean
  Protected m_startPan As New Vf2d(0.0F, 0.0F)
  Protected m_viewArea As Vi2d
  Protected m_zoomClamp As Boolean
  Protected m_maxScale As New Vf2d(0.0F, 0.0F)
  Protected m_minScale As New Vf2d(0.0F, 0.0F)

  Public Sub New()
  End Sub

  ''' <param name="viewArea">The size of the area the view covers on the screen, in pixels.</param>
  Public Overridable Sub Initialise(viewArea As Vi2d)
    Initialise(viewArea, New Vf2d(1.0F, 1.0F))
  End Sub

  ''' <param name="viewArea">The size of the area the view covers on the screen, in pixels.</param>
  ''' <param name="pixelScale">How many screen pixels one world unit is to begin with (for a tile view, the size of a tile). Also the size a decal or a sprite is drawn at for a scale of 1.</param>
  Public Overridable Sub Initialise(viewArea As Vi2d, pixelScale As Vf2d)
    SetViewArea(viewArea)
    SetWorldScale(pixelScale)
    m_pixelScale = pixelScale
    m_recipPixel = 1.0F / m_pixelScale
  End Sub

  Public Function GetPGE() As PixelGameEngine
    Return Pge
  End Function

#Region "The view"

  ''' <summary>The world position at the top left of the view.</summary>
  Public Sub SetWorldOffset(offset As Vf2d)
    m_worldOffset = offset
  End Sub

  Public Sub MoveWorldOffset(deltaOffset As Vf2d)
    m_worldOffset += deltaOffset
  End Sub

  ''' <summary>Screen pixels per world unit, for each axis. Clamped to the scale extents when that is enabled.</summary>
  Public Sub SetWorldScale(scale As Vf2d)
    m_worldScale = scale
    If m_zoomClamp Then m_worldScale = m_worldScale.Clamp(m_minScale, m_maxScale)
  End Sub

  Public Sub SetViewArea(viewArea As Vi2d)
    m_viewArea = viewArea
  End Sub

  Public Function GetWorldTL() As Vf2d
    Return ScreenToWorld(New Vf2d(0, 0))
  End Function

  Public Function GetWorldBR() As Vf2d
    Return ScreenToWorld(New Vf2d(m_viewArea.x, m_viewArea.y))
  End Function

  Public Function GetWorldVisibleArea() As Vf2d
    Return GetWorldBR() - GetWorldTL()
  End Function

  ''' <summary>The smallest and largest world scale that zooming may reach. Takes effect when <see cref="EnableScaleClamp"/> is on.</summary>
  Public Sub SetScaleExtents(scaleMin As Vf2d, scaleMax As Vf2d)
    m_maxScale = scaleMax
    m_minScale = scaleMin
  End Sub

  Public Sub EnableScaleClamp(enable As Boolean)
    m_zoomClamp = enable
  End Sub

  ''' <summary>Multiplies the scale by <paramref name="deltaZoom"/>, keeping the world position under <paramref name="pos"/> (a screen position) where it is.</summary>
  Public Sub ZoomAtScreenPos(deltaZoom As Single, pos As Vi2d)
    Dim before = ScreenToWorld(pos)
    m_worldScale *= deltaZoom
    If m_zoomClamp Then m_worldScale = m_worldScale.Clamp(m_minScale, m_maxScale)
    Dim after = ScreenToWorld(pos)
    m_worldOffset += before - after
  End Sub

  ''' <summary>Sets the same scale on both axes, keeping the world position under <paramref name="pos"/> (a screen position) where it is.</summary>
  Public Sub SetZoom(zoom As Single, pos As Vf2d)
    Dim before = ScreenToWorld(pos)
    m_worldScale = New Vf2d(zoom, zoom)
    If m_zoomClamp Then m_worldScale = m_worldScale.Clamp(m_minScale, m_maxScale)
    Dim after = ScreenToWorld(pos)
    m_worldOffset += before - after
  End Sub

  Public Sub StartPan(pos As Vi2d)
    m_panning = True
    m_startPan = New Vf2d(pos.x, pos.y)
  End Sub

  Public Sub UpdatePan(pos As Vi2d)
    If m_panning Then
      Dim p As New Vf2d(pos.x, pos.y)
      m_worldOffset -= (p - m_startPan) / m_worldScale
      m_startPan = p
    End If
  End Sub

  Public Sub EndPan(pos As Vi2d)
    UpdatePan(pos)
    m_panning = False
  End Sub

  Public Function GetWorldOffset() As Vf2d
    Return m_worldOffset
  End Function

  Public Function GetWorldScale() As Vf2d
    Return m_worldScale
  End Function

  Public Overridable Function WorldToScreen(worldPos As Vf2d) As Vf2d
    Return (worldPos - m_worldOffset) * m_worldScale
  End Function

  Public Overridable Function ScreenToWorld(screenPos As Vf2d) As Vf2d
    Return screenPos / m_worldScale + m_worldOffset
  End Function

  ''' <summary>Converts a distance in screen pixels to a distance in the world.</summary>
  Public Overridable Function ScaleToWorld(screenSize As Vf2d) As Vf2d Implements Wireframe.IWireRenderer.ScaleToWorld
    Return screenSize / m_worldScale
  End Function

  ''' <summary>Converts a distance in the world to a distance in screen pixels.</summary>
  Public Overridable Function ScaleToScreen(worldSize As Vf2d) As Vf2d
    Return worldSize * m_worldScale
  End Function

  Public Overridable Function IsPointVisible(pos As Vf2d) As Boolean
    Dim s As Vi2d = WorldToScreen(pos)
    Return s.x >= 0 AndAlso s.x < m_viewArea.x AndAlso s.y >= 0 AndAlso s.y < m_viewArea.y
  End Function

  Public Overridable Function IsRectVisible(pos As Vf2d, size As Vf2d) As Boolean
    Dim sp As Vi2d = WorldToScreen(pos)
    Dim ss As Vi2d = size * m_worldScale
    Return sp.x < m_viewArea.x AndAlso sp.x + ss.x > 0 AndAlso sp.y < m_viewArea.y AndAlso sp.y + ss.y > 0
  End Function

  ''' <summary>Pan with a mouse button held (1 is the right button, 2 the middle) and zoom with the wheel. Call it once a frame.</summary>
  Public Overridable Sub HandlePanAndZoom(Optional mouseButton As Integer = 2, Optional zoomRate As Single = 0.1F, Optional pan As Boolean = True, Optional zoom As Boolean = True)
    Dim mousePos = Pge.GetMousePos
    If pan Then
      Dim b = Pge.GetMouse(mouseButton)
      If b.Pressed Then StartPan(mousePos)
      If b.Held Then UpdatePan(mousePos)
      If b.Released Then EndPan(mousePos)
    End If
    If zoom Then
      Dim wheel = Pge.GetMouseWheel
      If wheel > 0 Then ZoomAtScreenPos(1.0F + zoomRate, mousePos)
      If wheel < 0 Then ZoomAtScreenPos(1.0F - zoomRate, mousePos)
    End If
  End Sub

#End Region

#Region "Pixels and shapes"

  ' A world position as the whole screen pixel the engine plots (the C++ vf2d to vi2d conversion truncates)
  Private Shared Function ToPixel(v As Vf2d) As Vi2d
    Return New Vi2d(CInt(Fix(v.x)), CInt(Fix(v.y)))
  End Function

  Public Overridable Function Draw(x As Single, y As Single, p As Pixel) As Boolean
    Return Draw(New Vf2d(x, y), p)
  End Function

  Public Function Draw(x As Single, y As Single) As Boolean
    Return Draw(x, y, Presets.White)
  End Function

  Public Function Draw(pos As Vf2d, p As Pixel) As Boolean
    Dim s = ToPixel(WorldToScreen(pos))
    Return Pge.Draw(s.x, s.y, p)
  End Function

  Public Function Draw(pos As Vf2d) As Boolean
    Return Draw(pos, Presets.White)
  End Function

  Public Sub DrawLine(x1 As Single, y1 As Single, x2 As Single, y2 As Single, p As Pixel, Optional pattern As UInteger = &HFFFFFFFFUI)
    DrawLine(New Vf2d(x1, y1), New Vf2d(x2, y2), p, pattern)
  End Sub

  Public Sub DrawLine(x1 As Single, y1 As Single, x2 As Single, y2 As Single)
    DrawLine(x1, y1, x2, y2, Presets.White)
  End Sub

  Public Sub DrawLine(pos1 As Vf2d, pos2 As Vf2d, p As Pixel, Optional pattern As UInteger = &HFFFFFFFFUI)
    Pge.DrawLine(ToPixel(WorldToScreen(pos1)), ToPixel(WorldToScreen(pos2)), p, pattern)
  End Sub

  Public Sub DrawLine(pos1 As Vf2d, pos2 As Vf2d)
    DrawLine(pos1, pos2, Presets.White)
  End Sub

  Private Sub DrawLineImpl(pos1 As Vf2d, pos2 As Vf2d, p As Pixel) Implements Wireframe.IWireRenderer.DrawLine
    DrawLine(pos1, pos2, p)
  End Sub

  Public Sub DrawCircle(x As Single, y As Single, radius As Single, p As Pixel, Optional mask As Byte = &HFF)
    DrawCircle(New Vf2d(x, y), radius, p, mask)
  End Sub

  Public Sub DrawCircle(x As Single, y As Single, radius As Single)
    DrawCircle(x, y, radius, Presets.White)
  End Sub

  Public Sub DrawCircle(pos As Vf2d, radius As Single, p As Pixel, Optional mask As Byte = &HFF)
    Pge.DrawCircle(ToPixel(WorldToScreen(pos)), CInt(Fix(radius * m_worldScale.x)), p, mask)
  End Sub

  Public Sub DrawCircle(pos As Vf2d, radius As Single)
    DrawCircle(pos, radius, Presets.White)
  End Sub

  Public Sub FillCircle(x As Single, y As Single, radius As Single, p As Pixel)
    FillCircle(New Vf2d(x, y), radius, p)
  End Sub

  Public Sub FillCircle(x As Single, y As Single, radius As Single)
    FillCircle(x, y, radius, Presets.White)
  End Sub

  Public Sub FillCircle(pos As Vf2d, radius As Single, p As Pixel)
    Pge.FillCircle(ToPixel(WorldToScreen(pos)), CInt(Fix(radius * m_worldScale.x)), p)
  End Sub

  Public Sub FillCircle(pos As Vf2d, radius As Single)
    FillCircle(pos, radius, Presets.White)
  End Sub

  Private Sub FillCircleImpl(pos As Vf2d, radius As Single, p As Pixel) Implements Wireframe.IWireRenderer.FillCircle
    FillCircle(pos, radius, p)
  End Sub

  Public Sub DrawRect(x As Single, y As Single, w As Single, h As Single, p As Pixel)
    DrawRect(New Vf2d(x, y), New Vf2d(w, h), p)
  End Sub

  Public Sub DrawRect(x As Single, y As Single, w As Single, h As Single)
    DrawRect(x, y, w, h, Presets.White)
  End Sub

  Public Sub DrawRect(pos As Vf2d, size As Vf2d, p As Pixel)
    Pge.DrawRect(ToPixel(WorldToScreen(pos)), ToPixel((size * m_worldScale + New Vf2d(0.5F, 0.5F)).Floor()), p)
  End Sub

  Public Sub DrawRect(pos As Vf2d, size As Vf2d)
    DrawRect(pos, size, Presets.White)
  End Sub

  Public Sub FillRect(x As Single, y As Single, w As Single, h As Single, p As Pixel)
    FillRect(New Vf2d(x, y), New Vf2d(w, h), p)
  End Sub

  Public Sub FillRect(x As Single, y As Single, w As Single, h As Single)
    FillRect(x, y, w, h, Presets.White)
  End Sub

  Public Sub FillRect(pos As Vf2d, size As Vf2d, p As Pixel)
    Pge.FillRect(ToPixel(WorldToScreen(pos)), ToPixel(size * m_worldScale), p)
  End Sub

  Public Sub FillRect(pos As Vf2d, size As Vf2d)
    FillRect(pos, size, Presets.White)
  End Sub

  Public Sub DrawTriangle(x1 As Single, y1 As Single, x2 As Single, y2 As Single, x3 As Single, y3 As Single, p As Pixel)
    DrawTriangle(New Vf2d(x1, y1), New Vf2d(x2, y2), New Vf2d(x3, y3), p)
  End Sub

  Public Sub DrawTriangle(x1 As Single, y1 As Single, x2 As Single, y2 As Single, x3 As Single, y3 As Single)
    DrawTriangle(x1, y1, x2, y2, x3, y3, Presets.White)
  End Sub

  Public Sub DrawTriangle(pos1 As Vf2d, pos2 As Vf2d, pos3 As Vf2d, p As Pixel)
    Pge.DrawTriangle(ToPixel(WorldToScreen(pos1)), ToPixel(WorldToScreen(pos2)), ToPixel(WorldToScreen(pos3)), p)
  End Sub

  Public Sub DrawTriangle(pos1 As Vf2d, pos2 As Vf2d, pos3 As Vf2d)
    DrawTriangle(pos1, pos2, pos3, Presets.White)
  End Sub

  Public Sub FillTriangle(x1 As Single, y1 As Single, x2 As Single, y2 As Single, x3 As Single, y3 As Single, p As Pixel)
    FillTriangle(New Vf2d(x1, y1), New Vf2d(x2, y2), New Vf2d(x3, y3), p)
  End Sub

  Public Sub FillTriangle(x1 As Single, y1 As Single, x2 As Single, y2 As Single, x3 As Single, y3 As Single)
    FillTriangle(x1, y1, x2, y2, x3, y3, Presets.White)
  End Sub

  Public Sub FillTriangle(pos1 As Vf2d, pos2 As Vf2d, pos3 As Vf2d, p As Pixel)
    Pge.FillTriangle(ToPixel(WorldToScreen(pos1)), ToPixel(WorldToScreen(pos2)), ToPixel(WorldToScreen(pos3)), p)
  End Sub

  Public Sub FillTriangle(pos1 As Vf2d, pos2 As Vf2d, pos3 As Vf2d)
    FillTriangle(pos1, pos2, pos3, Presets.White)
  End Sub

#End Region

#Region "Sprites and text"

  ''' <summary>Draws a sprite, sampled for each screen pixel it covers, so it scales smoothly to any zoom. Only the visible part is worked on.</summary>
  Public Sub DrawSprite(x As Single, y As Single, sprite As Sprite, Optional scalex As Single = 1, Optional scaley As Single = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
    DrawSprite(New Vf2d(x, y), sprite, New Vf2d(scalex, scaley), flip)
  End Sub

  Public Sub DrawSprite(pos As Vf2d, sprite As Sprite, scale As Vf2d, Optional flip As Sprite.Flip = Sprite.Flip.None)
    Dim spriteSize As New Vf2d(sprite.Width, sprite.Height)
    If Not IsRectVisible(pos, spriteSize * scale) Then Return

    Dim scaled = spriteSize * m_recipPixel * m_worldScale * scale
    Dim start = ToPixel(WorldToScreen(pos))
    Dim finish = ToPixel(WorldToScreen(spriteSize * scale + pos))
    Dim from As New Vi2d(Math.Max(0, start.x), Math.Max(0, start.y))
    Dim until As New Vi2d(Math.Min(Pge.ScreenWidth, finish.x), Math.Min(Pge.ScreenHeight, finish.y))
    Dim step1 As New Vf2d(1.0F / scaled.x, 1.0F / scaled.y)

    For y = from.y To until.y - 1
      For x = from.x To until.x - 1
        Dim u = (x - start.x) * step1.x
        Dim v = (y - start.y) * step1.y
        If (flip And Sprite.Flip.Horizontal) <> 0 Then u = 1.0F - u
        If (flip And Sprite.Flip.Vertical) <> 0 Then v = 1.0F - v
        Pge.Draw(x, y, sprite.Sample(u, v))
      Next
    Next
  End Sub

  Public Sub DrawPartialSprite(x As Single, y As Single, sprite As Sprite, ox As Integer, oy As Integer, w As Integer, h As Integer, Optional scalex As Single = 1, Optional scaley As Single = 1, Optional flip As Sprite.Flip = Sprite.Flip.None)
    DrawPartialSprite(New Vf2d(x, y), sprite, New Vi2d(ox, oy), New Vi2d(w, h), New Vf2d(scalex, scaley), flip)
  End Sub

  Public Sub DrawPartialSprite(pos As Vf2d, sprite As Sprite, sourcePos As Vi2d, size As Vi2d, scale As Vf2d, Optional flip As Sprite.Flip = Sprite.Flip.None)
    Dim sz As New Vf2d(size.x, size.y)
    If Not IsRectVisible(pos, sz * scale) Then Return

    Dim scaled = sz * m_recipPixel * m_worldScale * scale
    Dim texel As New Vf2d(1.0F / sprite.Width, 1.0F / sprite.Height)
    Dim start = ToPixel(WorldToScreen(pos))
    Dim finish = ToPixel(scaled + New Vf2d(start.x, start.y))
    Dim screenStep As New Vf2d(1.0F / scaled.x, 1.0F / scaled.y)

    For y = start.y To finish.y - 1
      For x = start.x To finish.x - 1
        Dim fu = (x - start.x) * screenStep.x
        Dim fv = (y - start.y) * screenStep.y
        If (flip And Sprite.Flip.Horizontal) <> 0 Then fu = 1.0F - fu
        If (flip And Sprite.Flip.Vertical) <> 0 Then fv = 1.0F - fv
        Dim u = fu * size.x * texel.x + sourcePos.x * texel.x
        Dim v = fv * size.y * texel.y + sourcePos.y * texel.y
        Pge.Draw(x, y, sprite.Sample(u, v))
      Next
    Next
  End Sub

  Public Sub DrawString(x As Single, y As Single, text As String, col As Pixel, scale As Vf2d)
    DrawString(New Vf2d(x, y), text, col, scale)
  End Sub

  ''' <summary>Draws text in the engine's font, which grows and shrinks with the view. A <paramref name="scale"/> of (1, 1) makes a character one world unit scaled by the pixel scale given to <see cref="Initialise"/>.</summary>
  ''' <remarks>Puts the pixel mode back as it was, a custom one included.</remarks>
  Public Sub DrawString(pos As Vf2d, text As String, col As Pixel, scale As Vf2d)
    Dim offset As New Vf2d(0.0F, 0.0F)
    Dim mode = Pge.GetPixelMode
    Dim modeFunction = Pge.PixelModeFunction
    Pge.SetPixelMode(Function(x As Integer, y As Integer, source As Pixel, dest As Pixel) If(source.R > 1, col, dest))
    Dim font = Pge.Font
    Dim atlas = font.Atlas

    For Each c In text
      If c = ControlChars.Lf Then
        offset = New Vf2d(0.0F, offset.y + font.LineHeight * m_recipPixel.y * scale.y)
      Else
        Dim glyph As Glyph
        If font.TryGetGlyph(font.CodeOf(c), glyph) Then
          DrawPartialSprite(pos + offset, atlas, New Vi2d(glyph.SourceX, glyph.SourceY), New Vi2d(glyph.SourceWidth, glyph.SourceHeight), scale)
          offset = New Vf2d(offset.x + glyph.MonoAdvance * m_recipPixel.x * scale.x, offset.y)
        Else
          offset = New Vf2d(offset.x + font.CellWidth * m_recipPixel.x * scale.x, offset.y)
        End If
      End If
    Next
    If mode = Pixel.Mode.Custom Then Pge.SetPixelMode(modeFunction) Else Pge.SetPixelMode(mode)
  End Sub

#End Region

#Region "Decals"

  ' The size a decal is drawn at: its own scale, times the view's, times the starting pixel scale's reciprocal
  Private Function DecalScale(scale As Vf2d) As Vf2d
    Return scale * m_worldScale * m_recipPixel
  End Function

  Private Function Corners(pos As Vf2d()) As Vf2d()
    Dim t(pos.Length - 1) As Vf2d
    For i = 0 To pos.Length - 1
      t(i) = WorldToScreen(pos(i))
    Next
    Return t
  End Function

  Public Sub DrawDecal(pos As Vf2d, decal As Decal)
    DrawDecal(pos, decal, New Vf2d(1.0F, 1.0F), Presets.White)
  End Sub

  Public Sub DrawDecal(pos As Vf2d, decal As Decal, scale As Vf2d)
    DrawDecal(pos, decal, scale, Presets.White)
  End Sub

  Public Sub DrawDecal(pos As Vf2d, decal As Decal, scale As Vf2d, tint As Pixel)
    Pge.DrawDecal(WorldToScreen(pos), decal, DecalScale(scale), tint)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialDecal(pos, decal, sourcePos, sourceSize, New Vf2d(1.0F, 1.0F), Presets.White)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d)
    DrawPartialDecal(pos, decal, sourcePos, sourceSize, scale, Presets.White)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d, tint As Pixel)
    Pge.DrawPartialDecal(WorldToScreen(pos), decal, sourcePos, sourceSize, DecalScale(scale), tint)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, size As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialDecal(pos, size, decal, sourcePos, sourceSize, Presets.White)
  End Sub

  Public Sub DrawPartialDecal(pos As Vf2d, size As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, tint As Pixel)
    Pge.DrawPartialDecal(WorldToScreen(pos), DecalScale(size), decal, sourcePos, sourceSize, tint)
  End Sub

  ' Through a shader (the original's OLC_USING_PGEX_SHADER overloads): the same, into the Shade's target decal

  Public Sub DrawDecal(shader As Shade, pos As Vf2d, decal As Decal)
    DrawDecal(shader, pos, decal, New Vf2d(1.0F, 1.0F), Presets.White)
  End Sub

  Public Sub DrawDecal(shader As Shade, pos As Vf2d, decal As Decal, scale As Vf2d)
    DrawDecal(shader, pos, decal, scale, Presets.White)
  End Sub

  Public Sub DrawDecal(shader As Shade, pos As Vf2d, decal As Decal, scale As Vf2d, tint As Pixel)
    shader.DrawDecal(WorldToScreen(pos), decal, DecalScale(scale), tint)
  End Sub

  Public Sub DrawPartialDecal(shader As Shade, pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialDecal(shader, pos, decal, sourcePos, sourceSize, New Vf2d(1.0F, 1.0F), Presets.White)
  End Sub

  Public Sub DrawPartialDecal(shader As Shade, pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d)
    DrawPartialDecal(shader, pos, decal, sourcePos, sourceSize, scale, Presets.White)
  End Sub

  Public Sub DrawPartialDecal(shader As Shade, pos As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d, tint As Pixel)
    shader.DrawPartialDecal(WorldToScreen(pos), decal, sourcePos, sourceSize, DecalScale(scale), tint)
  End Sub

  Public Sub DrawPartialDecal(shader As Shade, pos As Vf2d, size As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialDecal(shader, pos, size, decal, sourcePos, sourceSize, Presets.White)
  End Sub

  Public Sub DrawPartialDecal(shader As Shade, pos As Vf2d, size As Vf2d, decal As Decal, sourcePos As Vf2d, sourceSize As Vf2d, tint As Pixel)
    shader.DrawPartialDecal(WorldToScreen(pos), DecalScale(size), decal, sourcePos, sourceSize, tint)
  End Sub

  Public Sub DrawExplicitDecal(decal As Decal, pos As Vf2d(), uv As Vf2d(), col As Pixel(), Optional elements As Integer = 4)
    Pge.DrawExplicitDecal(decal, Corners(pos), uv, col, elements)
  End Sub

  Public Sub DrawWarpedDecal(decal As Decal, pos As Vf2d())
    DrawWarpedDecal(decal, pos, Presets.White)
  End Sub

  Public Sub DrawWarpedDecal(decal As Decal, pos As Vf2d(), tint As Pixel)
    Pge.DrawWarpedDecal(decal, Corners(pos), tint)
  End Sub

  Public Sub DrawPartialWarpedDecal(decal As Decal, pos As Vf2d(), sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialWarpedDecal(decal, pos, sourcePos, sourceSize, Presets.White)
  End Sub

  Public Sub DrawPartialWarpedDecal(decal As Decal, pos As Vf2d(), sourcePos As Vf2d, sourceSize As Vf2d, tint As Pixel)
    Pge.DrawPartialWarpedDecal(decal, Corners(pos), sourcePos, sourceSize, tint)
  End Sub

  Public Sub DrawRotatedDecal(pos As Vf2d, decal As Decal, angle As Single)
    DrawRotatedDecal(pos, decal, angle, New Vf2d(0.0F, 0.0F), New Vf2d(1.0F, 1.0F), Presets.White)
  End Sub

  Public Sub DrawRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d)
    DrawRotatedDecal(pos, decal, angle, center, New Vf2d(1.0F, 1.0F), Presets.White)
  End Sub

  Public Sub DrawRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, scale As Vf2d)
    DrawRotatedDecal(pos, decal, angle, center, scale, Presets.White)
  End Sub

  Public Sub DrawRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, scale As Vf2d, tint As Pixel)
    Pge.DrawRotatedDecal(WorldToScreen(pos), decal, angle, center, DecalScale(scale), tint)
  End Sub

  Public Sub DrawPartialRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, sourcePos As Vf2d, sourceSize As Vf2d)
    DrawPartialRotatedDecal(pos, decal, angle, center, sourcePos, sourceSize, New Vf2d(1.0F, 1.0F), Presets.White)
  End Sub

  Public Sub DrawPartialRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d)
    DrawPartialRotatedDecal(pos, decal, angle, center, sourcePos, sourceSize, scale, Presets.White)
  End Sub

  Public Sub DrawPartialRotatedDecal(pos As Vf2d, decal As Decal, angle As Single, center As Vf2d, sourcePos As Vf2d, sourceSize As Vf2d, scale As Vf2d, tint As Pixel)
    Pge.DrawPartialRotatedDecal(WorldToScreen(pos), decal, angle, center, sourcePos, sourceSize, DecalScale(scale), tint)
  End Sub

  Public Sub DrawStringDecal(pos As Vf2d, text As String)
    DrawStringDecal(pos, text, Presets.White, New Vf2d(1.0F, 1.0F))
  End Sub

  Public Sub DrawStringDecal(pos As Vf2d, text As String, col As Pixel)
    DrawStringDecal(pos, text, col, New Vf2d(1.0F, 1.0F))
  End Sub

  Public Sub DrawStringDecal(pos As Vf2d, text As String, col As Pixel, scale As Vf2d)
    Pge.DrawStringDecal(WorldToScreen(pos), text, col, DecalScale(scale))
  End Sub

  Public Sub DrawStringPropDecal(pos As Vf2d, text As String)
    DrawStringPropDecal(pos, text, Presets.White, New Vf2d(1.0F, 1.0F))
  End Sub

  Public Sub DrawStringPropDecal(pos As Vf2d, text As String, col As Pixel)
    DrawStringPropDecal(pos, text, col, New Vf2d(1.0F, 1.0F))
  End Sub

  Public Sub DrawStringPropDecal(pos As Vf2d, text As String, col As Pixel, scale As Vf2d)
    Pge.DrawStringPropDecal(WorldToScreen(pos), text, col, DecalScale(scale))
  End Sub

  Public Sub FillRectDecal(pos As Vf2d, size As Vf2d)
    FillRectDecal(pos, size, Presets.White)
  End Sub

  ''' <summary>The size is rounded up to whole screen pixels, so neighboring tiles leave no seams.</summary>
  Public Sub FillRectDecal(pos As Vf2d, size As Vf2d, col As Pixel)
    Pge.FillRectDecal(WorldToScreen(pos), (size * m_worldScale).Ceil(), col)
  End Sub

  Public Sub DrawRectDecal(pos As Vf2d, size As Vf2d)
    DrawRectDecal(pos, size, Presets.White)
  End Sub

  Public Sub DrawRectDecal(pos As Vf2d, size As Vf2d, col As Pixel)
    Pge.DrawRectDecal(WorldToScreen(pos), (size * m_worldScale).Ceil(), col)
  End Sub

  Public Sub GradientFillRectDecal(pos As Vf2d, size As Vf2d, colTL As Pixel, colBL As Pixel, colBR As Pixel, colTR As Pixel)
    Pge.GradientFillRectDecal(WorldToScreen(pos), size * m_worldScale, colTL, colBL, colBR, colTR)
  End Sub

  Public Sub DrawLineDecal(pos1 As Vf2d, pos2 As Vf2d)
    DrawLineDecal(pos1, pos2, Presets.White)
  End Sub

  Public Sub DrawLineDecal(pos1 As Vf2d, pos2 As Vf2d, p As Pixel)
    Pge.DrawLineDecal(WorldToScreen(pos1), WorldToScreen(pos2), p)
  End Sub

  Private Function Corners(pos As IList(Of Vf2d)) As Vf2d()
    Dim t(pos.Count - 1) As Vf2d
    For i = 0 To pos.Count - 1
      t(i) = WorldToScreen(pos(i))
    Next
    Return t
  End Function

  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d))
    Pge.DrawPolygonDecal(decal, Corners(pos), uv)
  End Sub

  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d), tint As Pixel)
    Pge.DrawPolygonDecal(decal, Corners(pos), uv, tint)
  End Sub

  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d), tint As IList(Of Pixel))
    Pge.DrawPolygonDecal(decal, Corners(pos), uv, tint)
  End Sub

  Public Sub DrawPolygonDecal(decal As Decal, pos As IList(Of Vf2d), uv As IList(Of Vf2d), colours As IList(Of Pixel), tint As Pixel)
    Pge.DrawPolygonDecal(decal, Corners(pos), uv, colours, tint)
  End Sub

#End Region

End Class

''' <summary>A <see cref="TransformedView"/> for a world of tiles: one world unit is one tile, drawn <c>tileSize</c> pixels wide.</summary>
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public Class TileTransformedView
  Inherits TransformedView

  Public Sub New()
  End Sub

  Public Sub New(viewArea As Vi2d, tileSize As Vi2d)
    Initialise(viewArea, New Vf2d(tileSize.x, tileSize.y))
  End Sub

  Public Function GetTopLeftTile() As Vi2d
    Dim t = ScreenToWorld(New Vf2d(0, 0)).Floor()
    Return New Vi2d(CInt(t.x), CInt(t.y))
  End Function

  Public Function GetBottomRightTile() As Vi2d
    Dim t = ScreenToWorld(New Vf2d(m_viewArea.x, m_viewArea.y)).Ceil()
    Return New Vi2d(CInt(t.x), CInt(t.y))
  End Function

  Public Function GetVisibleTiles() As Vi2d
    Return GetBottomRightTile() - GetTopLeftTile()
  End Function

  Public Function GetTileUnderScreenPos(pos As Vi2d) As Vi2d
    Dim t = ScreenToWorld(New Vf2d(pos.x, pos.y)).Floor()
    Return New Vi2d(CInt(t.x), CInt(t.y))
  End Function

  ''' <summary>How far the first visible tile's left and top edges are before the view's, in screen pixels (so a tile map scrolls smoothly).</summary>
  Public Function GetTileOffset() As Vi2d
    Return New Vi2d(CInt(Fix((m_worldOffset.x - MathF.Floor(m_worldOffset.x)) * m_worldScale.x)),
                    CInt(Fix((m_worldOffset.y - MathF.Floor(m_worldOffset.y)) * m_worldScale.y)))
  End Function

End Class
