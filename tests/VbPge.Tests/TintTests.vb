Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Tint (a color multiplied into another): white leaves a picture as it is, and the arithmetic does not drift.
Friend Module TintTests

  ' A ramp picture 256 across with every grey from 0 to 255, drawn 1:1 with a tint over black; returns what each pixel became
  Private Function DrawRamp(tint As Pixel, passes As Integer) As Pixel()
    Dim ramp As New Sprite(256, 1)
    For i = 0 To 255
      ramp.SetPixel(i, 0, New Pixel(CByte(i), CByte(i), CByte(i), 255))
    Next
    Dim decal As New Decal(ramp)
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = 2}
    game.Frame = Sub(g, n)
                   g.Clear(Presets.Black)
                   For k = 1 To passes
                     g.DrawDecal(New Vf2d(0, 0), decal, New Vf2d(1, 1), tint)
                   Next
                 End Sub
    game.Construct(256, 1, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() renderer)
    game.Start()
    Return CType(renderer.LastFrame.GetData().Clone(), Pixel())
  End Function

  Public Sub Run()
    ' Pixel * Pixel: each channel is a * b / 255, rounded down (as olcPixelGameEngine 2.x does), exactly
    Dim white As New Pixel(255, 255, 255, 255)
    Dim wrong = 0
    Dim whiteWrong = 0
    For a = 0 To 255
      For b = 0 To 255
        Dim p = New Pixel(CByte(a), CByte(a), CByte(a), CByte(a)) * New Pixel(CByte(b), CByte(b), CByte(b), CByte(b))
        If p.R <> a * b \ 255 OrElse p.A <> a * b \ 255 Then wrong += 1
      Next
      Dim w = New Pixel(CByte(a), CByte(a), CByte(a), CByte(a)) * white
      If w.R <> a OrElse w.G <> a OrElse w.B <> a OrElse w.A <> a Then whiteWrong += 1
    Next
    Check("tint: Pixel * Pixel is a * b / 255 rounded down for every pair of values", wrong = 0)
    Check("tint: Pixel * white leaves every value as it was", whiteWrong = 0)

    ' Tinting again and again by white does not wear the value down
    Dim p0 As New Pixel(200, 100, 50, 255)
    Dim worn = p0
    For i = 1 To 1000
      worn = worn * white
    Next
    Check("tint: a thousand tints by white leave the pixel as it was", worn.R = 200 AndAlso worn.G = 100 AndAlso worn.B = 50 AndAlso worn.A = 255)

    ' Decals: a white tint shows every grey of a picture exactly, and drawing it again over itself keeps it
    Dim ramp = DrawRamp(Presets.White, 1)
    Dim off = 0
    For i = 0 To 255
      If ramp(i).R <> i OrElse ramp(i).G <> i OrElse ramp(i).B <> i Then off += 1
    Next
    Check("tint: a decal tinted white shows every grey of its picture exactly", off = 0)

    Dim twice = DrawRamp(Presets.White, 5)
    off = 0
    For i = 0 To 255
      If twice(i).R <> i Then off += 1
    Next
    Check("tint: drawing the same opaque decal five times over itself gives the same greys", off = 0)

    ' A half tint: within one step of the exact answer, and never brighter than the picture
    Dim half = DrawRamp(New Pixel(128, 128, 128, 255), 1)
    Dim worst = 0.0
    Dim brighter = 0
    For i = 0 To 255
      Dim exact = i * 128.0 / 255.0
      worst = Math.Max(worst, Math.Abs(half(i).R - exact))
      If half(i).R > i Then brighter += 1
    Next
    Check("tint: a half tint is the nearest value to the exact answer (within half a step)", worst <= 0.5001)
    Check("tint: a half tint is never brighter than the picture", brighter = 0)
  End Sub

End Module
