Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' The engine's extension hooks (PgeExtension with hook = True) and the SplashScreen built on them.
Friend Module SplashScreenTests

  ' An extension that writes down what the engine called, and may change the elapsed time or take over frames
  Private NotInheritable Class Probe
    Inherits PgeExtension

    Public Calls As New List(Of String)
    Public SetElapsed As Single = -1.0F
    Public BlockFrames As Integer
    Private m_frames As Integer

    Public Sub New()
      MyBase.New(True)
    End Sub

    Protected Overrides Sub OnBeforeUserCreate()
      Calls.Add("before create")
    End Sub

    Protected Overrides Sub OnAfterUserCreate()
      Calls.Add("after create")
    End Sub

    Protected Overrides Function OnBeforeUserUpdate(ByRef elapsedTime As Single) As Boolean
      m_frames += 1
      If SetElapsed >= 0.0F Then elapsedTime = SetElapsed
      Calls.Add("before update")
      Return m_frames <= BlockFrames
    End Function

    Protected Overrides Sub OnAfterUserUpdate(elapsedTime As Single)
      Calls.Add("after update")
    End Sub
  End Class

  Private NotInheritable Class HookGame
    Inherits PixelGameEngine

    Public ReadOnly Probe As New Probe
    Public ReadOnly Order As List(Of String) = Probe.Calls
    Public Updates As Integer
    Public LastElapsed As Single
    Public Quit As Integer = 3

    Protected Overrides Function OnUserCreate() As Boolean
      Order.Add("create")
      Return True
    End Function

    Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
      Updates += 1
      LastElapsed = elapsedTime
      Order.Add("update")
      Return Updates < Quit
    End Function
  End Class

  Private NotInheritable Class SplashGame
    Inherits PixelGameEngine

    Public ReadOnly Warp As New Probe With {.SetElapsed = 1.0F}
    Public ReadOnly Splash As New SplashScreen(1)
    Public Updates As Integer

    Protected Overrides Function OnUserCreate() As Boolean
      Clear(Presets.Black)
      Return True
    End Function

    Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
      Updates += 1
      Return Updates < 2
    End Function
  End Class

  Private NotInheritable Class EngineLogoGame
    Inherits PixelGameEngine

    Public ReadOnly Warp As New Probe With {.SetElapsed = 1.0F}
    Public ReadOnly Splash As New SplashScreen(SplashScreen.EngineLogo(), "Made with vbPixelGameEngine", 1)
    Public Updates As Integer

    Protected Overrides Function OnUserCreate() As Boolean
      Clear(Presets.Black)
      Return True
    End Function

    Protected Overrides Function OnUserUpdate(elapsedTime As Single) As Boolean
      Updates += 1
      Return False
    End Function
  End Class

  Private Function Run(game As PixelGameEngine, width As Integer, height As Integer, terminateAtFrame As Integer) As Sprite
    Dim renderer As New HeadlessRenderer
    game.Construct(width, height, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) If n = terminateAtFrame Then host.Terminate()), Function() renderer)
    game.Start()
    Return renderer.LastFrame
  End Function

  Public Sub Run()
    ' The hooks come around the program's own calls, in order, and the elapsed time can be changed on the way
    Dim hooked As New HookGame
    hooked.Probe.SetElapsed = 0.5F
    Run(hooked, 32, 24, 0)
    Dim expect = "before create,create,after create,before update,update,after update,before update,update,after update,before update,update,after update"
    Check("the hooks come around create and update, in order", String.Join(",", hooked.Order) = expect)
    Check("a hook can change the elapsed time the program gets", Math.Abs(hooked.LastElapsed - 0.5F) < 0.0001F)

    Dim blocked As New HookGame
    blocked.Probe.BlockFrames = 2
    Run(blocked, 32, 24, 0)
    Check("a hook that takes over a frame skips the program's update (and the after hook still runs)",
          blocked.Updates = 3 AndAlso blocked.Order.Where(Function(c) c = "after update").Count() = 5)

    ' The splash screen: the program's updates wait for it, and it draws the logo and its credit
    Dim splash As New SplashGame
    Run(splash, 320, 180, 0)
    Check("the program's update waits for the splash (5 seconds of it, as told by the time warp)", splash.Splash.IsComplete AndAlso splash.Updates = 2)

    Dim shown As New SplashGame
    Dim frame = Run(shown, 320, 180, 2) ' the first frame, while the logo is still together
    Check("nothing of the program ran while the splash was up", shown.Updates = 0 AndAlso Not shown.Splash.IsComplete)
    If frame Is Nothing Then
      Check("a frame was shown", False)
      Return
    End If
    Dim orange = 0, blue = 0, white = 0
    For y = 0 To 119
      For x = 0 To 319
        Dim p = frame.GetPixel(x, y)
        If p.R > 200 AndAlso p.G > 80 AndAlso p.G < 200 AndAlso p.B < 80 Then orange += 1
        If p.B > 200 AndAlso p.R < 120 AndAlso p.G > 140 Then blue += 1
        If p.R > 200 AndAlso p.G > 200 AndAlso p.B > 200 Then white += 1
      Next
    Next
    Console.WriteLine("     orange {0}, blue {1}, white {2}", orange, blue, white)
    Check("the default logo is the engine wordmark, drawn in its colors (orange, blue and white)", orange > 100 AndAlso blue > 100 AndAlso white > 100)

    ' The engine's own logo: three blocks, orange, purple and cyan, on nothing (the black behind them is the program's)
    Dim own As New EngineLogoGame
    Dim ownFrame = Run(own, 320, 180, 2)
    Dim cyan = 0, orangeBlock = 0, purple = 0, dark = 0
    For y = 0 To 119
      For x = 0 To 319
        Dim p = ownFrame.GetPixel(x, y)
        If p.R < 90 AndAlso p.G > 150 AndAlso p.B > 200 Then cyan += 1
        If p.R > 200 AndAlso p.G > 100 AndAlso p.G < 200 AndAlso p.B < 120 Then orangeBlock += 1
        If p.R > 90 AndAlso p.R < 200 AndAlso p.B > 200 AndAlso p.G < 160 Then purple += 1
        If Not Lit(p) Then dark += 1
      Next
    Next
    Console.WriteLine("     cyan {0}, orange {1}, purple {2}", cyan, orangeBlock, purple)
    Check("the engine logo is drawn in the colors of its three blocks", cyan > 200 AndAlso orangeBlock > 200 AndAlso purple > 200)
    Check("and its transparent pixels are left out (the rest stays the program's black)", dark > 119 * 319 / 2)
    Dim ownCredit = 0
    For y = 140 To 179
      For x = 0 To 319
        If Lit(ownFrame.GetPixel(x, y)) Then ownCredit += 1
      Next
    Next
    Check("and its own credit line is shown", ownCredit > 100)

    ' The web loading screen's wordmark
    Dim mark = SplashScreen.EngineWordmark()
    Dim filled = 0, whiteish = 0, disc = 0
    For y = 0 To mark.Height - 1
      For x = 0 To mark.Width - 1
        Dim p = mark.GetPixel(x, y)
        If p.A = 0 Then Continue For
        filled += 1
        If p.R > 220 AndAlso p.G > 220 Then whiteish += 1
        If p.R = &HF AndAlso p.G = &H4C AndAlso p.B = &H8A Then disc += 1
      Next
    Next
    Console.WriteLine("     wordmark {0}x{1}, filled {2}, white {3}, disc {4}", mark.Width, mark.Height, filled, whiteish, disc)
    Check("the wordmark is 240 x 62 with a transparent background and the lettering, disc and blocks in it", mark.Width = 240 AndAlso mark.Height = 62 AndAlso filled > 1500 AndAlso filled < 2500 AndAlso whiteish > 100 AndAlso disc > 50)
  End Sub

End Module
