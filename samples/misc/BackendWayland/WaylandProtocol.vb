Imports System.Runtime.InteropServices

' What it takes to speak Wayland from .NET without any generated C code: the calls into libwayland-client, and the
' description of the xdg-shell protocol (the one that gives a program a window), which libwayland-client does not
' contain because it is generated from an XML file. The core interfaces (wl_surface, wl_shm ...) come from the library
' itself; the three xdg interfaces are built here in unmanaged memory in the layout of C's struct wl_interface.

''' <summary>Native calls and protocol descriptions for libwayland-client.</summary>
Friend NotInheritable Class WaylandProtocol

  Public Const Library As String = "libwayland-client.so.0"

  <DllImport(Library)> Public Shared Function wl_display_connect(name As IntPtr) As IntPtr
  End Function
  <DllImport(Library)> Public Shared Sub wl_display_disconnect(display As IntPtr)
  End Sub
  <DllImport(Library)> Public Shared Function wl_display_roundtrip(display As IntPtr) As Integer
  End Function
  <DllImport(Library)> Public Shared Function wl_display_dispatch_pending(display As IntPtr) As Integer
  End Function
  <DllImport(Library)> Public Shared Function wl_display_prepare_read(display As IntPtr) As Integer
  End Function
  <DllImport(Library)> Public Shared Function wl_display_read_events(display As IntPtr) As Integer
  End Function
  <DllImport(Library)> Public Shared Sub wl_display_cancel_read(display As IntPtr)
  End Sub
  <DllImport(Library)> Public Shared Function wl_display_flush(display As IntPtr) As Integer
  End Function
  <DllImport(Library)> Public Shared Function wl_display_get_fd(display As IntPtr) As Integer
  End Function
  <DllImport(Library)> Public Shared Function wl_proxy_add_listener(proxy As IntPtr, implementation As IntPtr, data As IntPtr) As Integer
  End Function
  <DllImport(Library)> Public Shared Sub wl_proxy_destroy(proxy As IntPtr)
  End Sub
  <DllImport(Library)> Private Shared Function wl_proxy_marshal_array_flags(proxy As IntPtr, opcode As UInteger, [interface] As IntPtr, version As UInteger, flags As UInteger, args As Long()) As IntPtr
  End Function

  <DllImport("libc.so.6")> Public Shared Function memfd_create(<MarshalAs(UnmanagedType.LPStr)> name As String, flags As UInteger) As Integer
  End Function
  <DllImport("libc.so.6")> Public Shared Function ftruncate(fd As Integer, length As IntPtr) As Integer
  End Function
  <DllImport("libc.so.6")> Public Shared Function mmap(address As IntPtr, length As IntPtr, protection As Integer, flags As Integer, fd As Integer, offset As IntPtr) As IntPtr
  End Function
  <DllImport("libc.so.6")> Public Shared Function munmap(address As IntPtr, length As IntPtr) As Integer
  End Function
  <DllImport("libc.so.6")> Public Shared Function close(fd As Integer) As Integer
  End Function
  <DllImport("libc.so.6")> Public Shared Function poll(ByRef fds As PollFd, count As UIntPtr, timeout As Integer) As Integer
  End Function

  <StructLayout(LayoutKind.Sequential)>
  Public Structure PollFd
    Public Fd As Integer
    Public Events As Short
    Public Revents As Short
  End Structure

  Private Const MarshalFlagDestroy As UInteger = 1

  ''' <summary>Sends a request. <paramref name="args"/> holds one 8 byte value per argument in the message's signature
  ''' (a new object takes 0 and is returned as the new proxy).</summary>
  Public Shared Function Request(proxy As IntPtr, opcode As Integer, [interface] As IntPtr, version As Integer, ParamArray args As Long()) As IntPtr
    Return wl_proxy_marshal_array_flags(proxy, CUInt(opcode), [interface], CUInt(version), 0, If(args.Length = 0, New Long() {0}, args))
  End Function

  ''' <summary>Sends a request that destroys the object it is sent to.</summary>
  Public Shared Sub DestroyingRequest(proxy As IntPtr, opcode As Integer)
    wl_proxy_marshal_array_flags(proxy, CUInt(opcode), IntPtr.Zero, 0, MarshalFlagDestroy, New Long() {0})
  End Sub

  ''' <summary>One of the interfaces that libwayland-client exports (such as "wl_surface").</summary>
  Public Shared Function CoreInterface(name As String) As IntPtr
    Dim handle = NativeLibrary.Load(Library)
    Return NativeLibrary.GetExport(handle, name & "_interface")
  End Function

  ' The xdg-shell protocol, version 1, described as struct wl_interface (name, version, method count, methods, event count, events)
  Public Shared XdgWmBase As IntPtr
  Public Shared XdgSurface As IntPtr
  Public Shared XdgToplevel As IntPtr

  Private Shared s_built As Boolean

  Public Shared Sub BuildXdgInterfaces()
    If s_built Then Return
    s_built = True

    XdgWmBase = Marshal.AllocHGlobal(40)
    XdgSurface = Marshal.AllocHGlobal(40)
    XdgToplevel = Marshal.AllocHGlobal(40)
    Dim wlSurface = CoreInterface("wl_surface")
    Dim none = IntPtr.Zero

    Fill(XdgWmBase, "xdg_wm_base", 1,
         {Message("destroy", "", {}), Message("create_positioner", "n", {none}), Message("get_xdg_surface", "no", {XdgSurface, wlSurface}), Message("pong", "u", {none})},
         {Message("ping", "u", {none})})
    Fill(XdgSurface, "xdg_surface", 1,
         {Message("destroy", "", {}), Message("get_toplevel", "n", {XdgToplevel}), Message("get_popup", "n?oo", {none, none, none}),
          Message("set_window_geometry", "iiii", {none, none, none, none}), Message("ack_configure", "u", {none})},
         {Message("configure", "u", {none})})
    Fill(XdgToplevel, "xdg_toplevel", 1,
         {Message("destroy", "", {}), Message("set_parent", "?o", {none}), Message("set_title", "s", {none}), Message("set_app_id", "s", {none}),
          Message("show_window_menu", "ouii", {none, none, none, none}), Message("move", "ou", {none, none}), Message("resize", "ouu", {none, none, none}),
          Message("set_max_size", "ii", {none, none}), Message("set_min_size", "ii", {none, none}), Message("set_maximized", "", {}),
          Message("unset_maximized", "", {}), Message("set_fullscreen", "?o", {none}), Message("unset_fullscreen", "", {}), Message("set_minimized", "", {})},
         {Message("configure", "iia", {none, none, none}), Message("close", "", {})})

  End Sub

  ' struct wl_message { const char *name; const char *signature; const struct wl_interface **types; } is 24 bytes
  Private Shared Function Message(name As String, signature As String, types As IntPtr()) As IntPtr
    Dim m = Marshal.AllocHGlobal(24)
    Dim typeArray = Marshal.AllocHGlobal(Math.Max(1, types.Length) * IntPtr.Size)
    Marshal.WriteIntPtr(typeArray, IntPtr.Zero)
    For i = 0 To types.Length - 1 : Marshal.WriteIntPtr(typeArray, i * IntPtr.Size, types(i)) : Next
    Marshal.WriteIntPtr(m, 0, Marshal.StringToHGlobalAnsi(name))
    Marshal.WriteIntPtr(m, 8, Marshal.StringToHGlobalAnsi(signature))
    Marshal.WriteIntPtr(m, 16, typeArray)
    Return m
  End Function

  Private Shared Function MessageArray(messages As IntPtr()) As IntPtr
    Dim block = Marshal.AllocHGlobal(Math.Max(1, messages.Length) * 24)
    For i = 0 To messages.Length - 1
      For b = 0 To 23 Step 8
        Marshal.WriteInt64(block, i * 24 + b, Marshal.ReadInt64(messages(i), b))
      Next
    Next
    Return block
  End Function

  ' struct wl_interface { const char *name; int version; int method_count; const struct wl_message *methods; int event_count; const struct wl_message *events; }
  Private Shared Sub Fill(target As IntPtr, name As String, version As Integer, methods As IntPtr(), events As IntPtr())
    Marshal.WriteIntPtr(target, 0, Marshal.StringToHGlobalAnsi(name))
    Marshal.WriteInt32(target, 8, version)
    Marshal.WriteInt32(target, 12, methods.Length)
    Marshal.WriteIntPtr(target, 16, MessageArray(methods))
    Marshal.WriteInt32(target, 24, events.Length)
    Marshal.WriteIntPtr(target, 32, MessageArray(events))
  End Sub

End Class
