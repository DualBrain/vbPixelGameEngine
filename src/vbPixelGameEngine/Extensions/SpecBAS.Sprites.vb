Imports System
Imports System.Collections.Generic

' SpecBAS's sprites: SPRITE NEW makes one, SPRITE ADDFRAME adds a picture to its animation (with the pause before the next one), SPRITE SHOW puts it on the screen, and
' SPRITE MOVE, SCALE and ROTATE take it to a place, a size and an angle, at once or over a number of frames (a frame is a fiftieth of a second).
' The sprites are drawn over the screen and the windows after each frame, like the menus and the mouse picture, and a sprite turns and grows about its middle.
Partial Public Class SpecBAS

  Private NotInheritable Class SpriteFrame
    Friend Picture As Surface
    Friend Pause As Integer
  End Class

  Private NotInheritable Class Tween
    Friend From As Double
    Friend Target As Double
    Friend Frames As Integer
    Friend Done As Integer
  End Class

  Private NotInheritable Class SpriteObj
    Friend X As Double
    Friend Y As Double
    Friend Scale As Double = 1
    Friend Angle As Double      ' radians
    Friend Frames As New List(Of SpriteFrame)
    Friend Current As Integer
    Friend Wait As Integer
    Friend Visible As Boolean
    Friend MoveX As Tween
    Friend MoveY As Tween
    Friend ScaleT As Tween
    Friend AngleT As Tween
  End Class

  Private Shared ReadOnly m_sprites As New Dictionary(Of Integer, SpriteObj)
  Private Shared m_nextSprite As Integer = 1
  Private Shared m_spriteTick As Double = -1

  Private Shared Function SpriteOf(id As Double) As SpriteObj
    Dim s As SpriteObj = Nothing
    Return If(m_sprites.TryGetValue(CInt(id), s), s, Nothing)
  End Function

  ''' <summary>SPRITE NEW id, x, y: makes a sprite (hidden until SPRITE SHOW) and returns its number.</summary>
  Public Shared Function SPRITENEW(x As Double, y As Double) As Double
    Dim id = m_nextSprite
    m_nextSprite += 1
    m_sprites(id) = New SpriteObj With {.X = x, .Y = y}
    Return id
  End Function

  ''' <summary>SPRITE ADDFRAME id, picture [PAUSE n]: adds a picture (see GRAPHIC NEW and WINDOW GRAB) to the animation, which shows each frame for n frames and goes round again.</summary>
  Public Shared Sub SPRITEADDFRAME(id As Double, picture As Double, pause As Double)
    Dim s = SpriteOf(id)
    Dim g = GraphicOf(picture)
    If s Is Nothing OrElse g Is Nothing Then Return
    s.Frames.Add(New SpriteFrame With {.Picture = g, .Pause = Math.Max(1, CInt(pause))})
    If s.Frames.Count = 1 Then s.Wait = s.Frames(0).Pause
  End Sub

  Public Shared Sub SPRITESHOW(id As Double)
    Dim s = SpriteOf(id)
    If s IsNot Nothing Then s.Visible = True
  End Sub

  Public Shared Sub SPRITEHIDE(id As Double)
    Dim s = SpriteOf(id)
    If s IsNot Nothing Then s.Visible = False
  End Sub

  Public Shared Sub SPRITEERASE(id As Double)
    m_sprites.Remove(CInt(id))
  End Sub

  Private Shared Function MakeTween(from As Double, target As Double, frames As Double) As Tween
    Return If(frames < 1, Nothing, New Tween With {.From = from, .Target = target, .Frames = CInt(frames)})
  End Function

  ''' <summary>SPRITE MOVE id TO x, y [FRAMES n]: the sprite's place (of its top left corner) is taken there, over n frames or at once.</summary>
  Public Shared Sub SPRITEMOVE(id As Double, x As Double, y As Double, frames As Double)
    Dim s = SpriteOf(id)
    If s Is Nothing Then Return
    s.MoveX = MakeTween(s.X, x, frames) : s.MoveY = MakeTween(s.Y, y, frames)
    If s.MoveX Is Nothing Then s.X = x : s.Y = y
  End Sub

  ''' <summary>SPRITE SCALE id, factor [FRAMES n]: the sprite's size, as a multiple of its pictures'.</summary>
  Public Shared Sub SPRITESCALE(id As Double, factor As Double, frames As Double)
    Dim s = SpriteOf(id)
    If s Is Nothing Then Return
    s.ScaleT = MakeTween(s.Scale, factor, frames)
    If s.ScaleT Is Nothing Then s.Scale = factor
  End Sub

  ''' <summary>SPRITE ROTATE id, angle [FRAMES n]: the sprite's angle (in the angle mode of the program) clockwise.</summary>
  Public Shared Sub SPRITEROTATE(id As Double, angle As Double, frames As Double)
    Dim s = SpriteOf(id)
    If s Is Nothing Then Return
    Dim a = AngleToRad(CSng(angle))
    s.AngleT = MakeTween(s.Angle, a, frames)
    If s.AngleT Is Nothing Then s.Angle = a
  End Sub

  Private Shared Function Step_(t As Tween, ByRef value As Double) As Tween
    If t Is Nothing Then Return Nothing
    t.Done += 1
    value = t.From + (t.Target - t.From) * Math.Min(1.0, t.Done / CDbl(t.Frames))
    Return If(t.Done >= t.Frames, Nothing, t)
  End Function

  Private Shared Sub SpriteStep()
    For Each s In m_sprites.Values
      s.MoveX = Step_(s.MoveX, s.X) : s.MoveY = Step_(s.MoveY, s.Y)
      s.ScaleT = Step_(s.ScaleT, s.Scale) : s.AngleT = Step_(s.AngleT, s.Angle)
      If s.Frames.Count > 1 Then
        s.Wait -= 1
        If s.Wait <= 0 Then
          s.Current = (s.Current + 1) Mod s.Frames.Count
          s.Wait = s.Frames(s.Current).Pause
        End If
      End If
    Next
  End Sub

  ''' <summary>Moves the sprites on by the fiftieths of a second that have passed, and draws them (called after each frame).</summary>
  Private Shared Sub SpritesFrame(scr As Pixel())
    If m_sprites.Count = 0 OrElse m_screenSurface Is Nothing Then Return
    Dim now = m_clock.Elapsed.TotalMilliseconds
    If m_spriteTick < 0 Then m_spriteTick = now
    Dim steps = 0
    Do While now - m_spriteTick >= 20.0 AndAlso steps < 10
      SpriteStep() : m_spriteTick += 20.0 : steps += 1
    Loop
    If now - m_spriteTick >= 200.0 Then m_spriteTick = now
    Dim sw = m_screenSurface.W, sh = m_screenSurface.H
    For Each s In m_sprites.Values
      If Not s.Visible OrElse s.Frames.Count = 0 Then Continue For
      Dim g = s.Frames(s.Current).Picture
      Dim half = Math.Abs(s.Scale) * Math.Sqrt(CDbl(g.W) * g.W + CDbl(g.H) * g.H) / 2
      Dim cx = s.X + g.W * s.Scale / 2, cy = s.Y + g.H * s.Scale / 2
      Dim cosA = Math.Cos(s.Angle), sinA = Math.Sin(s.Angle)
      Dim x0 = Math.Max(0, CInt(Math.Floor(cx - half))), x1 = Math.Min(sw - 1, CInt(Math.Ceiling(cx + half)))
      Dim y0 = Math.Max(0, CInt(Math.Floor(cy - half))), y1 = Math.Min(sh - 1, CInt(Math.Ceiling(cy + half)))
      If s.Scale = 0 Then Continue For
      For y = y0 To y1
        For x = x0 To x1
          Dim dx = x + 0.5 - cx, dy = y + 0.5 - cy
          Dim u = (dx * cosA + dy * sinA) / s.Scale + g.W / 2.0
          Dim v = (-dx * sinA + dy * cosA) / s.Scale + g.H / 2.0
          Dim iu = CInt(Math.Floor(u)), iv = CInt(Math.Floor(v))
          If iu < 0 OrElse iv < 0 OrElse iu >= g.W OrElse iv >= g.H Then Continue For
          Dim i = g.Idx(iv * g.W + iu)
          If i >= 0 AndAlso i = g.Trans Then Continue For
          scr(y * sw + x) = SurfaceColor(g, iu, iv)
        Next
      Next
    Next
  End Sub

End Class
