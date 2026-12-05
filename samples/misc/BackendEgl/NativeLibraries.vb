Imports System.Runtime.InteropServices

''' <summary>Tells .NET which file each library name in the DllImport declarations stands for on this system.</summary>
Friend Module NativeLibraries

  Private Const EglName As String = "egl"

  ''' <summary>The file name of the EGL library on this system.</summary>
  Public Function EglFile() As String
    If OperatingSystem.IsWindows() Then Return "libEGL" ' ANGLE
    If OperatingSystem.IsMacOS() Then Return "libEGL.dylib"
    Return "libEGL.so.1"
  End Function

  ''' <summary>True if EGL can be loaded here.</summary>
  Public Function HasEgl() As Boolean
    Dim handle As IntPtr
    If Not NativeLibrary.TryLoad(EglFile(), handle) Then Return False
    NativeLibrary.Free(handle)
    Return True
  End Function

  ''' <summary>Call once, before anything is drawn.</summary>
  Public Sub Register()
    NativeLibrary.SetDllImportResolver(GetType(NativeLibraries).Assembly,
      Function(name, assembly, path) As IntPtr
        Select Case name
          Case "egl"
            Return NativeLibrary.Load(EglFile())
          Case "gles"
            Return NativeLibrary.Load(If(OperatingSystem.IsWindows(), "libGLESv2",
                                      If(OperatingSystem.IsMacOS(), "libGLESv2.dylib", "libGLESv2.so.2")))
          Case Else
            Return IntPtr.Zero
        End Select
      End Function)
  End Sub

End Module
