Imports VbPixelGameEngine

' Tests for vbPixelGameEngine. Run from the repository root:
'
'   dotnet run --project tests/VbPge.Tests            the tests that need no window or graphics card
'   dotnet run --project tests/VbPge.Tests -- --gpu   also the ones that open a window on the OpenGL 3.3 backend (shaders, GPU decals)
'
' The exit code is 0 when everything that ran passed.
Friend Module Program

  Function Main(args As String()) As Integer
    Dim gpu = args.Contains("--gpu")

    Console.WriteLine("== Public surface")
    PublicSurfaceTests.Run()

    Console.WriteLine("== SpecBAS pen and coordinate window")
    SpecBasPenTests.Run()

    Console.WriteLine("== Extension hooks and SplashScreen")
    SplashScreenTests.Run()

    Console.WriteLine("== RayCastWorld")
    RayCastWorldTests.Run()

    Console.WriteLine("== TransformedView")
    TransformedViewTests.Run()

    Console.WriteLine("== Utilities: Palette, Camera2D, Animate2D")
    UtilityTests.Run()

    Console.WriteLine("== GameMode")
    GameModeTests.Run()

    Console.WriteLine("== Geometry2D")
    GeometryTests.Run()
    GeometryTests.ReflectChecks()

    Console.WriteLine("== QuadTree")
    QuadTreeTests.Run()

    Console.WriteLine("== Container")
    ContainerTests.Run()

    Console.WriteLine("== Frame rate limit and longest step")
    FrameTimingTests.Run()

    Console.WriteLine("== Draw metrics")
    DrawMetricsTests.Run()

    Console.WriteLine("== Decal pieces reused")
    DecalPoolingTests.Run()

    Console.WriteLine("== Tint")
    TintTests.Run()

    Console.WriteLine("== Input from another thread")
    InputThreadTests.Run()

    Console.WriteLine("== Engines running together")
    MultiEngineTests.Run()

    Console.WriteLine("== Window modes")
    WindowModeTests.Run()
    BehaviorTests.Run()

    Console.WriteLine("== Font golden")
    FontGoldenTests.Run()

    Console.WriteLine("== TrueType")
    TrueTypeTests.Run()

    Console.WriteLine("== Gfx3D")
    Gfx3DTests.Run()
    Gfx3DRenderTests.Run()
    ModalDialogTests.Run()
    QuickGuiInputTests.Run()

    Console.WriteLine("== QuickGui")
    QuickGuiTests.Run()

    Console.WriteLine("== PopUpMenu")
    PopUpMenuTests.Run()

    Console.WriteLine("== Gfx2D")
    Gfx2DTests.Run()

    Console.WriteLine("== Hardware3D utility")
    Hardware3DUtilityTests.Run()

    Console.WriteLine("== Hardware 3D (software rasterizer)")
    Hardware3DTests.Run()

    Console.WriteLine("== Manual rendering without a renderer that can")
    ManualRenderingTests.Run()

    If gpu Then
      Console.WriteLine("== Shaders (OpenGL 3.3)")
      ShaderTests.Run()
      Console.WriteLine("== GPU against software: decals and hardware 3D")
      GpuDecalTests.Run()
      Console.WriteLine("== Draw metrics on the GPU")
      DrawMetricsTests.RunOnGpu()
    Else
      Harness.Skip("Shaders and GPU decals", "add --gpu to run these; they open a window")
    End If

    Console.WriteLine()
    Console.WriteLine("{0} passed, {1} failed, {2} skipped", Harness.Passed, Harness.Failures, Harness.Skipped)
    Return If(Harness.Failures = 0, 0, 1)
  End Function

End Module
