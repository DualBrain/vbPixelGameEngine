Imports System.Threading
Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' Engines that run at the same time in one process (one per window) must not stop, or find, one another.
Friend Module MultiEngineTests

  Private Function Start(frames As Integer, onFrame As Action(Of ScriptGame, Integer)) As (Game As ScriptGame, Thread As Thread)
    Dim game As New ScriptGame With {.Frames = frames, .Frame = onFrame}
    game.Construct(32, 16, 1, 1)
    Dim renderer As New HeadlessRenderer
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return), Function() renderer)
    Dim t As New Thread(Sub() game.Start()) With {.IsBackground = True}
    t.Start()
    Return (game, t)
  End Function

  ' A game on the windowless backend that does (or does not) say it can run beside other engines
  Private Function StartOn(frames As Integer, supportsMultiple As Boolean, onFrame As Action(Of ScriptGame, Integer)) As (Game As ScriptGame, Thread As Thread, Result As PixelGameEngine.RCode())
    Dim game As New ScriptGame With {.Frames = frames, .Frame = onFrame}
    game.Construct(32, 16, 1, 1)
    Dim renderer As New HeadlessRenderer
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(host, n) Return) With {.SupportsMultipleEngines = supportsMultiple}, Function() renderer)
    Dim result(0) As PixelGameEngine.RCode
    Dim t As New Thread(Sub() result(0) = game.Start()) With {.IsBackground = True}
    t.Start()
    Return (game, t, result)
  End Function

  Private Sub RunSupportFlag()
    ' What the backend said is what the engine reports
    Dim yes, no As Boolean
    Dim before = New ScriptGame().SupportsMultipleEngines()
    StartOn(2, True, Sub(g, n) yes = g.SupportsMultipleEngines()).Thread.Join(10000)
    StartOn(2, False, Sub(g, n) no = g.SupportsMultipleEngines()).Thread.Join(10000)
    Check("support flag: false before a backend has been chosen", Not before)
    Check("support flag: a backend that says yes is reported as yes", yes)
    Check("support flag: a backend that does not say is reported as no", Not no)

    ' A backend that cannot share runs alone, and again after the engine before it has ended
    Dim first = StartOn(2, False, Sub(g, n) Return)
    first.Thread.Join(10000)
    Dim second = StartOn(2, False, Sub(g, n) Return)
    second.Thread.Join(10000)
    Check("support flag: engines on a backend that cannot share run one after another", first.Result(0) = PixelGameEngine.RCode.Ok AndAlso second.Result(0) = PixelGameEngine.RCode.Ok)

    ' ...but not beside another engine, whichever of the two cannot share
    Dim running = 0
    Dim holder = StartOn(100000, False, Sub(g, n)
                                          running = n
                                          Thread.Sleep(1)
                                        End Sub)
    SpinWait.SpinUntil(Function() running > 2, 10000)
    Dim refused = StartOn(2, True, Sub(g, n) Return)
    refused.Thread.Join(10000)
    Check("support flag: an engine is refused beside one on a backend that cannot share", refused.Result(0) = PixelGameEngine.RCode.Fail AndAlso running > 2)
    Dim refused2 = StartOn(2, False, Sub(g, n) Return)
    refused2.Thread.Join(10000)
    Check("support flag: a backend that cannot share is refused beside another engine", refused2.Result(0) = PixelGameEngine.RCode.Fail)
    holder.Game.Frames = 1 ' lets the holder end
    holder.Thread.Join(10000)
    Dim after = StartOn(2, True, Sub(g, n) Return)
    after.Thread.Join(10000)
    Check("support flag: once the other engine has ended, an engine starts again", after.Result(0) = PixelGameEngine.RCode.Ok)
  End Sub

  Public Sub Run()
    RunSupportFlag()
    ' A stops after 3 frames while B has 200 frames to run: B must still get all of them
    Dim bFrames = 0
    Dim aSeen As PixelGameEngine = Nothing
    Dim bSeen As PixelGameEngine = Nothing
    Dim b = Start(200, Sub(g, n)
                         bFrames = n
                         If n = 1 Then bSeen = g
                         Thread.Sleep(1)
                       End Sub)
    Dim a = Start(3, Sub(g, n)
                       If n = 1 Then aSeen = g
                     End Sub)
    a.Thread.Join(10000)
    b.Thread.Join(20000)
    Check("multiple engines: one that ends does not stop the others", bFrames = 200)
    Check("multiple engines: each engine's thread was its own", aSeen Is a.Game AndAlso bSeen Is b.Game)
  End Sub

End Module
