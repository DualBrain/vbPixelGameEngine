Imports System.Runtime.InteropServices
Imports VbPixelGameEngine
Imports VbPge.Tests.Harness

' The same decal scene drawn twice: put together by the engine on the CPU (the windowless backend) and drawn by the OpenGL 3.3
' renderer on the GPU. The two must agree to within the small differences between a software and a hardware rasterizer.
' Reading the window back uses opengl32 (OpenGL) or GDI (Direct3D 11), so this runs on Windows only.
Friend Module GpuDecalTests

  <DllImport("opengl32.dll", EntryPoint:="glReadBuffer")> Private Sub glReadBufferWindows(mode As UInteger)
  End Sub
  <DllImport("opengl32.dll", EntryPoint:="glReadPixels")> Private Sub glReadPixelsWindows(x As Integer, y As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, pixels As Byte())
  End Sub
  <DllImport("libGL.so.1", EntryPoint:="glReadBuffer")> Private Sub glReadBufferLinux(mode As UInteger)
  End Sub
  <DllImport("libGL.so.1", EntryPoint:="glReadPixels")> Private Sub glReadPixelsLinux(x As Integer, y As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, pixels As Byte())
  End Sub

  Private Sub glReadBuffer(mode As UInteger)
    If OperatingSystem.IsWindows() Then glReadBufferWindows(mode) Else glReadBufferLinux(mode)
  End Sub

  Private Sub glReadPixels(x As Integer, y As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, pixels As Byte())
    If OperatingSystem.IsWindows() Then glReadPixelsWindows(x, y, width, height, format, type, pixels) Else glReadPixelsLinux(x, y, width, height, format, type, pixels)
  End Sub

  <DllImport("user32.dll")> Private Function GetDC(hwnd As IntPtr) As IntPtr
  End Function
  <DllImport("user32.dll")> Private Function ReleaseDC(hwnd As IntPtr, dc As IntPtr) As Integer
  End Function
  <DllImport("gdi32.dll")> Private Function CreateCompatibleDC(dc As IntPtr) As IntPtr
  End Function
  <DllImport("gdi32.dll")> Private Function CreateCompatibleBitmap(dc As IntPtr, width As Integer, height As Integer) As IntPtr
  End Function
  <DllImport("gdi32.dll")> Private Function SelectObject(dc As IntPtr, obj As IntPtr) As IntPtr
  End Function
  <DllImport("gdi32.dll")> Private Function BitBlt(dest As IntPtr, x As Integer, y As Integer, w As Integer, h As Integer, src As IntPtr, sx As Integer, sy As Integer, rop As UInteger) As Boolean
  End Function
  <DllImport("gdi32.dll")> Private Function GetDIBits(dc As IntPtr, bitmap As IntPtr, start As UInteger, lines As UInteger, bits As Byte(), ByRef info As BitmapInfo, usage As UInteger) As Integer
  End Function
  <DllImport("gdi32.dll")> Private Function DeleteObject(obj As IntPtr) As Boolean
  End Function
  <DllImport("gdi32.dll")> Private Function DeleteDC(dc As IntPtr) As Boolean
  End Function

  <StructLayout(LayoutKind.Sequential)>
  Private Structure BitmapInfo
    Public Size As UInteger
    Public Width, Height As Integer
    Public Planes, BitCount As UShort
    Public Compression, SizeImage As UInteger
    Public XPels, YPels As Integer
    Public ColorsUsed, ColorsImportant As UInteger
  End Structure

  ' What both capturing renderers tell the comparison
  Private Interface IGrab
    Inherits IRenderer
    ReadOnly Property Pixels As Byte()
    ReadOnly Property GrabWidth As Integer
    ReadOnly Property GrabHeight As Integer
    ReadOnly Property UsedGpuDecals As Boolean
  End Interface

  ' A renderer (Direct3D 11 or the Windows OpenGL one) that, after each frame, copies the window's pixels with GDI. They are kept the way OpenGL gives
  ' them (R, G, B, A bytes, the bottom row first), so the comparison does not care which renderer it was.
  Private NotInheritable Class CaptureGdi
    Implements IGrab, IDecalRenderer, IHardware3DRenderer, IManualRenderer

    Private ReadOnly m_inner As IRenderer
    Private m_window As IntPtr
    Private m_pixels As Byte()
    Private m_width, m_height As Integer
    Private m_used As Boolean

    Public Sub New(inner As IRenderer)
      m_inner = inner
    End Sub

    Public ReadOnly Property Pixels As Byte() Implements IGrab.Pixels
      Get
        Return m_pixels
      End Get
    End Property
    Public ReadOnly Property GrabWidth As Integer Implements IGrab.GrabWidth
      Get
        Return m_width
      End Get
    End Property
    Public ReadOnly Property GrabHeight As Integer Implements IGrab.GrabHeight
      Get
        Return m_height
      End Get
    End Property
    Public ReadOnly Property UsedGpuDecals As Boolean Implements IGrab.UsedGpuDecals
      Get
        Return m_used
      End Get
    End Property

    Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice
      m_window = CType(platform, IWin32Window).WindowHandle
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
      m_used = False
      Grab(view)
    End Sub

    Public Sub DisplayLayers(layers As IReadOnlyList(Of LayerDesc), view As RenderView) Implements IDecalRenderer.DisplayLayers
      CType(m_inner, IDecalRenderer).DisplayLayers(layers, view)
      m_used = True
      Grab(view)
    End Sub

    Private m_manualView As RenderView

    Public Sub BeginManualFrame(view As RenderView) Implements IManualRenderer.BeginManualFrame
      m_manualView = view
      CType(m_inner, IManualRenderer).BeginManualFrame(view)
    End Sub

    Public Sub SetViewport(x As Integer, y As Integer, width As Integer, height As Integer, clear As Boolean) Implements IManualRenderer.SetViewport
      CType(m_inner, IManualRenderer).SetViewport(x, y, width, height, clear)
    End Sub

    Public Sub DrawLayer(layer As LayerDesc, refresh As Boolean) Implements IManualRenderer.DrawLayer
      CType(m_inner, IManualRenderer).DrawLayer(layer, refresh)
    End Sub

    Public Sub DrawTasks(tasks As IReadOnlyList(Of GPUTask)) Implements IManualRenderer.DrawTasks
      CType(m_inner, IManualRenderer).DrawTasks(tasks)
    End Sub

    Public Sub EndManualFrame() Implements IManualRenderer.EndManualFrame
      CType(m_inner, IManualRenderer).EndManualFrame()
      m_used = True
      Grab(m_manualView)
    End Sub

    Private Sub Grab(view As RenderView)
      Dim w = view.ViewWidth, h = view.ViewHeight
      Dim screen = GetDC(m_window)
      Dim memory = CreateCompatibleDC(screen)
      Dim bitmap = CreateCompatibleBitmap(screen, view.WindowWidth, view.WindowHeight)
      Dim old = SelectObject(memory, bitmap)
      BitBlt(memory, 0, 0, view.WindowWidth, view.WindowHeight, screen, 0, 0, &HCC0020UI Or &H40000000UI)
      Dim info As New BitmapInfo With {.Size = CUInt(Marshal.SizeOf(Of BitmapInfo)), .Width = view.WindowWidth, .Height = -view.WindowHeight, .Planes = 1, .BitCount = 32}
      Dim bgra(view.WindowWidth * view.WindowHeight * 4 - 1) As Byte
      GetDIBits(memory, bitmap, 0UI, CUInt(view.WindowHeight), bgra, info, 0UI)
      SelectObject(memory, old)
      DeleteObject(bitmap)
      DeleteDC(memory)
      ReleaseDC(m_window, screen)

      Dim out(w * h * 4 - 1) As Byte
      For y = 0 To h - 1
        For x = 0 To w - 1
          Dim i = ((y + view.ViewY) * view.WindowWidth + x + view.ViewX) * 4
          Dim o = ((h - 1 - y) * w + x) * 4
          out(o) = bgra(i + 2) : out(o + 1) = bgra(i + 1) : out(o + 2) = bgra(i) : out(o + 3) = 255
        Next
      Next
      m_width = w : m_height = h : m_pixels = out
    End Sub
  End Class

  ' The window system's part of an OpenGL context, passed on, except that just before each frame is swapped to the front its pixels
  ' (the back buffer: what the frame drew) are read
  Private NotInheritable Class ReadbackContext
    Implements IGlContext

    Private ReadOnly m_real As IGlContext
    Public View As RenderView
    Public Pixels As Byte()
    Public Width, Height As Integer

    Public Sub New()
      m_real = If(OperatingSystem.IsWindows(), CType(New WglContext, IGlContext), New GlxContext)
    End Sub

    Public Function Create(platform As IPlatform) As Boolean Implements IGlContext.Create
      Return m_real.Create(platform)
    End Function

    Public ReadOnly Property IsCreated As Boolean Implements IGlContext.IsCreated
      Get
        Return m_real.IsCreated
      End Get
    End Property

    Public Function GetProcAddress(name As String) As IntPtr Implements IGlContext.GetProcAddress
      Return m_real.GetProcAddress(name)
    End Function

    Public Sub SetSwapInterval(interval As Integer) Implements IGlContext.SetSwapInterval
      m_real.SetSwapInterval(interval)
    End Sub

    Public Sub SwapBuffers() Implements IGlContext.SwapBuffers
      glReadBuffer(&H405UI)
      Width = View.ViewWidth
      Height = View.ViewHeight
      Dim buffer(Width * Height * 4 - 1) As Byte
      glReadPixels(View.ViewX, View.ViewY, Width, Height, &H1908UI, &H1401UI, buffer)
      Pixels = buffer
      m_real.SwapBuffers()
    End Sub

    Public Sub Destroy() Implements IGlContext.Destroy
      m_real.Destroy()
    End Sub
  End Class

  ' A renderer that passes everything to the real one and keeps what each frame drew
  Private NotInheritable Class Capture
    Implements IGrab, IDecalRenderer, IHardware3DRenderer, IManualRenderer

    Private ReadOnly m_context As New ReadbackContext
    Private ReadOnly m_inner As Gl33Renderer
    Public UsedGpuDecals As Boolean

    Private ReadOnly Property IGrab_Pixels As Byte() Implements IGrab.Pixels
      Get
        Return m_context.Pixels
      End Get
    End Property
    Private ReadOnly Property IGrab_Width As Integer Implements IGrab.GrabWidth
      Get
        Return m_context.Width
      End Get
    End Property
    Private ReadOnly Property IGrab_Height As Integer Implements IGrab.GrabHeight
      Get
        Return m_context.Height
      End Get
    End Property
    Private ReadOnly Property IGrab_Used As Boolean Implements IGrab.UsedGpuDecals
      Get
        Return UsedGpuDecals
      End Get
    End Property

    Public Sub New()
      m_inner = New Gl33Renderer(m_context)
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
      m_context.View = view
      m_inner.DisplayFrame(frame, view)
      UsedGpuDecals = False
    End Sub

    Public Sub DisplayLayers(layers As IReadOnlyList(Of LayerDesc), view As RenderView) Implements IDecalRenderer.DisplayLayers
      m_context.View = view
      m_inner.DisplayLayers(layers, view)
      UsedGpuDecals = True
    End Sub

    Public Sub BeginManualFrame(view As RenderView) Implements IManualRenderer.BeginManualFrame
      m_context.View = view
      m_inner.BeginManualFrame(view)
    End Sub

    Public Sub SetViewport(x As Integer, y As Integer, width As Integer, height As Integer, clear As Boolean) Implements IManualRenderer.SetViewport
      m_inner.SetViewport(x, y, width, height, clear)
    End Sub

    Public Sub DrawLayer(layer As LayerDesc, refresh As Boolean) Implements IManualRenderer.DrawLayer
      m_inner.DrawLayer(layer, refresh)
    End Sub

    Public Sub DrawTasks(tasks As IReadOnlyList(Of GPUTask)) Implements IManualRenderer.DrawTasks
      m_inner.DrawTasks(tasks)
    End Sub

    Public Sub EndManualFrame() Implements IManualRenderer.EndManualFrame
      m_inner.EndManualFrame()
      UsedGpuDecals = True
    End Sub
  End Class

  Public Sub Run()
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

    Dim decals As Action(Of ScriptGame, Integer) = Sub(g, n) TransformedViewTests.DrawDecalScene(g, decal, white)
    Dim scene3D As Action(Of ScriptGame, Integer) = Sub(g, n) Hardware3DTests.DrawScene(g, decal)
    Dim w3 = Hardware3DTests.SceneWidth, h3 = Hardware3DTests.SceneHeight
    Dim manual3D As Action(Of ScriptGame, Integer) = Sub(g, n) ManualRenderingTests.DrawManually(g, decal)
    Compare("OpenGL 3.3 decals", 160, 120, decals, New Capture)
    Compare("OpenGL 3.3 hardware 3D", w3, h3, scene3D, New Capture)
    Compare("OpenGL 3.3 manually rendered hardware 3D", w3, h3, scene3D, New Capture, manual3D)
    RunRegions("OpenGL 3.3", New Capture)
    If Not OperatingSystem.IsWindows() Then Return
    Compare("Direct3D 11 decals", 160, 120, decals, New CaptureGdi(New D3d11Renderer))
    Compare("Direct3D 11 hardware 3D", w3, h3, scene3D, New CaptureGdi(New D3d11Renderer))
    Compare("Direct3D 11 manually rendered hardware 3D", w3, h3, scene3D, New CaptureGdi(New D3d11Renderer), manual3D)
    RunRegions("Direct3D 11", New CaptureGdi(New D3d11Renderer))
    Compare("Windows OpenGL (WGL) decals", 160, 120, decals, New CaptureGdi(New WglRenderer))
    Compare("Windows OpenGL (WGL) hardware 3D", w3, h3, scene3D, New CaptureGdi(New WglRenderer))
    Compare("Windows OpenGL (WGL) manually rendered hardware 3D", w3, h3, scene3D, New CaptureGdi(New WglRenderer), manual3D)
    RunRegions("Windows OpenGL (WGL)", New CaptureGdi(New WglRenderer))
  End Sub

  ' A program that draws a frame in regions of the window, on a GPU renderer: what each region of the window shows
  Private Sub RunRegions(name As String, capture As IGrab)
    Dim game As New ScriptGame With {.Frames = 4, .Frame = Sub(g, n) ManualRenderingTests.DrawRegions(g)}
    If Not game.Construct(160, 120, 1, 1) Then
      Skip("manual rendering: " & name, "the window could not be made")
      Return
    End If
    game.Backend = New Backend("capture", Function() Backend.Find("gl33").CreatePlatform(), Function() CType(capture, IRenderer))
    game.Start()
    If capture.Pixels Is Nothing Then
      Skip("manual rendering: " & name, "nothing was captured")
      Return
    End If
    Check("manual rendering is supported (" & name & ")", game.IsManualRenderingSupported)
    ' The capture keeps the bottom row first, as OpenGL gives it
    Dim pixels = capture.Pixels, w = capture.GrabWidth, h = capture.GrabHeight
    ManualRenderingTests.CheckRegions(name, w, h, Function(x, y)
                                                    Dim o = ((h - 1 - y) * w + x) * 4
                                                    Return New Pixel(pixels(o), pixels(o + 1), pixels(o + 2), 255)
                                                  End Function)
  End Sub

  ' Draws a scene in software (the windowless backend) and on the GPU, and compares the two
  Private Sub Compare(name As String, width As Integer, height As Integer, scene As Action(Of ScriptGame, Integer), capture As IGrab, Optional gpuScene As Action(Of ScriptGame, Integer) = Nothing)
    Dim software = RunHeadless(width, height, scene)

    Dim game As New ScriptGame With {.Frames = 4, .Frame = If(gpuScene, scene)}
    If Not game.Construct(width, height, 1, 1) Then
      Skip("GPU against software: " & name, "the window could not be made")
      Return
    End If
    game.Backend = New Backend("capture", Function() Backend.Find("gl33").CreatePlatform(), Function() CType(capture, IRenderer))
    game.Start()

    If capture.Pixels Is Nothing Then
      Skip("GPU against software: " & name, "nothing was captured")
      Return
    End If
    Check("the " & name & " were drawn by the GPU", capture.UsedGpuDecals)
    Check("the window is the size of the screen (" & name & ")", capture.GrabWidth = width AndAlso capture.GrabHeight = height)

    ' glReadPixels starts at the bottom row
    Dim different = 0
    For y = 0 To height - 1
      For x = 0 To width - 1
        Dim o = ((height - 1 - y) * width + x) * 4
        Dim s = software.GetPixel(x, y)
        If Math.Abs(CInt(s.R) - capture.Pixels(o)) > 32 OrElse Math.Abs(CInt(s.G) - capture.Pixels(o + 1)) > 32 OrElse Math.Abs(CInt(s.B) - capture.Pixels(o + 2)) > 32 Then different += 1
      Next
    Next
    Console.WriteLine("     {0} of {1} pixels differ by more than 32", different, width * height)
    Check("the GPU and software " & name & " agree (under 2% of pixels differ)", different < width * height * 2 \ 100)
  End Sub

End Module
