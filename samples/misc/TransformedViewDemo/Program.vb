Imports VbPixelGameEngine

' A map you can pan and zoom, drawn in world units with TransformedView (a TileTransformedView here, one world unit per tile).
' The tiles are decals, the trees are circles and a sprite on the canvas, and the labels are decal text, so everything
' follows the view.
'
'   Right mouse button   pan (drag)
'   Mouse wheel          zoom at the mouse
'   Arrow keys           pan
'   Home                 back to the start

Friend Module Program

  Sub Main()
    Dim game As New TransformedViewDemo
    If game.Construct(320, 200, 3, 3) Then
      game.Start()
    End If
  End Sub

End Module

Friend Class TransformedViewDemo
  Inherits PixelGameEngine

  Private Const MapSize As Integer = 64
  Private ReadOnly m_ground(MapSize - 1, MapSize - 1) As Integer
  Private m_view As TileTransformedView
  Private m_flag As Sprite

  Protected Overrides Function OnUserCreate() As Boolean
    AppName = "Transformed View Demo"

    ' A map made of grass, sand, water and a few trees, from a little noise
    Dim rnd As New Random(7)
    For y = 0 To MapSize - 1
      For x = 0 To MapSize - 1
        Dim n = Math.Sin(x * 0.21) + Math.Cos(y * 0.17) + Math.Sin((x + y) * 0.09) + (rnd.NextDouble() - 0.5) * 0.5
        m_ground(x, y) = If(n < -0.6, 2, If(n < -0.2, 1, If(rnd.Next(14) = 0, 3, 0)))
      Next
    Next

    m_flag = New Sprite(8, 8)
    For y = 0 To 7
      For x = 0 To 7
        m_flag.SetPixel(x, y, If(x = 0, Presets.White, If(y < 4 AndAlso x < 7, Presets.Red, New Pixel(0, 0, 0, 0))))
      Next
    Next

    m_view = New TileTransformedView(New Vi2d(ScreenWidth, ScreenHeight), New Vi2d(16, 16))
    m_view.SetScaleExtents(New Vf2d(2, 2), New Vf2d(96, 96))
    m_view.EnableScaleClamp(True)
    Home()
    Return True
  End Function

  Private Sub Home()
    m_view.SetWorldScale(New Vf2d(16, 16))
    m_view.SetWorldOffset(New Vf2d(MapSize / 2.0F - 10, MapSize / 2.0F - 6))
  End Sub

  Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
    m_view.HandlePanAndZoom(1) ' button 1 is the right one
    Dim step1 = 400.0F * elapsedTime / m_view.GetWorldScale().x
    If GetKey(Key.LEFT).Held Then m_view.MoveWorldOffset(New Vf2d(-step1, 0))
    If GetKey(Key.RIGHT).Held Then m_view.MoveWorldOffset(New Vf2d(step1, 0))
    If GetKey(Key.UP).Held Then m_view.MoveWorldOffset(New Vf2d(0, -step1))
    If GetKey(Key.DOWN).Held Then m_view.MoveWorldOffset(New Vf2d(0, step1))
    If GetKey(Key.HOME).Pressed Then Home()

    Clear(New Pixel(20, 24, 40))

    ' Only the tiles on the screen are drawn
    Dim tl = m_view.GetTopLeftTile()
    Dim br = m_view.GetBottomRightTile()
    Dim colors() As Pixel = {New Pixel(70, 130, 60), New Pixel(214, 190, 120), New Pixel(50, 90, 170), New Pixel(70, 130, 60)}
    For y = Math.Max(0, tl.y) To Math.Min(MapSize - 1, br.y)
      For x = Math.Max(0, tl.x) To Math.Min(MapSize - 1, br.x)
        m_view.FillRectDecal(New Vf2d(x, y), New Vf2d(1, 1), colors(m_ground(x, y)))
      Next
    Next

    ' Pixel drawing follows the view too: trees as circles, with a flag at the start
    For y = Math.Max(0, tl.y) To Math.Min(MapSize - 1, br.y)
      For x = Math.Max(0, tl.x) To Math.Min(MapSize - 1, br.x)
        If m_ground(x, y) = 3 Then
          m_view.FillCircle(New Vf2d(x + 0.5F, y + 0.5F), 0.4F, New Pixel(30, 80, 30))
          m_view.DrawCircle(New Vf2d(x + 0.5F, y + 0.5F), 0.4F, New Pixel(15, 50, 15))
        End If
      Next
    Next
    m_view.DrawSprite(New Vf2d(MapSize / 2.0F, MapSize / 2.0F - 1), m_flag, New Vf2d(1.0F / 8, 1.0F / 8) * 8)

    ' A grid when zoomed in, and a highlight on the tile under the mouse
    If m_view.GetWorldScale().x >= 24 Then
      For y = Math.Max(0, tl.y) To Math.Min(MapSize, br.y)
        m_view.DrawLineDecal(New Vf2d(tl.x, y), New Vf2d(br.x, y), New Pixel(0, 0, 0, 50))
      Next
      For x = Math.Max(0, tl.x) To Math.Min(MapSize, br.x)
        m_view.DrawLineDecal(New Vf2d(x, tl.y), New Vf2d(x, br.y), New Pixel(0, 0, 0, 50))
      Next
    End If
    Dim tile = m_view.GetTileUnderScreenPos(GetMousePos())
    m_view.DrawRectDecal(New Vf2d(tile.x, tile.y), New Vf2d(1, 1), Presets.White)
    m_view.DrawStringDecal(New Vf2d(MapSize / 2.0F + 1, MapSize / 2.0F - 1), "START", Presets.White, New Vf2d(1.0F / 16 * 8, 1.0F / 16 * 8))

    DrawStringDecal(New Vf2d(4, 4), $"tile {tile.x},{tile.y}   zoom {m_view.GetWorldScale().x:0.0}   {m_view.GetVisibleTiles().x}x{m_view.GetVisibleTiles().y} tiles shown", Presets.White)
    Return True
  End Function

End Class
