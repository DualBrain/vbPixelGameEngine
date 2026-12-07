#Disable Warning IDE1006 ' Naming Styles
<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Public Class QB64
  Inherits PgeExtension

  Private Shared m_fg As New Pixel(128, 128, 128)

  Private Shared m_px As Integer
  Private Shared m_py As Integer

  ' The default QB64 (VGA SCREEN 13) palette: 0-15 are the EGA colors, 16-31 a grey ramp, 32-247 three
  ' brightness groups of three saturations of 24 hues, and 248-255 are black.
  Public Shared ReadOnly Palette As List(Of Pixel) = BuildPalette()

  Private Shared Function BuildPalette() As List(Of Pixel)

    Dim list As New List(Of Pixel)(256)

    ' 0-15: EGA colors
    Dim ega() As Integer = {&H0, &HAA, &HAA00, &HAAAA, &HAA0000, &HAA00AA, &HAA5500, &HAAAAAA,
                            &H555555, &H5555FF, &H55FF55, &H55FFFF, &HFF5555, &HFF55FF, &HFFFF55, &HFFFFFF}
    For Each c In ega
      list.Add(New Pixel((c >> 16) And &HFF, (c >> 8) And &HFF, c And &HFF, &HFF))
    Next

    ' 16-31: grey ramp (6-bit VGA values)
    For Each g In {0, 5, 8, 11, 14, 17, 20, 24, 28, 32, 36, 40, 45, 50, 56, 63}
      list.Add(Vga(g, g, g))
    Next

    ' 32-247: hues from blue round through red, green and cyan; the 5 levels run from the minimum to the maximum
    Dim levels()() As Integer = {New Integer() {0, 16, 31, 47, 63}, New Integer() {31, 39, 47, 55, 63}, New Integer() {45, 49, 54, 58, 63},
                                 New Integer() {0, 7, 14, 21, 28}, New Integer() {14, 17, 21, 24, 28}, New Integer() {20, 22, 24, 26, 28},
                                 New Integer() {0, 4, 8, 12, 16}, New Integer() {8, 10, 12, 14, 16}, New Integer() {11, 12, 13, 15, 16}}
    For Each lv In levels
      Dim lo = lv(0), hi = lv(4)
      For p = 0 To 23
        Dim k = p Mod 4
        Select Case p \ 4
          Case 0 : list.Add(Vga(lv(k), lo, hi))
          Case 1 : list.Add(Vga(hi, lo, lv(4 - k)))
          Case 2 : list.Add(Vga(hi, lv(k), lo))
          Case 3 : list.Add(Vga(lv(4 - k), hi, lo))
          Case 4 : list.Add(Vga(lo, hi, lv(k)))
          Case Else : list.Add(Vga(lo, lv(4 - k), hi))
        End Select
      Next
    Next

    ' 248-255: black
    For i = 1 To 8
      list.Add(Vga(0, 0, 0))
    Next

    Return list

  End Function

  Private Shared Function Vga(r As Integer, g As Integer, b As Integer) As Pixel
    Return New Pixel(CInt(Math.Round(r * 255 / 63.0)), CInt(Math.Round(g * 255 / 63.0)), CInt(Math.Round(b * 255 / 63.0)), &HFF)
  End Function

  ''' <summary>Sets the drawing color to a palette index (0-255); any other value throws.</summary>
  Public Shared Sub COLOR(value As Double)
    COLOR(CInt(Fix(value)))
  End Sub

  Public Shared Sub COLOR(value As Integer)
    If value < 0 OrElse value >= Palette.Count Then Throw New ArgumentOutOfRangeException(NameOf(value), "COLOR must be 0 to 255")
    m_fg = Palette(value)
  End Sub

  Public Shared Sub PSET(x As Double, y As Double)
    Pge.Draw(x, y, m_fg) : m_px = CInt(Fix(x)) : m_py = CInt(Fix(y))
  End Sub

  Public Shared Sub LINE(x1 As Double, y1 As Double, x2 As Double, y2 As Double)
    Pge.DrawLine(x1, y1, x2, y2, m_fg) : m_px = CInt(Fix(x2)) : m_py = CInt(Fix(y2))
  End Sub

  Public Shared Sub LINE(x2 As Double, y2 As Double)
    Pge.DrawLine(m_px, m_py, x2, y2, m_fg) : m_px = CInt(Fix(x2)) : m_py = CInt(Fix(y2))
  End Sub

  Public Shared Function ABS(n As Double) As Double
    Return Math.Abs(n)
  End Function

  Public Shared Function ABS(n As Single) As Single
    Return MathF.Abs(n)
  End Function

  Public Shared Function ABS(n As Short) As Short
    Return Math.Abs(n)
  End Function

  Public Shared Function ABS(n As Integer) As Integer
    Return Math.Abs(n)
  End Function

  Public Shared Function ABS(n As Long) As Long
    Return Math.Abs(n)
  End Function

  Public Shared Function COS(n As Single) As Single
    Return MathF.Cos(n)
  End Function

  Public Shared Function COS(n As Double) As Double
    Return Math.Cos(n)
  End Function

  Public Shared Function SQR(n As Single) As Single
    Return MathF.Sqrt(n)
  End Function

  Public Shared Function SQR(n As Double) As Double
    Return Math.Sqrt(n)
  End Function

  Public Shared Function _D2R(n As Single) As Single
    Return n * MathF.PI / 180
  End Function

  Public Shared Function _D2R(n As Double) As Double
    Return n * Math.PI / 180
  End Function

  Public Shared Function _PI(Optional multiplier As Single = 1) As Single
    Return MathF.PI * multiplier
  End Function

  Public Shared Function SIN(n As Single) As Single
    Return MathF.Sin(n)
  End Function

  Public Shared Function SIN(n As Double) As Double
    Return Math.Sin(n)
  End Function

End Class
#Enable Warning IDE1006 ' Naming Styles
