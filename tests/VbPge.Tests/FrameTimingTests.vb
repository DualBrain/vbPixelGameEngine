Imports System.Threading
Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' The frame rate limit and the longest step an update is given.
Friend Module FrameTimingTests

  ' Runs a game for some frames on the windowless backend and returns how long it took; steps gets what each frame was told about time
  Private Function RunTimed(frames As Integer, maxFps As Integer, maxStep As Single, onFrame As Action(Of ScriptGame, Integer), steps As List(Of Single)) As TimeSpan
    Dim renderer As New HeadlessRenderer
    Dim game As New ScriptGame With {.Frames = frames}
    game.Frame = Sub(g, n)
                   steps.Add(g.GetElapsedTime())
                   onFrame?.Invoke(g, n)
                 End Sub
    game.MaxFPS = maxFps
    game.MaxElapsedTime = maxStep
    game.Construct(32, 16, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() renderer)
    Dim clock = Stopwatch.StartNew()
    game.Start()
    Return clock.Elapsed
  End Function

  Public Sub Run()
    Check("frame timing: no limit by default", New ScriptGame().MaxFPS = 0 AndAlso New ScriptGame().MaxElapsedTime = 0)

    ' Limited to 100 frames a second, 31 frames take at least 30 intervals, however fast the game is
    Dim steps As New List(Of Single)
    Dim limited = RunTimed(31, 100, 0, Nothing, steps)
    Check("frame timing: MaxFPS holds the rate down", limited.TotalSeconds >= 0.28)
    Check("frame timing: MaxFPS does not make the frames much slower than asked", limited.TotalSeconds < 0.6)
    steps.RemoveAt(0) ' the first frame has no frame before it
    Check("frame timing: each step is about one interval", steps.All(Function(s) s >= 0.008F))

    ' Without a limit the same frames run at once
    Dim free = RunTimed(31, 0, 0, Nothing, New List(Of Single))
    Check("frame timing: without MaxFPS the frames are not held back", free.TotalSeconds < limited.TotalSeconds)

    ' A stall of 0.3 s: the next step is the real one, or the longest allowed
    Dim real As New List(Of Single)
    RunTimed(4, 0, 0, Sub(g, n) If n = 2 Then Thread.Sleep(300), real)
    Check("frame timing: a stall gives one long step when there is no limit", real.Count = 4 AndAlso real(2) >= 0.29F)
    Dim clamped As New List(Of Single)
    RunTimed(4, 0, 0.1F, Sub(g, n) If n = 2 Then Thread.Sleep(300), clamped)
    Check("frame timing: MaxElapsedTime holds the step to the longest allowed", clamped.Count = 4 AndAlso Math.Abs(clamped(2) - 0.1F) < 0.0001F)
    Check("frame timing: MaxElapsedTime leaves ordinary steps alone", clamped(1) < 0.1F AndAlso clamped(3) < 0.1F)
  End Sub

End Module
