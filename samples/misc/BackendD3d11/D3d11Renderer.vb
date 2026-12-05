Imports System.Runtime.InteropServices
Imports VbPixelGameEngine

' A Direct3D 11 renderer, written against the COM interfaces directly (no wrapper library). The frame is uploaded to a
' texture each frame and a single triangle covering the viewport samples it with nearest neighbor filtering. The shaders
' are compiled at start up by d3dcompiler_47.dll, which ships with Windows. The window comes from the platform through
' IWin32Window. Windows only: Direct3D does not exist anywhere else.

''' <summary>Draws the screen into a Win32 window with Direct3D 11.</summary>
Friend NotInheritable Class D3d11Renderer
  Implements IRenderer

  Private Const DXGI_FORMAT_R8G8B8A8_UNORM As UInteger = 28UI
  Private Const DXGI_USAGE_RENDER_TARGET_OUTPUT As UInteger = &H20UI
  Private Const DXGI_MWA_NO_ALT_ENTER As UInteger = 2UI
  Private Const D3D_DRIVER_TYPE_HARDWARE As Integer = 1
  Private Const D3D_DRIVER_TYPE_WARP As Integer = 5
  Private Const D3D11_SDK_VERSION As UInteger = 7UI
  Private Const D3D11_BIND_SHADER_RESOURCE As UInteger = 8UI
  Private Const D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST As UInteger = 4UI

  Private Const Hlsl As String =
    "struct VOut { float4 pos : SV_Position; float2 uv : TEXCOORD0; };" & vbLf &
    "VOut vs(uint id : SV_VertexID) {" & vbLf &
    "  VOut o; float2 uv = float2((id << 1) & 2, id & 2);" & vbLf &
    "  o.pos = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1); o.uv = uv; return o; }" & vbLf &
    "Texture2D tex : register(t0); SamplerState smp : register(s0);" & vbLf &
    "float4 ps(VOut i) : SV_Target { return tex.Sample(smp, i.uv); }"

  <StructLayout(LayoutKind.Sequential)>
  Private Structure SwapChainDesc
    Public Width As UInteger
    Public Height As UInteger
    Public RefreshNumerator As UInteger
    Public RefreshDenominator As UInteger
    Public Format As UInteger
    Public ScanlineOrdering As UInteger
    Public Scaling As UInteger
    Public SampleCount As UInteger
    Public SampleQuality As UInteger
    Public BufferUsage As UInteger
    Public BufferCount As UInteger
    Public OutputWindow As IntPtr
    Public Windowed As Integer
    Public SwapEffect As UInteger
    Public Flags As UInteger
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure Texture2DDesc
    Public Width As UInteger
    Public Height As UInteger
    Public MipLevels As UInteger
    Public ArraySize As UInteger
    Public Format As UInteger
    Public SampleCount As UInteger
    Public SampleQuality As UInteger
    Public Usage As UInteger
    Public BindFlags As UInteger
    Public CpuAccessFlags As UInteger
    Public MiscFlags As UInteger
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure SamplerDesc
    Public Filter As UInteger
    Public AddressU As UInteger
    Public AddressV As UInteger
    Public AddressW As UInteger
    Public MipLodBias As Single
    Public MaxAnisotropy As UInteger
    Public ComparisonFunc As UInteger
    Public BorderR As Single
    Public BorderG As Single
    Public BorderB As Single
    Public BorderA As Single
    Public MinLod As Single
    Public MaxLod As Single
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure Viewport
    Public X As Single
    Public Y As Single
    Public Width As Single
    Public Height As Single
    Public MinDepth As Single
    Public MaxDepth As Single
  End Structure

  <DllImport("d3d11")>
  Private Shared Function D3D11CreateDeviceAndSwapChain(adapter As IntPtr, driverType As Integer, software As IntPtr, flags As UInteger,
                                                        featureLevels As IntPtr, featureLevelCount As UInteger, sdkVersion As UInteger,
                                                        ByRef desc As SwapChainDesc, ByRef swapChain As IntPtr, ByRef device As IntPtr,
                                                        ByRef featureLevel As Integer, ByRef context As IntPtr) As Integer
  End Function

  <DllImport("d3dcompiler_47", CharSet:=CharSet.Ansi)>
  Private Shared Function D3DCompile(source As Byte(), sourceSize As IntPtr, sourceName As String, defines As IntPtr, include As IntPtr,
                                     entry As String, target As String, flags1 As UInteger, flags2 As UInteger,
                                     ByRef code As IntPtr, ByRef errors As IntPtr) As Integer
  End Function

  ' The COM methods used, called through the object's vtable. The first parameter is always the object itself.
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function ReleaseFn(self As IntPtr) As UInteger
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function BlobPointerFn(self As IntPtr) As IntPtr
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function GetParentFn(self As IntPtr, ByRef iid As Guid, ByRef parent As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function MakeWindowAssociationFn(self As IntPtr, window As IntPtr, flags As UInteger) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function PresentFn(self As IntPtr, syncInterval As UInteger, flags As UInteger) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function GetBufferFn(self As IntPtr, index As UInteger, ByRef iid As Guid, ByRef surface As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function ResizeBuffersFn(self As IntPtr, count As UInteger, width As UInteger, height As UInteger, format As UInteger, flags As UInteger) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateViewFn(self As IntPtr, resource As IntPtr, desc As IntPtr, ByRef view As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateTexture2DFn(self As IntPtr, ByRef desc As Texture2DDesc, initial As IntPtr, ByRef texture As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateShaderFn(self As IntPtr, code As IntPtr, length As IntPtr, linkage As IntPtr, ByRef shader As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateSamplerFn(self As IntPtr, ByRef desc As SamplerDesc, ByRef sampler As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetResourcesFn(self As IntPtr, start As UInteger, count As UInteger, ByRef resource As IntPtr)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetShaderFn(self As IntPtr, shader As IntPtr, instances As IntPtr, count As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub DrawFn(self As IntPtr, count As UInteger, start As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetTopologyFn(self As IntPtr, topology As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetRenderTargetsFn(self As IntPtr, count As UInteger, ByRef targets As IntPtr, depth As IntPtr)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetViewportsFn(self As IntPtr, count As UInteger, ByRef viewport As Viewport)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub ClearTargetFn(self As IntPtr, target As IntPtr, color As Single())
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub UpdateSubresourceFn(self As IntPtr, resource As IntPtr, subresource As UInteger, box As IntPtr, data As UInteger(), rowPitch As UInteger, depthPitch As UInteger)

  Private m_window As IntPtr
  Private m_swapChain As IntPtr
  Private m_device As IntPtr
  Private m_context As IntPtr
  Private m_backBuffer As IntPtr
  Private m_target As IntPtr
  Private m_texture As IntPtr
  Private m_textureView As IntPtr
  Private m_vertexShader As IntPtr
  Private m_pixelShader As IntPtr
  Private m_sampler As IntPtr
  Private m_bits As UInteger()
  Private m_syncInterval As UInteger
  Private m_width As Integer
  Private m_height As Integer

  Private m_present As PresentFn
  Private m_getBuffer As GetBufferFn
  Private m_resizeBuffers As ResizeBuffersFn
  Private m_createRenderTargetView As CreateViewFn
  Private m_updateSubresource As UpdateSubresourceFn
  Private m_setTopology As SetTopologyFn
  Private m_setRenderTargets As SetRenderTargetsFn
  Private m_setViewports As SetViewportsFn
  Private m_clearTarget As ClearTargetFn
  Private m_setVertexShader As SetShaderFn
  Private m_setPixelShader As SetShaderFn
  Private m_setPixelResources As SetResourcesFn
  Private m_setPixelSamplers As SetResourcesFn
  Private m_draw As DrawFn

  Private Shared ReadOnly IidTexture2D As New Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c")
  Private Shared ReadOnly IidFactory As New Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369")

  ' The method at a position in an object's vtable
  Private Shared Function Method(Of T As Class)(obj As IntPtr, index As Integer) As T
    Dim table = Marshal.ReadIntPtr(obj)
    Return Marshal.GetDelegateForFunctionPointer(Of T)(Marshal.ReadIntPtr(table, index * IntPtr.Size))
  End Function

  Private Shared Sub Release(ByRef obj As IntPtr)
    If obj <> IntPtr.Zero Then
      Method(Of ReleaseFn)(obj, 2)(obj)
      obj = IntPtr.Zero
    End If
  End Sub

  Public Function CreateDevice(platform As IPlatform, screenWidth As Integer, screenHeight As Integer, fullScreen As Boolean, vsync As Boolean) As Boolean Implements IRenderer.CreateDevice

    Dim window = TryCast(platform, IWin32Window)
    If window Is Nothing OrElse window.WindowHandle = IntPtr.Zero Then Return False
    m_window = window.WindowHandle
    m_syncInterval = If(vsync, 1UI, 0UI)

    ' A windowed swap chain the size of the window; a hardware device if there is one, otherwise the software rasterizer
    Dim desc As New SwapChainDesc With {.Format = DXGI_FORMAT_R8G8B8A8_UNORM, .SampleCount = 1, .BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT,
                                        .BufferCount = 1, .OutputWindow = m_window, .Windowed = 1}
    Dim level As Integer
    Dim hr = D3D11CreateDeviceAndSwapChain(IntPtr.Zero, D3D_DRIVER_TYPE_HARDWARE, IntPtr.Zero, 0UI, IntPtr.Zero, 0UI, D3D11_SDK_VERSION, desc, m_swapChain, m_device, level, m_context)
    If hr < 0 Then hr = D3D11CreateDeviceAndSwapChain(IntPtr.Zero, D3D_DRIVER_TYPE_WARP, IntPtr.Zero, 0UI, IntPtr.Zero, 0UI, D3D11_SDK_VERSION, desc, m_swapChain, m_device, level, m_context)
    If hr < 0 Then Return False

    ' Alt+Enter would make DXGI switch to exclusive full screen on its own; the engine toggles full screen itself
    Dim factory As IntPtr
    If Method(Of GetParentFn)(m_swapChain, 6)(m_swapChain, IidFactory, factory) >= 0 Then
      Method(Of MakeWindowAssociationFn)(factory, 8)(factory, m_window, DXGI_MWA_NO_ALT_ENTER)
      Release(factory)
    End If

    m_present = Method(Of PresentFn)(m_swapChain, 8)
    m_getBuffer = Method(Of GetBufferFn)(m_swapChain, 9)
    m_resizeBuffers = Method(Of ResizeBuffersFn)(m_swapChain, 13)
    m_createRenderTargetView = Method(Of CreateViewFn)(m_device, 9)

    m_setPixelResources = Method(Of SetResourcesFn)(m_context, 8)
    m_setPixelShader = Method(Of SetShaderFn)(m_context, 9)
    m_setPixelSamplers = Method(Of SetResourcesFn)(m_context, 10)
    m_setVertexShader = Method(Of SetShaderFn)(m_context, 11)
    m_draw = Method(Of DrawFn)(m_context, 13)
    m_setTopology = Method(Of SetTopologyFn)(m_context, 24)
    m_setRenderTargets = Method(Of SetRenderTargetsFn)(m_context, 33)
    m_setViewports = Method(Of SetViewportsFn)(m_context, 44)
    m_updateSubresource = Method(Of UpdateSubresourceFn)(m_context, 48)
    m_clearTarget = Method(Of ClearTargetFn)(m_context, 50)

    If Not CreateShaders() Then Return False
    If Not CreateTexture(screenWidth, screenHeight) Then Return False
    Return CreateTarget()

  End Function

  Private Function CreateShaders() As Boolean

    Dim vsBytes = Compile("vs", "vs_4_0")
    Dim psBytes = Compile("ps", "ps_4_0")
    If vsBytes Is Nothing OrElse psBytes Is Nothing Then Return False

    Dim createVertexShader = Method(Of CreateShaderFn)(m_device, 12)
    Dim createPixelShader = Method(Of CreateShaderFn)(m_device, 15)
    Dim createSampler = Method(Of CreateSamplerFn)(m_device, 23)

    Dim handle = GCHandle.Alloc(vsBytes, GCHandleType.Pinned)
    Try
      If createVertexShader(m_device, handle.AddrOfPinnedObject, New IntPtr(vsBytes.Length), IntPtr.Zero, m_vertexShader) < 0 Then Return False
    Finally
      handle.Free()
    End Try
    handle = GCHandle.Alloc(psBytes, GCHandleType.Pinned)
    Try
      If createPixelShader(m_device, handle.AddrOfPinnedObject, New IntPtr(psBytes.Length), IntPtr.Zero, m_pixelShader) < 0 Then Return False
    Finally
      handle.Free()
    End Try

    ' Point filtering and clamping: pixels stay square and sharp
    Dim sampler As New SamplerDesc With {.Filter = 0, .AddressU = 3, .AddressV = 3, .AddressW = 3, .MaxAnisotropy = 1, .ComparisonFunc = 1, .MaxLod = Single.MaxValue}
    Return createSampler(m_device, sampler, m_sampler) >= 0

  End Function

  ' Compiles the shader source to byte code (null if it does not compile)
  Private Shared Function Compile(entry As String, target As String) As Byte()
    Dim source = System.Text.Encoding.ASCII.GetBytes(Hlsl)
    Dim code, errors As IntPtr
    Dim hr = D3DCompile(source, New IntPtr(source.Length), "frame.hlsl", IntPtr.Zero, IntPtr.Zero, entry, target, 0UI, 0UI, code, errors)
    Try
      If hr < 0 Then
        If errors <> IntPtr.Zero Then Console.WriteLine(Marshal.PtrToStringAnsi(Method(Of BlobPointerFn)(errors, 3)(errors)))
        Return Nothing
      End If
      Dim size = CInt(Method(Of BlobPointerFn)(code, 4)(code))
      Dim bytes(size - 1) As Byte
      Marshal.Copy(Method(Of BlobPointerFn)(code, 3)(code), bytes, 0, size)
      Return bytes
    Finally
      Release(code)
      Release(errors)
    End Try
  End Function

  Private Function CreateTexture(width As Integer, height As Integer) As Boolean

    Dim desc As New Texture2DDesc With {.Width = CUInt(width), .Height = CUInt(height), .MipLevels = 1, .ArraySize = 1,
                                        .Format = DXGI_FORMAT_R8G8B8A8_UNORM, .SampleCount = 1, .BindFlags = D3D11_BIND_SHADER_RESOURCE}
    If Method(Of CreateTexture2DFn)(m_device, 5)(m_device, desc, IntPtr.Zero, m_texture) < 0 Then Return False
    Return Method(Of CreateViewFn)(m_device, 7)(m_device, m_texture, IntPtr.Zero, m_textureView) >= 0

  End Function

  ' A render target view of the swap chain's back buffer
  Private Function CreateTarget() As Boolean
    If m_getBuffer(m_swapChain, 0UI, IidTexture2D, m_backBuffer) < 0 Then Return False
    Return m_createRenderTargetView(m_device, m_backBuffer, IntPtr.Zero, m_target) >= 0
  End Function

  Public Sub DestroyDevice() Implements IRenderer.DestroyDevice
    Release(m_target)
    Release(m_backBuffer)
    Release(m_sampler)
    Release(m_pixelShader)
    Release(m_vertexShader)
    Release(m_textureView)
    Release(m_texture)
    Release(m_context)
    Release(m_swapChain)
    Release(m_device)
  End Sub

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    ' The window changed size (or full screen was toggled): the swap chain follows
    If view.WindowWidth <> m_width OrElse view.WindowHeight <> m_height Then
      If view.WindowWidth <= 0 OrElse view.WindowHeight <= 0 Then Return
      Dim none As IntPtr = IntPtr.Zero
      m_setRenderTargets(m_context, 1UI, none, IntPtr.Zero)
      Release(m_target)
      Release(m_backBuffer)
      m_resizeBuffers(m_swapChain, 0UI, 0UI, 0UI, 0UI, 0UI)
      If Not CreateTarget() Then Return
      m_width = view.WindowWidth
      m_height = view.WindowHeight
    End If

    ' The engine's pixels are R,G,B,A bytes, which is exactly the texture's format
    Dim pixels = frame.GetData
    If m_bits Is Nothing OrElse m_bits.Length <> pixels.Length Then m_bits = New UInteger(pixels.Length - 1) {}
    For i = 0 To pixels.Length - 1
      m_bits(i) = pixels(i).N
    Next
    m_updateSubresource(m_context, m_texture, 0UI, IntPtr.Zero, m_bits, CUInt(frame.Width * 4), 0UI)

    ' Black bars around the screen where the window is not the same shape, then the screen inside the view rectangle
    m_setRenderTargets(m_context, 1UI, m_target, IntPtr.Zero)
    m_clearTarget(m_context, m_target, New Single() {0, 0, 0, 1})
    Dim viewport As New Viewport With {.X = view.ViewX, .Y = view.ViewY, .Width = view.ViewWidth, .Height = view.ViewHeight, .MaxDepth = 1}
    m_setViewports(m_context, 1UI, viewport)
    m_setTopology(m_context, D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST)
    m_setVertexShader(m_context, m_vertexShader, IntPtr.Zero, 0UI)
    m_setPixelShader(m_context, m_pixelShader, IntPtr.Zero, 0UI)
    m_setPixelResources(m_context, 0UI, 1UI, m_textureView)
    m_setPixelSamplers(m_context, 0UI, 1UI, m_sampler)
    m_draw(m_context, 3UI, 0UI)

    m_present(m_swapChain, m_syncInterval, 0UI)

  End Sub

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    If m_target <> IntPtr.Zero Then
      m_clearTarget(m_context, m_target, New Single() {0, 0, 0, 1})
      m_present(m_swapChain, 0UI, 0UI)
    End If
  End Sub

End Class
