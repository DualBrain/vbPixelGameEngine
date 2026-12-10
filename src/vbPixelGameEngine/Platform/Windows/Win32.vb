' Interop declarations and constants for the Win32 API.
' NOTE: These are the pieces of the Windows backend that talk to the operating system directly.

Imports System.Runtime.InteropServices

Friend Module Win32Constants

#Region "Win32 - Const"

  Friend Const VK_CAPITAL = &H14
  Friend Const VK_NUMLOCK = &H90

  Friend Const VK_OEM_1 = &HBA ' ;:
  Friend Const VK_OEM_PLUS = &HBB ' -_
  Friend Const VK_OEM_COMMA = &HBC ' ,<
  Friend Const VK_OEM_MINUS = &HBD ' =+
  Friend Const VK_OEM_PERIOD = 190 ' .>
  Friend Const VK_OEM_2 = &HBF ' /?
  Friend Const VK_OEM_3 = &HC0 ' `~
  Friend Const VK_OEM_4 = &HDB ' [{
  Friend Const VK_OEM_5 = &HDC ' \|
  Friend Const VK_OEM_6 = &HDD ' ]}
  Friend Const VK_OEM_7 = &HDE ' '"

  Friend Const VK_F1 As Integer = &H70
  Friend Const VK_F2 As Integer = &H71
  Friend Const VK_F3 As Integer = &H72
  Friend Const VK_F4 As Integer = &H73
  Friend Const VK_F5 As Integer = &H74
  Friend Const VK_F6 As Integer = &H75
  Friend Const VK_F7 As Integer = &H76
  Friend Const VK_F8 As Integer = &H77
  Friend Const VK_F9 As Integer = &H78
  Friend Const VK_F10 As Integer = &H79
  Friend Const VK_F11 As Integer = &H7A
  Friend Const VK_F12 As Integer = &H7B

  Friend Const VK_DOWN As Integer = &H28
  Friend Const VK_LEFT As Integer = &H25
  Friend Const VK_RIGHT As Integer = &H27
  Friend Const VK_UP As Integer = &H26
  Friend Const VK_RETURN As Integer = &HD
  Friend Const VK_BACK As Integer = &H8
  Friend Const VK_ESCAPE As Integer = &H1B
  Friend Const VK_PAUSE As Integer = &H13
  Friend Const VK_SCROLL As Integer = &H91
  Friend Const VK_TAB As Integer = &H9
  Friend Const VK_DELETE As Integer = &H2E
  Friend Const VK_HOME As Integer = &H24
  Friend Const VK_END As Integer = &H23
  Friend Const VK_PRIOR As Integer = &H21
  Friend Const VK_NEXT As Integer = &H22
  Friend Const VK_INSERT As Integer = &H2D
  Friend Const VK_SHIFT As Integer = &H10
  Friend Const VK_CONTROL As Integer = &H11
  Friend Const VK_SPACE As Integer = &H20
  Friend Const VK_MENU As Integer = &H12

  Friend Const VK_NUMPAD0 As Integer = &H60
  Friend Const VK_NUMPAD1 As Integer = &H61
  Friend Const VK_NUMPAD2 As Integer = &H62
  Friend Const VK_NUMPAD3 As Integer = &H63
  Friend Const VK_NUMPAD4 As Integer = &H64
  Friend Const VK_NUMPAD5 As Integer = &H65
  Friend Const VK_NUMPAD6 As Integer = &H66
  Friend Const VK_NUMPAD7 As Integer = &H67
  Friend Const VK_NUMPAD8 As Integer = &H68
  Friend Const VK_NUMPAD9 As Integer = &H69

  Friend Const VK_MULTIPLY As Integer = &H6A
  Friend Const VK_ADD As Integer = &H6B
  Friend Const VK_DIVIDE As Integer = &H6F
  Friend Const VK_SUBTRACT As Integer = &H6D
  Friend Const VK_DECIMAL As Integer = &H6E

  'Private Const CS_USEDEFAULT As UInteger = &H80000000UI
  'Private Const CS_DBLCLKS As UInteger = 8
  Friend Const CS_VREDRAW As UInteger = 1
  Friend Const CS_HREDRAW As UInteger = 2
  Friend Const CS_OWNDC As Integer = &H20

  'Private Const TME_LEAVE As Integer = &H2

  'Private Const COLOR_WINDOW As UInteger = 5
  Friend Const COLOR_BACKGROUND As UInteger = 1

  Friend Const IDI_APPLICATION As Integer = &H7F00

  'Private Const IDC_CROSS As UInteger = 32515
  Friend Const IDC_ARROW As Integer = 32512

  Friend Const WM_DESTROY As UInteger = 2
  'Private Const WM_PAINT As UInteger = &HF
  Friend Const WM_LBUTTONUP As UInteger = &H202
  'Private Const WM_LBUTTONDBLCLK As UInteger = &H203
  Friend Const WM_MOUSEMOVE As UInteger = &H200
  Friend Const WM_CLOSE As UInteger = &H10
  Friend Const WM_MBUTTONUP As Integer = &H208
  Friend Const WM_MBUTTONDOWN As Integer = &H207
  Friend Const WM_RBUTTONUP As Integer = &H205
  Friend Const WM_RBUTTONDOWN As Integer = &H204
  Friend Const WM_LBUTTONDOWN As Integer = &H201
  Friend Const WM_KEYUP As Integer = &H101
  Friend Const WM_KEYDOWN As Integer = &H100
  Friend Const WM_SYSKEYDOWN As Integer = &H104
  Friend Const WM_SYSKEYUP As Integer = &H105
  Friend Const WM_KILLFOCUS As Integer = &H8
  Friend Const WM_SETFOCUS As Integer = &H7
  Friend Const WM_MOUSELEAVE As Integer = &H2A3
  Friend Const WM_MOUSEWHEEL As Integer = &H20A
  Friend Const WM_SIZE As Integer = &H5
  Friend Const WM_ERASEBKGND As Integer = &H14
  Friend Const WM_CREATE As Integer = &H1
  Friend Const WM_SYSCOMMAND = &H112
  'Private Const WM_GETICON As Integer = &H7F
  'Private Const WM_SETICON As Integer = &H80
  Friend Const SC_KEYMENU = &HF100

  'Private Const SW_SHOWMAXIMIZED As Integer = 3
  'Private Const SW_SHOWNORMAL As Integer = 1

  Friend Const WS_OVERLAPPEDWINDOW As UInteger = &HCF0000
  Friend Const WS_VISIBLE As UInteger = &H10000000
  Friend Const WS_EX_APPWINDOW As UInteger = &H40000UI
  Friend Const WS_EX_WINDOWEDGE As UInteger = &H100
  Friend Const WS_CAPTION As UInteger = &HC00000
  Friend Const WS_SYSMENU As UInteger = &H80000
  Friend Const WS_THICKFRAME As UInteger = &H40000
  Friend Const WS_POPUP As UInteger = &H80000000UI
  Friend Const WS_MINIMIZEBOX = &H20000UI
  Friend Const WS_MAXIMIZEBOX = &H10000UI

  ' Window size and position flags
  'Private Const SWP_NOSIZE As Integer = &H1
  Friend Const SWP_NOMOVE As Integer = &H2
  Friend Const SWP_FRAMECHANGED As Integer = &H20
  Friend Const SWP_NOZORDER As Integer = &H4
  Friend Const SWP_NOOWNERZORDER As UInteger = &H200

  Friend Const GWL_STYLE As Integer = -16
  Friend Const GWL_EXSTYLE As Integer = -20

  'Private Const ICON_BIG As Integer = 1

  Friend Const MONITOR_DEFAULTTONEAREST As Integer = &H2

  'Private Const SW_HIDE As Integer = 0

  Friend Const PFD_DRAW_TO_WINDOW As Integer = &H4
  Friend Const PFD_SUPPORT_OPENGL As Integer = &H20
  Friend Const PFD_DOUBLEBUFFER As Integer = &H1
  Friend Const PFD_TYPE_RGBA As Byte = 0
  Friend Const PFD_MAIN_PLANE As Byte = 0

  Friend Const GL_TEXTURE_2D As UInteger = &HDE1
  Friend Const GL_TEXTURE_MAG_FILTER As UInteger = &H2800
  Friend Const GL_TEXTURE_MIN_FILTER As UInteger = &H2801
  Friend Const GL_NEAREST As UInteger = &H2600
  Friend Const GL_TEXTURE_ENV As UInteger = &H2300
  Friend Const GL_TEXTURE_ENV_MODE As UInteger = &H2200
  Friend Const GL_DECAL As UInteger = &H2101
  Friend Const GL_RGBA As UInteger = &H1908
  Friend Const GL_UNSIGNED_BYTE As UInteger = &H1401
  'Private Const GL_INT As UInteger = &H1404
  Friend Const GL_QUADS As UInteger = &H7
  Friend Const GL_COLOR_BUFFER_BIT As UInteger = &H4000
  Friend Const GL_DEPTH_BUFFER_BIT As UInteger = &H100
  Friend Const GL_DEPTH_TEST As UInteger = &HB71
  Friend Const GL_CULL_FACE As UInteger = &HB44
  Friend Const GL_FRONT As UInteger = &H404
  Friend Const GL_BACK As UInteger = &H405
  Friend Const GL_MODELVIEW As UInteger = &H1700
  Friend Const GL_PROJECTION As UInteger = &H1701
  Friend Const GL_BLEND As UInteger = &HBE2
  Friend Const GL_ZERO As UInteger = 0
  Friend Const GL_ONE As UInteger = 1
  Friend Const GL_SRC_ALPHA As UInteger = &H302
  Friend Const GL_ONE_MINUS_SRC_ALPHA As UInteger = &H303
  Friend Const GL_DST_COLOR As UInteger = &H306
  Friend Const GL_LINEAR As UInteger = &H2601
  Friend Const GL_REPEAT As UInteger = &H2901
  Friend Const GL_CLAMP_TO_EDGE As UInteger = &H812F
  Friend Const GL_TEXTURE_WRAP_S As UInteger = &H2802
  Friend Const GL_TEXTURE_WRAP_T As UInteger = &H2803
  Friend Const GL_MODULATE As UInteger = &H2100
  Friend Const GL_LINES As UInteger = &H1
  Friend Const GL_LINE_LOOP As UInteger = &H2
  Friend Const GL_LINE_STRIP As UInteger = &H3
  Friend Const GL_TRIANGLES As UInteger = &H4
  Friend Const GL_TRIANGLE_STRIP As UInteger = &H5
  Friend Const GL_TRIANGLE_FAN As UInteger = &H6
  Friend Const GL_FRONT_AND_BACK As UInteger = &H408
  Friend Const GL_LINE As UInteger = &H1B01
  Friend Const GL_FILL As UInteger = &H1B02

#End Region

End Module

Friend Class Win32

  Delegate Function WndProc(hWnd As IntPtr, msg As UInteger, wParam As IntPtr, lParam As IntPtr) As IntPtr

#Region "Win32 - Structure"

  <StructLayout(LayoutKind.Sequential)>
  Friend Structure WINDOWPLACEMENT
    Public Length As UInteger
    Public Flags As UInteger
    Public ShowCmd As UInteger
    Public MinPosition As Point
    Public MaxPosition As Point
    Public NormalPosition As RECT
    'Public Device As RECT ' only on Mac?
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Friend Class CREATESTRUCT
    Public lpCreateParams As IntPtr
    Public hInstance As IntPtr
    Public hMenu As IntPtr
    Public hwndParent As IntPtr
    Public cy As Integer
    Public cx As Integer
    Public y As Integer
    Public x As Integer
    Public style As Integer
    Public lpszName As String
    Public lpszClass As String
    Public dwExStyle As UInteger
  End Class

  <StructLayout(LayoutKind.Sequential)>
  Friend Structure Point
    Public X As Integer
    Public Y As Integer
    Public Sub New(x As Integer, y As Integer)
      Me.X = x
      Me.Y = y
    End Sub
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Friend Structure RECT
    Public Left As Integer
    Public Top As Integer
    Public Right As Integer
    Public Bottom As Integer
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Friend Structure MONITORINFO
    Public cbSize As Integer
    Public rcMonitor As RECT
    Public rcWork As RECT
    Public dwFlags As UInt32
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Friend Structure MSG
    Public hWnd As IntPtr
    Public message As UInteger
    Public wParam As IntPtr
    Public lParam As IntPtr
    Public time As Integer
    Public pt As Point
  End Structure

  <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Auto)>
  Friend Structure WNDCLASS
    <MarshalAs(UnmanagedType.U4)> Public Style As Integer
    Public WndProc As IntPtr
    Public ClsExtra As Integer
    Public WndExtra As Integer
    Public hInstance As IntPtr
    Public hIcon As IntPtr
    Public hCursor As IntPtr
    Public hBackground As IntPtr
    Public MenuName As String
    Public ClassName As String
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Friend Structure TRACKMOUSEEVENTSTRUCT
    <MarshalAs(UnmanagedType.U4)> Public cbSize As Integer
    <MarshalAs(UnmanagedType.U4)> Public dwFlags As Integer
    Public hWnd As IntPtr
    <MarshalAs(UnmanagedType.U4)> Public dwHoverTime As Integer
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Friend Structure PIXELFORMATDESCRIPTOR
    Public nSize As UShort
    Public nVersion As UShort
    Public dwFlags As UInteger
    Public iPixelType As Byte
    Public cColorBits As Byte
    Public cRedBits As Byte
    Public cRedShift As Byte
    Public cGreenBits As Byte
    Public cGreenShift As Byte
    Public cBlueBits As Byte
    Public cBlueShift As Byte
    Public cAlphaBits As Byte
    Public cAlphaShift As Byte
    Public cAccumBits As Byte
    Public cAccumRedBits As Byte
    Public cAccumGreenBits As Byte
    Public cAccumBlueBits As Byte
    Public cAccumAlphaBits As Byte
    Public cDepthBits As Byte
    Public cStencilBits As Byte
    Public cAuxBuffers As Byte
    Public iLayerType As Byte
    Public bReserved As Byte
    Public dwLayerMask As UInteger
    Public dwVisibleMask As UInteger
    Public dwDamageMask As UInteger
  End Structure

#End Region

#Region "Win32 - P/Invoke"

  Friend Declare Function ShowCursor Lib "user32" (show As Integer) As Integer

  Friend Declare Function wglCreateContext Lib "opengl32" (hdc As IntPtr) As IntPtr
#Disable Warning CA2101 ' Specify marshaling for P/Invoke string arguments
  Friend Declare Function wglGetProcAddress Lib "opengl32" Alias "wglGetProcAddress" (<MarshalAs(UnmanagedType.LPStr)> lpProcName As String) As IntPtr
#Enable Warning CA2101 ' Specify marshaling for P/Invoke string arguments
  Friend Declare Function wglMakeCurrent Lib "opengl32" (hdc As IntPtr, hglrc As IntPtr) As Integer
  Friend Declare Sub glViewport Lib "opengl32" (x As Integer, y As Integer, width As Integer, height As Integer)
  Friend Declare Sub glEnable Lib "opengl32.dll" (cap As UInteger)
  Friend Declare Sub glGenTextures Lib "opengl32.dll" (n As Integer, ByRef textures As UInteger)
  Friend Declare Sub glBindTexture Lib "opengl32.dll" (target As UInteger, texture As UInteger)
  Friend Declare Sub glTexParameteri Lib "opengl32.dll" (target As UInteger, pname As UInteger, param As Integer)
  Friend Declare Sub glTexEnvf Lib "opengl32.dll" (target As UInteger, pname As UInteger, param As Single)
  Friend Declare Sub glTexImage2D Lib "opengl32.dll" (target As UInteger, level As Integer, internalformat As Integer, width As Integer, height As Integer, border As Integer, format As UInteger, type As UInteger, data As IntPtr)
  Friend Declare Sub glTexSubImage2D Lib "opengl32.dll" (target As UInteger, level As Integer, xoffset As Integer, yoffset As Integer, width As Integer, height As Integer, format As UInteger, type As UInteger, pixels As IntPtr)
  Friend Declare Sub glBegin Lib "opengl32.dll" (mode As UInteger)
  Friend Declare Sub glTexCoord2f Lib "opengl32.dll" (s As Single, t As Single)
  Friend Declare Sub glEnd Lib "opengl32.dll" ()
  Friend Declare Sub glVertex3f Lib "opengl32.dll" (x As Single, y As Single, z As Single)
  Friend Declare Function wglDeleteContext Lib "opengl32.dll" (hglrc As IntPtr) As Boolean
  Friend Declare Sub glClear Lib "opengl32.dll" (mask As UInteger)
  Friend Declare Sub glDisable Lib "opengl32.dll" (cap As UInteger)
  Friend Declare Sub glBlendFunc Lib "opengl32.dll" (sfactor As UInteger, dfactor As UInteger)
  Friend Declare Sub glColor4ub Lib "opengl32.dll" (r As Byte, g As Byte, b As Byte, a As Byte)
  Friend Declare Sub glTexCoord4f Lib "opengl32.dll" (s As Single, t As Single, r As Single, q As Single)
  Friend Declare Sub glVertex2f Lib "opengl32.dll" (x As Single, y As Single)
  Friend Declare Sub glDeleteTextures Lib "opengl32.dll" (n As Integer, ByRef textures As UInteger)
  Friend Declare Sub glPolygonMode Lib "opengl32.dll" (face As UInteger, mode As UInteger)
  Friend Declare Sub glClearColor Lib "opengl32.dll" (r As Single, g As Single, b As Single, a As Single)
  Friend Declare Sub glMatrixMode Lib "opengl32.dll" (mode As UInteger)
  Friend Declare Sub glLoadIdentity Lib "opengl32.dll" ()
  Friend Declare Sub glLoadMatrixf Lib "opengl32.dll" (m As Single())
  Friend Declare Sub glCullFace Lib "opengl32.dll" (mode As UInteger)

  Friend Declare Function GetSystemMetrics Lib "user32.dll" (index As Integer) As Integer
  Friend Declare Function AdjustWindowRectEx Lib "user32.dll" (ByRef lpRect As RECT, dwStyle As UInteger, bMenu As Boolean, dwExStyle As UInteger) As Boolean
  Friend Declare Function CreateWindowEx Lib "user32.dll" Alias "CreateWindowExW" (exStyle As UInteger,
                                                                                   atom As UShort,
                                                                                   <MarshalAs(UnmanagedType.LPWStr)> windowName As String,
                                                                                   style As UInteger,
                                                                                   x As Integer,
                                                                                   y As Integer,
                                                                                   width As Integer,
                                                                                   height As Integer,
                                                                                   wndParent As IntPtr,
                                                                                   menu As IntPtr,
                                                                                   hInstance As IntPtr,
                                                                                   lpParam As IntPtr) As IntPtr
  Friend Declare Function DefWindowProc Lib "user32.dll" Alias "DefWindowProcW" (hWnd As IntPtr, msg As UInteger, wParam As IntPtr, lParam As IntPtr) As IntPtr
  Friend Declare Function DestroyWindow Lib "user32.dll" (hWnd As IntPtr) As Boolean
  Friend Declare Function DispatchMessage Lib "user32.dll" Alias "DispatchMessageW" (ByRef lpMsg As MSG) As Integer
  Friend Declare Function FindWindow Lib "user32.dll" (<MarshalAs(UnmanagedType.LPWStr)> lpClassName As String,
                                                       <MarshalAs(UnmanagedType.LPWStr)> lpWindowName As String) As Boolean
  Friend Declare Function GetDC Lib "user32" (hWnd As IntPtr) As IntPtr
  Friend Declare Function GetDesktopWindow Lib "user32.dll" () As IntPtr
  Friend Declare Function GetKeyState Lib "user32.dll" (virtKey As Integer) As Short
  Friend Declare Function GetMessage Lib "user32.dll" Alias "GetMessageW" (ByRef lpMsg As MSG, hWnd As IntPtr, wMsgFilterMin As UInteger, wMsgFilterMax As UInteger) As Integer
  Friend Declare Function GetMonitorInfo Lib "user32.dll" Alias "GetMonitorInfoA" (hMonitor As IntPtr, ByRef lpmi As MONITORINFO) As Boolean
  Friend Declare Function GetWindowLong Lib "user32.dll" Alias "GetWindowLongA" (hWnd As IntPtr, index As Integer) As Long
  Friend Declare Function GetWindowPlacement Lib "user32.dll" (hWnd As IntPtr, ByRef lpwndpl As WINDOWPLACEMENT) As Boolean
  Friend Declare Function ClientToScreen Lib "user32.dll" (hWnd As IntPtr, ByRef lpPoint As Point) As Boolean
  Friend Declare Function GetClientRect Lib "user32.dll" (hWnd As IntPtr, ByRef lpRect As RECT) As Boolean
  Friend Declare Function SetCursor Lib "user32.dll" (hCursor As IntPtr) As IntPtr
  Friend Declare Function LoadCursor Lib "user32.dll" Alias "LoadCursorA" (hInstance As IntPtr, cursorName As Integer) As IntPtr
  Friend Declare Function LoadIcon Lib "user32.dll" Alias "LoadIconA" (hInstance As IntPtr, lpIconName As Integer) As IntPtr
  Friend Declare Function MonitorFromWindow Lib "user32.dll" (hwnd As IntPtr, dwFlags As UInteger) As IntPtr
  Friend Declare Sub PostQuitMessage Lib "user32.dll" (exitCode As Integer)

  ' Files dragged from Explorer onto the window (WM_DROPFILES)
  Friend Const WM_DROPFILES As Integer = &H233
  Friend Declare Sub DragAcceptFiles Lib "shell32.dll" (hWnd As IntPtr, fAccept As Boolean)
  Friend Declare Unicode Function DragQueryFile Lib "shell32.dll" Alias "DragQueryFileW" (hDrop As IntPtr, iFile As UInteger, lpszFile As System.Text.StringBuilder, cch As UInteger) As UInteger
  Friend Declare Sub DragFinish Lib "shell32.dll" (hDrop As IntPtr)
  Friend Declare Function DragQueryPoint Lib "shell32.dll" (hDrop As IntPtr, ByRef pt As Point) As Integer
  Friend Declare Function PostMessage Lib "user32.dll" Alias "PostMessageA" (hwnd As IntPtr, wMsg As UInteger, wParam As IntPtr, lParam As IntPtr) As Boolean
  Friend Declare Function CreateIconFromResourceEx Lib "user32.dll" (presbits As Byte(), dwResSize As UInteger, fIcon As Boolean, dwVer As UInteger, cxDesired As Integer, cyDesired As Integer, flags As UInteger) As IntPtr
  Friend Declare Function DestroyIcon Lib "user32.dll" (hIcon As IntPtr) As Boolean
  Friend Declare Function RegisterClass Lib "user32.dll" Alias "RegisterClassW" (ByRef lpWndClass As WNDCLASS) As UShort
  Friend Declare Function UnregisterClass Lib "user32.dll" Alias "UnregisterClassW" (<MarshalAs(UnmanagedType.LPWStr)> className As String, hInstance As IntPtr) As Boolean
  Friend Declare Function SendMessage Lib "user32.dll" Alias "SendMessageA" (hWnd As IntPtr, msg As UInteger, wParam As IntPtr, lParam As IntPtr) As IntPtr
  Friend Declare Function SetWindowLong Lib "user32.dll" Alias "SetWindowLongA" (hWnd As IntPtr, index As Integer, newLong As Long) As Long
  Friend Declare Function SetWindowPlacement Lib "user32.dll" (hWnd As IntPtr, ByRef lpwndpl As WINDOWPLACEMENT) As Boolean
  Friend Declare Function SetWindowPos Lib "user32.dll" (hWnd As IntPtr, hWndInsertAfter As IntPtr, x As Integer, y As Integer, cx As Integer, cy As Integer, flags As UInteger) As Boolean
  Friend Declare Function SetWindowText Lib "user32.dll" Alias "SetWindowTextW" (hwnd As IntPtr, <MarshalAs(UnmanagedType.LPWStr)> lpString As String) As Boolean
  Friend Declare Function ShowWindow Lib "user32.dll" (hWnd As IntPtr, cmdShow As Integer) As <MarshalAs(UnmanagedType.Bool)> Boolean
  Friend Declare Function TrackMouseEvent Lib "user32.dll" (ByRef tme As TRACKMOUSEEVENTSTRUCT) As Boolean
  Friend Declare Function TranslateMessage Lib "user32.dll" (ByRef lpMsg As MSG) As Boolean
  Friend Declare Function UpdateWindow Lib "user32.dll" (hWnd As IntPtr) As Boolean

  Friend Declare Function FreeConsole Lib "kernel32.dll" () As Boolean
  Friend Declare Function GetConsoleWindow Lib "kernel32.dll" () As IntPtr
  Friend Declare Function GetLastError Lib "kernel32.dll" () As UInteger
  Friend Declare Function GetModuleHandle Lib "kernel32.dll" Alias "GetModuleHandleA" (lpModuleName As IntPtr) As IntPtr

  Friend Declare Function ChoosePixelFormat Lib "gdi32" (hdc As IntPtr, ByRef pfd As PIXELFORMATDESCRIPTOR) As Integer
  Friend Declare Function SetPixelFormat Lib "gdi32" (hdc As IntPtr, iPixelFormat As Integer, ByRef pfd As PIXELFORMATDESCRIPTOR) As Integer
  Friend Declare Function SwapBuffers Lib "gdi32.dll" (hdc As IntPtr) As Boolean

#End Region

End Class
