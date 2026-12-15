Imports VbPixelGameEngine
Imports VbPixelGameEngine.QuickGui
Imports VbPge.Tests.Harness

' QuickGui drawn with decals: each control's DrawDecal shows what its Draw shows (the same colors in the same places, give or take the edge pixel).
Friend Module QuickGuiTests

  Private Function Count(s As Sprite, x0 As Integer, y0 As Integer, x1 As Integer, y1 As Integer, test As Func(Of Pixel, Boolean)) As Integer
    Dim n = 0
    For y = y0 To y1
      For x = x0 To x1
        If test(s.GetPixel(x, y)) Then n += 1
      Next
    Next
    Return n
  End Function

  Private Sub Keep(control As BaseControl)
  End Sub

  Private Function IsWhite(p As Pixel) As Boolean
    Return p.R > 200 AndAlso p.G > 200 AndAlso p.B > 200
  End Function

  Private Function Same(p As Pixel, q As Pixel) As Boolean
    Return Math.Abs(CInt(p.R) - q.R) <= 2 AndAlso Math.Abs(CInt(p.G) - q.G) <= 2 AndAlso Math.Abs(CInt(p.B) - q.B) <= 2
  End Function

  ' Draws what build puts in a manager, once with Draw and once with DrawDecal
  Private Sub Both(width As Integer, height As Integer, build As Action(Of Manager), ByRef pixels As Sprite, ByRef decals As Sprite)
    Dim a As Sprite = Nothing, b As Sprite = Nothing
    a = RunHeadless(width, height, Sub(g, n)
                                     g.Clear(Presets.Black)
                                     Dim m As New Manager(False)
                                     build(m)
                                     m.Draw(g)
                                   End Sub)
    b = RunHeadless(width, height, Sub(g, n)
                                     g.Clear(Presets.Black)
                                     Dim m As New Manager(False)
                                     build(m)
                                     m.DrawDecal(g)
                                   End Sub)
    pixels = a : decals = b
  End Sub

  Public Sub Run()
    Dim navy As Pixel = Presets.DarkBlue
    Dim px As Sprite = Nothing, dc As Sprite = Nothing

    ' Button: filled with the normal color, outlined, with its text in the middle
    Both(120, 60, Sub(m) Keep(New Button(m, "OK", New Vf2d(10, 10), New Vf2d(100, 30))), px, dc)
    Check("quickgui decal: a button is filled with the normal color", Same(dc.GetPixel(20, 15), navy) AndAlso Same(px.GetPixel(20, 15), navy))
    Check("quickgui decal: a button has its text in white in the middle", Count(dc, 50, 18, 70, 32, AddressOf IsWhite) > 5 AndAlso Count(px, 50, 18, 70, 32, AddressOf IsWhite) > 5)
    Check("quickgui decal: a button has a border, and is empty outside", Count(dc, 10, 10, 109, 11, AddressOf IsWhite) > 50 AndAlso dc.GetPixel(5, 25).R = 0 AndAlso dc.GetPixel(9, 25).R = 0)
    Check("quickgui decal: the decal text is where the pixel text is", Math.Abs(Count(dc, 50, 18, 70, 32, AddressOf IsWhite) - Count(px, 50, 18, 70, 32, AddressOf IsWhite)) <= 6)

    ' Disabled and hidden
    Both(120, 60, Sub(m)
                    Dim b = New Button(m, "No", New Vf2d(10, 10), New Vf2d(100, 30))
                    b.Enable(False)
                  End Sub, px, dc)
    Check("quickgui decal: a disabled button is drawn in the disable color", Same(dc.GetPixel(20, 15), Presets.DarkGrey) AndAlso Same(px.GetPixel(20, 15), Presets.DarkGrey))
    Both(120, 60, Sub(m)
                    Dim b = New Button(m, "No", New Vf2d(10, 10), New Vf2d(100, 30))
                    b.Visible = False
                  End Sub, px, dc)
    Check("quickgui decal: a hidden button draws nothing", Count(dc, 0, 0, 119, 59, Function(p) p.R > 0 OrElse p.G > 0 OrElse p.B > 0) = 0)

    ' Label: background and border are options; the text follows the alignment
    Dim lab As Func(Of Alignment, Action(Of Manager)) = Function(al)
                                                         Return Sub(m)
                                                                  Dim l = New Label(m, "Hi", New Vf2d(10, 10), New Vf2d(100, 20))
                                                                  l.Alignment = al
                                                                  l.HasBackground = True
                                                                  l.HasBorder = True
                                                                End Sub
                                                       End Function
    Both(120, 40, lab(Alignment.Left), px, dc)
    Dim leftText = Count(dc, 11, 12, 30, 28, AddressOf IsWhite)
    Both(120, 40, lab(Alignment.Right), px, dc)
    Dim rightText = Count(dc, 90, 12, 108, 28, AddressOf IsWhite)
    Both(120, 40, lab(Alignment.Left), px, dc)
    Dim leftInRight = Count(dc, 90, 12, 108, 28, AddressOf IsWhite)
    Check("quickgui decal: a label's text follows its alignment", leftText > 4 AndAlso rightText > 4 AndAlso leftInRight = 0)
    Check("quickgui decal: a label's background is filled", Same(dc.GetPixel(60, 14), navy))

    ' CheckBox: the mark only when checked
    Dim box As Func(Of Boolean, Action(Of Manager)) = Function(c) Sub(m) Keep(New CheckBox(m, "", c, New Vf2d(10, 10), New Vf2d(30, 30)))
    Both(60, 50, box(False), px, dc)
    Dim plain = Count(dc, 12, 12, 38, 38, AddressOf IsWhite)
    Both(60, 50, box(True), px, dc)
    Dim marked = Count(dc, 12, 12, 38, 38, AddressOf IsWhite)
    Check("quickgui decal: a checked check box shows its mark", marked > plain + 20)

    ' Slider: the line and the handle
    Both(120, 60, Sub(m) Keep(New Slider(m, New Vf2d(20, 30), New Vf2d(100, 30), 0, 100, 50)), px, dc)
    Check("quickgui decal: a slider draws its line", Count(dc, 20, 29, 100, 30, AddressOf IsWhite) > 30)
    Check("quickgui decal: a slider's handle is at the value, in the normal color", Same(dc.GetPixel(60, 30), navy) AndAlso Same(px.GetPixel(60, 30), navy))

    ' ListBox: items in white, the selected one highlighted
    Dim items As New List(Of String) From {"alpha", "beta", "gamma", "delta"}
    Both(120, 70, Sub(m) Keep(New ListBox(m, items, New Vf2d(10, 10), New Vf2d(100, 50))), px, dc)
    Check("quickgui decal: a list box shows its items", Count(dc, 12, 12, 80, 50, AddressOf IsWhite) > 40 AndAlso Math.Abs(Count(dc, 12, 12, 80, 50, AddressOf IsWhite) - Count(px, 12, 12, 80, 50, AddressOf IsWhite)) < 40)
    Check("quickgui decal: the selected item is highlighted with the hover color", Same(dc.GetPixel(60, 14), Presets.Blue) AndAlso Same(px.GetPixel(60, 14), Presets.Blue))

    ' ImageButton: the icon is drawn on the button, from the sprite
    Dim icon As New Sprite(6, 6)
    For y = 0 To 5
      For x = 0 To 5
        icon.SetPixel(x, y, New Pixel(250, 20, 20, 255))
      Next
    Next
    Both(60, 50, Sub(m) Keep(New ImageButton(m, icon, New Vf2d(10, 10), New Vf2d(30, 30))), px, dc)
    Check("quickgui decal: an image button shows its icon", Same(dc.GetPixel(16, 16), New Pixel(250, 20, 20, 255)) AndAlso Same(px.GetPixel(16, 16), New Pixel(250, 20, 20, 255)))

    ' A control of our own that does not override DrawDecal still draws with Draw
    Dim own = RunHeadless(20, 20, Sub(g, n)
                                    g.Clear(Presets.Black)
                                    Dim m As New Manager(False)
                                    Dim c As New Plain(m)
                                    m.DrawDecal(g)
                                  End Sub)
    Check("quickgui decal: a control without its own DrawDecal falls back to Draw", own.GetPixel(5, 5).R = 255)
  End Sub

  Private Class Plain
    Inherits BaseControl
    Public Sub New(m As Manager)
      MyBase.New(m)
    End Sub
    Public Overrides Sub Draw(pge As PixelGameEngine)
      pge.FillRect(New Vi2d(0, 0), New Vi2d(10, 10), New Pixel(255, 0, 0, 255))
    End Sub
  End Class

End Module
