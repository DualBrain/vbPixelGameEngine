Imports System.Runtime.InteropServices

' The few C library calls the framebuffer backend needs (Linux, 64 bit).
Friend Module Libc

  Public Const O_RDONLY As Integer = 0
  Public Const O_RDWR As Integer = 2
  Public Const O_NONBLOCK As Integer = &H800
  Public Const PROT_READ_WRITE As Integer = 3
  Public Const MAP_SHARED As Integer = 1

  <DllImport("libc", EntryPoint:="open", SetLastError:=True)>
  Public Function Open(path As String, flags As Integer, Optional mode As UInteger = 0UI) As Integer
  End Function

  <DllImport("libc", EntryPoint:="close")>
  Public Function Close(fd As Integer) As Integer
  End Function

  <DllImport("libc", EntryPoint:="read")>
  Public Function Read(fd As Integer, buffer As Byte(), count As UIntPtr) As IntPtr
  End Function

  <DllImport("libc", EntryPoint:="ioctl", SetLastError:=True)>
  Public Function Ioctl(fd As Integer, request As ULong, buffer As Byte()) As Integer
  End Function

  <DllImport("libc", EntryPoint:="ioctl", SetLastError:=True)>
  Public Function IoctlInt(fd As Integer, request As ULong, value As Integer) As Integer
  End Function

  <DllImport("libc", EntryPoint:="ioctl", SetLastError:=True)>
  Public Function IoctlRef(fd As Integer, request As ULong, ByRef value As Integer) As Integer
  End Function

  <DllImport("libc", EntryPoint:="mmap", SetLastError:=True)>
  Public Function MMap(address As IntPtr, length As UIntPtr, protection As Integer, flags As Integer, fd As Integer, offset As Long) As IntPtr
  End Function

  <DllImport("libc", EntryPoint:="munmap")>
  Public Function MUnmap(address As IntPtr, length As UIntPtr) As Integer
  End Function

  <DllImport("libc", EntryPoint:="ftruncate")>
  Public Function FTruncate(fd As Integer, length As Long) As Integer
  End Function

End Module
