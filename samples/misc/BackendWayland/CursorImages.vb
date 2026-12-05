' Mouse cursor pictures drawn in code. Wayland has no cursor of its own: the program hands the compositor a picture.
' Programs normally load one from the desktop's cursor theme, but a theme is not always installed (WSLg has none), so
' these few are made here: an arrow and the four resize arrows.

''' <summary>The cursor shapes this backend uses.</summary>
Friend Enum CursorShape
  Arrow
  ResizeHorizontal
  ResizeVertical
  ResizeDiagonalDown ' top left to bottom right
  ResizeDiagonalUp   ' bottom left to top right
End Enum

''' <summary>A cursor picture: 0xAARRGGBB pixels, row by row, and the pixel that is the pointer's position.</summary>
Friend Structure CursorImage
  Public Pixels As UInteger()
  Public Width As Integer
  Public Height As Integer
  Public HotspotX As Integer
  Public HotspotY As Integer
End Structure

Friend Module CursorImages

  Private Const Black As UInteger = &HFF000000UI
  Private Const White As UInteger = &HFFFFFFFFUI

  Private ReadOnly ArrowArt As String() = {
    "X...........",
    "XX..........",
    "XOX.........",
    "XOOX........",
    "XOOOX.......",
    "XOOOOX......",
    "XOOOOOX.....",
    "XOOOOOOX....",
    "XOOOOOOOX...",
    "XOOOOOOOOX..",
    "XOOOOOXXXXX.",
    "XOOXOOX.....",
    "XOX.XOOX....",
    "XX..XOOX....",
    "X....XOOX...",
    ".....XOOX...",
    "......XX...."}

  Public Function Create(shape As CursorShape) As CursorImage

    If shape = CursorShape.Arrow Then
      Dim image As New CursorImage With {.Width = 12, .Height = ArrowArt.Length, .HotspotX = 0, .HotspotY = 0}
      image.Pixels = New UInteger(image.Width * image.Height - 1) {}
      For y = 0 To image.Height - 1
        For x = 0 To image.Width - 1
          Select Case ArrowArt(y)(x)
            Case "X"c : image.Pixels(y * image.Width + x) = Black
            Case "O"c : image.Pixels(y * image.Width + x) = White
          End Select
        Next
      Next
      Return image
    End If

    ' A double headed arrow: a thick line with two arrow heads, black with a white edge so it shows on anything
    Const Size As Integer = 24
    Dim ink(Size - 1, Size - 1) As Boolean
    Dim a, b As (X As Double, Y As Double)
    Select Case shape
      Case CursorShape.ResizeHorizontal : a = (3, 12) : b = (21, 12)
      Case CursorShape.ResizeVertical : a = (12, 3) : b = (12, 21)
      Case CursorShape.ResizeDiagonalDown : a = (4, 4) : b = (20, 20)
      Case Else : a = (20, 4) : b = (4, 20)
    End Select
    Segment(ink, a, b)
    Head(ink, a, b)
    Head(ink, b, a)

    Dim result As New CursorImage With {.Width = Size, .Height = Size, .HotspotX = Size \ 2, .HotspotY = Size \ 2}
    result.Pixels = New UInteger(Size * Size - 1) {}
    For y = 0 To Size - 1
      For x = 0 To Size - 1
        If ink(x, y) Then
          result.Pixels(y * Size + x) = Black
        ElseIf NextToInk(ink, x, y) Then
          result.Pixels(y * Size + x) = White
        End If
      Next
    Next
    Return result

  End Function

  Private Sub Segment(ink As Boolean(,), a As (X As Double, Y As Double), b As (X As Double, Y As Double))
    Dim length = Math.Sqrt((b.X - a.X) ^ 2 + (b.Y - a.Y) ^ 2)
    Dim steps = CInt(length * 3)
    For i = 0 To steps
      Dim t = i / steps
      Dim cx = a.X + (b.X - a.X) * t, cy = a.Y + (b.Y - a.Y) * t
      For y = CInt(Math.Floor(cy - 1.3)) To CInt(Math.Ceiling(cy + 1.3))
        For x = CInt(Math.Floor(cx - 1.3)) To CInt(Math.Ceiling(cx + 1.3))
          If x >= 1 AndAlso y >= 1 AndAlso x < ink.GetLength(0) - 1 AndAlso y < ink.GetLength(1) - 1 AndAlso (x - cx) ^ 2 + (y - cy) ^ 2 <= 1.7 Then ink(x, y) = True
        Next
      Next
    Next
  End Sub

  ' The head at <paramref name="tip"/>: two strokes going back along the line at an angle
  Private Sub Head(ink As Boolean(,), tip As (X As Double, Y As Double), other As (X As Double, Y As Double))
    Dim length = Math.Sqrt((other.X - tip.X) ^ 2 + (other.Y - tip.Y) ^ 2)
    Dim dx = (other.X - tip.X) / length, dy = (other.Y - tip.Y) / length
    For Each angle In {0.7, -0.7}
      Dim hx = dx * Math.Cos(angle) - dy * Math.Sin(angle), hy = dx * Math.Sin(angle) + dy * Math.Cos(angle)
      Segment(ink, tip, (tip.X + hx * 7, tip.Y + hy * 7))
    Next
  End Sub

  Private Function NextToInk(ink As Boolean(,), x As Integer, y As Integer) As Boolean
    For dy = -1 To 1
      For dx = -1 To 1
        Dim nx = x + dx, ny = y + dy
        If nx >= 0 AndAlso ny >= 0 AndAlso nx < ink.GetLength(0) AndAlso ny < ink.GetLength(1) AndAlso ink(nx, ny) Then Return True
      Next
    Next
    Return False
  End Function

End Module
