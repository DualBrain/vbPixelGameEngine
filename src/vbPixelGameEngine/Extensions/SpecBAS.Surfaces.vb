Imports System

' SpecBAS windows and graphics: extra drawing surfaces. Window 0 is the screen. A window has a position and sits over the screen (and the
' windows made before it), with one palette index of its own standing for "see through"; a graphic is a surface that is not shown, a picture to
' draw on and to put onto windows. Every surface keeps the palette index of each pixel, so the PALETTE statements recolor all of them.
' Drawing (PLOT, DRAW, CIRCLE, TEXT and the rest) goes to the current surface, which WINDOWTARGET and WINDOWGRAPHIC choose.
Partial Public Class SpecBAS

  Friend Class Surface
    Friend W As Integer
    Friend H As Integer
    Friend Sprite As Sprite
    Friend Idx As Short()
    Friend X As Integer
    Friend Y As Integer
    Friend Trans As Integer = -1
    Friend Visible As Boolean = True
    Friend OrgX As Double
    Friend OrgY As Double
    Friend ScaleX As Double = 1
    Friend ScaleY As Double = 1
    Friend Flip As Boolean
    Friend Font As FontFace   ' the font chosen while this window was the one drawn on (Nothing: the built in font); each window keeps its own
    Friend PrintX As Integer ' where PRINT writes next, in pixels
    Friend PrintY As Integer
    Friend OwnPal As Boolean ' a picture loaded on a true color screen shows the colors of its own file, not the screen's palette
    Friend ImgPal As Pixel() ' the palette of the file a picture was loaded from
    Friend TrueColor As Boolean ' 32 bit window: colors are 24 bit values, not palette entries
    Friend Alpha As Boolean ' and the top byte is how opaque (a pixel can be see-through)
    Friend Z As Integer ' stacking: windows with a higher number are drawn later (in front)
  End Class

  Private Shared m_screenSurface As Surface
  Private Shared m_current As Surface ' where drawing goes: the window, or the picture WINDOW GRAPHIC chose
  Private Shared m_window As Surface ' the window WINDOW n chose: what PUT, GRAB and the like work on
  Private Shared ReadOnly m_windows As New SortedDictionary(Of Integer, Surface)
  Private Shared ReadOnly m_graphics As New Dictionary(Of Integer, Surface)
  Private Shared m_nextGraphic As Integer = 1
  Private Shared m_nextWindow As Integer = 1
  Private Shared m_saved As Pixel()
  Private Shared m_composed As Boolean

  ''' <summary>Called by INDEXED: the screen becomes surface 0.</summary>
  Private Shared Sub InitSurfaces()
    m_screenSurface = New Surface With {.W = Pge.ScreenWidth, .H = Pge.ScreenHeight, .Sprite = Pge.GetDrawTarget(), .Idx = m_screenIndex}
    m_current = m_screenSurface
    m_window = m_screenSurface
  End Sub

  ''' <summary>A new engine instance (a test run, say) starts over: the surfaces and the hook belong to the old one.</summary>
  Private Shared Sub ResetForNewEngine()
    m_indexed = False
    m_instance = Nothing
    m_modeOwned = False
    m_windows.Clear() : m_zTop = 0 : m_zBottom = 0
    m_graphics.Clear()
    m_cursorGfx = Nothing
    m_byteBanks.Clear() : m_nextByteBank = 1
    m_sprites.Clear() : m_nextSprite = 1 : m_spriteTick = -1
    m_zones.Clear() : m_nextZone = 1
    m_mem.Clear() : m_memNext = &H10000L : m_memLast = Nothing
    m_menus.Clear() : m_menuOpen.Clear() : m_menuEvents.Clear()
    m_onMenuItem = Nothing : m_onMenuShow = Nothing : m_onMenuHide = Nothing
    m_nextMenu = 1 : m_lastM = 0 : m_lastMI = 0
    m_nextGraphic = 1
    m_nextWindow = 1
    m_composed = False
    m_saved = Nothing
    m_screenSurface = Nothing
  End Sub

  Private Shared Function NewSurface(w As Integer, h As Integer, fill As Integer) As Surface
    w = Math.Max(1, w) : h = Math.Max(1, h)
    Dim s As New Surface With {.W = w, .H = h, .Sprite = New Sprite(w, h), .Idx = New Short(w * h - 1) {}}
    Dim f = Wrap(fill)
    Array.Fill(s.Idx, CShort(f))
    Array.Fill(s.Sprite.GetData(), Palette(f), 0, w * h)
    Return s
  End Function

  Private Shared Sub SwitchTo(s As Surface)
    If s Is Nothing OrElse s Is m_current Then Return
    m_current.OrgX = m_orgX : m_current.OrgY = m_orgY : m_current.ScaleX = m_scaleX : m_current.ScaleY = m_scaleY : m_current.Flip = m_flip
    m_current.Font = m_font
    m_current = s
    m_font = If(s.Font, m_fonts(0))
    Pge.SetDrawTarget(If(s Is m_screenSurface, Nothing, s.Sprite))
    m_screenIndex = s.Idx
    m_trueColor = If(s Is m_screenSurface, m_screenTrue, s.TrueColor)
    m_surfAlpha = s.Alpha
    m_lookup = Nothing
    m_screenWidth = s.W
    m_orgX = s.OrgX : m_orgY = s.OrgY : m_scaleX = s.ScaleX : m_scaleY = s.ScaleY : m_flip = s.Flip
  End Sub

  Private Shared Function WindowOf(id As Double) As Surface
    Dim i = CInt(id)
    If i = 0 Then Return m_screenSurface
    Dim s As Surface = Nothing
    Return If(m_windows.TryGetValue(i, s), s, Nothing)
  End Function

  Private Shared Function GraphicOf(id As Double) As Surface
    Dim s As Surface = Nothing
    Return If(m_graphics.TryGetValue(CInt(id), s), s, Nothing)
  End Function

  ''' <summary>The width of the current surface (SpecBAS's SCRw inside a window).</summary>
  Private Shared Function CurW() As Integer
    Return Pge.GetDrawTargetWidth()
  End Function

  Private Shared Function CurH() As Integer
    Return Pge.GetDrawTargetHeight()
  End Function

  ''' <summary>GPOINT(id, x, y): the palette index of a pixel of a picture (0 outside it).</summary>
  Public Shared Function GPOINT(id As Double, x As Double, y As Double) As Double
    Dim g = GraphicOf(id)
    Dim px = CInt(Fix(x)), py = CInt(Fix(y))
    If g Is Nothing OrElse px < 0 OrElse py < 0 OrElse px >= g.W OrElse py >= g.H Then Return 0
    Dim v = g.Idx(py * g.W + px)
    Return If(v < 0, 0, v)
  End Function

  ''' <summary>GFXW(id): the width of a picture.</summary>
  Public Shared Function GFXW(id As Double) As Double
    Dim g = GraphicOf(id)
    Return If(g Is Nothing, 0, g.W)
  End Function

  ''' <summary>GFXH(id): the height of a picture.</summary>
  Public Shared Function GFXH(id As Double) As Double
    Dim g = GraphicOf(id)
    Return If(g Is Nothing, 0, g.H)
  End Function

  ''' <summary>WINW(id): the width of a window (0 is the screen).</summary>
  Public Shared Function WINW(id As Double) As Double
    Dim w = WindowOf(id)
    Return If(w Is Nothing, 0, w.W)
  End Function

  ''' <summary>WINH(id): the height of a window (0 is the screen).</summary>
  Public Shared Function WINH(id As Double) As Double
    Dim w = WindowOf(id)
    Return If(w Is Nothing, 0, w.H)
  End Function

  ''' <summary>RGBN(rgb): the palette entry nearest to a 24 bit color.</summary>
  Public Shared Function RGBN(rgb As Double) As Double
    Dim v = CLng(rgb)
    Dim r = CInt((v >> 16) And 255), g = CInt((v >> 8) And 255), b = CInt(v And 255)
    Dim best = 0, bd = Integer.MaxValue
    For i = 0 To 255
      Dim dr = CInt(Palette(i).R) - r, dg = CInt(Palette(i).G) - g, db = CInt(Palette(i).B) - b
      Dim d = dr * dr + dg * dg + db * db
      If d < bd Then bd = d : best = i
    Next
    Return best
  End Function

  ''' <summary>GRAPHIC NEW id, w, h [TRANSPARENT c]: a new picture to draw on, filled with the paper (or with the see-through index, if there is one). Returns its number.</summary>
  Public Shared Function GRAPHICNEW(w As Double, h As Double, trans As Double) As Double
    If Not m_indexed Then INDEXED()
    Dim id = m_nextGraphic : m_nextGraphic += 1
    Dim g = NewSurface(CInt(w), CInt(h), If(trans >= 0, CInt(trans), m_paper))
    If trans >= 0 Then g.Trans = Wrap(CInt(trans))
    m_graphics(id) = g
    Return id
  End Function

  ''' <summary>GRAPHIC ERASE id: the picture is gone.</summary>
  Public Shared Sub GRAPHICERASE(id As Double)
    Dim g = GraphicOf(id)
    If g Is Nothing Then Return
    If g Is m_current Then SwitchTo(m_window)
    m_graphics.Remove(CInt(id))
  End Sub

  ''' <summary>WINDOW GRAPHIC id: drawing goes to that picture from now on.</summary>
  Public Shared Sub WINDOWGRAPHIC(id As Double)
    SwitchTo(GraphicOf(id))
  End Sub

  ''' <summary>WINDOW id: drawing goes to that window (0 is the screen), and PUT and GRAB work on it.</summary>
  Public Shared Sub WINDOWTARGET(id As Double)
    If Not m_indexed Then INDEXED()
    Dim w = WindowOf(id)
    If w Is Nothing Then Return
    m_window = w
    SwitchTo(w)
  End Sub

  ''' <summary>WINDOW NEW id, x, y, w, h [TRANS c]: a window over the screen; the palette index <paramref name="trans"/> (or -1 for none) shows what is below. Returns its number. As in SpecBAS the new window becomes the one that is drawn on.</summary>
  Public Shared Function WINDOWNEW(x As Double, y As Double, w As Double, h As Double, trans As Double) As Double
    If Not m_indexed Then INDEXED()
    Dim id = m_nextWindow : m_nextWindow += 1
    Dim s = NewSurface(CInt(w), CInt(h), If(trans >= 0, CInt(trans), m_paper))
    s.X = CInt(Fix(x)) : s.Y = CInt(Fix(y)) : s.Trans = If(trans >= 0, Wrap(CInt(trans)), -1)
    m_windows(id) = s
    m_window = s
    SwitchTo(s)
    Return id
  End Function

  ''' <summary>WINDOW NEW id, x, y, w, h BPP 32 [ALPHA]: a window whose colors are 24 bit values (like <see cref="RGBTOINT"/>) instead of palette entries, so the PALETTE statements leave it alone. With <paramref name="alpha"/> the top byte of a color (&amp;HAARRGGBB) is how see-through that pixel is (SpecBAS keeps it that way round: 0 is solid, 255 shows what is below), CLS makes the whole window see-through, and it starts out see-through, and the window is blended over what is below it. Returns its number.</summary>
  Public Shared Function WINDOWNEWDEEP(x As Double, y As Double, w As Double, h As Double, alpha As Boolean) As Double
    If Not m_indexed Then INDEXED()
    Dim id = m_nextWindow : m_nextWindow += 1
    Dim iw = Math.Max(1, CInt(w)), ih = Math.Max(1, CInt(h))
    Dim s As New Surface With {.W = iw, .H = ih, .Sprite = New Sprite(iw, ih), .Idx = New Short(iw * ih - 1) {}}
    Array.Fill(s.Idx, CShort(-1))
    Array.Fill(s.Sprite.GetData(), If(alpha, New Pixel(0, 0, 0, 0), New Pixel(0, 0, 0)), 0, iw * ih)
    s.X = CInt(Fix(x)) : s.Y = CInt(Fix(y)) : s.TrueColor = True : s.Alpha = alpha
    m_windows(id) = s
    m_window = s
    SwitchTo(s)
    Return id
  End Function

  Public Shared Sub WINDOWMOVE(id As Double, x As Double, y As Double)
    Dim s = WindowOf(id)
    If s Is Nothing OrElse s Is m_screenSurface Then Return
    s.X = CInt(Fix(x)) : s.Y = CInt(Fix(y))
  End Sub

  ''' <summary>WINDOW FRONT id: the window is drawn in front of all the others.</summary>
  Public Shared Sub WINDOWFRONT(id As Double)
    Dim s = WindowOf(id)
    If s Is Nothing OrElse s Is m_screenSurface Then Return
    m_zTop += 1 : s.Z = m_zTop
  End Sub

  ''' <summary>WINDOW BACK id: the window is drawn behind all the others.</summary>
  Public Shared Sub WINDOWBACK(id As Double)
    Dim s = WindowOf(id)
    If s Is Nothing OrElse s Is m_screenSurface Then Return
    m_zBottom -= 1 : s.Z = m_zBottom
  End Sub

  Private Shared m_zTop As Integer
  Private Shared m_zBottom As Integer

  ''' <summary>WINDOW MIRROR id: the contents turn left to right.</summary>
  Public Shared Sub WINDOWMIRROR(id As Double)
    MirrorSurface(WindowOf(id))
  End Sub

  ''' <summary>GRAPHIC MIRROR id: the picture turns left to right.</summary>
  Public Shared Sub GRAPHICMIRROR(id As Double)
    MirrorSurface(GraphicOf(id))
  End Sub

  ''' <summary>GRAPHIC FLIP id: the picture turns upside down.</summary>
  Public Shared Sub GRAPHICFLIP(id As Double)
    FlipSurface(GraphicOf(id))
  End Sub

  Private Shared Sub MirrorSurface(s As Surface)
    If s Is Nothing Then Return
    Dim w = s.W, h = s.H, pix = s.Sprite.GetData()
    For y = 0 To h - 1
      Array.Reverse(s.Idx, y * w, w)
      Array.Reverse(pix, y * w, w)
    Next
  End Sub

  ''' <summary>WINDOW FLIP id: the contents turn upside down.</summary>
  Public Shared Sub WINDOWFLIP(id As Double)
    FlipSurface(WindowOf(id))
  End Sub

  Private Shared Sub FlipSurface(s As Surface)
    If s Is Nothing Then Return
    Dim w = s.W, h = s.H, pix = s.Sprite.GetData()
    For y = 0 To h \ 2 - 1
      Dim y2 = h - 1 - y
      For x = 0 To w - 1
        Dim t = s.Idx(y * w + x) : s.Idx(y * w + x) = s.Idx(y2 * w + x) : s.Idx(y2 * w + x) = t
        Dim p = pix(y * w + x) : pix(y * w + x) = pix(y2 * w + x) : pix(y2 * w + x) = p
      Next
    Next
  End Sub

  Public Shared Sub WINDOWHIDE(id As Double)
    Dim s = WindowOf(id)
    If s IsNot Nothing AndAlso s IsNot m_screenSurface Then s.Visible = False
  End Sub

  Public Shared Sub WINDOWSHOW(id As Double)
    Dim s = WindowOf(id)
    If s IsNot Nothing AndAlso s IsNot m_screenSurface Then s.Visible = True
  End Sub

  ''' <summary>WINDOW ERASE id: the window is gone.</summary>
  Public Shared Sub WINDOWERASE(id As Double)
    Dim s = WindowOf(id)
    If s Is Nothing OrElse s Is m_screenSurface Then Return
    If s Is m_window Then m_window = m_screenSurface
    If s Is m_current Then SwitchTo(m_window)
    m_windows.Remove(CInt(id))
  End Sub

  Private Shared Sub SetSurfacePixel(s As Surface, x As Integer, y As Integer, idx As Integer, c As Pixel)
    If x < 0 OrElse y < 0 OrElse x >= s.W OrElse y >= s.H Then Return
    s.Idx(y * s.W + x) = CShort(idx)
    s.Sprite.GetData()(y * s.W + x) = c
  End Sub

  Private Shared Function SurfaceColor(s As Surface, x As Integer, y As Integer) As Pixel
    Dim i = s.Idx(y * s.W + x)
    Return If(i >= 0, IndexColor(s, i), s.Sprite.GetData()(y * s.W + x))
  End Function

  Private Shared Function IndexColor(s As Surface, i As Integer) As Pixel
    If s.OwnPal AndAlso s.ImgPal IsNot Nothing AndAlso i < s.ImgPal.Length Then Return s.ImgPal(i)
    Return Palette(i)
  End Function

  ''' <summary>POKE$ bank, offset, text: writes the characters of <paramref name="text"/> as palette indexes, one pixel each, row after row, starting at the offset (bank 0 is the screen, any other bank a picture made with GRAPHIC NEW or LOAD). On a true color screen the text is four bytes a pixel: blue, green, red, alpha.</summary>
  Public Shared Sub POKES(bank As Double, offset As Double, text As String)
    If m_trueColor AndAlso CInt(bank) = 0 Then
      ' a true color screen has four bytes a pixel (blue, green, red, alpha)
      If String.IsNullOrEmpty(text) Then Return
      Dim w = CurW(), total = CLng(w) * CurH()
      Dim first = CLng(Fix(offset)) \ 4
      For i = 0 To text.Length \ 4 - 1
        Dim p = first + i
        If p < 0 OrElse p >= total Then Continue For
        Pge.Draw(CInt(p Mod w), CInt(p \ w), New Pixel(CByte(AscW(text(i * 4 + 2)) And 255), CByte(AscW(text(i * 4 + 1)) And 255), CByte(AscW(text(i * 4)) And 255)))
      Next
      Return
    End If
    If Not m_indexed Then INDEXED()
    Dim s = If(CInt(bank) = 0, m_screenSurface, GraphicOf(bank))
    If s Is Nothing OrElse String.IsNullOrEmpty(text) Then Return
    Dim at = CLng(Fix(offset))
    For i = 0 To text.Length - 1
      Dim p = at + i
      If p < 0 OrElse p >= CLng(s.W) * s.H Then Continue For
      Dim idx = AscW(text(i)) And 255
      SetSurfacePixel(s, CInt(p Mod s.W), CInt(p \ s.W), idx, Palette(idx))
    Next
  End Sub

  ''' <summary>PEEK$(bank, offset, length): the palette indexes of that many pixels (row after row from the offset) as a text, one character each.</summary>
  Public Shared Function PEEKS(bank As Double, offset As Double, length As Double) As String
    If Not m_indexed Then INDEXED()
    Dim s = If(CInt(bank) = 0, m_screenSurface, GraphicOf(bank))
    If s Is Nothing OrElse length <= 0 Then Return ""
    Dim at = CLng(Fix(offset)), n = CInt(Math.Min(length, 100000000.0))
    Dim sb As New System.Text.StringBuilder(n)
    For i = 0 To n - 1
      Dim p = at + i
      If p < 0 OrElse p >= CLng(s.W) * s.H Then
        sb.Append(ChrW(0))
      Else
        sb.Append(ChrW(Math.Max(0, CInt(s.Idx(CInt(p))))))
      End If
    Next
    Return sb.ToString()
  End Function

  ''' <summary>WINDOW ROLL id, dx, dy: the contents move that far, what leaves one side coming back on the other.</summary>
  Public Shared Sub WINDOWROLL(id As Double, dx As Double, dy As Double)
    Dim s = WindowOf(id)
    If s Is Nothing Then Return
    Dim w = s.W, h = s.H
    Dim sx = ((CInt(Fix(dx)) Mod w) + w) Mod w, sy = ((CInt(Fix(dy)) Mod h) + h) Mod h
    If sx = 0 AndAlso sy = 0 Then Return
    Dim oldIdx = CType(s.Idx.Clone(), Short())
    Dim oldPix = CType(s.Sprite.GetData().Clone(), Pixel())
    Dim pix = s.Sprite.GetData()
    For y = 0 To h - 1
      Dim ny = (y + sy) Mod h
      For x = 0 To w - 1
        Dim nx = (x + sx) Mod w
        s.Idx(ny * w + nx) = oldIdx(y * w + x)
        pix(ny * w + nx) = oldPix(y * w + x)
      Next
    Next
  End Sub

  ''' <summary>WINDOW SCROLL id, dx, dy: the contents of that window (0 is the screen) move that far; what is uncovered becomes paper.</summary>
  Public Shared Sub WINDOWSCROLL(id As Double, dx As Double, dy As Double)
    Dim s = WindowOf(id)
    If s Is Nothing Then Return
    Dim w = s.W, h = s.H, ix = CInt(Fix(dx)), iy = CInt(Fix(dy))
    If ix = 0 AndAlso iy = 0 Then Return
    Dim oldIdx = CType(s.Idx.Clone(), Short())
    Dim oldPix = CType(s.Sprite.GetData().Clone(), Pixel())
    Dim pix = s.Sprite.GetData()
    Dim paper = Palette(m_paper)
    For y = 0 To h - 1
      For x = 0 To w - 1
        Dim ox = x - ix, oy = y - iy
        If ox >= 0 AndAlso oy >= 0 AndAlso ox < w AndAlso oy < h Then
          s.Idx(y * w + x) = oldIdx(oy * w + ox)
          pix(y * w + x) = oldPix(oy * w + ox)
        Else
          s.Idx(y * w + x) = CShort(m_paper)
          pix(y * w + x) = paper
        End If
      Next
    Next
  End Sub

  ''' <summary>
  ''' WINDOW PUT GRAPHIC g, window, x, y [ROTATE angle] [SCALE factor]: the picture is drawn on that window (0 is the screen) with its top left at x, y.
  ''' Pixels with the picture's see-through index are skipped; the angle is in degrees and turns the picture about its middle.
  ''' </summary>
  Public Shared Sub WINDOWPUTGRAPHIC(id As Double, window As Double, x As Double, y As Double, rotate As Double, scale As Double)
    Dim g = GraphicOf(id)
    Dim d = WindowOf(window)
    If g Is Nothing OrElse d Is Nothing Then Return
    If scale <= 0 Then scale = 1
    Dim dw = g.W * scale, dh = g.H * scale
    Dim ox = Math.Floor(x), oy = Math.Floor(y)
    If rotate = 0 Then
      Dim x0 = Math.Max(0, CInt(ox)), y0 = Math.Max(0, CInt(oy))
      Dim x1 = Math.Min(d.W - 1, CInt(ox + dw) - 1), y1 = Math.Min(d.H - 1, CInt(oy + dh) - 1)
      For py = y0 To y1
        Dim sy = Math.Min(g.H - 1, CInt(Math.Floor((py - oy) / scale)))
        For px = x0 To x1
          Dim sx = Math.Min(g.W - 1, CInt(Math.Floor((px - ox) / scale)))
          PutOne(g, sx, sy, d, px, py)
        Next
      Next
      Return
    End If
    Dim a = rotate * Math.PI / 180
    Dim ca = Math.Cos(a), sa = Math.Sin(a)
    Dim cx = ox + dw / 2, cy = oy + dh / 2
    Dim r = Math.Sqrt(dw * dw + dh * dh) / 2
    For py = Math.Max(0, CInt(Math.Floor(cy - r))) To Math.Min(d.H - 1, CInt(Math.Ceiling(cy + r)))
      For px = Math.Max(0, CInt(Math.Floor(cx - r))) To Math.Min(d.W - 1, CInt(Math.Ceiling(cx + r)))
        Dim rx = px + 0.5 - cx, ry = py + 0.5 - cy
        Dim ux = (rx * ca + ry * sa) / scale + g.W / 2.0
        Dim uy = (-rx * sa + ry * ca) / scale + g.H / 2.0
        Dim sx = CInt(Math.Floor(ux)), sy = CInt(Math.Floor(uy))
        If sx < 0 OrElse sy < 0 OrElse sx >= g.W OrElse sy >= g.H Then Continue For
        PutOne(g, sx, sy, d, px, py)
      Next
    Next
  End Sub

  Private Shared Sub PutOne(g As Surface, sx As Integer, sy As Integer, d As Surface, px As Integer, py As Integer)
    Dim i = g.Idx(sy * g.W + sx)
    If i >= 0 AndAlso i = g.Trans Then Return
    SetSurfacePixel(d, px, py, i, SurfaceColor(g, sx, sy))
  End Sub

  ''' <summary>
  ''' WINDOW GRAB id, window, x, y, w, h [TRANSPARENT c]: a part of that window becomes a picture. <paramref name="reuse"/> is the number of a
  ''' picture to fill again (or 0 for a new one). Returns the picture's number.
  ''' </summary>
  Public Shared Function WINDOWGRAB(reuse As Double, window As Double, x As Double, y As Double, w As Double, h As Double, trans As Double) As Double
    Return GrabFrom(If(WindowOf(window), m_screenSurface), reuse, x, y, w, h, trans)
  End Function

  ''' <summary>GRAPHIC GRAB a$, picture, x, y, w, h [TRANSPARENT c]: a part of a picture becomes a picture of its own.</summary>
  Public Shared Function GRAPHICGRAB(reuse As Double, picture As Double, x As Double, y As Double, w As Double, h As Double, trans As Double) As Double
    Dim src = GraphicOf(picture)
    If src Is Nothing Then Return reuse
    Return GrabFrom(src, reuse, x, y, w, h, trans)
  End Function

  ''' <summary>GRAPHIC SCALE id, factor: the picture becomes that many times bigger (or smaller).</summary>
  Public Shared Sub GRAPHICSCALE(id As Double, fx As Double, Optional fy As Double = Double.NaN)
    Dim g = GraphicOf(id)
    If g Is Nothing Then Return
    If Double.IsNaN(fy) Then fy = fx
    GRAPHICSCALETO(id, Math.Max(1, Math.Round(g.W * fx)), Math.Max(1, Math.Round(g.H * fy)))
  End Sub

  ''' <summary>GRAPHIC SCALE id TO w, h: the picture is stretched (or squeezed) to that size.</summary>
  Public Shared Sub GRAPHICSCALETO(id As Double, w As Double, h As Double)
    Dim g = GraphicOf(id)
    If g Is Nothing Then Return
    Dim nw = Math.Max(1, CInt(Math.Round(w))), nh = Math.Max(1, CInt(Math.Round(h)))
    Dim n = NewSurface(nw, nh, 0)
    Dim src = g.Sprite.GetData(), dst = n.Sprite.GetData()
    For y = 0 To nh - 1
      Dim sy = Math.Min(g.H - 1, CInt(Math.Floor((y + 0.5) * g.H / nh)))
      For x = 0 To nw - 1
        Dim sx = Math.Min(g.W - 1, CInt(Math.Floor((x + 0.5) * g.W / nw)))
        n.Idx(y * nw + x) = g.Idx(sy * g.W + sx)
        dst(y * nw + x) = src(sy * g.W + sx)
      Next
    Next
    n.Trans = g.Trans : n.OwnPal = g.OwnPal : n.ImgPal = g.ImgPal : n.TrueColor = g.TrueColor : n.Alpha = g.Alpha : n.Font = g.Font
    If g Is m_current Then SwitchTo(n)
    m_graphics(CInt(id)) = n
  End Sub

  Private Shared Function GrabFrom(s As Surface, reuse As Double, x As Double, y As Double, w As Double, h As Double, trans As Double) As Double
    Dim g = NewSurface(CInt(w), CInt(h), 0)
    Dim x0 = CInt(Fix(x)), y0 = CInt(Fix(y))
    For py = 0 To g.H - 1
      For px = 0 To g.W - 1
        Dim sx = x0 + px, sy = y0 + py
        If sx >= 0 AndAlso sy >= 0 AndAlso sx < s.W AndAlso sy < s.H Then
          SetSurfacePixel(g, px, py, s.Idx(sy * s.W + sx), SurfaceColor(s, sx, sy))
        End If
      Next
    Next
    g.Trans = If(trans >= 0, Wrap(CInt(trans)), -1)
    Dim id As Integer
    If reuse >= 1 AndAlso m_graphics.ContainsKey(CInt(reuse)) Then
      id = CInt(reuse)
    Else
      id = m_nextGraphic : m_nextGraphic += 1
    End If
    m_graphics(id) = g
    Return id
  End Function

  ''' <summary>A picture's number as a string, for the string variables SpecBAS keeps pictures in (WINDOW GRAB a$ ... WINDOW PUT a$).</summary>
  Public Shared Function GRAPHICSTRING(id As Double) As String
    Return ChrW(&HE001) & CInt(id).ToString(Globalization.CultureInfo.InvariantCulture)
  End Function

  ''' <summary>The number a picture string stands for, or -1 for a string that is not one.</summary>
  Public Shared Function GRAPHICNUMBER(s As String) As Double
    Dim v As Integer
    If s IsNot Nothing AndAlso s.Length > 1 AndAlso s(0) = ChrW(&HE001) AndAlso Integer.TryParse(s.Substring(1), v) Then Return v
    Return -1
  End Function

  ''' <summary>WINDOW COPY src, x, y, w, h TO dst, x, y [, w, h]: a part of one window (0 is the screen) is copied into another, scaled if the sizes differ.</summary>
  Public Shared Sub WINDOWCOPY(src As Double, sx As Double, sy As Double, sw As Double, sh As Double, dst As Double, dx As Double, dy As Double, dw As Double, dh As Double)
    Dim s = WindowOf(src), d = WindowOf(dst)
    If s Is Nothing OrElse d Is Nothing Then Return
    Dim isx = CInt(Fix(sx)), isy = CInt(Fix(sy)), isw = Math.Max(1, CInt(Fix(sw))), ish = Math.Max(1, CInt(Fix(sh)))
    Dim idx = CInt(Fix(dx)), idy = CInt(Fix(dy))
    Dim idw = If(dw < 0, isw, Math.Max(1, CInt(Fix(dw)))), idh = If(dh < 0, ish, Math.Max(1, CInt(Fix(dh))))
    ' read the source first, so that overlapping copies (a window onto itself) come out right
    Dim bufI(idw * idh - 1) As Short
    Dim bufP(idw * idh - 1) As Pixel
    For py = 0 To idh - 1
      Dim fy = isy + Math.Min(ish - 1, py * ish \ idh)
      For px = 0 To idw - 1
        Dim fx = isx + Math.Min(isw - 1, px * isw \ idw)
        If fx >= 0 AndAlso fy >= 0 AndAlso fx < s.W AndAlso fy < s.H Then
          bufI(py * idw + px) = s.Idx(fy * s.W + fx)
          bufP(py * idw + px) = SurfaceColor(s, fx, fy)
        Else
          bufI(py * idw + px) = -2
        End If
      Next
    Next
    For py = 0 To idh - 1
      For px = 0 To idw - 1
        If bufI(py * idw + px) <> -2 Then SetSurfacePixel(d, idx + px, idy + py, bufI(py * idw + px), bufP(py * idw + px))
      Next
    Next
  End Sub

  ''' <summary>Called before each frame's update: the windows laid over the screen at the end of the last frame are taken off again.</summary>
  Protected Overrides Function OnBeforeUserUpdate(ByRef elapsedTime As Single) As Boolean
    If m_composed Then
      Array.Copy(m_saved, m_screenSurface.Sprite.GetData(), m_saved.Length)
      m_composed = False
    End If
    Return False
  End Function

  ''' <summary>Lays the visible windows over the screen for display (the screen's own contents are kept and put back before the next frame).</summary>
  Private Shared Sub ComposeWindows()
    If m_screenSurface Is Nothing OrElse (m_windows.Count = 0 AndAlso m_cursorGfx Is Nothing AndAlso m_menuOpen.Count = 0 AndAlso m_sprites.Count = 0) Then Return
    Dim scr = m_screenSurface.Sprite.GetData()
    Dim n = m_screenSurface.W * m_screenSurface.H
    If m_saved Is Nothing OrElse m_saved.Length <> n Then ReDim m_saved(n - 1)
    Array.Copy(scr, m_saved, n)
    m_composed = True
    For Each w In m_windows.Values.OrderBy(Function(q) q.Z)
      If Not w.Visible Then Continue For
      BlitSurface(scr, w, w.X, w.Y)
    Next
    SpritesFrame(scr)
    MenusFrame(scr)
    DrawCursorPicture(scr)
  End Sub

  ''' <summary>Copies a surface onto the screen's pixels with its top left at x, y: a pixel with the surface's see-through index is skipped, and on a 32 bit surface with alpha a pixel is blended with what is below.</summary>
  Private Shared Sub BlitSurface(scr As Pixel(), g As Surface, x0 As Integer, y0 As Integer)
    Dim sw = m_screenSurface.W, sh = m_screenSurface.H
    For y = 0 To g.H - 1
      Dim ty = y0 + y
      If ty < 0 OrElse ty >= sh Then Continue For
      For x = 0 To g.W - 1
        Dim tx = x0 + x
        If tx < 0 OrElse tx >= sw Then Continue For
        Dim i = g.Idx(y * g.W + x)
        If i >= 0 AndAlso i = g.Trans Then Continue For
        Dim src = SurfaceColor(g, x, y)
        If g.Alpha AndAlso i < 0 Then
          If src.A = 0 Then Continue For
          If src.A < 255 Then
            Dim a = CInt(src.A), ia = 255 - a, below = scr(ty * sw + tx)
            src = New Pixel(CByte((src.R * a + below.R * ia) \ 255), CByte((src.G * a + below.G * ia) \ 255), CByte((src.B * a + below.B * ia) \ 255))
          End If
        End If
        scr(ty * sw + tx) = src
      Next
    Next
  End Sub

  Private Shared m_cursorGfx As Surface
  Private Shared m_cursorHotX As Integer
  Private Shared m_cursorHotY As Integer

  ''' <summary>MOUSE GRAPHIC id POINT x, y: a picture (see-through where it has its see-through index) is drawn at the mouse position, with its point x, y on the mouse's. The pointer of the system is not hidden: the engine cannot do that, so both show. id 0 or a picture that is gone puts the system pointer back alone.</summary>
  Public Shared Sub MOUSEGRAPHIC(id As Double, hotX As Double, hotY As Double)
    m_cursorGfx = GraphicOf(id)
    m_cursorHotX = CInt(Fix(hotX)) : m_cursorHotY = CInt(Fix(hotY))
  End Sub

  Private Shared Sub DrawCursorPicture(scr As Pixel())
    Dim g = m_cursorGfx
    If g Is Nothing OrElse m_screenSurface Is Nothing Then Return
    BlitSurface(scr, g, Pge.GetMouseX() - m_cursorHotX, Pge.GetMouseY() - m_cursorHotY)
  End Sub

End Class
