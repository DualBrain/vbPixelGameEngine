Imports System.Runtime.InteropServices

''' <summary>Tells .NET which file each library name in the DllImport declarations stands for on this system.</summary>
Friend Module NativeLibraries

  ''' <summary>Call once, before anything is drawn.</summary>
  Public Sub Register()
    NativeLibrary.SetDllImportResolver(GetType(NativeLibraries).Assembly,
      Function(name, assembly, path) As IntPtr
        Select Case name
          Case "gl"
            Return NativeLibrary.Load(If(OperatingSystem.IsWindows(), "opengl32",
                                      If(OperatingSystem.IsMacOS(), "/System/Library/Frameworks/OpenGL.framework/OpenGL", "libGL.so.1")))
          Case "glut"
            Return NativeLibrary.Load(If(OperatingSystem.IsWindows(), "freeglut",
                                      If(OperatingSystem.IsMacOS(), "/System/Library/Frameworks/GLUT.framework/GLUT", "libglut.so.3")))
          Case Else
            Return IntPtr.Zero
        End Select
      End Function)
  End Sub

End Module
