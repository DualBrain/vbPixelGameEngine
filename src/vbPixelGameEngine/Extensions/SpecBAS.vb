<System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
Partial Public Class SpecBAS
  Inherits PgeExtension

  Public Const PI As Single = 3.14159274
  Public Const TAU As Single = 6.28318548

  Private Shared m_ink As Integer = 0
  Private Shared m_paper As Integer = 8
  Private Shared m_stroke As Integer = 1

  Private Shared m_mathMode As MathMode = MathMode.Radians

  Private Enum MathMode
    Radians
    Degrees
    Turns
    Gradians
  End Enum

  ''' <summary>Wraps a palette index into 0 to 255 (negative values wrap round from the top).</summary>
  Private Shared Function Wrap(index As Integer) As Integer
    Return ((index Mod 256) + 256) Mod 256
  End Function

  Public Shared Sub CLS()
    Pge.Clear(If(m_trueColor, FromRgb(m_paperRgb), Palette(m_paper)))
    If m_indexed Then Array.Fill(m_screenIndex, CShort(m_paper))
    HomeCursor()
  End Sub

  Private Shared ReadOnly m_clock As Stopwatch = Stopwatch.StartNew()
  Private Shared m_nextFrame As Double

  ''' <summary>Frames a second that <see cref="WAITFRAME"/> paces to (60 by default).</summary>
  Public Shared Property FPS As Double = 60.0

  ''' <summary>
  ''' Paces a program to a steady number of frames a second (<see cref="FPS"/>, 60 unless changed): call it once at the start of each update
  ''' and it waits until the next frame boundary has come (it sleeps while there is time to spare and spins for the last millisecond or so). If the program has fallen
  ''' more than a few frames behind it starts counting again from now instead of racing to catch up. Without it an update runs as
  ''' fast as the engine can go, which makes WAIT SCREEN and PAUSE animations play far too quickly.
  ''' </summary>
  Public Shared Sub WAITFRAME()
    Dim frameMs = 1000.0 / Math.Max(1.0, FPS)
    Dim now = m_clock.Elapsed.TotalMilliseconds
    If now - m_nextFrame > frameMs * 5 Then m_nextFrame = now
    m_nextFrame += frameMs
    Do
      Dim remaining = m_nextFrame - m_clock.Elapsed.TotalMilliseconds
      If remaining <= 0 Then Exit Do
      If remaining > 2 Then Threading.Thread.Sleep(CInt(Math.Min(remaining - 2, 5))) Else Threading.Thread.SpinWait(200)
    Loop
    PollMenus()
    PollEvery()
  End Sub

  Private Shared m_every As Action
  Private Shared m_everyMs As Double
  Private Shared m_everyDue As Double
  Private Shared m_inEvery As Boolean

  ''' <summary>ON EVERY n statements: the handler runs every n fiftieths of a second (SpecBAS's frame), checked at each frame of the program. A second ON EVERY replaces the first.</summary>
  Public Shared Sub EVERY(frames As Double, handler As Action)
    m_every = handler
    m_everyMs = Math.Max(1.0, frames) * 20.0
    m_everyDue = m_clock.Elapsed.TotalMilliseconds + m_everyMs
  End Sub

  ''' <summary>ON EVERY OFF: stops the handler.</summary>
  Public Shared Sub EVERYOFF()
    m_every = Nothing
  End Sub

  Private Shared Sub PollEvery()
    If m_every Is Nothing OrElse m_inEvery Then Return
    Dim now = m_clock.Elapsed.TotalMilliseconds
    If now < m_everyDue Then Return
    m_everyDue = now + m_everyMs   ' missed ticks are not made up
    m_inEvery = True
    Try
      m_every.Invoke()
    Finally
      m_inEvery = False
    End Try
  End Sub

  ''' <summary>CLS ALPHA color: in true color, covers the whole drawing surface with that &amp;HAARRGGBB color, blended by its alpha (so what was drawn fades); on an indexed screen it clears as CLS does.</summary>
  Public Shared Sub CLSALPHA(color As Long)
    If Not m_trueColor Then CLS(color) : Return
    Dim was = m_alpha
    m_alpha = True : ApplyMode()
    Pge.FillRect(New Vi2d(0, 0), New Vi2d(Pge.GetDrawTargetWidth(), Pge.GetDrawTargetHeight()), FromRgb(CInt(color And &HFFFFFFFFL)))
    m_alpha = was : ApplyMode()
  End Sub

  Public Shared Sub CLS(ink As Long)
    If m_surfAlpha Then
      Dim c0 = ColorOf(ink)
      Pge.Clear(New Pixel(c0.R, c0.G, c0.B, 0))  ' a see-through window clears to nothing
    Else
      Pge.Clear(ColorOf(ink))
    End If
    If m_indexed Then Array.Fill(m_screenIndex, If(m_trueColor, CShort(-1), CShort(WrapL(ink))))
    HomeCursor()
  End Sub

  Private Shared m_trueColor As Boolean
  Private Shared m_inkRgb As Integer
  Private Shared m_paperRgb As Integer = &HFFFFFF

  Private Shared m_alpha As Boolean
  Private Shared m_screenTrue As Boolean ' whether the screen itself is true color (a window may differ)
  Private Shared m_surfAlpha As Boolean ' the surface drawn on keeps an alpha channel (WINDOW NEW .. BPP 32 ALPHA): the top byte of a color is stored as it is

  Private Shared Function FromRgb(rgb As Integer) As Pixel
    If m_surfAlpha Then Return New Pixel(CByte((rgb >> 16) And 255), CByte((rgb >> 8) And 255), CByte(rgb And 255), CByte(255 - ((rgb >> 24) And 255)))
    Return New Pixel(CByte((rgb >> 16) And 255), CByte((rgb >> 8) And 255), CByte(rgb And 255), If(m_alpha, CByte((rgb >> 24) And 255), CByte(255)))
  End Function

  ''' <summary>
  ''' ALPHA on or off (true color only): while on, the top byte of a 24 bit color number (&amp;HAARRGGBB) is how opaque it is, and what is drawn is blended
  ''' with what is there. SpecBAS's ALPHA modifier of a drawing statement.
  ''' </summary>
  Public Shared Sub ALPHA(enabled As Boolean)
    m_alpha = enabled
    ApplyMode()
  End Sub

  ''' <summary>
  ''' WINDOW DEPTH 0, bits: 32 makes the screen true color, where INK, PAPER and the colors of drawing statements are 24 bit values
  ''' (<see cref="RGBTOINT"/>) rather than palette entries; 8 goes back to the palette.
  ''' </summary>
  Public Shared Sub DEPTH(bits As Integer)
    m_screenTrue = bits >= 24
    If m_current Is Nothing OrElse m_current Is m_screenSurface Then m_trueColor = m_screenTrue
    m_lookup = Nothing
  End Sub

  ''' <summary>The color a SpecBAS color number stands for: a 24 bit value in true color, else a palette entry.</summary>
  Public Shared Function ColorOf(value As Long) As Pixel
    If m_trueColor Then Return FromRgb(Bits32(value))
    m_hint = WrapL(value)
    Return Palette(m_hint)
  End Function

  ''' <summary>The palette index of the color ColorOf gave last: when several entries hold the same color, drawing with that entry keeps its own number.</summary>
  Private Shared m_hint As Integer = -1

  ''' <summary>The low 32 bits of a number, as an Integer (so &amp;HFF000000 is allowed).</summary>
  Private Shared Function Bits32(value As Long) As Integer
    Return BitConverter.ToInt32(BitConverter.GetBytes(CUInt(value And &HFFFFFFFFL)), 0)
  End Function

  Private Shared Function WrapL(value As Long) As Integer
    Return CInt(((value Mod 256) + 256) Mod 256)
  End Function

  Public Shared Sub INK(index As Long)
    m_ink = WrapL(index)
    m_inkRgb = Bits32(index)
  End Sub

  Public Shared Sub PAPER(index As Long)
    m_paper = WrapL(index)
    m_paperRgb = Bits32(index)
  End Sub

  Public Shared Function SCRH() As Integer
    Return CurH()
  End Function

  Public Shared Function SCRW() As Integer
    Return CurW()
  End Function

  ''' <summary>
  ''' STROKE n: the width of the pen in pixels. While it is more than 1 every pixel that is drawn (lines, circles, plots, outlines) is made
  ''' an n by n square, through the engine's custom pixel mode. Filled shapes grow by about half the width as well.
  ''' </summary>
  Public Shared Sub STROKE(size As Double)
    m_stroke = Math.Max(1, CInt(Fix(size)))
    ApplyMode()
  End Sub

  Public Shared Function RGBTOINT(r As Double, g As Double, b As Double) As Integer
    Dim rr = CInt(Math.Clamp(Math.Truncate(r), 0, 255))
    Dim gg = CInt(Math.Clamp(Math.Truncate(g), 0, 255))
    Dim bb = CInt(Math.Clamp(Math.Truncate(b), 0, 255))
    Return (rr << 16) Or (gg << 8) Or bb
  End Function

  ''' <summary>BREV(n, bits): the lowest <paramref name="bits"/> bits of n in reverse order (BREV(1, 5) is 16).</summary>
  Public Shared Function BREV(n As Double, bits As Double) As Double
    Dim v = CLng(Math.Truncate(n)), nb = Math.Clamp(CInt(Math.Truncate(bits)), 0, 32), r = 0L
    For i = 0 To nb - 1
      r = (r << 1) Or ((v >> i) And 1L)
    Next
    Return CDbl(r)
  End Function

  Public Shared Sub RADIANS()
    m_mathMode = MathMode.Radians
  End Sub

  Public Shared Sub DEGREES()
    m_mathMode = MathMode.Degrees
  End Sub

  Public Shared Sub TURNS()
    m_mathMode = MathMode.Turns
  End Sub

  Public Shared Sub GRADIANS()
    m_mathMode = MathMode.Gradians
  End Sub

  Public Shared Function DEGTORAD(n As Double) As Double
    Return n * Math.PI / 180
  End Function

  Public Shared Function DEGTORAD(n As Single) As Single
    Return n * MathF.PI / 180
  End Function

  Public Shared Function RADTODEG(n As Double) As Double
    Return n * 180 / Math.PI
  End Function

  Public Shared Function RADTODEG(n As Single) As Single
    Return n * 180 / MathF.PI
  End Function

  Private Shared Function RadToAngle(angle As Single) As Single
    Select Case m_mathMode
      Case MathMode.Degrees : Return RADTODEG(angle) ' Degrees to radians
      Case MathMode.Turns : Return angle / (PI * 2) ' Turns to radians
      Case MathMode.Gradians : Return angle / (PI / 200) ' Gradians to radians
      Case Else ' MathMode.Radians
        Return angle
    End Select
  End Function

  Private Shared Function RadToAngle(angle As Double) As Double
    Select Case m_mathMode
      Case MathMode.Degrees : Return RADTODEG(angle) ' Radians to degrees
      Case MathMode.Turns : Return angle / (PI * 2) ' Radians to turns
      Case MathMode.Gradians : Return angle / (PI / 200) ' Radians to Gradians
      Case Else ' MathMode.Radians
        Return angle
    End Select
  End Function

  Private Shared Function AngleToRad(angle As Single) As Single
    Select Case m_mathMode
      Case MathMode.Degrees : Return DEGTORAD(angle) ' Degrees to radians
      Case MathMode.Turns : Return angle * (PI * 2) ' Turns to radians
      Case MathMode.Gradians : Return angle * (PI / 200) ' Gradians to radians
      Case Else ' MathMode.Radians
        Return angle
    End Select
  End Function

  Private Shared Function AngleToRad(angle As Double) As Double
    Select Case m_mathMode
      Case MathMode.Degrees : Return DEGTORAD(angle) ' Degrees to radians
      Case MathMode.Turns : Return angle * (PI * 2) ' Turns to radians
      Case MathMode.Gradians : Return angle * (PI / 200) ' Gradians to radians
      Case Else ' MathMode.Radians
        Return angle
    End Select
  End Function

  Public Shared Function SIN(n As Single) As Single
    Dim v = AngleToRad(n)
    Return MathF.Sin(v)
  End Function

  Public Shared Function SIN(n As Double) As Double
    Dim v = AngleToRad(n)
    Return Math.Sin(v)
  End Function

  Public Shared Function COS(n As Single) As Single
    Dim v = AngleToRad(n)
    Return MathF.Cos(v)
  End Function

  Public Shared Function COS(n As Double) As Double
    Dim v = AngleToRad(n)
    Return Math.Cos(v)
  End Function

  Public Shared Function ACS(n As Single) As Single
    Return RadToAngle(MathF.Acos(n))
  End Function

  Public Shared Function ACS(n As Double) As Double
    Return RadToAngle(Math.Acos(n))
  End Function

  Public Shared Function CEIL(n As Single) As Integer
    Return CInt(Fix(MathF.Ceiling(n)))
  End Function

  Public Shared Function CEIL(n As Double) As Integer
    Return CInt(Fix(Math.Ceiling(n)))
  End Function

  Public Shared Function ATN(n As Single) As Single
    Return RadToAngle(MathF.Atan(n))
  End Function

  Public Shared Function ATN(n As Double) As Double
    Return RadToAngle(Math.Atan(n))
  End Function

  Public Shared Function ASN(n As Single) As Single
    Return RadToAngle(MathF.Asin(n))
  End Function

  Public Shared Function ASN(n As Double) As Double
    Return RadToAngle(Math.Asin(n))
  End Function

  Public Shared Function TAN(n As Single) As Single
    Dim v = AngleToRad(n)
    Return MathF.Tan(v)
  End Function

  Public Shared Function TAN(n As Double) As Double
    Dim v = AngleToRad(n)
    Return Math.Tan(v)
  End Function

  Public Shared Function SQR(n As Single) As Single
    Return MathF.Sqrt(n)
  End Function

  Public Shared Function SQR(n As Double) As Double
    Return Math.Sqrt(n)
  End Function

  Public Shared Function ABS(n As Double) As Double
    Return Math.Abs(n)
  End Function

  Public Shared Function ABS(n As Single) As Single
    Return Math.Abs(n)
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

#Region "DEC"

  ''' <summary>Subtracts amount, wrapping to max when the result passes min.</summary>
  Public Shared Sub DEC(ByRef n As Byte, Optional amount As Byte = 1, Optional min As Byte = Byte.MinValue, Optional max As Byte = Byte.MaxValue)
    Dim v As Long = CType(n, Long) - CType(amount, Long)
    If v < CType(min, Long) Then n = max Else n = CByte(v)
  End Sub

  Public Shared Sub DEC(ByRef n As Short, Optional amount As Short = 1, Optional min As Short = Short.MinValue, Optional max As Short = Short.MaxValue)
    Dim v As Long = CType(n, Long) - CType(amount, Long)
    If v < CType(min, Long) Then n = max Else n = CShort(v)
  End Sub

  Public Shared Sub DEC(ByRef n As Integer, Optional amount As Integer = 1, Optional min As Integer = Integer.MinValue, Optional max As Integer = Integer.MaxValue)
    Dim v As Long = CType(n, Long) - CType(amount, Long)
    If v < CType(min, Long) Then n = max Else n = CInt(v)
  End Sub

  Public Shared Sub DEC(ByRef n As Long, Optional amount As Long = 1, Optional min As Long = Long.MinValue, Optional max As Long = Long.MaxValue)
    Dim v As Decimal = CType(n, Decimal) - CType(amount, Decimal)
    If v < CType(min, Decimal) Then n = max Else n = CLng(v)
  End Sub

  Public Shared Sub DEC(ByRef n As Single, Optional amount As Single = 1, Optional min As Single = Single.MinValue, Optional max As Single = Single.MaxValue)
    n -= amount
    If n < min Then n = max
  End Sub

  Public Shared Sub DEC(ByRef n As Double, Optional amount As Double = 1, Optional min As Double = Double.MinValue, Optional max As Double = Double.MaxValue)
    n -= amount
    If n < min Then n = max
  End Sub

#End Region

#Region "INC"

  ''' <summary>Adds amount, wrapping to min when the result passes max.</summary>
  Public Shared Sub INC(ByRef n As Byte, Optional amount As Byte = 1, Optional min As Byte = Byte.MinValue, Optional max As Byte = Byte.MaxValue)
    Dim v As Long = CType(n, Long) + CType(amount, Long)
    If v > CType(max, Long) Then n = min Else n = CByte(v)
  End Sub

  Public Shared Sub INC(ByRef n As Short, Optional amount As Short = 1, Optional min As Short = Short.MinValue, Optional max As Short = Short.MaxValue)
    Dim v As Long = CType(n, Long) + CType(amount, Long)
    If v > CType(max, Long) Then n = min Else n = CShort(v)
  End Sub

  Public Shared Sub INC(ByRef n As Integer, Optional amount As Integer = 1, Optional min As Integer = Integer.MinValue, Optional max As Integer = Integer.MaxValue)
    Dim v As Long = CType(n, Long) + CType(amount, Long)
    If v > CType(max, Long) Then n = min Else n = CInt(v)
  End Sub

  Public Shared Sub INC(ByRef n As Long, Optional amount As Long = 1, Optional min As Long = Long.MinValue, Optional max As Long = Long.MaxValue)
    Dim v As Decimal = CType(n, Decimal) + CType(amount, Decimal)
    If v > CType(max, Decimal) Then n = min Else n = CLng(v)
  End Sub

  Public Shared Sub INC(ByRef n As Single, Optional amount As Single = 1, Optional min As Single = Single.MinValue, Optional max As Single = Single.MaxValue)
    n += amount
    If n > max Then n = min
  End Sub

  Public Shared Sub INC(ByRef n As Double, Optional amount As Double = 1, Optional min As Double = Double.MinValue, Optional max As Double = Double.MaxValue)
    n += amount
    If n > max Then n = min
  End Sub

#End Region

  Public Shared ReadOnly Palette As New List(Of Pixel) From {New Pixel(&H0, &H0, &H0, &HFF), ' Black
                                                             New Pixel(&H0, &H0, &HB0, &HFF), ' Blue
                                                             New Pixel(&HB0, &H0, &H0, &HFF), ' Red
                                                             New Pixel(&HB0, &H0, &HB0, &HFF), ' Magenta
                                                             New Pixel(&H0, &HB0, &H0, &HFF), ' Green
                                                             New Pixel(&H0, &HB0, &HB0, &HFF), ' Cyan
                                                             New Pixel(&HB0, &HB0, &H0, &HFF), ' Yellow
                                                             New Pixel(&HC0, &HC0, &HC0, &HFF), ' White
                                                             New Pixel(&H80, &H80, &H80, &HFF),
                                                             Presets.Blue,
                                                             Presets.Red,
                                                             Presets.Magenta,
                                                             Presets.Green,
                                                             Presets.Cyan,
                                                             Presets.Yellow,
                                                             Presets.White,
                                                             New Pixel() With {.B = &H33, .G = &H0, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H0, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H0, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H0, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H33, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H33, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H33, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H33, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H33, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H33, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H66, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H66, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H66, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H66, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H66, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H66, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H99, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H99, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H99, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H99, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H99, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H99, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HCC, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HCC, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HCC, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HCC, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HCC, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HCC, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HFF, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HFF, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HFF, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HFF, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H0, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H0, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H0, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H0, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H0, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H0, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H33, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H33, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H33, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H33, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H33, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H33, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H66, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H66, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H66, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H66, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H66, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H66, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H99, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H99, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H99, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H99, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H99, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H99, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HCC, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HCC, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HCC, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HCC, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HCC, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HCC, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HFF, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HFF, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HFF, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HFF, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HFF, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HFF, .R = &H33, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H0, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H0, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H0, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H0, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H0, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H0, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H33, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H33, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H33, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H33, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H33, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H33, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H66, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H66, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H66, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H66, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H66, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H66, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H99, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H99, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H99, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H99, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H99, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H99, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HCC, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HCC, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HCC, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HCC, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HCC, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HCC, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HFF, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HFF, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HFF, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HFF, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HFF, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HFF, .R = &H66, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H0, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H0, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H0, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H0, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H0, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H0, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H33, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H33, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H33, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H33, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H33, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H33, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H66, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H66, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H66, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H66, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H66, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H66, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H99, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H99, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H99, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H99, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H99, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H99, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HCC, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HCC, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HCC, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HCC, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HCC, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HCC, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HFF, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HFF, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HFF, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HFF, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HFF, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HFF, .R = &H99, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H0, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H0, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H0, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H0, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H0, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H0, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H33, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H33, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H33, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H33, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H33, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H33, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H66, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H66, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H66, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H66, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H66, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H66, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H99, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H99, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H99, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H99, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H99, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H99, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HCC, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HCC, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HCC, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HCC, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HCC, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HCC, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HFF, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HFF, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HFF, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HFF, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HFF, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HFF, .R = &HCC, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H0, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H0, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H0, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H0, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H33, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H33, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H33, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H33, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H33, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H33, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H66, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H66, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H66, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H66, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H66, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H66, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H99, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &H99, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &H99, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &H99, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &H99, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &H99, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &HCC, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HCC, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HCC, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HCC, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HCC, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HFF, .G = &HCC, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H33, .G = &HFF, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H66, .G = &HFF, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H99, .G = &HFF, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &HCC, .G = &HFF, .R = &HFF, .A = &HFF},
                                                             New Pixel() With {.B = &H0, .G = &H0, .R = &H0, .A = &HFF},
                                                             New Pixel() With {.B = &H8, .G = &H8, .R = &H8, .A = &HFF},
                                                             New Pixel() With {.B = &H10, .G = &H10, .R = &H10, .A = &HFF},
                                                             New Pixel() With {.B = &H18, .G = &H18, .R = &H18, .A = &HFF},
                                                             New Pixel() With {.B = &H20, .G = &H20, .R = &H20, .A = &HFF},
                                                             New Pixel() With {.B = &H28, .G = &H28, .R = &H28, .A = &HFF},
                                                             New Pixel() With {.B = &H30, .G = &H30, .R = &H30, .A = &HFF},
                                                             New Pixel() With {.B = &H38, .G = &H38, .R = &H38, .A = &HFF},
                                                             New Pixel() With {.B = &H40, .G = &H40, .R = &H40, .A = &HFF},
                                                             New Pixel() With {.B = &H48, .G = &H48, .R = &H48, .A = &HFF},
                                                             New Pixel() With {.B = &H50, .G = &H50, .R = &H50, .A = &HFF},
                                                             New Pixel() With {.B = &H58, .G = &H58, .R = &H58, .A = &HFF},
                                                             New Pixel() With {.B = &H60, .G = &H60, .R = &H60, .A = &HFF},
                                                             New Pixel() With {.B = &H68, .G = &H68, .R = &H68, .A = &HFF},
                                                             New Pixel() With {.B = &H70, .G = &H70, .R = &H70, .A = &HFF},
                                                             New Pixel() With {.B = &H78, .G = &H78, .R = &H78, .A = &HFF},
                                                             New Pixel() With {.B = &H80, .G = &H80, .R = &H80, .A = &HFF},
                                                             New Pixel() With {.B = &H88, .G = &H88, .R = &H88, .A = &HFF},
                                                             New Pixel() With {.B = &H90, .G = &H90, .R = &H90, .A = &HFF},
                                                             New Pixel() With {.B = &H98, .G = &H98, .R = &H98, .A = &HFF},
                                                             New Pixel() With {.B = &HA0, .G = &HA0, .R = &HA0, .A = &HFF},
                                                             New Pixel() With {.B = &HA8, .G = &HA8, .R = &HA8, .A = &HFF},
                                                             New Pixel() With {.B = &HB0, .G = &HB0, .R = &HB0, .A = &HFF},
                                                             New Pixel() With {.B = &HB8, .G = &HB8, .R = &HB8, .A = &HFF},
                                                             New Pixel() With {.B = &HC0, .G = &HC0, .R = &HC0, .A = &HFF},
                                                             New Pixel() With {.B = &HC8, .G = &HC8, .R = &HC8, .A = &HFF},
                                                             New Pixel() With {.B = &HD0, .G = &HD0, .R = &HD0, .A = &HFF},
                                                             New Pixel() With {.B = &HD8, .G = &HD8, .R = &HD8, .A = &HFF},
                                                             New Pixel() With {.B = &HE0, .G = &HE0, .R = &HE0, .A = &HFF},
                                                             New Pixel() With {.B = &HE8, .G = &HE8, .R = &HE8, .A = &HFF},
                                                             New Pixel() With {.B = &HF0, .G = &HF0, .R = &HF0, .A = &HFF},
                                                             New Pixel() With {.B = &HF8, .G = &HF8, .R = &HF8, .A = &HFF}}

  Private Shared ReadOnly m_defaultPalette As Pixel() = Palette.ToArray()

  Private Shared Function Polyterm(x As Single, p As Single, q As Single, r As Single, n As Integer) As Single

    Dim acc = 0!
    Dim mul = 1.0!

    For s = 1 To n - 1
      Dim harm = MathF.Log(s)
      Dim zeta = If(r = 0, 1, MathF.Exp(harm * r))
      harm = If(p = 0, 1, MathF.Exp(harm * p))
      mul = mul * x * harm
      acc += mul * zeta * MathF.Cos(q * (s - 1))
    Next

    Return acc

  End Function

  Private Shared Function Under(x As Single, p As Single, q As Single, r As Single, n As Integer) As Single

    Dim acc = 0!
    For s = 1 To n - 1
      Dim harm = x / s
      acc = acc + harm + Polyterm(harm, p, q, r, n)
    Next

    Return Polyterm(acc, r, q, p, n)

  End Function

  'TODO: SP_CompSimpson

  Private Shared Function Mandel(x As Single, y As Single, MaxIters As Integer) As Integer

    Dim p2y = y * y
    Dim q = ((x - 0.25!) * (x - 0.25!)) + p2y
    If (((x + 1) * (x + 1)) + p2y < 0.0625) Or (q * (q + (x - 0.25)) < p2y / 4) Then
      Return 0
    End If

    Dim zr = x
    Dim zi = y
    Dim p = 0
    Dim ptot = 8

    Do

      Dim ckr = zr
      Dim cki = zi
      ptot += ptot
      If ptot > MaxIters Then ptot = MaxIters

      Do
        p += 1
        Dim tmp = (zr * zr) - (zi * zi) + x
        zi = (zi * 2 * zr) + y
        zr = tmp

        If (zr * zr) + (zi * zi) > 4 Then
          Return p
        ElseIf (zr = ckr) And (zi = cki) Then
          Return 0
        End If

      Loop Until p >= ptot

    Loop Until ptot = MaxIters

    Return 0

  End Function

  ' Perlin noise

  Private Shared ReadOnly p2 As New List(Of Integer) _
    From {151, 160, 137, 91, 90, 15, 131, 13, 201, 95, 96, 53, 194, 233, 7, 225, 140, 36, 103, 30, 69, 142, 8, 99, 37, 240, 21, 10, 23,
          190, 6, 148, 247, 120, 234, 75, 0, 26, 197, 62, 94, 252, 219, 203, 117, 35, 11, 32, 57, 177, 33, 88, 237, 149, 56, 87, 174, 20, 125, 136, 171, 168, 68, 175, 74, 165, 71, 134, 139, 48, 27, 166,
          77, 146, 158, 231, 83, 111, 229, 122, 60, 211, 133, 230, 220, 105, 92, 41, 55, 46, 245, 40, 244, 102, 143, 54, 65, 25, 63, 161, 1, 216, 80, 73, 209, 76, 132, 187, 208, 89, 18, 169, 200, 196,
          135, 130, 116, 188, 159, 86, 164, 100, 109, 198, 173, 186, 3, 64, 52, 217, 226, 250, 124, 123, 5, 202, 38, 147, 118, 126, 255, 82, 85, 212, 207, 206, 59, 227, 47, 16, 58, 17, 182, 189, 28, 42,
          223, 183, 170, 213, 119, 248, 152, 2, 44, 154, 163, 70, 221, 153, 101, 155, 167, 43, 172, 9, 129, 22, 39, 253, 19, 98, 108, 110, 79, 113, 224, 232, 178, 185, 112, 104, 218, 246, 97, 228,
          251, 34, 242, 193, 238, 210, 144, 12, 191, 179, 162, 241, 81, 51, 145, 235, 249, 14, 239, 107, 49, 192, 214, 31, 181, 199, 106, 157, 184, 84, 204, 176, 115, 121, 50, 45, 127, 4, 150, 254,
          138, 236, 205, 93, 222, 114, 67, 29, 24, 72, 243, 141, 128, 195, 78, 66, 215, 61, 156, 180, 151, 160, 137, 91, 90, 15, 131, 13, 201, 95, 96, 53, 194, 233, 7, 225, 140, 36, 103, 30, 69, 142, 8, 99, 37, 240, 21, 10, 23,
          190, 6, 148, 247, 120, 234, 75, 0, 26, 197, 62, 94, 252, 219, 203, 117, 35, 11, 32, 57, 177, 33, 88, 237, 149, 56, 87, 174, 20, 125, 136, 171, 168, 68, 175, 74, 165, 71, 134, 139, 48, 27, 166,
          77, 146, 158, 231, 83, 111, 229, 122, 60, 211, 133, 230, 220, 105, 92, 41, 55, 46, 245, 40, 244, 102, 143, 54, 65, 25, 63, 161, 1, 216, 80, 73, 209, 76, 132, 187, 208, 89, 18, 169, 200, 196,
          135, 130, 116, 188, 159, 86, 164, 100, 109, 198, 173, 186, 3, 64, 52, 217, 226, 250, 124, 123, 5, 202, 38, 147, 118, 126, 255, 82, 85, 212, 207, 206, 59, 227, 47, 16, 58, 17, 182, 189, 28, 42,
          223, 183, 170, 213, 119, 248, 152, 2, 44, 154, 163, 70, 221, 153, 101, 155, 167, 43, 172, 9, 129, 22, 39, 253, 19, 98, 108, 110, 79, 113, 224, 232, 178, 185, 112, 104, 218, 246, 97, 228,
          251, 34, 242, 193, 238, 210, 144, 12, 191, 179, 162, 241, 81, 51, 145, 235, 249, 14, 239, 107, 49, 192, 214, 31, 181, 199, 106, 157, 184, 84, 204, 176, 115, 121, 50, 45, 127, 4, 150, 254,
          138, 236, 205, 93, 222, 114, 67, 29, 24, 72, 243, 141, 128, 195, 78, 66, 215, 61, 156, 180}

  Private Shared Function Lerp(a As Single, b As Single, x As Single) As Single
    Return a + x * (b - a)
  End Function

  Private Shared Function Fade(t As Single) As Single
    Return t * t * t * (t * (t * 6 - 15) + 10)
  End Function

  Private Shared Function Grad(hash As Integer, x As Single, y As Single, z As Single) As Single

    Select Case hash And &HF
      Case 0 : Return x + y
      Case 1 : Return -x + y
      Case 2 : Return x - y
      Case 3 : Return -x - y
      Case 4 : Return x + z
      Case 5 : Return -x + z
      Case 6 : Return x - z
      Case 7 : Return -x - z
      Case 8 : Return y + z
      Case 9 : Return -y + z
      Case &HA : Return y - z
      Case &HB : Return -y - z
      Case &HC : Return y + x
      Case &HD : Return -y + z
      Case &HE : Return y - x
      Case &HF : Return -y - z
      Case Else : Return 0
    End Select

  End Function

  Public Shared Function NOISE(x As Single, y As Single, z As Single) As Single
    ' Internally calls Perlin, but the keyword is NOISE

    x = MathF.Abs(x)
    y = MathF.Abs(y)
    z = MathF.Abs(z)

    Dim t = CInt(MathF.Truncate(x))
    Dim xi = t And &HFF
    Dim xf = x - t

    t = CInt(MathF.Truncate(y))
    Dim yi = t And &HFF
    Dim yf = y - t

    t = CInt(Math.Truncate(z))
    Dim zi = t And &HFF
    Dim zf = z - t

    Dim u = Fade(xf)
    Dim v = Fade(yf)
    Dim w = Fade(zf)

    Dim p = p2(xi)
    Dim aaa = p2(p2(p + yi) + zi)
    Dim aba = p2(p2(p + yi + 1) + zi)
    Dim aab = p2(p2(p + yi) + zi + 1)
    Dim abb = p2(p2(p + yi + 1) + zi + 1)

    p = p2(xi + 1)
    Dim baa = p2(p2(p + yi) + zi)
    Dim bba = p2(p2(p + yi + 1) + zi)
    Dim bab = p2(p2(p + yi) + zi + 1)
    Dim bbb = p2(p2(p + yi + 1) + zi + 1)

    Dim x1 = Lerp(Grad(aaa, xf, yf, zf), Grad(baa, xf - 1, yf, zf), u)
    Dim x2 = Lerp(Grad(aba, xf, yf - 1, zf), Grad(bba, xf - 1, yf - 1, zf), u)
    Dim y1 = Lerp(x1, x2, v)
    x1 = Lerp(Grad(aab, xf, yf, zf - 1), Grad(bab, xf - 1, yf, zf - 1), u)
    x2 = Lerp(Grad(abb, xf, yf - 1, zf - 1), Grad(bbb, xf - 1, yf - 1, zf - 1), u)
    Dim y2 = Lerp(x1, x2, v)

    Return Lerp(y1, y2, w) + 0.5!

  End Function

  Public Shared Function OCTNOISE(x As Single, y As Single, z As Single, octaves As Integer, persistence As Single) As Single
    ' Internally calls OctavePerlin, but the keyword is OCTNOISE

    Dim total = 0!
    Dim frequency = 1.0!
    Dim amplitude = 1.0!
    Dim maxvalue = 0!

    For i = 0 To octaves - 1
      total += NOISE(x * frequency, y * frequency, z * frequency) * amplitude
      maxvalue += amplitude
      amplitude *= persistence
      frequency *= 2
    Next

    Return total / maxvalue

  End Function

  ' -----

  ''' <summary>
  ''' MAP(n,a1,a2,b1,b2) where a and b are ranges, n gets mapped from range a to range b
  ''' </summary>
  ''' <param name="n"></param>
  ''' <param name="rMin"></param>
  ''' <param name="rMax"></param>
  ''' <param name="mMin"></param>
  ''' <param name="mMax"></param>
  ''' <returns></returns>
  Public Shared Function MAP(n As Single, rMin As Single, rMax As Single, mMin As Single, mMax As Single) As Single
    Return (((n - rMin) / (rMax - rMin)) * (mMax - mMin)) + mMin
  End Function

  ' ---- The coordinate window (ORIGIN), the pen and the turtle ----------------------------------------------------------------
  ' The pen is kept in screen pixels; every position a program gives is in the program's own (logical) coordinates.

  Private Shared m_penX As Double
  Private Shared m_penY As Double
  Private Shared m_heading As Double ' in the current angle mode
  Private Shared m_orgX As Double
  Private Shared m_orgY As Double
  Private Shared m_scaleX As Double = 1
  Private Shared m_scaleY As Double = 1
  Private Shared m_flip As Boolean

  ''' <summary>The current ink as a color.</summary>
  Public Shared ReadOnly Property InkColor As Pixel
    Get
      If Not m_trueColor Then m_hint = m_ink
      Return If(m_trueColor, FromRgb(m_inkRgb), Palette(m_ink))
    End Get
  End Property

  ''' <summary>The color drawing uses: the ink, or the paper while INVERSE is on.</summary>
  Public Shared ReadOnly Property DrawColor As Pixel
    Get
      If m_trueColor Then Return FromRgb(If(m_inverse <> 0, m_paperRgb, m_inkRgb))
      m_hint = If(m_inverse <> 0, m_paper, m_ink)
      Return Palette(m_hint)
    End Get
  End Property

  Private Shared m_over As Integer
  Private Shared m_inverse As Integer

  ' ---- the indexed screen: what the engine's pixel mode keeps so that OVER can use the palette index that is there,
  ' and so that changing the palette recolors what is already drawn.
  Private Shared m_indexed As Boolean
  Private Shared m_screenIndex As Short() ' the palette index of each screen pixel, or -1 for a pixel that was not drawn with a palette color
  Private Shared m_screenWidth As Integer
  Private Shared m_changed(255) As Boolean
  Private Shared m_dirty As Boolean
  Private Shared m_lookup As Dictionary(Of UInteger, Integer)
  Private Shared m_instance As SpecBAS
  Private Shared m_engine As PixelGameEngine
  Private Shared m_modeOwned As Boolean
  Private Shared m_savedMode As Pixel.Mode
  Private Shared m_savedFunction As PixelGameEngine.PixelModeDelegate

  Private Sub New(hook As Boolean)
    MyBase.New(hook)
  End Sub

  ''' <summary>Called after each frame's update: a palette that changed during it is shown on what is already drawn.</summary>
  Protected Overrides Sub OnAfterUserUpdate(elapsedTime As Single)
    ShowPaletteChanges()
    ComposeWindows()
  End Sub

  ''' <summary>
  ''' Starts keeping the palette index of everything drawn (with the engine's custom pixel mode), so that the PALETTE statements recolor what is
  ''' already on the screen, the way they do in SpecBAS, and OVER works on the indexes that are really there. Call it once, in OnUserCreate.
  ''' A pixel drawn in a color that two palette entries share counts as the ink's entry, or else the lowest.
  ''' </summary>
  Public Shared Sub INDEXED()
    If m_indexed AndAlso Not ReferenceEquals(m_engine, Pge) Then ResetForNewEngine()
    If m_indexed Then Return
    m_engine = Pge
    m_screenWidth = Pge.ScreenWidth
    m_screenIndex = New Short(Pge.ScreenWidth * Pge.ScreenHeight - 1) {}
    Array.Fill(m_screenIndex, CShort(-1))
    m_indexed = True
    InitSurfaces()
    If m_instance Is Nothing Then m_instance = New SpecBAS(True)
    ApplyMode()
  End Sub

  ''' <summary>The engine's pixel mode is ours while OVER is not 0 or the screen is indexed; it is given back when neither is so.</summary>
  Private Shared Sub ApplyMode()
    If m_indexed OrElse m_over <> 0 OrElse m_stroke > 1 OrElse m_alpha Then
      If Not m_modeOwned Then
        m_savedMode = Pge.GetPixelMode
        m_savedFunction = Pge.PixelModeFunction
        m_modeOwned = True
      End If
      Pge.SetPixelMode(AddressOf ModeBlend)
    ElseIf m_modeOwned Then
      m_modeOwned = False
      If m_savedMode = Pixel.Mode.Custom AndAlso m_savedFunction IsNot Nothing Then Pge.SetPixelMode(m_savedFunction) Else Pge.SetPixelMode(m_savedMode)
    End If
  End Sub

  ''' <summary>The current OVER mode (0 is normal drawing).</summary>
  Public Shared ReadOnly Property OverMode As Integer
    Get
      Return m_over
    End Get
  End Property

  ''' <summary>Whether INVERSE is on (drawing in the paper instead of the ink).</summary>
  Public Shared ReadOnly Property InverseMode As Integer
    Get
      Return m_inverse
    End Get
  End Property

  ''' <summary>INVERSE n: while it is not 0, drawing uses the paper instead of the ink.</summary>
  Public Shared Sub INVERSE(mode As Integer)
    m_inverse = mode
  End Sub

  ''' <summary>
  ''' OVER n: how new drawing combines with what is already there. 0 replaces; 1 XOR; 2 add; 3 subtract; 4 AND; 5 OR; 6 invert what is there;
  ''' 7 average; 8 the larger; 9 the smaller; 10 multiply; 11 paper where it was black and ink elsewhere; 12 add and stop at the top; 13 subtract and stop at zero.
  ''' It works on the palette indexes (so XOR of two ink numbers is the color of the number you get), and on the red, green and blue
  ''' separately for any pixel that is not a palette color. The engine's pixel mode is used for it and put back by OVER(0).
  ''' </summary>
  Public Shared Sub OVER(mode As Integer)
    If mode = m_over Then Return
    m_over = mode
    ApplyMode()
  End Sub

  Private Shared Function KeyOf(p As Pixel) As Integer
    Return (CInt(p.R) << 16) Or (CInt(p.G) << 8) Or p.B
  End Function

  Private Shared Function Key(p As Pixel) As UInteger
    Return (CUInt(p.R) << 16) Or (CUInt(p.G) << 8) Or p.B
  End Function

  ''' <summary>The palette index a drawn color stands for, or -1 for a color that is not in the palette.</summary>
  Private Shared Function IndexOfColor(c As Pixel) As Integer
    If m_trueColor Then Return -1
    If m_lookup Is Nothing Then
      m_lookup = New Dictionary(Of UInteger, Integer)
      For i = Palette.Count - 1 To 0 Step -1
        m_lookup(Key(Palette(i))) = i
      Next
    End If
    If m_hint >= 0 AndAlso Palette(m_hint) = c Then Return m_hint
    If Palette(m_ink) = c Then Return m_ink
    If Palette(m_paper) = c Then Return m_paper
    Dim idx As Integer
    Return If(m_lookup.TryGetValue(Key(c), idx), idx, -1)
  End Function

  Private Shared Function ModeBlend(x As Integer, y As Integer, src As Pixel, dst As Pixel) As Pixel
    Dim result = BlendOne(x, y, src, dst)
    If m_stroke > 1 Then
      Dim target = Pge.GetDrawTarget()
      Dim lo = -((m_stroke - 1) \ 2), hi = m_stroke \ 2
      For dy = lo To hi
        For dx = lo To hi
          If dx = 0 AndAlso dy = 0 Then Continue For
          Dim nx = x + dx, ny = y + dy
          If nx < 0 OrElse ny < 0 OrElse nx >= target.Width OrElse ny >= target.Height Then Continue For
          target.SetPixel(nx, ny, BlendOne(nx, ny, src, target.GetPixel(nx, ny)))
        Next
      Next
    End If
    Return result
  End Function

  ''' <summary>POINT(x, y): the palette index of the screen pixel (0 for a color that is not in the palette).</summary>
  Public Shared Function POINT(x As Double, y As Double) As Double
    Dim px = CInt(Fix(TX(x))), py = CInt(Fix(TY(y)))
    Dim target = Pge.GetDrawTarget()
    If px < 0 OrElse py < 0 OrElse px >= target.Width OrElse py >= target.Height Then Return 0
    If Not m_trueColor AndAlso m_indexed AndAlso px < m_screenWidth AndAlso py * m_screenWidth + px < m_screenIndex.Length Then
      Dim v = m_screenIndex(py * m_screenWidth + px)
      If v >= 0 Then Return v
    End If
    If m_trueColor Then Return KeyOf(target.GetPixel(px, py))
    Dim i = IndexOfColor(target.GetPixel(px, py))
    Return If(i < 0, 0, i)
  End Function

  Private Shared Function BlendOne(x As Integer, y As Integer, src As Pixel, dst As Pixel) As Pixel
    If m_trueColor AndAlso m_alpha AndAlso src.A < 255 Then
      Dim a = CInt(src.A), ia = 255 - a
      Return New Pixel(CByte((src.R * a + dst.R * ia) \ 255), CByte((src.G * a + dst.G * ia) \ 255), CByte((src.B * a + dst.B * ia) \ 255))
    End If
    Dim inside = m_indexed AndAlso x >= 0 AndAlso y >= 0 AndAlso x < m_screenWidth AndAlso y * m_screenWidth + x < m_screenIndex.Length
    Dim si = IndexOfColor(src)
    If m_over = 0 Then
      If inside Then m_screenIndex(y * m_screenWidth + x) = CShort(si)
      Return src
    End If
    Dim di = If(inside, CInt(m_screenIndex(y * m_screenWidth + x)), -1)
    If di < 0 Then di = IndexOfColor(dst)
    If si >= 0 AndAlso di >= 0 Then
      Dim r = Combine(di, si, m_over) And 255
      If inside Then m_screenIndex(y * m_screenWidth + x) = CShort(r)
      Return Palette(r)
    End If
    If inside Then m_screenIndex(y * m_screenWidth + x) = -1
    If m_over = 11 Then Return If(CInt(dst.R) + dst.G + dst.B = 0, Palette(m_paper), Palette(m_ink))
    Return New Pixel(CByte(Combine(dst.R, src.R, m_over) And 255), CByte(Combine(dst.G, src.G, m_over) And 255), CByte(Combine(dst.B, src.B, m_over) And 255))
  End Function

  ''' <summary>Shows the entries the PALETTE statements changed on every pixel that has them.</summary>
  Private Shared Sub ShowPaletteChanges()
    If Not m_dirty Then Return
    m_dirty = False
    m_lookup = Nothing
    If Not m_indexed Then Return
    Dim target = m_screenSurface.Sprite
    Dim w = m_screenSurface.W
    Dim screenIdx = m_screenSurface.Idx
    For i = 0 To screenIdx.Length - 1
      Dim idx = screenIdx(i)
      If idx >= 0 AndAlso m_changed(idx) Then target.SetPixel(i Mod w, i \ w, Palette(idx))
    Next
    Array.Clear(m_changed)
  End Sub

  ''' <summary>Shows the palette changes made so far on what is already drawn, instead of at the end of the frame.</summary>
  Public Shared Sub REPAINT()
    ShowPaletteChanges()
  End Sub

  Private Shared Sub SetEntry(index As Integer, c As Pixel)
    Dim i = Wrap(index)
    If Palette(i) = c Then Return
    Palette(i) = c
    m_changed(i) = True
    m_dirty = True
    m_lookup = Nothing
  End Sub

  Private Shared Function Channel(v As Double) As Byte
    Return CByte(Math.Max(0, Math.Min(255, Math.Round(v, MidpointRounding.AwayFromZero))))
  End Function

  ''' <summary>PALETTE n, r, g, b: sets a palette entry (each part 0 to 255). On an indexed screen what is drawn in that entry changes at the end of the frame.</summary>
  Public Shared Sub PALETTESET(index As Integer, r As Double, g As Double, b As Double)
    SetEntry(index, New Pixel(Channel(r), Channel(g), Channel(b)))
  End Sub

  ''' <summary>PALETTE n, rgb: sets a palette entry from a 24 bit value (&amp;HRRGGBB).</summary>
  Public Shared Sub PALETTESET(index As Integer, rgb As Integer)
    SetEntry(index, New Pixel(CByte((rgb >> 16) And 255), CByte((rgb >> 8) And 255), CByte(rgb And 255)))
  End Sub

  ''' <summary>PALETTE HSV n, h, s, v: sets a palette entry from hue (degrees) and saturation and value (0 to 255).</summary>
  Public Shared Sub PALETTEHSV(index As Integer, h As Double, s As Double, v As Double)
    SetEntry(index, HsvToPixel(h, s, v))
  End Sub

  Private Shared Function HsvToPixel(h As Double, s As Double, v As Double) As Pixel
    h = ((h Mod 360) + 360) Mod 360
    Return Pixel.FromHsv(CSng(h), CSng(Math.Max(0, Math.Min(255, s)) / 255.0), CSng(Math.Max(0, Math.Min(255, v)) / 255.0))
  End Function

  ''' <summary>HSVTORGB(h, s, v): the 24 bit color for a hue (0 to 360) and a saturation and value (0 to 255), for INK in true color.</summary>
  Public Shared Function HSVTORGB(h As Double, s As Double, v As Double) As Integer
    Dim c = HsvToPixel(h, s, v)
    Return (CInt(c.R) << 16) Or (CInt(c.G) << 8) Or c.B
  End Function

  ''' <summary>POLAR(dx, dy): the angle of a point from the origin, in the current angle mode.</summary>
  Public Shared Function POLAR(dx As Double, dy As Double) As Double
    Return RadToAngle(Math.Atan2(dy, dx))
  End Function

  ''' <summary>POLARDIST(dx, dy): the distance of a point from the origin.</summary>
  Public Shared Function POLARDIST(dx As Double, dy As Double) As Double
    Return Math.Sqrt(dx * dx + dy * dy)
  End Function

  Private Shared m_textPaper As Boolean
  Private Shared m_textPaperColor As Pixel

  ''' <summary>The background for the next TEXT (SpecBAS's PAPER inside a TEXT statement); <see cref="TEXTPAPEROFF"/> ends it.</summary>
  Public Shared Sub TEXTPAPER(index As Long)
    m_textPaper = True
    m_textPaperColor = ColorOf(index)
  End Sub

  Public Shared Sub TEXTPAPEROFF()
    m_textPaper = False
  End Sub

  ''' <summary>TEXT MOVE x, y; s: text in the 8 by 8 font at a pixel position, in the ink (on a background if TEXTPAPER was given).</summary>
  Private Shared m_textInverse As Boolean

  ''' <summary>TEXT INVERSE n; ...: while it is on (n is not 0) the next TEXT is drawn the other way round, the paper color on a box of the ink color. TEXTINVERSE(False) after it puts things back.</summary>
  Public Shared Sub TEXTINVERSE(flag As Boolean)
    m_textInverse = flag
  End Sub

  Public Shared Sub TEXT(x As Double, y As Double, s As String)
    Dim px = CInt(Fix(TX(x))), py = CInt(Fix(TY(y)))
    If m_textInverse Then
      Pge.FillRect(px, py, 8 * s.Length, 8, DrawColor)
      Pge.DrawString(px, py, s, If(m_trueColor, FromRgb(m_paperRgb), Palette(m_paper)))
      Return
    End If
    If m_font IsNot m_fonts(0) Then TextInFont(px, py, s) : Return
    If m_textPaper Then Pge.FillRect(px, py, 8 * s.Length, 8, m_textPaperColor)
    Pge.DrawString(px, py, s, DrawColor)
  End Sub

  ''' <summary>ELLIPSE x, y, rx, ry [FILL]: an ellipse about a center, in the draw color (so STROKE, OVER and ALPHA apply).</summary>
  Public Shared Sub ELLIPSE(cx As Double, cy As Double, rx As Double, ry As Double, fill As Boolean)
    Dim x0 = TX(cx), y0 = TY(cy)
    Dim ia = CInt(Math.Round(Math.Abs(TW(rx)))), ib = CInt(Math.Round(Math.Abs(TH(ry))))
    Dim c = DrawColor
    Dim cxi = CInt(Math.Round(x0)), cyi = CInt(Math.Round(y0))
    If ia = 0 OrElse ib = 0 Then
      Pge.DrawLine(cxi - ia, cyi - ib, cxi + ia, cyi + ib, c)
      Return
    End If
    If fill Then
      For dy = -ib To ib
        Dim half = CInt(Math.Round(ia * Math.Sqrt(Math.Max(0.0, 1.0 - (dy / CDbl(ib)) ^ 2))))
        Pge.DrawLine(cxi - half, cyi + dy, cxi + half, cyi + dy, c)
      Next
      Return
    End If
    Dim lastX = cxi + ia, lastY = cyi
    Dim steps = Math.Max(24, CInt(2 * Math.PI * Math.Max(ia, ib)))
    For i = 1 To steps
      Dim t = 2 * Math.PI * i / steps
      Dim px = cxi + CInt(Math.Round(ia * Math.Cos(t))), py = cyi + CInt(Math.Round(ib * Math.Sin(t)))
      Pge.DrawLine(lastX, lastY, px, py, c)
      lastX = px : lastY = py
    Next
  End Sub

  ''' <summary>PALETTE SHL n, first TO last: moves the entries n places toward the start, the first ones coming round to the end of the range.</summary>
  Public Shared Sub PALETTESHL(count As Integer, first As Integer, last As Integer)
    ShiftPalette(-count, first, last)
  End Sub

  ''' <summary>PALETTE SHR n, first TO last: moves the entries n places toward the end, the last ones coming round to the start of the range.</summary>
  Public Shared Sub PALETTESHR(count As Integer, first As Integer, last As Integer)
    ShiftPalette(count, first, last)
  End Sub

  ''' <summary>RAINBOW first TO last: the entries between the two become a gradient from the color at first to the color at last.</summary>
  Public Shared Sub PALETTERAINBOW(first As Integer, last As Integer)
    Dim lo = Math.Max(0, Math.Min(255, first)), hi = Math.Max(0, Math.Min(255, last))
    If hi < lo Then Dim t = lo : lo = hi : hi = t
    If hi = lo Then Return
    Dim a = Palette(lo), b = Palette(hi)
    For i = lo To hi - 1
      Dim f = (i - lo) / CDbl(hi - lo)
      SetEntry(i, New Pixel(Channel(CInt(a.R) + (CInt(b.R) - CInt(a.R)) * f), Channel(CInt(a.G) + (CInt(b.G) - CInt(a.G)) * f), Channel(CInt(a.B) + (CInt(b.B) - CInt(a.B)) * f)))
    Next
  End Sub

  ''' <summary>
  ''' PARTICLE a() [FRICTION f] [GRAVITY heading, strength]: moves every row of the array one step. A row is x, y, colour, radius, mass, dx, dy
  ''' (columns <paramref name="first"/> to <paramref name="first"/> + 6; further columns are left alone). A particle with mass 0 only moves; any other
  ''' one is pulled by gravity (or, with no gravity, slowed by <paramref name="friction"/>), and a particle with a positive mass bounces off
  ''' the others it touches, sharing the push by mass (a mass of 0 behaves as an immovable one), the bounce keeping <paramref name="friction"/> of its speed
  ''' when there is gravity. The heading is in the current angle mode, 0 pointing right and 90 down the screen. This follows the SpecBAS source.
  ''' </summary>
  Public Shared Sub PARTICLE(a As Double(,), first As Integer, friction As Double, heading As Double, strength As Double)
    If a Is Nothing OrElse a.GetLength(1) - first < 7 Then Return
    Dim refrict = If(strength = 0, 1.0, friction)
    Dim h = AngleToRad(heading)
    Dim gx = strength * Math.Cos(h), gy = strength * Math.Sin(h)
    Dim x = first, y = first + 1, r = first + 3, m = first + 4, dx = first + 5, dy = first + 6
    Dim last = a.GetUpperBound(0)
    For p = first To last
      Dim cm = a(p, m)
      a(p, x) += a(p, dx)
      a(p, y) += a(p, dy)
      If cm <> 0 Then
        If strength = 0 Then
          a(p, dx) *= friction
          a(p, dy) *= friction
        Else
          a(p, dx) += gx
          a(p, dy) += gy
        End If
      End If
      If cm <= 0 Then Continue For
      For q = first To last
        If q = p Then Continue For
        Dim cd = a(p, r) + a(q, r)
        Dim xd = a(q, x) - a(p, x), yd = a(q, y) - a(p, y)
        Dim ad = Math.Sqrt(xd * xd + yd * yd)
        If ad > cd Then Continue For
        Dim qm = a(q, m)
        Dim nm = If(qm = 0, 1.0E+300, qm)
        Dim ang = Math.Atan2(yd, xd)
        Dim nx = Math.Cos(ang), ny = Math.Sin(ang)
        Dim md1 = (cd - ad) * (nm / (cm + nm)), md2 = (cd - ad) * (cm / (cm + nm))
        a(p, x) += md1 * Math.Cos(ang + Math.PI)
        a(p, y) += md1 * Math.Sin(ang + Math.PI)
        If qm > 0 Then
          a(q, x) += md2 * nx
          a(q, y) += md2 * ny
        End If
        Dim a1 = a(p, dx) * nx + a(p, dy) * ny
        Dim a2 = a(q, dx) * nx + a(q, dy) * ny
        Dim op = (2 * (a1 - a2)) / (cm + nm)
        a(p, dx) -= op * nm * nx * refrict
        a(p, dy) -= op * nm * ny * refrict
        If qm > 0 Then
          a(q, dx) += op * cm * nx * refrict
          a(q, dy) += op * cm * ny * refrict
        End If
      Next
    Next
  End Sub

  ''' <summary>
  ''' TRANSFORM2D src() TO dst() [SCALE s] [ROTATE a] [MOVE x, y]: the first two columns of every row are scaled, rotated about the origin (in the
  ''' current angle mode) and moved, in that order; any other columns are copied. <paramref name="dst"/> is made the size of the source.
  ''' </summary>
  Public Shared Sub TRANSFORM2D(src As Double(,), ByRef dst As Double(,), first As Integer, ParamArray ops As (Kind As String, A As Double, B As Double, C As Double)())
    Dim rows = src.GetLength(0), cols = src.GetLength(1)
    Dim result(rows - 1, cols - 1) As Double
    Dim sc = 1.0, ang = 0.0, mx = 0.0, my = 0.0
    For Each op In ops
      Select Case op.Kind
        Case "SCALE" : sc = op.A
        Case "ROTATE" : ang = AngleToRad(op.A)
        Case "MOVE" : mx = op.A : my = op.B
      End Select
    Next
    Dim ca = Math.Cos(ang), sa = Math.Sin(ang)
    For i = 0 To rows - 1
      For j = 0 To cols - 1
        result(i, j) = src(i, j)
      Next
      If i < first Then Continue For
      Dim x = src(i, first) * sc, y = src(i, first + 1) * sc
      result(i, first) = x * ca - y * sa + mx
      result(i, first + 1) = x * sa + y * ca + my
    Next
    dst = result
  End Sub

  ''' <summary>RGB(n): the 24 bit value (&amp;HRRGGBB) of a palette entry, for PALETTE n, rgb.</summary>
  Public Shared Function RGBOF(index As Double) As Double
    Dim c = Palette(Wrap(CInt(index)))
    Return CDbl((CInt(c.R) << 16) Or (CInt(c.G) << 8) Or c.B)
  End Function

  ''' <summary>RAINBOW HSV first TO last: like RAINBOW, but the gradient runs through hue, saturation and value instead of red, green and blue.</summary>
  Public Shared Sub PALETTERAINBOWHSV(first As Integer, last As Integer)
    Dim lo = Math.Max(0, Math.Min(255, first)), hi = Math.Max(0, Math.Min(255, last))
    If hi < lo Then Dim t = lo : lo = hi : hi = t
    If hi = lo Then Return
    Dim a = ToHsv(Palette(lo)), b = ToHsv(Palette(hi))
    For i = lo To hi - 1
      Dim f = (i - lo) / CDbl(hi - lo)
      SetEntry(i, HsvToPixel(a.H + (b.H - a.H) * f, a.S + (b.S - a.S) * f, a.V + (b.V - a.V) * f))
    Next
  End Sub

  Private Shared Function ToHsv(p As Pixel) As (H As Double, S As Double, V As Double)
    Dim r = p.R / 255.0, g = p.G / 255.0, b = p.B / 255.0
    Dim mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b))
    Dim d = mx - mn
    Dim h As Double
    If d > 0 Then
      If mx = r Then
        h = 60 * ((((g - b) / d) Mod 6 + 6) Mod 6)
      ElseIf mx = g Then
        h = 60 * ((b - r) / d + 2)
      Else
        h = 60 * ((r - g) / d + 4)
      End If
    End If
    Return (h, If(mx = 0, 0, d / mx) * 255, mx * 255)
  End Function

  ''' <summary>PALETTE DEFAULT: the 256 colors the palette started with.</summary>
  Public Shared Sub PALETTEDEFAULT()
    For i = 0 To 255
      SetEntry(i, m_defaultPalette(i))
    Next
  End Sub

  Private Shared Sub ShiftPalette(amount As Integer, first As Integer, last As Integer)
    Dim lo = Wrap(first), hi = Wrap(last)
    Dim n = If(hi >= lo, hi - lo + 1, 256 - lo + hi + 1)
    Dim old(n - 1) As Pixel
    For i = 0 To n - 1 : old(i) = Palette((lo + i) And 255) : Next
    amount = ((amount Mod n) + n) Mod n
    For i = 0 To n - 1
      SetEntry((lo + ((i + amount) Mod n)) And 255, old(i))
    Next
  End Sub

  ''' <summary>One OVER step on one value: d is what is there and s what is being drawn.</summary>
  Private Shared Function Combine(d As Integer, s As Integer, mode As Integer) As Integer
    Select Case mode
      Case 1 : Return d Xor s
      Case 2 : Return (d + s) And 255
      Case 3 : Return (d - s) And 255
      Case 4 : Return d And s
      Case 5 : Return d Or s
      Case 6 : Return (Not d) And 255
      Case 7 : Return (d + s) >> 1
      Case 8 : Return Math.Max(d, s)
      Case 9 : Return Math.Min(d, s)
      Case 10 : Return (d * s) And 255
      Case 11 : Return If(d = 0, m_paper, m_ink) And 255
      Case 12 : Return Math.Min(d + s, 255)
      Case 13 : Return Math.Max(d - s, 0)
    End Select
    Return s
  End Function

  ''' <summary>The current paper as a color.</summary>
  Public Shared ReadOnly Property PaperColor As Pixel
    Get
      If Not m_trueColor Then m_hint = m_paper
      Return If(m_trueColor, FromRgb(m_paperRgb), Palette(m_paper))
    End Get
  End Property

  ''' <summary>The current ink as a palette index.</summary>
  Public Shared ReadOnly Property InkIndex As Integer
    Get
      Return If(m_trueColor, m_inkRgb, m_ink)
    End Get
  End Property

  ''' <summary>ORIGIN OFF: pixel coordinates again.</summary>
  Public Shared Sub ORIGIN()
    m_orgX = 0 : m_orgY = 0 : m_scaleX = 1 : m_scaleY = 1 : m_flip = False
  End Sub

  ''' <summary>ORIGIN x, y: the point (x, y) is the top left of the screen.</summary>
  Public Shared Sub ORIGIN(x As Double, y As Double)
    m_orgX = x : m_orgY = y : m_scaleX = 1 : m_scaleY = 1 : m_flip = False
  End Sub

  ''' <summary>ORIGIN x1, y1 TO x2, y2 [FLIP]: the screen shows that rectangle of the plane; with <paramref name="flip"/> y grows upward.</summary>
  Public Shared Sub ORIGIN(x1 As Double, y1 As Double, x2 As Double, y2 As Double, Optional flip As Boolean = False)
    m_orgX = x1 : m_orgY = y1
    m_scaleX = (x2 - x1) / CurW() : m_scaleY = (y2 - y1) / CurH()
    If m_scaleX = 0 Then m_scaleX = 1
    If m_scaleY = 0 Then m_scaleY = 1
    m_flip = flip
  End Sub

  ''' <summary>LOGW: the width of the screen in the program's coordinates (the screen width unless ORIGIN gives it another scale).</summary>
  Public Shared Function LOGW() As Double
    Return Math.Abs(CurW() * m_scaleX)
  End Function

  ''' <summary>LOGH: the height of the screen in the program's coordinates.</summary>
  Public Shared Function LOGH() As Double
    Return Math.Abs(CurH() * m_scaleY)
  End Function

  ''' <summary>A position in the program's coordinates as a screen x.</summary>
  Public Shared Function TX(x As Double) As Double
    Return (x - m_orgX) / m_scaleX
  End Function

  ''' <summary>A position in the program's coordinates as a screen y.</summary>
  Public Shared Function TY(y As Double) As Double
    Dim v = (y - m_orgY) / m_scaleY
    Return If(m_flip, CurH() - 1 - v, v)
  End Function

  ''' <summary>A length across the screen (a radius, say) in the program's coordinates as pixels.</summary>
  Public Shared Function TW(w As Double) As Double
    Return w / m_scaleX
  End Function

  ''' <summary>A length down the screen in the program's coordinates as pixels.</summary>
  Public Shared Function TH(h As Double) As Double
    Return h / m_scaleY
  End Function

  ''' <summary>MOVE TO x, y: the pen goes there without drawing.</summary>
  Public Shared Sub MOVETO(x As Double, y As Double)
    m_penX = TX(x) : m_penY = TY(y)
  End Sub

  ''' <summary>MOVE dx, dy: the pen moves by that much without drawing.</summary>
  Public Shared Sub MOVE(dx As Double, dy As Double)
    m_penX += dx / m_scaleX
    m_penY += If(m_flip, -dy, dy) / m_scaleY
  End Sub

  ''' <summary>MOVE d: the pen moves d along the heading without drawing.</summary>
  Public Shared Sub MOVE(distance As Double)
    Dim dx As Double, dy As Double
    TurtleStep(distance, dx, dy)
    m_penX += dx : m_penY += dy
  End Sub

  ''' <summary>ROTATE a: the turtle turns by a, in the current angle mode.</summary>
  Public Shared Sub ROTATE(angle As Double)
    m_heading += angle
  End Sub

  ''' <summary>ROTATE TO a: sets the heading.</summary>
  Public Shared Sub ROTATETO(angle As Double)
    m_heading = angle
  End Sub

  Private Shared Sub TurtleStep(distance As Double, ByRef dx As Double, ByRef dy As Double)
    Dim a = AngleToRad(m_heading)
    dx = distance * Math.Cos(a) / m_scaleX
    dy = distance * Math.Sin(a) / m_scaleY
    If m_flip Then dy = -dy
  End Sub

  ''' <summary>DRAW dx, dy: a line from the pen, relative to it.</summary>
  Public Shared Sub DRAW(dx As Double, dy As Double)
    LineRel(dx / m_scaleX, If(m_flip, -dy, dy) / m_scaleY)
  End Sub

  ''' <summary>DRAW d: a line d long along the heading.</summary>
  Public Shared Sub DRAW(distance As Double)
    Dim dx As Double, dy As Double
    TurtleStep(distance, dx, dy)
    LineRel(dx, dy)
  End Sub

  ''' <summary>DRAW dx, dy, angle: an arc from the pen to the point dx, dy away through that angle (as ZX Spectrum BASIC does).</summary>
  Public Shared Sub DRAW(dx As Double, dy As Double, angle As Double)
    ArcRel(dx / m_scaleX, If(m_flip, -dy, dy) / m_scaleY, If(m_flip, -angle, angle))
  End Sub

  ''' <summary>DRAW x1, y1 TO x2, y2: a line between two points; the pen ends at the second.</summary>
  Public Shared Sub DRAW(x1 As Double, y1 As Double, x2 As Double, y2 As Double)
    m_penX = TX(x1) : m_penY = TY(y1)
    DRAWTO(x2, y2)
  End Sub

  ''' <summary>RECTANGLE TO x, y [FILL]: a rectangle with one corner at the pen and the other at the point; the pen ends at the point.</summary>
  Public Shared Sub RECTTOPEN(x As Double, y As Double, fill As Boolean)
    Dim nx = CInt(Math.Round(TX(x))), ny = CInt(Math.Round(TY(y)))
    Dim px = CInt(Math.Round(m_penX)), py = CInt(Math.Round(m_penY))
    Dim rx = Math.Min(px, nx), ry = Math.Min(py, ny), rw = Math.Abs(nx - px) + 1, rh = Math.Abs(ny - py) + 1
    If fill Then Pge.FillRect(rx, ry, rw, rh, DrawColor) Else Pge.DrawRect(rx, ry, rw - 1, rh - 1, DrawColor)
    m_penX = nx : m_penY = ny
  End Sub

  ''' <summary>DRAW TO x, y: a line from the pen to a point.</summary>
  Public Shared Sub DRAWTO(x As Double, y As Double)
    Dim nx = TX(x), ny = TY(y)
    Pge.DrawLine(m_penX, m_penY, nx, ny, DrawColor)
    m_penX = nx : m_penY = ny
  End Sub

  ''' <summary>CURVE x1,y1 TO x2,y2 TO x3,y3 [,steps]: a quadratic Bezier curve from the first point to the last, bent towards the middle point. With only two points (CURVE x2,y2 TO x3,y3 [,steps]) it starts at the pen. The pen ends at the last point. Without a step count it picks one from the length of the curve. Give 4 or 5 numbers (from the pen) or 6 or 7.</summary>
  Public Shared Sub CURVE(ParamArray p() As Double)
    Dim x0, y0, x1, y1, x2, y2 As Double
    Dim n = 0
    Select Case p.Length
      Case 4, 5
        x0 = m_penX : y0 = m_penY
        x1 = TX(p(0)) : y1 = TY(p(1)) : x2 = TX(p(2)) : y2 = TY(p(3))
        If p.Length = 5 Then n = CInt(p(4))
      Case Is >= 6
        x0 = TX(p(0)) : y0 = TY(p(1)) : x1 = TX(p(2)) : y1 = TY(p(3)) : x2 = TX(p(4)) : y2 = TY(p(5))
        If p.Length >= 7 Then n = CInt(p(6))
      Case Else
        Return
    End Select
    If n <= 0 Then n = Math.Max(8, CInt((Math.Abs(x1 - x0) + Math.Abs(y1 - y0) + Math.Abs(x2 - x1) + Math.Abs(y2 - y1)) / 3))
    n = Math.Min(n, 2000)
    Dim c = DrawColor
    Dim lx = x0, ly = y0
    For i = 1 To n
      Dim t = i / CDbl(n), u = 1 - t
      Dim bx = u * u * x0 + 2 * u * t * x1 + t * t * x2
      Dim by = u * u * y0 + 2 * u * t * y1 + t * t * y2
      Pge.DrawLine(CInt(Math.Round(lx)), CInt(Math.Round(ly)), CInt(Math.Round(bx)), CInt(Math.Round(by)), c)
      lx = bx : ly = by
    Next
    m_penX = x2 : m_penY = y2
  End Sub

  ''' <summary>DRAW TO x, y, angle: an arc from the pen to a point.</summary>
  Public Shared Sub DRAWTO(x As Double, y As Double, angle As Double)
    ArcRel(TX(x) - m_penX, TY(y) - m_penY, If(m_flip, -angle, angle))
  End Sub

  Private Shared Sub LineRel(dx As Double, dy As Double)
    Dim nx = m_penX + dx, ny = m_penY + dy
    Pge.DrawLine(m_penX, m_penY, nx, ny, DrawColor)
    m_penX = nx : m_penY = ny
  End Sub

  Private Shared Sub ArcRel(dx As Double, dy As Double, angle As Double)
    Dim th = AngleToRad(angle)
    Dim l = Math.Sqrt(dx * dx + dy * dy)
    If Math.Abs(th) < 0.000001 OrElse l < 0.5 Then LineRel(dx, dy) : Return
    th = Math.Max(-2 * Math.PI, Math.Min(2 * Math.PI, th))
    Dim rho = l / (2 * Math.Sin(th / 2))
    Dim ux = dx / l, uy = dy / l
    Dim lx = uy, ly = -ux ' to the left of the direction of travel (y is down)
    Dim arcLen = Math.Abs(rho * th) / 2
    Dim n = If(Double.IsFinite(arcLen), Math.Max(6, CInt(Math.Min(arcLen, 400.0))), 6)
    Dim x0 = m_penX, y0 = m_penY
    Dim px = x0, py = y0
    For k = 1 To n
      Dim phi = -th / 2 + th * k / n
      Dim xl = l / 2 + rho * Math.Sin(phi)
      Dim yl = rho * (Math.Cos(phi) - Math.Cos(th / 2))
      Dim qx = x0 + ux * xl + lx * yl, qy = y0 + uy * xl + ly * yl
      Pge.DrawLine(px, py, qx, qy, DrawColor)
      px = qx : py = qy
    Next
    m_penX = x0 + dx : m_penY = y0 + dy
  End Sub

  ''' <summary>The pen's x in the program's coordinates.</summary>
  Public Shared Function DRPOSX() As Double
    Return m_penX * m_scaleX + m_orgX
  End Function

  ''' <summary>The pen's y in the program's coordinates.</summary>
  Public Shared Function DRPOSY() As Double
    Dim v = If(m_flip, CurH() - 1 - m_penY, m_penY)
    Return v * m_scaleY + m_orgY
  End Function

  ''' <summary>
  ''' POLYGON: a closed shape through the points, in the current ink, through the coordinate window (ORIGIN).
  ''' With fill, the inside is filled by the even-odd rule, so a concave or self-crossing shape comes out as SpecBAS draws it.
  ''' </summary>
  Public Shared Sub POLYGON(points As (X As Double, Y As Double)(), Optional fill As Boolean = False, Optional open As Boolean = False)
    If points Is Nothing OrElse points.Length < 2 Then Return
    Dim px(points.Length - 1) As Double, py(points.Length - 1) As Double
    For i = 0 To points.Length - 1
      px(i) = TX(points(i).X) : py(i) = TY(points(i).Y)
    Next
    If fill AndAlso Not open Then ScanFill(px, py)
    Dim c = DrawColor
    For i = 0 To If(open, px.Length - 2, px.Length - 1)
      Dim j = (i + 1) Mod px.Length
      Pge.DrawLine(px(i), py(i), px(j), py(j), c)
    Next
  End Sub

  ''' <summary>
  ''' POLYGON a(): the shape whose corners are the rows of an array, x in column first and y in the next one,
  ''' from row first down to the array's last row (SpecBAS arrays count from 1 unless the program says BASE 0).
  ''' </summary>
  Public Shared Sub POLYGON(points As Double(,), fill As Boolean, first As Integer, Optional open As Boolean = False)
    Dim rows = points.GetLength(0) - first
    If rows < 2 Then Return
    Dim pts(rows - 1) As (X As Double, Y As Double)
    For i = 0 To rows - 1
      pts(i) = (points(first + i, first), points(first + i, first + 1))
    Next
    POLYGON(pts, fill, open)
  End Sub

  ''' <summary>MANDEL(x, y, max): how many steps of z = z * z + c (c being x, y) it takes z to get further than 2 from the origin, or 0 if it has not by max steps (the point is in the Mandelbrot set).</summary>
  Public Shared Function MANDEL(x As Double, y As Double, max As Double) As Double
    Dim zr = 0.0, zi = 0.0
    Dim limit = CInt(Math.Max(0, Math.Min(max, 100000000)))
    For i = 1 To limit
      Dim t = zr * zr - zi * zi + x
      zi = 2 * zr * zi + y
      zr = t
      If zr * zr + zi * zi > 4 Then Return i
    Next
    Return 0
  End Function

  ''' <summary>CLEAR a(), value: sets every element of the array to the value (0 when none is given).</summary>
  Public Shared Sub FILLARRAY(a As Double(), value As Double)
    If a IsNot Nothing Then Array.Fill(a, value)
  End Sub

  Public Shared Sub FILLARRAY(a As Double(,), value As Double)
    If a Is Nothing Then Return
    For i = 0 To a.GetUpperBound(0)
      For j = 0 To a.GetUpperBound(1)
        a(i, j) = value
      Next
    Next
  End Sub

  ''' <summary>GETOPT "name": the current value of a SpecBAS system option: CPAPER (the paper), CINK (the ink), DRPOSX and DRPOSY (where the pen is); 0 for any other.</summary>
  Private Shared ReadOnly m_byteBanks As New Dictionary(Of Integer, Byte())
  Private Shared m_nextByteBank As Integer = 1

  ''' <summary>BANK NEW id, size: a block of bytes that starts as zeros; returns its number.</summary>
  Public Shared Function BANKNEW(size As Double) As Double
    Dim id = m_nextByteBank
    m_nextByteBank += 1
    m_byteBanks(id) = New Byte(Math.Max(0, CInt(size)) - 1) {}
    Return id
  End Function

  Private Shared m_pickBank As Double = 0
  Private Shared m_pickDone As Boolean

  ''' <summary>LOAD "" BANK NEW id: SpecBAS asks for a file; here the file is the first command line argument, or the first file dropped on the window (the prompt is shown until then).</summary>
  Public Shared Sub BANKPICKOPEN(prompt As String)
    m_pickDone = False : m_pickBank = 0
    Dim args = Environment.GetCommandLineArgs()
    If args.Length > 1 AndAlso IO.File.Exists(args(1)) Then
      BankFromFile(args(1))
    ElseIf Pge IsNot Nothing Then
      Pge.DrawString(8, 8, prompt, Presets.White)
    End If
  End Sub

  ''' <summary>True once the file for <see cref="BANKPICKOPEN"/> has arrived.</summary>
  Public Shared Function BANKPICKDONE() As Boolean
    If m_pickDone Then Return True
    If Pge IsNot Nothing Then
      For Each f In Pge.GetDroppedFiles()
        If IO.File.Exists(f) Then BankFromFile(f) : Exit For
      Next
    End If
    Return m_pickDone
  End Function

  ''' <summary>The bank made from the file (see <see cref="BANKPICKOPEN"/>).</summary>
  Public Shared Function BANKPICKRESULT() As Double
    Return m_pickBank
  End Function

  Private Shared Sub BankFromFile(path As String)
    Dim data = IO.File.ReadAllBytes(path)
    Dim id = CInt(BANKNEW(data.Length))
    m_byteBanks(id) = data
    m_pickBank = id : m_pickDone = True
  End Sub

  ''' <summary>BANKLEN(bank): the number of bytes in a bank.</summary>
  Public Shared Function BANKLENGTH(bank As Double) As Double
    Dim b As Byte() = Nothing
    If m_byteBanks.TryGetValue(CInt(bank), b) Then Return b.Length
    Return 0
  End Function

  ''' <summary>PEEK(bank, address): the byte there (0 outside the bank).</summary>
  Public Shared Function BANKPEEK(bank As Double, address As Double) As Double
    Dim b As Byte() = Nothing
    Dim a = CInt(Math.Floor(address))
    If m_byteBanks.TryGetValue(CInt(bank), b) AndAlso a >= 0 AndAlso a < b.Length Then Return b(a)
    Return 0
  End Function

  ''' <summary>POKE bank, address, value: stores a byte (the value wraps into 0 to 255; outside the bank nothing happens).</summary>
  Public Shared Sub BANKPOKE(bank As Double, address As Double, value As Double)
    Dim b As Byte() = Nothing
    Dim a = CInt(Math.Floor(address))
    If m_byteBanks.TryGetValue(CInt(bank), b) AndAlso a >= 0 AndAlso a < b.Length Then b(a) = CByte(CLng(Math.Floor(value)) And 255)
  End Sub

  ''' <summary>DIM a$(SPLIT text, sep, ...): the pieces of the text between any of the separators (pieces with nothing in them are left out); with <paramref name="base"/> 1 the first slot is left empty.</summary>
  Public Shared Function SPLITTEXT(text As String, base As Integer, ParamArray seps() As String) As String()
    Dim parts As New List(Of String)
    If base = 1 Then parts.Add("")
    Dim cur As New System.Text.StringBuilder
    Dim i = 0
    Do While i <= text.Length
      Dim hit = ""
      If i < text.Length Then
        For Each sp In seps
          If sp.Length > 0 AndAlso String.CompareOrdinal(text, i, sp, 0, sp.Length) = 0 AndAlso sp.Length > hit.Length Then hit = sp
        Next
      End If
      If i = text.Length OrElse hit.Length > 0 Then
        If cur.Length > 0 Then parts.Add(cur.ToString()) : cur.Clear()
        i += Math.Max(1, hit.Length)
      Else
        cur.Append(text(i)) : i += 1
      End If
    Loop
    Return parts.ToArray()
  End Function

  Public Shared Function GETOPT(name As String) As Double
    Select Case If(name, "").ToUpperInvariant()
      Case "CPAPER" : Return If(m_trueColor, m_paperRgb, m_paper)
      Case "CINK" : Return If(m_trueColor, m_inkRgb, m_ink)
      Case "DRPOSX" : Return m_penX
      Case "DRPOSY" : Return m_penY
      Case Else : Return 0
    End Select
  End Function

  ''' <summary>Fills a polygon (in pixels) with the current ink, a row at a time: the crossings of each pixel row with the edges, in pairs.</summary>
  Private Shared Sub ScanFill(px As Double(), py As Double())
    Dim n = px.Length
    Dim top = Double.MaxValue, bottom = Double.MinValue
    For i = 0 To n - 1
      top = Math.Min(top, py(i)) : bottom = Math.Max(bottom, py(i))
    Next
    Dim c = DrawColor
    Dim y0 = Math.Max(0, CInt(Math.Ceiling(top - 0.5)))
    Dim y1 = Math.Min(CurH() - 1, CInt(Math.Floor(bottom - 0.5)))
    Dim xs As New List(Of Double)
    For y = y0 To y1
      Dim sy = y + 0.5
      xs.Clear()
      For i = 0 To n - 1
        Dim j = (i + 1) Mod n
        Dim ya = py(i), yb = py(j)
        If (ya <= sy AndAlso yb > sy) OrElse (yb <= sy AndAlso ya > sy) Then
          xs.Add(px(i) + (sy - ya) / (yb - ya) * (px(j) - px(i)))
        End If
      Next
      xs.Sort()
      For k = 0 To xs.Count - 2 Step 2
        Dim xa = CInt(Math.Ceiling(xs(k) - 0.5)), xb = CInt(Math.Floor(xs(k + 1) - 0.5))
        If xb >= xa Then Pge.DrawLine(xa, y, xb, y, c)
      Next
    Next
  End Sub

  ''' <summary>PLOT x, y: a point in the current ink; it becomes the pen's position.</summary>
  Public Shared Sub PLOT(x As Double, y As Double)
    m_penX = TX(x) : m_penY = TY(y)
    Pge.Draw(m_penX, m_penY, DrawColor)
  End Sub

  ''' <summary>PLOT INK ink; x, y: a point in another ink.</summary>
  Public Shared Sub PLOT(ink As Double, x As Double, y As Double)
    m_penX = TX(x) : m_penY = TY(y)
    Pge.Draw(m_penX, m_penY, ColorOf(CLng(Fix(ink))))
  End Sub

  ''' <summary>The distance of the viewer used by PROJECT3D.</summary>
  Public Shared FDIST As Double = 300

  ''' <summary>
  ''' TRANSFORM3D src() TO dst() MOVE .. ROTATE .. SCALE ..: the rows of an array (x, y, z, ...) moved, rotated or scaled, in the order given.
  ''' <paramref name="first"/> is the lowest index of the arrays (1 for SpecBAS's normal arrays, 0 after BASE 0); the result has the shape of the source.
  ''' Each operation is "MOVE", "ROTATE" or "SCALE" with three values, the angles in the current angle mode.
  ''' </summary>
  Public Shared Sub TRANSFORM3D(src As Double(,), ByRef dst As Double(,), first As Integer, ParamArray ops As (Kind As String, A As Double, B As Double, C As Double)())
    Dim rows = src.GetLength(0), cols = src.GetLength(1)
    If dst Is Nothing OrElse Not Object.ReferenceEquals(dst, src) AndAlso (dst.GetLength(0) <> rows OrElse dst.GetLength(1) <> cols) Then dst = New Double(rows - 1, cols - 1) {}
    If Not Object.ReferenceEquals(dst, src) Then Array.Copy(src, dst, src.Length)
    For Each op In ops
      Select Case op.Kind
        Case "ROTATE"
          Dim rx = AngleToRad(op.A), ry = AngleToRad(op.B), rz = AngleToRad(op.C)
          Dim xc = Math.Cos(rx), yc = Math.Cos(ry), zc = Math.Cos(rz), xs = Math.Sin(rx), ys = Math.Sin(ry), zs = Math.Sin(rz)
          For i = first To rows - 1
            Dim px = dst(i, first), py = dst(i, first + 1), pz = dst(i, first + 2)
            Dim y1 = py * xc + pz * xs, z1 = pz * xc - py * xs
            Dim x2 = px * yc - z1 * ys, z2 = px * ys + z1 * yc
            dst(i, first) = x2 * zc - y1 * zs : dst(i, first + 1) = x2 * zs + y1 * zc : dst(i, first + 2) = z2
          Next
        Case "SCALE"
          For i = first To rows - 1 : dst(i, first) *= op.A : dst(i, first + 1) *= op.B : dst(i, first + 2) *= op.C : Next
        Case "MOVE"
          For i = first To rows - 1 : dst(i, first) += op.A : dst(i, first + 1) += op.B : dst(i, first + 2) += op.C : Next
      End Select
    Next
  End Sub

  ''' <summary>
  ''' PROJECT3D src() TO dst() [MOVE ..] [ROTATE ..] [SCALE ..]: the rows of an array (x, y, z, ...) scaled, then moved, then rotated, then put in
  ''' perspective on the screen (FDIST is the distance of the viewer) as rows of (x, y, ...); points behind the viewer are left out.
  ''' </summary>
  Public Shared Sub PROJECT3D(src As Double(,), ByRef dst As Double(,), first As Integer, ParamArray ops As (Kind As String, A As Double, B As Double, C As Double)())
    Dim rows = src.GetLength(0), cols = src.GetLength(1)
    Dim w = cols - first
    Dim outCols = If(w > 3, w - 1, 2)
    Dim hasS = False, hasM = False, hasR = False
    Dim sc, mv, rt As (Kind As String, A As Double, B As Double, C As Double)
    For Each op In ops
      Select Case op.Kind
        Case "SCALE" : sc = op : hasS = True
        Case "MOVE" : mv = op : hasM = True
        Case "ROTATE" : rt = op : hasR = True
      End Select
    Next
    Dim rx = 0.0, ry = 0.0, rz = 0.0
    If hasR Then rx = AngleToRad(rt.A) : ry = AngleToRad(rt.B) : rz = AngleToRad(rt.C)
    Dim xc = Math.Cos(rx), yc = Math.Cos(ry), zc = Math.Cos(rz), xs = Math.Sin(rx), ys = Math.Sin(ry), zs = Math.Sin(rz)
    Dim sw = CDbl(CurW()), sh = CDbl(CurH())
    Dim result(rows - first - 1, outCols - 1) As Double
    Dim kept = 0
    For i = first To rows - 1
      Dim px = src(i, first), py = src(i, first + 1), pz = src(i, first + 2)
      If hasS Then px *= sc.A : py *= sc.B : pz *= sc.C
      If hasM Then px += mv.A : py += mv.B : pz += mv.C
      Dim x3 = px, y3 = py, z2 = pz
      If hasR Then
        Dim y1 = py * xc + pz * xs, z1 = pz * xc - py * xs
        Dim x2 = px * yc - z1 * ys
        z2 = px * ys + z1 * yc
        x3 = x2 * zc - y1 * zs : y3 = x2 * zs + y1 * zc
      End If
      If z2 > -FDIST Then
        Dim f = FDIST / (z2 + FDIST)
        result(kept, 0) = x3 * f + sw / 2
        result(kept, 1) = sh - (y3 * f + sh / 2)
        For k = 2 To outCols - 1 : result(kept, k) = src(i, first + k + 1) : Next
        kept += 1
      End If
    Next
    dst = New Double(kept - 1 + first, outCols - 1 + first) {}
    For r = 0 To kept - 1
      For c = 0 To outCols - 1 : dst(r + first, c + first) = result(r, c) : Next
    Next
  End Sub

  ''' <summary>PLOT a(): a point for each row (x, y[, ink]) of an array whose lowest index is <paramref name="first"/>.</summary>
  Public Shared Sub PLOT(a(,) As Double, first As Integer)
    If a Is Nothing Then Return
    Dim hasInk = a.GetLength(1) - first > 2
    For i = first To a.GetUpperBound(0)
      Dim x = TX(a(i, first)), y = TY(a(i, first + 1))
      If Double.IsNaN(x) OrElse Double.IsNaN(y) OrElse Math.Abs(x) > 1000000000.0 OrElse Math.Abs(y) > 1000000000.0 Then Continue For
      Dim pc = If(hasInk, ColorOf(CLng(Fix(a(i, first + 2)))), DrawColor)
      If a.GetLength(1) - first > 3 AndAlso a(i, first + 3) >= 1 Then
        Pge.FillCircle(New Vi2d(CInt(Math.Round(x)), CInt(Math.Round(y))), CInt(Math.Round(a(i, first + 3))), pc) ' column 4 is a radius
      Else
        Pge.Draw(x, y, pc)
      End If
      m_penX = x : m_penY = y
    Next
  End Sub

  Public Shared Sub PLOT(a(,) As Double)
    PLOT(a, 1)
  End Sub

  Public Shared Sub MAT(target(,) As Integer, source(,) As Integer)
    For a = 0 To UBound(target, 1)
      For b = 0 To UBound(target, 2)
        target(a, b) = source(a, b)
      Next
    Next
  End Sub

  Public Shared Sub MAT(target(,) As Long, source(,) As Long)
    For a = 0 To UBound(target, 1)
      For b = 0 To UBound(target, 2)
        target(a, b) = source(a, b)
      Next
    Next
  End Sub

  Public Shared Sub MAT(target(,) As Single, source(,) As Single)
    For a = 0 To UBound(target, 1)
      For b = 0 To UBound(target, 2)
        target(a, b) = source(a, b)
      Next
    Next
  End Sub

  Public Shared Sub MAT(target(,) As Double, source(,) As Double)
    For a = 0 To UBound(target, 1)
      For b = 0 To UBound(target, 2)
        target(a, b) = source(a, b)
      Next
    Next
  End Sub

  Public Shared Function MID(a As Single, b As Single, c As Single) As Single
    Return MathF.Max(MathF.Min(a, b), MathF.Min(MathF.Max(a, b), c))
  End Function

  Public Shared Function MID(a As Double, b As Double, c As Double) As Double
    Return Math.Max(Math.Min(a, b), Math.Min(Math.Max(a, b), c))
  End Function

  Public Shared Function MSECS() As Integer
    Return CInt(Environment.TickCount64 And &H7FFFFFFFL)
  End Function

End Class
