Imports System.Runtime.InteropServices
Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' The same decal scene drawn twice: put together by the engine on the CPU (the windowless backend) and drawn by the OpenGL 3.3
' renderer on the GPU. The two must agree to within the small differences between a software and a hardware rasterizer.
' Reading the window back uses opengl32, so this runs on Windows only.
Friend Module GpuDecalTests

  <DllImport("opengl32.dll")> Private Sub glReadBuffer(mode As UInteger)
  End Sub
  <DllImport("opengl32.dll")> Private Sub glReadPixels(x As Integer, y As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, pixels As Byte())
  End Sub

  ' A renderer that passes everything to the real one and, after each frame, reads what is in the window
  Private NotInheritable Class Capture
    Implements IRenderer, IDecalRenderer

    Private ReadOnly m_inner As Gl33Renderer
    Public Pixels As Byte()
    Public Width, Height As Integer
    Public UsedGpuDecals As Boolean

    Public Sub New()
      m_inner = New Gl33Renderer
    End Sub

    Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice
      Return m_inner.CreateDevice(platform, screenWidth, screenHeight, fullScreen, vsync)
    End Function

    Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
      m_inner.DestroyDevice()
    End Sub

    Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
      m_inner.ClearBuffer()
    End Sub

    Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame
      m_inner.DisplayFrame(frame, view)
      UsedGpuDecals = False
      Grab(view)
    End Sub

    Public Sub DisplayLayers(layers As IReadOnlyList(Of LayerDesc), view As RenderView) Implements IDecalRenderer.DisplayLayers
      m_inner.DisplayLayers(layers, view)
      UsedGpuDecals = True
      Grab(view)
    End Sub

    ' The frame was just swapped to the front
    Private Sub Grab(view As RenderView)
      glReadBuffer(&H404UI)
      Width = view.ViewWidth
      Height = view.ViewHeight
      Dim buffer(Width * Height * 4 - 1) As Byte
      glReadPixels(view.ViewX, view.ViewY, Width, Height, &H1908UI, &H1401UI, buffer)
      Pixels = buffer
    End Sub
  End Class

  Public Sub Run()
    If Not OperatingSystem.IsWindows() Then
      Skip("GPU decals against software decals", "reading the window back is written for Windows")
      Return
    End If
    If Backend.Find("gl33") Is Nothing Then
      Skip("GPU decals against software decals", "no OpenGL 3.3 backend")
      Return
    End If

    Dim picture As New Sprite(2, 2)
    picture.SetPixel(0, 0, Presets.Red) : picture.SetPixel(1, 0, Presets.Green)
    picture.SetPixel(0, 1, Presets.Blue) : picture.SetPixel(1, 1, Presets.White)
    Dim decal As New Decal(picture)
    Dim whiteSprite As New Sprite(1, 1)
    whiteSprite.SetPixel(0, 0, Presets.White)
    Dim white As New Decal(whiteSprite)

    Dim software = RunHeadless(160, 120, Sub(g, n) TransformedViewTests.DrawDecalScene(g, decal, white))

    Dim capture As New Capture
    Dim game As New ScriptGame With {.Frames = 4, .Frame = Sub(g, n) TransformedViewTests.DrawDecalScene(g, decal, white)}
    If Not game.Construct(160, 120, 1, 1) Then
      Skip("GPU decals against software decals", "the window could not be made")
      Return
    End If
    game.Backend = New Backend("gl33 capture", Function() New WindowsPlatform, Function() capture)
    game.Start()

    If capture.Pixels Is Nothing Then
      Skip("GPU decals against software decals", "nothing was captured")
      Return
    End If
    Check("the decals were drawn by the GPU", capture.UsedGpuDecals)
    Check("the window is the size of the screen", capture.Width = 160 AndAlso capture.Height = 120)

    ' glReadPixels starts at the bottom row
    Dim different = 0
    For y = 0 To 119
      For x = 0 To 159
        Dim o = ((119 - y) * 160 + x) * 4
        Dim s = software.GetPixel(x, y)
        If Math.Abs(CInt(s.R) - capture.Pixels(o)) > 32 OrElse Math.Abs(CInt(s.G) - capture.Pixels(o + 1)) > 32 OrElse Math.Abs(CInt(s.B) - capture.Pixels(o + 2)) > 32 Then different += 1
      Next
    Next
    Console.WriteLine("     {0} of {1} pixels differ by more than 32", different, 160 * 120)
    Check("the GPU and software decals agree (under 2% of pixels differ)", different < 160 * 120 * 2 \ 100)
  End Sub

End Module
