Imports System.Threading
Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' On a real window, the window's thread reports input while the engine thread runs the frames. These tests play the window's part from
' another thread, as fast as it can go, and check what the frames see.
Friend Module InputThreadTests

  Private Const ScreenSize As Integer = 200

  Public Sub Run()
    Dim frames = 40000
    Dim wheelSent As Long
    Dim wheelSeen As Long
    Dim spuriousReleases = 0
    Dim spuriousPresses = 0
    Dim tornMouse = 0
    Dim outOfRange = 0
    Dim buttonSpurious = 0
    Dim keyFrames = 0

    Dim host As IEngineHost = Nothing
    Dim hammer As Thread = Nothing
    Dim stop_ As Integer
    Dim wasHeld = False
    Dim buttonHeld = False
    Dim startedAt = Stopwatch.StartNew()

    Dim game As New ScriptGame With {.Frames = frames}
    game.Frame = Sub(g, n)
                   If n = 1 Then
                     hammer = New Thread(Sub()
                                           Dim i = 0
                                           While Volatile.Read(stop_) = 0
                                             i += 1
                                             host.UpdateKey(PixelGameEngine.Key.A, True)
                                             host.UpdateKey(PixelGameEngine.Key.A, False)
                                             host.UpdateKey(PixelGameEngine.Key.A, True)
                                             host.UpdateMouseButton(0, True)
                                             host.UpdateMouseButton(0, False)
                                             ' Positions run past the edge of the window, so the engine has to pull them back in
                                             Dim p = i Mod 300
                                             host.UpdateMouse(p, p)
                                             host.UpdateMouseWheel(1)
                                             wheelSent += 1
                                             host.UpdateKey(PixelGameEngine.Key.A, False)
                                           End While
                                         End Sub)
                     hammer.IsBackground = True
                     hammer.Start()
                   End If

                   Dim k = g.GetKey(PixelGameEngine.Key.A)
                   ' A release can only follow a key that was held, and a press only one that was not
                   If k.Released AndAlso Not wasHeld Then spuriousReleases += 1
                   If k.Pressed AndAlso wasHeld Then spuriousPresses += 1
                   wasHeld = k.Held
                   If k.Pressed OrElse k.Released Then keyFrames += 1

                   Dim b = g.GetMouse(0)
                   If b.Released AndAlso Not buttonHeld Then buttonSpurious += 1
                   buttonHeld = b.Held

                   Dim mx = g.GetMouseX(), my = g.GetMouseY()
                   If mx <> my Then tornMouse += 1
                   If mx < 0 OrElse my < 0 OrElse mx >= ScreenSize OrElse my >= ScreenSize Then outOfRange += 1

                   wheelSeen += g.GetMouseWheel()

                   ' Near the end, the window's thread stops, and the last frames pick up what is left
                   If n = frames - 4 Then
                     Volatile.Write(stop_, 1)
                     hammer.Join()
                   End If
                 End Sub
    game.Construct(ScreenSize, ScreenSize, 1, 1)
    game.Backend = New Backend("Headless", Function() New HeadlessPlatform(Sub(h, n) host = h), Function() New HeadlessRenderer)
    game.Start()
    Console.WriteLine("  {0} frames in {1:0.0} s; the window thread sent {2} wheel notches; {3} frames saw a key press or release", frames, startedAt.Elapsed.TotalSeconds, wheelSent, keyFrames)

    Check("input threads: no wheel notch is lost between the window thread and the frames", wheelSeen = wheelSent)
    Check("input threads: a key is never reported released when it was not held", spuriousReleases = 0)
    Check("input threads: a key is never reported pressed twice running", spuriousPresses = 0)
    Check("input threads: a mouse button is never reported released when it was not held", buttonSpurious = 0)
    Check("input threads: the mouse position is never torn between x and y", tornMouse = 0)
    Check("input threads: the mouse position is never outside the screen", outOfRange = 0)
  End Sub

End Module
