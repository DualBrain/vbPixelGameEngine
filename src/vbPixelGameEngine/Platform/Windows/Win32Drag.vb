' Dragging files out of the window to Explorer and other applications (OLE drag and drop, Windows only).
' The data object is the shell's own (SHCreateDataObject over the files' item ids), so the target gets the same
' formats it would from an Explorer window: CF_HDROP, the shell id list, "Preferred DropEffect" ...

Imports System.IO
Imports System.Runtime.InteropServices

Friend Module Win32Drag

  ' The drop source is a small COM object built by hand: a block of memory that starts with a pointer to a table of function pointers (IUnknown's
  ' three, then IDropSource's two). Windows calls through those pointers. Nothing here uses the runtime's COM marshalling, which a trimmed,
  ' ahead-of-time compiled program cannot rely on.

  Private Delegate Function QueryInterfaceFn(self As IntPtr, ByRef riid As Guid, ByRef ppv As IntPtr) As Integer
  Private Delegate Function AddRefFn(self As IntPtr) As UInteger
  Private Delegate Function ReleaseFn(self As IntPtr) As UInteger
  Private Delegate Function QueryContinueDragFn(self As IntPtr, escapePressed As Integer, keyState As Integer) As Integer
  Private Delegate Function GiveFeedbackFn(self As IntPtr, effect As Integer) As Integer

  Private Const MK_LBUTTON As Integer = 1
  Private Const DRAGDROP_S_DROP As Integer = &H40100
  Private Const DRAGDROP_S_CANCEL As Integer = &H40101
  Private Const DRAGDROP_S_USEDEFAULTCURSORS As Integer = &H40102
  Private Const E_NOINTERFACE As Integer = &H80004002

  ' static, so the delegates (and the function pointers made from them) live as long as the program
  Private ReadOnly QueryInterfaceDelegate As New QueryInterfaceFn(AddressOf DropQueryInterface)
  Private ReadOnly AddRefDelegate As New AddRefFn(AddressOf DropAddRef)
  Private ReadOnly ReleaseDelegate As New ReleaseFn(AddressOf DropRelease)
  Private ReadOnly QueryContinueDragDelegate As New QueryContinueDragFn(AddressOf DropQueryContinueDrag)
  Private ReadOnly GiveFeedbackDelegate As New GiveFeedbackFn(AddressOf DropGiveFeedback)

  Private ReadOnly IidUnknown As New Guid("00000000-0000-0000-C000-000000000046")
  Private ReadOnly IidDropSource As New Guid("00000121-0000-0000-C000-000000000046")

  Private Function DropQueryInterface(self As IntPtr, ByRef riid As Guid, ByRef ppv As IntPtr) As Integer
    If riid = IidUnknown OrElse riid = IidDropSource Then
      ppv = self
      Return 0
    End If
    ppv = IntPtr.Zero
    Return E_NOINTERFACE
  End Function

  ' The object lives only for the one DoDragDrop call that is given it, and is freed after, so it needs no count of its own.
  Private Function DropAddRef(self As IntPtr) As UInteger
    Return 2UI
  End Function

  Private Function DropRelease(self As IntPtr) As UInteger
    Return 1UI
  End Function

  Private Function DropQueryContinueDrag(self As IntPtr, escapePressed As Integer, keyState As Integer) As Integer
    If escapePressed <> 0 Then Return DRAGDROP_S_CANCEL
    If (keyState And MK_LBUTTON) = 0 Then Return DRAGDROP_S_DROP
    Return 0
  End Function

  Private Function DropGiveFeedback(self As IntPtr, effect As Integer) As Integer
    Return DRAGDROP_S_USEDEFAULTCURSORS
  End Function

  ''' <summary>Makes the drop source object: returns its address, and the memory to free with <see cref="FreeDropSource"/> afterwards.</summary>
  Private Function CreateDropSource(ByRef table As IntPtr) As IntPtr
    table = Marshal.AllocHGlobal(5 * IntPtr.Size)
    Marshal.WriteIntPtr(table, 0 * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(QueryInterfaceDelegate))
    Marshal.WriteIntPtr(table, 1 * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(AddRefDelegate))
    Marshal.WriteIntPtr(table, 2 * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(ReleaseDelegate))
    Marshal.WriteIntPtr(table, 3 * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(QueryContinueDragDelegate))
    Marshal.WriteIntPtr(table, 4 * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(GiveFeedbackDelegate))
    Dim obj = Marshal.AllocHGlobal(IntPtr.Size)
    Marshal.WriteIntPtr(obj, table)
    Return obj
  End Function

  Private Sub FreeDropSource(obj As IntPtr, table As IntPtr)
    Marshal.FreeHGlobal(obj)
    Marshal.FreeHGlobal(table)
  End Sub

  <DllImport("ole32.dll")>
  Private Function OleInitialize(pvReserved As IntPtr) As Integer
  End Function

  <DllImport("ole32.dll")>
  Private Function DoDragDrop(pDataObj As IntPtr, pDropSource As IntPtr, dwOKEffects As Integer, ByRef pdwEffect As Integer) As Integer
  End Function

  <DllImport("ole32.dll")>
  Private Sub CoTaskMemFree(pv As IntPtr)
  End Sub

  <DllImport("shell32.dll", CharSet:=CharSet.Unicode)>
  Private Function SHParseDisplayName(name As String, bindingContext As IntPtr, ByRef pidl As IntPtr, sfgaoIn As UInteger, ByRef sfgaoOut As UInteger) As Integer
  End Function

  <DllImport("shell32.dll")>
  Private Function ILFindLastID(pidl As IntPtr) As IntPtr
  End Function

  <DllImport("shell32.dll")>
  Private Function SHCreateDataObject(pidlFolder As IntPtr, cidl As UInteger, apidl As IntPtr(), pdtInner As IntPtr, ByRef riid As Guid, ByRef ppv As IntPtr) As Integer
  End Function

  Private Const DROPEFFECT_COPY As Integer = 1

  ''' <summary>
  ''' Runs a copy drag of the files, which must all be in one folder; returns when the user drops or cancels (so it keeps
  ''' the calling thread, which must be a single-threaded apartment thread, in a modal loop). True when something accepted a copy.
  ''' </summary>
  Friend Function DragFiles(files As IReadOnlyList(Of String)) As Boolean
    If files.Count = 0 Then Return False
    Dim parent = Path.GetDirectoryName(files(0))
    If parent Is Nothing Then Return False
    OleInitialize(IntPtr.Zero)    ' S_FALSE when the thread already has it; either is fine
    Dim parentPidl = IntPtr.Zero
    Dim childPidls As New List(Of IntPtr)
    Dim data = IntPtr.Zero
    Try
      Dim attrs As UInteger
      If SHParseDisplayName(parent, IntPtr.Zero, parentPidl, 0UI, attrs) <> 0 Then Return False
      For Each f In files
        Dim pidl = IntPtr.Zero
        If SHParseDisplayName(f, IntPtr.Zero, pidl, 0UI, attrs) <> 0 Then Return False
        childPidls.Add(pidl)
      Next
      Dim children = childPidls.Select(Function(p) ILFindLastID(p)).ToArray()
      Dim iid As New Guid("0000010e-0000-0000-C000-000000000046")   ' IDataObject
      If SHCreateDataObject(parentPidl, CUInt(children.Length), children, IntPtr.Zero, iid, data) <> 0 Then Return False
      Dim effect As Integer
      Dim table As IntPtr
      Dim source = CreateDropSource(table)
      Dim hr As Integer
      Try
        hr = DoDragDrop(data, source, DROPEFFECT_COPY, effect)
      Finally
        FreeDropSource(source, table)
      End Try
      Return hr = &H40100 AndAlso effect <> 0
    Finally
      If data <> IntPtr.Zero Then Marshal.Release(data)
      For Each p In childPidls
        CoTaskMemFree(p)
      Next
      If parentPidl <> IntPtr.Zero Then CoTaskMemFree(parentPidl)
    End Try
  End Function

End Module
