Imports System.Runtime.InteropServices

' A Direct3D 11 renderer, written against the COM interfaces directly (no wrapper library). The frame is uploaded to a
' texture each frame and a single triangle covering the viewport samples it with nearest neighbor filtering. The shaders
' are compiled at start up by d3dcompiler_47.dll, which ships with Windows. The window comes from the platform through
' IWin32Window. Windows only: Direct3D does not exist anywhere else.
'
' As an IDecalRenderer it also draws layers and decals on the GPU at the window's resolution: vertices are streamed to a
' vertex buffer and drawn with blend states for the decal modes. The same renderer without the decals, written out as a
' stand alone sample for learning how to make your own, is the BackendD3d11 example, in the Examples repository (github.com/DualBrain/Examples).

''' <summary>Draws into a Win32 window with Direct3D 11 (and layers and decals, at the window's resolution).</summary>
Public NotInheritable Class D3d11Renderer
  Implements IRenderer, IDecalRenderer, IColorClearRenderer, IHardware3DRenderer, IManualRenderer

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
    "float4 ps(VOut i) : SV_Target { return tex.Sample(smp, i.uv); }" & vbLf &
    "struct DIn { float3 pos : POSITION; float3 uvq : TEXCOORD0; float4 col : COLOR; };" & vbLf &
    "struct DOut { float4 pos : SV_Position; float3 uvq : TEXCOORD0; float4 col : COLOR; };" & vbLf &
    "DOut vsDecal(DIn i) { DOut o; o.pos = float4(i.pos.xy, 0, 1); o.uvq = i.uvq; o.col = i.col; return o; }" & vbLf &
    "cbuffer Matrices : register(b0) { float4x4 mvp; };" & vbLf &
    "DOut vs3D(DIn i) {" & vbLf &
    "  DOut o; float4 p = mul(mvp, float4(i.pos, 1));" & vbLf &
    "  p.z = (p.z + p.w) * 0.5;" & vbLf &
    "  o.pos = p; o.uvq = i.uvq; o.col = i.col; return o; }" & vbLf &
    "float4 psTextured(DOut i) : SV_Target { return i.col * tex.Sample(smp, i.uvq.xy / i.uvq.z); }" & vbLf &
    "float4 psFlat(DOut i) : SV_Target { return i.col; }"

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

  <StructLayout(LayoutKind.Sequential)>
  Private Structure BufferDesc
    Public ByteWidth As UInteger
    Public Usage As UInteger
    Public BindFlags As UInteger
    Public CpuAccessFlags As UInteger
    Public MiscFlags As UInteger
    Public StructureByteStride As UInteger
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure InputElementDesc
    Public SemanticName As IntPtr
    Public SemanticIndex As UInteger
    Public Format As UInteger
    Public InputSlot As UInteger
    Public AlignedByteOffset As UInteger
    Public InputSlotClass As UInteger
    Public InstanceDataStepRate As UInteger
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure RenderTargetBlendDesc
    Public BlendEnable As Integer
    Public SrcBlend As UInteger
    Public DestBlend As UInteger
    Public BlendOp As UInteger
    Public SrcBlendAlpha As UInteger
    Public DestBlendAlpha As UInteger
    Public BlendOpAlpha As UInteger
    Public RenderTargetWriteMask As UInteger
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure BlendDesc
    Public AlphaToCoverageEnable As Integer
    Public IndependentBlendEnable As Integer
    Public Target0 As RenderTargetBlendDesc
    Public Target1 As RenderTargetBlendDesc
    Public Target2 As RenderTargetBlendDesc
    Public Target3 As RenderTargetBlendDesc
    Public Target4 As RenderTargetBlendDesc
    Public Target5 As RenderTargetBlendDesc
    Public Target6 As RenderTargetBlendDesc
    Public Target7 As RenderTargetBlendDesc
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure RasterizerDesc
    Public FillMode As UInteger
    Public CullMode As UInteger
    Public FrontCounterClockwise As Integer
    Public DepthBias As Integer
    Public DepthBiasClamp As Single
    Public SlopeScaledDepthBias As Single
    Public DepthClipEnable As Integer
    Public ScissorEnable As Integer
    Public MultisampleEnable As Integer
    Public AntialiasedLineEnable As Integer
  End Structure

  ' One corner as the decal shader takes it: clip space position, texture coordinates times q, q, and a color
  <StructLayout(LayoutKind.Sequential)>
  Private Structure DecalVertex
    Public X, Y, Z, U, V, Q As Single
    Public R, G, B, A As Byte
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure StencilOpDesc
    Public StencilFailOp, StencilDepthFailOp, StencilPassOp, StencilFunc As UInteger
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Private Structure DepthStencilDesc
    Public DepthEnable As Integer
    Public DepthWriteMask As UInteger
    Public DepthFunc As UInteger
    Public StencilEnable As Integer
    Public StencilReadMask As Byte
    Public StencilWriteMask As Byte
    Public FrontFace As StencilOpDesc
    Public BackFace As StencilOpDesc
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

  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateBufferFn(self As IntPtr, ByRef desc As BufferDesc, initial As IntPtr, ByRef buffer As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateInputLayoutFn(self As IntPtr, elements As InputElementDesc(), count As UInteger, code As IntPtr, length As IntPtr, ByRef layout As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateBlendStateFn(self As IntPtr, ByRef desc As BlendDesc, ByRef state As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateRasterizerStateFn(self As IntPtr, ByRef desc As RasterizerDesc, ByRef state As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub UpdatePtrFn(self As IntPtr, resource As IntPtr, subresource As UInteger, box As IntPtr, data As IntPtr, rowPitch As UInteger, depthPitch As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetInputLayoutFn(self As IntPtr, layout As IntPtr)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetVertexBuffersFn(self As IntPtr, slot As UInteger, count As UInteger, ByRef buffer As IntPtr, ByRef stride As UInteger, ByRef offset As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetBlendStateFn(self As IntPtr, state As IntPtr, factor As Single(), mask As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetRasterizerStateFn(self As IntPtr, state As IntPtr)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Function CreateDepthStencilStateFn(self As IntPtr, ByRef desc As DepthStencilDesc, ByRef state As IntPtr) As Integer
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub SetDepthStencilStateFn(self As IntPtr, state As IntPtr, reference As UInteger)
  <UnmanagedFunctionPointer(CallingConvention.StdCall)> Private Delegate Sub ClearDepthFn(self As IntPtr, view As IntPtr, flags As UInteger, depth As Single, stencil As Byte)

  Private m_window As IntPtr
  Private m_swapChain As IntPtr
  Private m_device As IntPtr
  Private m_context As IntPtr
  Private m_backBuffer As IntPtr
  Private m_target As IntPtr
  Private m_texture As IntPtr
  Private m_textureWidth As Integer
  Private m_textureHeight As Integer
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

  ' For layers and decals
  Private m_createBuffer As CreateBufferFn
  Private m_createInputLayout As CreateInputLayoutFn
  Private m_createBlendState As CreateBlendStateFn
  Private m_createRasterizerState As CreateRasterizerStateFn
  Private m_createSampler As CreateSamplerFn
  Private m_createShaderResourceView As CreateViewFn
  Private m_createTexture2D As CreateTexture2DFn
  Private m_updatePtr As UpdatePtrFn
  Private m_setInputLayout As SetInputLayoutFn
  Private m_setVertexBuffers As SetVertexBuffersFn
  Private m_setBlendState As SetBlendStateFn
  Private m_setRasterizerState As SetRasterizerStateFn
  Private m_decalVertexShader As IntPtr
  Private m_texturedShader As IntPtr
  Private m_flatShader As IntPtr
  Private m_inputLayout As IntPtr
  Private m_vertexBuffer As IntPtr
  Private m_vertexCapacity As Integer
  Private ReadOnly m_blendStates(4) As IntPtr
  Private m_solidState As IntPtr
  Private m_wireState As IntPtr
  ' For hardware 3D: a depth buffer the size of the window, the matrix, and rasterizer states (index = (wire ? 3 : 0) + cull: none, front, back)
  Private m_depthTexture As IntPtr
  Private m_depthView As IntPtr
  Private m_depthOn As IntPtr
  Private m_depthOff As IntPtr
  Private m_vertexShader3D As IntPtr
  Private m_matrixBuffer As IntPtr
  Private m_matrixBytes As IntPtr
  Private ReadOnly m_state3D(5) As IntPtr
  Private m_createDepthStencilState As CreateDepthStencilStateFn
  Private m_setDepthStencilState As SetDepthStencilStateFn
  Private m_clearDepth As ClearDepthFn
  Private m_createDepthStencilView As CreateViewFn
  Private m_setVertexConstants As SetResourcesFn
  ' point/linear, clamp/wrap: index = (filter ? 1 : 0) + (clamp ? 0 : 2)
  Private ReadOnly m_samplers(3) As IntPtr
  Private m_scratch(63) As DecalVertex
  Private m_source(63) As DecalVertex
  Private m_box As IntPtr
  Private m_blendMode As Integer = -1
  Private ReadOnly m_dead As New System.Collections.Concurrent.ConcurrentQueue(Of IntPtr)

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

    m_createBuffer = Method(Of CreateBufferFn)(m_device, 3)
    m_createTexture2D = Method(Of CreateTexture2DFn)(m_device, 5)
    m_createShaderResourceView = Method(Of CreateViewFn)(m_device, 7)
    m_createInputLayout = Method(Of CreateInputLayoutFn)(m_device, 11)
    m_createBlendState = Method(Of CreateBlendStateFn)(m_device, 20)
    m_createRasterizerState = Method(Of CreateRasterizerStateFn)(m_device, 22)
    m_createSampler = Method(Of CreateSamplerFn)(m_device, 23)
    m_setInputLayout = Method(Of SetInputLayoutFn)(m_context, 17)
    m_setVertexBuffers = Method(Of SetVertexBuffersFn)(m_context, 18)
    m_setBlendState = Method(Of SetBlendStateFn)(m_context, 35)
    m_setRasterizerState = Method(Of SetRasterizerStateFn)(m_context, 43)
    m_updatePtr = Method(Of UpdatePtrFn)(m_context, 48)
    m_createDepthStencilView = Method(Of CreateViewFn)(m_device, 10)
    m_createDepthStencilState = Method(Of CreateDepthStencilStateFn)(m_device, 21)
    m_setVertexConstants = Method(Of SetResourcesFn)(m_context, 7)
    m_setDepthStencilState = Method(Of SetDepthStencilStateFn)(m_context, 36)
    m_clearDepth = Method(Of ClearDepthFn)(m_context, 53)

    If Not CreateShaders() Then Return False
    If Not CreateDecalResources() Then Return False
    If Not CreateTexture(screenWidth, screenHeight) Then Return False
    m_textureWidth = screenWidth
    m_textureHeight = screenHeight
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
    DeleteDeadTextures()
    For i = 0 To m_blendStates.Length - 1
      Release(m_blendStates(i))
    Next
    For i = 0 To m_samplers.Length - 1
      Release(m_samplers(i))
    Next
    If m_box <> IntPtr.Zero Then Marshal.FreeHGlobal(m_box)
    m_box = IntPtr.Zero
    For i = 0 To m_state3D.Length - 1
      Release(m_state3D(i))
    Next
    If m_matrixBytes <> IntPtr.Zero Then Marshal.FreeHGlobal(m_matrixBytes)
    m_matrixBytes = IntPtr.Zero
    Release(m_matrixBuffer)
    Release(m_vertexShader3D)
    Release(m_depthOn)
    Release(m_depthOff)
    Release(m_depthView)
    Release(m_depthTexture)
    Release(m_solidState)
    Release(m_wireState)
    Release(m_vertexBuffer)
    Release(m_inputLayout)
    Release(m_flatShader)
    Release(m_texturedShader)
    Release(m_decalVertexShader)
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

  ' The window changed size (or full screen was toggled): the swap chain follows. False if there is nothing to draw into.
  Private Function EnsureTarget(view As RenderView) As Boolean
    If view.WindowWidth <> m_width OrElse view.WindowHeight <> m_height Then
      If view.WindowWidth <= 0 OrElse view.WindowHeight <= 0 Then Return False
      Dim none As IntPtr = IntPtr.Zero
      m_setRenderTargets(m_context, 1UI, none, IntPtr.Zero)
      Release(m_target)
      Release(m_backBuffer)
      Release(m_depthView)
      Release(m_depthTexture)
      m_resizeBuffers(m_swapChain, 0UI, 0UI, 0UI, 0UI, 0UI)
      If Not CreateTarget() Then Return False
      m_width = view.WindowWidth
      m_height = view.WindowHeight
      If Not CreateDepthBuffer(m_width, m_height) Then Return False
    End If
    Return True
  End Function

  ' The depth buffer for 3D drawing, as big as the window
  Private Function CreateDepthBuffer(width As Integer, height As Integer) As Boolean
    Dim desc As New Texture2DDesc With {.Width = CUInt(width), .Height = CUInt(height), .MipLevels = 1, .ArraySize = 1,
                                        .Format = DXGI_FORMAT_D32_FLOAT, .SampleCount = 1, .BindFlags = D3D11_BIND_DEPTH_STENCIL}
    If m_createTexture2D(m_device, desc, IntPtr.Zero, m_depthTexture) < 0 Then Return False
    Return m_createDepthStencilView(m_device, m_depthTexture, IntPtr.Zero, m_depthView) >= 0
  End Function

  Public Sub DisplayFrame(frame As Sprite, view As RenderView) Implements IRenderer.DisplayFrame

    If Not EnsureTarget(view) Then Return

    ' The screen can change size while the program runs (a window that follows its size), so the texture follows the frame
    If frame.Width <> m_textureWidth OrElse frame.Height <> m_textureHeight Then
      Release(m_textureView)
      Release(m_texture)
      m_textureView = IntPtr.Zero
      m_texture = IntPtr.Zero
      If Not CreateTexture(frame.Width, frame.Height) Then Return
      m_textureWidth = frame.Width
      m_textureHeight = frame.Height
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
    m_setInputLayout(m_context, IntPtr.Zero)
    m_setBlendState(m_context, IntPtr.Zero, Nothing, &HFFFFFFFFUI)
    m_setRasterizerState(m_context, IntPtr.Zero)
    m_setVertexShader(m_context, m_vertexShader, IntPtr.Zero, 0UI)
    m_setPixelShader(m_context, m_pixelShader, IntPtr.Zero, 0UI)
    m_setPixelResources(m_context, 0UI, 1UI, m_textureView)
    m_setPixelSamplers(m_context, 0UI, 1UI, m_sampler)
    m_draw(m_context, 3UI, 0UI)

    m_present(m_swapChain, m_syncInterval, 0UI)

  End Sub

#Region "Layers and decals"

  Private Const D3D11_BIND_VERTEX_BUFFER As UInteger = 1UI
  Private Const TOPOLOGY_LINELIST As UInteger = 2UI
  Private Const TOPOLOGY_LINESTRIP As UInteger = 3UI
  Private Const TOPOLOGY_TRIANGLESTRIP As UInteger = 5UI
  Private Const VertexStride As UInteger = 28UI
  Private Const D3D11_BIND_CONSTANT_BUFFER As UInteger = 4UI
  Private Const D3D11_BIND_DEPTH_STENCIL As UInteger = &H40UI
  Private Const DXGI_FORMAT_D32_FLOAT As UInteger = 40UI
  Private Const MinVertexCapacity As Integer = 4096

  <StructLayout(LayoutKind.Sequential)>
  Private Structure SubresourceData
    Public Memory As IntPtr
    Public Pitch As UInteger
    Public SlicePitch As UInteger
  End Structure

  ' A texture made for a picture (a decal's, or a layer's). Its finalizer queues the texture and its view for releasing on the render thread.
  Private NotInheritable Class D3Texture
    Public Texture, View As IntPtr
    Public Version As Integer = -1
    Public Width, Height As Integer
    Public Source As Sprite
    Public ReadOnly Dead As System.Collections.Concurrent.ConcurrentQueue(Of IntPtr)

    Public Sub New(dead As System.Collections.Concurrent.ConcurrentQueue(Of IntPtr))
      Me.Dead = dead
    End Sub

    Protected Overrides Sub Finalize()
      If Texture <> IntPtr.Zero Then Dead.Enqueue(Texture)
      If View <> IntPtr.Zero Then Dead.Enqueue(View)
    End Sub
  End Class

  Private Sub DeleteDeadTextures()
    Dim p As IntPtr
    While m_dead.TryDequeue(p)
      Release(p)
    End While
  End Sub

  ' A shader made from compiled byte code (the vertex shader at vtable position 12, the pixel shader at 15)
  Private Function MakeShader(bytes As Byte(), position As Integer, ByRef shader As IntPtr) As Boolean
    If bytes Is Nothing Then Return False
    Dim handle = GCHandle.Alloc(bytes, GCHandleType.Pinned)
    Try
      Return Method(Of CreateShaderFn)(m_device, position)(m_device, handle.AddrOfPinnedObject, New IntPtr(bytes.Length), IntPtr.Zero, shader) >= 0
    Finally
      handle.Free()
    End Try
  End Function

  Private Shared Function BlendTarget(src As UInteger, dest As UInteger) As RenderTargetBlendDesc
    Return New RenderTargetBlendDesc With {.BlendEnable = 1, .SrcBlend = src, .DestBlend = dest, .BlendOp = 1UI,
                                           .SrcBlendAlpha = 2UI, .DestBlendAlpha = 1UI, .BlendOpAlpha = 1UI, .RenderTargetWriteMask = 15UI}
  End Function

  Private Function CreateDecalResources() As Boolean

    Dim vs = Compile("vsDecal", "vs_4_0")
    If Not MakeShader(vs, 12, m_decalVertexShader) Then Return False
    If Not MakeShader(Compile("vs3D", "vs_4_0"), 12, m_vertexShader3D) Then Return False
    If Not MakeShader(Compile("psTextured", "ps_4_0"), 15, m_texturedShader) Then Return False
    If Not MakeShader(Compile("psFlat", "ps_4_0"), 15, m_flatShader) Then Return False

    ' Position (x, y, z), the texture coordinates with their q, and a color: 28 bytes a corner
    Dim names = {Marshal.StringToHGlobalAnsi("POSITION"), Marshal.StringToHGlobalAnsi("TEXCOORD"), Marshal.StringToHGlobalAnsi("COLOR")}
    Dim handle = GCHandle.Alloc(vs, GCHandleType.Pinned)
    Try
      Dim elements = {
        New InputElementDesc With {.SemanticName = names(0), .Format = 6UI, .AlignedByteOffset = 0UI},
        New InputElementDesc With {.SemanticName = names(1), .Format = 6UI, .AlignedByteOffset = 12UI},
        New InputElementDesc With {.SemanticName = names(2), .Format = DXGI_FORMAT_R8G8B8A8_UNORM, .AlignedByteOffset = 24UI}}
      If m_createInputLayout(m_device, elements, 3UI, handle.AddrOfPinnedObject, New IntPtr(vs.Length), m_inputLayout) < 0 Then Return False
    Finally
      handle.Free()
      For Each n In names
        Marshal.FreeHGlobal(n)
      Next
    End Try

    ' Blend states: source alpha over, adding, multiplying, stencil and illuminate (as DecalRasterizer.Blend works them out)
    Dim blends = {BlendTarget(5UI, 6UI), BlendTarget(5UI, 2UI), BlendTarget(9UI, 6UI), BlendTarget(1UI, 5UI), BlendTarget(6UI, 5UI)}
    For i = 0 To blends.Length - 1
      Dim desc As New BlendDesc With {.Target0 = blends(i)}
      If m_createBlendState(m_device, desc, m_blendStates(i)) < 0 Then Return False
    Next

    Dim solid As New RasterizerDesc With {.FillMode = 3UI, .CullMode = 1UI, .DepthClipEnable = 1}
    If m_createRasterizerState(m_device, solid, m_solidState) < 0 Then Return False
    Dim wire As New RasterizerDesc With {.FillMode = 2UI, .CullMode = 1UI, .DepthClipEnable = 1}
    If m_createRasterizerState(m_device, wire, m_wireState) < 0 Then Return False

    ' Hardware 3D: a depth test (less) or none, faces counterclockwise in front, and a matrix for the vertex shader
    Dim keep As New StencilOpDesc With {.StencilFailOp = 1UI, .StencilDepthFailOp = 1UI, .StencilPassOp = 1UI, .StencilFunc = 8UI}
    Dim depthOn As New DepthStencilDesc With {.DepthEnable = 1, .DepthWriteMask = 1UI, .DepthFunc = 2UI, .StencilReadMask = 255, .StencilWriteMask = 255, .FrontFace = keep, .BackFace = keep}
    If m_createDepthStencilState(m_device, depthOn, m_depthOn) < 0 Then Return False
    Dim depthOff As New DepthStencilDesc With {.DepthEnable = 0, .DepthWriteMask = 0UI, .DepthFunc = 2UI, .StencilReadMask = 255, .StencilWriteMask = 255, .FrontFace = keep, .BackFace = keep}
    If m_createDepthStencilState(m_device, depthOff, m_depthOff) < 0 Then Return False
    For i = 0 To 5
      Dim state As New RasterizerDesc With {.FillMode = If(i >= 3, 2UI, 3UI), .CullMode = CUInt(1 + (i Mod 3)), .FrontCounterClockwise = 1, .DepthClipEnable = 1}
      If m_createRasterizerState(m_device, state, m_state3D(i)) < 0 Then Return False
    Next
    Dim matrices As New BufferDesc With {.ByteWidth = 64UI, .BindFlags = D3D11_BIND_CONSTANT_BUFFER}
    If m_createBuffer(m_device, matrices, IntPtr.Zero, m_matrixBuffer) < 0 Then Return False
    m_matrixBytes = Marshal.AllocHGlobal(64)

    For i = 0 To 3
      Dim filter = (i And 1) <> 0
      Dim address = If((i And 2) <> 0, 1UI, 3UI) ' wrap or clamp
      Dim desc As New SamplerDesc With {.Filter = If(filter, &H15UI, 0UI), .AddressU = address, .AddressV = address, .AddressW = address,
                                        .MaxAnisotropy = 1, .ComparisonFunc = 1, .MaxLod = Single.MaxValue}
      If m_createSampler(m_device, desc, m_samplers(i)) < 0 Then Return False
    Next

    Return EnsureVertexCapacity(MinVertexCapacity)

  End Function

  Private Function EnsureVertexCapacity(count As Integer) As Boolean
    If m_vertexBuffer <> IntPtr.Zero AndAlso count <= m_vertexCapacity Then Return True
    Release(m_vertexBuffer)
    m_vertexCapacity = Math.Max(count, MinVertexCapacity)
    Dim desc As New BufferDesc With {.ByteWidth = CUInt(m_vertexCapacity) * VertexStride, .BindFlags = D3D11_BIND_VERTEX_BUFFER}
    Return m_createBuffer(m_device, desc, IntPtr.Zero, m_vertexBuffer) >= 0
  End Function

  ' Makes the picture's texture, or sends its pixels again, when needed
  Private Function BindPicture(existing As Object, sprite As Sprite, version As Integer, refresh As Boolean) As D3Texture
    Dim t = TryCast(existing, D3Texture)
    If t Is Nothing OrElse t.Dead IsNot m_dead Then t = New D3Texture(m_dead)

    Dim pixels = GCHandle.Alloc(sprite.GetData, GCHandleType.Pinned)
    Try
      Dim remake = t.Texture = IntPtr.Zero OrElse t.Width <> sprite.Width OrElse t.Height <> sprite.Height
      If remake Then
        Release(t.View)
        Release(t.Texture)
        Dim desc As New Texture2DDesc With {.Width = CUInt(sprite.Width), .Height = CUInt(sprite.Height), .MipLevels = 1, .ArraySize = 1,
                                            .Format = DXGI_FORMAT_R8G8B8A8_UNORM, .SampleCount = 1, .BindFlags = D3D11_BIND_SHADER_RESOURCE}
        Dim data As New SubresourceData With {.Memory = pixels.AddrOfPinnedObject, .Pitch = CUInt(sprite.Width * 4)}
        Dim block = Marshal.AllocHGlobal(Marshal.SizeOf(Of SubresourceData))
        Try
          Marshal.StructureToPtr(data, block, False)
          If m_createTexture2D(m_device, desc, block, t.Texture) < 0 Then Return Nothing
        Finally
          Marshal.FreeHGlobal(block)
        End Try
        If m_createShaderResourceView(m_device, t.Texture, IntPtr.Zero, t.View) < 0 Then Return Nothing
        t.Width = sprite.Width
        t.Height = sprite.Height
        t.Source = sprite
        t.Version = version
      ElseIf refresh OrElse t.Version <> version OrElse t.Source IsNot sprite Then
        m_updatePtr(m_context, t.Texture, 0UI, IntPtr.Zero, pixels.AddrOfPinnedObject, CUInt(sprite.Width * 4), 0UI)
        t.Source = sprite
        t.Version = version
      End If
    Finally
      pixels.Free()
    End Try
    Return t
  End Function

  Private Sub SetBlend(mode As DecalMode)
    Dim index As Integer
    Select Case mode
      Case DecalMode.Additive : index = 1
      Case DecalMode.Multiplicative : index = 2
      Case DecalMode.Stencil : index = 3
      Case DecalMode.Illuminate : index = 4
      Case Else : index = 0
    End Select
    If index = m_blendMode Then Return
    m_blendMode = index
    m_setBlendState(m_context, m_blendStates(index), Nothing, &HFFFFFFFFUI)
  End Sub

  ' Sends vertices to the vertex buffer and draws them
  Private Sub DrawVertices(vertices As DecalVertex(), count As Integer, topology As UInteger)
    If Not EnsureVertexCapacity(count) Then Return
    ' Only the corners in use are sent: the box is the range of bytes (left, top, front, right, bottom, back)
    If m_box = IntPtr.Zero Then m_box = Marshal.AllocHGlobal(24)
    Marshal.Copy(New Integer() {0, 0, 0, count * CInt(VertexStride), 1, 1}, 0, m_box, 6)
    Dim handle = GCHandle.Alloc(vertices, GCHandleType.Pinned)
    Try
      m_updatePtr(m_context, m_vertexBuffer, 0UI, m_box, handle.AddrOfPinnedObject, 0UI, 0UI)
    Finally
      handle.Free()
    End Try
    Dim stride = VertexStride
    Dim offset = 0UI
    m_setVertexBuffers(m_context, 0UI, 1UI, m_vertexBuffer, stride, offset)
    m_setTopology(m_context, topology)
    m_draw(m_context, CUInt(count), 0UI)
  End Sub

  Private Shared Function Corner(x As Single, y As Single, u As Single, v As Single, c As Pixel) As DecalVertex
    Return New DecalVertex With {.X = x, .Y = y, .Z = 0.0F, .U = u, .V = v, .Q = 1.0F, .R = c.R, .G = c.G, .B = c.B, .A = c.A}
  End Function

  Private Sub BindTexture(t As D3Texture, filter As Boolean, clamp As Boolean)
    m_setPixelResources(m_context, 0UI, 1UI, t.View)
    m_setPixelSamplers(m_context, 0UI, 1UI, m_samplers((If(filter, 1, 0)) + (If(clamp, 0, 2))))
  End Sub

  Public Sub DisplayLayers(layers As IReadOnlyList(Of LayerDesc), view As RenderView) Implements IDecalRenderer.DisplayLayers

    BeginManualFrame(view)
    If Not m_manualReady Then Return
    m_clearTarget(m_context, m_target, New Single() {0, 0, 0, 1})
    m_clearDepth(m_context, m_depthView, 1UI, 1.0F, 0)

    For i = layers.Count - 1 To 0 Step -1
      Dim layer = layers(i)
      If i > 0 AndAlso Not layer.Show Then Continue For
      DrawLayer(layer, i = 0 OrElse layer.Update)
      If layer.Hook Is Nothing Then DrawTasks(layer.Tasks)
    Next

    EndManualFrame()
  End Sub

#Region "Manual rendering"

  Private m_manualReady As Boolean
  Private m_manualView As RenderView

  Public Sub BeginManualFrame(view As RenderView) Implements IManualRenderer.BeginManualFrame
    DeleteDeadTextures()
    m_manualReady = EnsureTarget(view)
    If Not m_manualReady Then Return
    m_manualView = view

    m_setRenderTargets(m_context, 1UI, m_target, m_depthView)
    m_setDepthStencilState(m_context, m_depthOff, 0UI)
    Dim viewport As New Viewport With {.X = view.ViewX, .Y = view.ViewY, .Width = view.ViewWidth, .Height = view.ViewHeight, .MaxDepth = 1}
    m_setViewports(m_context, 1UI, viewport)
    m_setInputLayout(m_context, m_inputLayout)
    m_setVertexShader(m_context, m_decalVertexShader, IntPtr.Zero, 0UI)
    m_setRasterizerState(m_context, m_solidState)
    m_blendMode = -1
  End Sub

  Public Sub SetViewport(x As Integer, y As Integer, width As Integer, height As Integer, clear As Boolean) Implements IManualRenderer.SetViewport
    If Not m_manualReady Then Return
    If clear Then
      m_clearTarget(m_context, m_target, New Single() {0, 0, 0, 1})
      m_clearDepth(m_context, m_depthView, 1UI, 1.0F, 0)
    End If
    Dim viewport As New Viewport With {.X = x, .Y = y, .Width = width, .Height = height, .MaxDepth = 1}
    m_setViewports(m_context, 1UI, viewport)
  End Sub

  Public Sub DrawLayer(layer As LayerDesc, refresh As Boolean) Implements IManualRenderer.DrawLayer
    If Not m_manualReady Then Return
    If layer.Hook IsNot Nothing Then
      layer.Hook()
      m_blendMode = -1
      Return
    End If

    ' The layer's picture, over the whole viewport: bottom left, top left, bottom right, top right
    Dim picture = BindPicture(layer.RendererData, layer.DrawTarget.Sprite(), 0, refresh)
    layer.RendererData = picture
    If picture Is Nothing Then Return
    SetBlend(DecalMode.Normal)
    m_setPixelShader(m_context, m_texturedShader, IntPtr.Zero, 0UI)
    BindTexture(picture, False, True)
    Dim u0 = layer.Offset.x, v0 = layer.Offset.y
    Dim u1 = layer.Scale.x + layer.Offset.x, v1 = layer.Scale.y + layer.Offset.y
    m_scratch(0) = Corner(-1.0F, -1.0F, u0, v1, layer.Tint)
    m_scratch(1) = Corner(-1.0F, 1.0F, u0, v0, layer.Tint)
    m_scratch(2) = Corner(1.0F, -1.0F, u1, v1, layer.Tint)
    m_scratch(3) = Corner(1.0F, 1.0F, u1, v0, layer.Tint)
    DrawVertices(m_scratch, 4, TOPOLOGY_TRIANGLESTRIP)
  End Sub

  Public Sub DrawTasks(tasks As IReadOnlyList(Of GPUTask)) Implements IManualRenderer.DrawTasks
    If Not m_manualReady Then Return
    For Each task In tasks
      DrawTask(task)
    Next
  End Sub

  Public Sub EndManualFrame() Implements IManualRenderer.EndManualFrame
    If m_manualReady Then m_present(m_swapChain, m_syncInterval, 0UI)
  End Sub

#End Region

  Private Sub DrawTask(task As GPUTask)
    Dim count = task.Vertices.Count
    If count = 0 Then Return
    SetBlend(task.Mode)

    If task.Decal Is Nothing Then
      m_setPixelShader(m_context, m_flatShader, IntPtr.Zero, 0UI)
    Else
      Dim d = task.Decal
      Dim t = BindPicture(d.RendererData, d.Sprite, d.Version, False)
      d.RendererData = t
      If t Is Nothing Then Return
      m_setPixelShader(m_context, m_texturedShader, IntPtr.Zero, 0UI)
      BindTexture(t, d.Filter, d.Clamp)
    End If

    If count > m_source.Length Then ReDim m_source(count - 1)
    Dim tint = task.Tint
    Dim tinted = tint.N <> New Pixel(255, 255, 255, 255).N
    For i = 0 To count - 1
      Dim v = task.Vertices(i)
      Dim c = If(tinted, v.Color * tint, v.Color)
      m_source(i) = New DecalVertex With {.X = v.X, .Y = v.Y, .Z = v.Z, .U = v.U, .V = v.V, .Q = v.W, .R = c.R, .G = c.G, .B = c.B, .A = c.A}
    Next

    If task.Is3D Then Begin3D(task)

    ' Direct3D has no triangle fan and no line loop: they become a list of triangles, or a strip of lines closed on the first corner
    Dim wire = task.Mode = DecalMode.Wireframe
    Dim n As Integer
    Dim topology As UInteger
    Dim filled = True
    Select Case task.Layout
      Case DecalStructure.Line
        topology = If(wire, TOPOLOGY_LINELIST, TOPOLOGY_LINESTRIP)
      Case DecalStructure.Strip
        topology = TOPOLOGY_TRIANGLESTRIP
        filled = Not wire
      Case DecalStructure.List
        topology = D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST
        filled = Not wire
      Case Else
        If wire Then topology = TOPOLOGY_LINESTRIP Else topology = D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST
    End Select

    If task.Layout = DecalStructure.Fan Then
      If wire Then
        n = count + 1
      Else
        If count < 3 Then
          If task.Is3D Then End3D()
          Return
        End If
        n = (count - 2) * 3
      End If
      If n > m_scratch.Length Then ReDim m_scratch(n - 1)
      If wire Then
        Array.Copy(m_source, m_scratch, count)
        m_scratch(count) = m_source(0)
      Else
        For i = 1 To count - 2
          m_scratch((i - 1) * 3) = m_source(0)
          m_scratch((i - 1) * 3 + 1) = m_source(i)
          m_scratch((i - 1) * 3 + 2) = m_source(i + 1)
        Next
      End If
      m_setRasterizerState(m_context, If(task.Is3D, State3D(task, wire), m_solidState))
      DrawVertices(m_scratch, n, topology)
    Else
      m_setRasterizerState(m_context, If(task.Is3D, State3D(task, Not filled), If(filled, m_solidState, m_wireState)))
      DrawVertices(m_source, count, topology)
    End If
    If task.Is3D Then End3D()
  End Sub

  ' The rasterizer state of a 3D task: solid or wire, and which faces to leave out (CW keeps the clockwise ones, so it leaves out the front)
  Private Function State3D(task As GPUTask, wire As Boolean) As IntPtr
    Dim cull = If(task.Cull = CullMode.CW, 1, If(task.Cull = CullMode.CCW, 2, 0))
    Return m_state3D(If(wire, 3, 0) + cull)
  End Function

  ' Matrices are column by column, which is how HLSL reads a matrix from a constant buffer
  Private Sub Begin3D(task As GPUTask)
    Dim m = If(task.Projection Is Nothing, task.ModelView, Rasterizer3D.Multiply(task.Projection, task.ModelView))
    Marshal.Copy(m, 0, m_matrixBytes, 16)
    m_updatePtr(m_context, m_matrixBuffer, 0UI, IntPtr.Zero, m_matrixBytes, 0UI, 0UI)
    m_setVertexConstants(m_context, 0UI, 1UI, m_matrixBuffer)
    m_setVertexShader(m_context, m_vertexShader3D, IntPtr.Zero, 0UI)
    m_setDepthStencilState(m_context, If(task.Depth, m_depthOn, m_depthOff), 0UI)
  End Sub

  Private Sub End3D()
    m_setVertexShader(m_context, m_decalVertexShader, IntPtr.Zero, 0UI)
    m_setDepthStencilState(m_context, m_depthOff, 0UI)
  End Sub

#End Region

  Public Sub ClearBuffer() Implements IRenderer.ClearBuffer
    If m_target <> IntPtr.Zero Then
      m_clearTarget(m_context, m_target, New Single() {0, 0, 0, 1})
      m_present(m_swapChain, 0UI, 0UI)
    End If
  End Sub

  Public Sub ClearBuffer(color As Pixel, depth As Boolean) Implements IColorClearRenderer.ClearBuffer
    If m_target <> IntPtr.Zero Then m_clearTarget(m_context, m_target, New Single() {color.R / 255.0F, color.G / 255.0F, color.B / 255.0F, color.A / 255.0F})
    If depth AndAlso m_depthView <> IntPtr.Zero Then m_clearDepth(m_context, m_depthView, 1UI, 1.0F, 0)
  End Sub

End Class
