Imports System.Buffers.Binary
Imports System.Net
Imports System.Net.Sockets
Imports System.Runtime.CompilerServices
Imports System.Runtime.InteropServices
Imports System.Security.Cryptography
Imports System.Text
Imports System.Threading
Imports System.Threading.Channels

' Port of the olcPGEX_Network extension v1.0: a small client/server messaging library over TCP.
' It does not depend on the engine; it is here because the original ships with the extensions.
'
' A message is an id (your own Enum) and a body of bytes. Values are pushed on to the body and popped off in
' reverse order, like a stack:
'
'   Enum Msg As Integer : Ping : Chat : End Enum
'
'   Dim m As New Message(Of Msg)(Msg.Chat)
'   m.Push(42).Push(3.5F)                 ' an Integer, then a Single
'   Dim f = m.Pop(Of Single)()            ' 3.5F first...
'   Dim i = m.Pop(Of Integer)()           ' ...then 42
'
' A server derives from ServerInterface and overrides what it cares about; a client uses ClientInterface:
'
'   Class MyServer : Inherits ServerInterface(Of Msg)
'     Public Sub New() : MyBase.New(60000) : End Sub
'     Protected Overrides Function OnClientConnect(client As Connection(Of Msg)) As Boolean : Return True : End Function
'     Protected Overrides Sub OnMessage(client As Connection(Of Msg), msg As Message(Of Msg)) ...
'   End Class
'   server.Start()  ...  server.Update()     ' Update, in your game loop, hands received messages to OnMessage
'
'   Dim client As New ClientInterface(Of Msg)
'   If client.Connect("127.0.0.1", 60000) Then client.Send(m)
'   If Not client.Incoming.IsEmpty Then Dim owned = client.Incoming.PopFront()
'
' On the wire it is the same as the C++ original (an 8 byte header of a 32-bit id and a 32-bit body size, then the
' body, little endian), so the two can talk to each other, provided the C++ message enum is 32 bits wide.
'
' Differences from the C++ original:
'   - Messages are plain value types pushed by their bytes; a type that holds references cannot be pushed.
'     PushString and PopString are added, which store UTF-8 text with its length.
'   - Receiving checks the size in a header against MaxMessageSize (16 MiB by default) before allocating,
'     and a peer that sends a bigger one is disconnected.
'   - The original prints progress to the console; here nothing is printed unless you set NetworkLog.Handler.
'   - Connect waits for the connection and returns False if it failed, where the original returned at once.
'   - A message is copied when it is sent, so changing it afterwards does not change what is sent.
'   - The queues and the connection list are locked; the original shared them between threads without locks.
'   - MessageClient removes a dead client properly, and a client that did not finish the handshake is not
'     counted as having connected or disconnected, and does not receive MessageAllClients messages.
'   - A connection that never completes the handshake is dropped after a timeout.
'   - The server can be told which address to listen on (IPAddress.Loopback keeps it to this machine).
'
' The handshake is only a check that the other end speaks this protocol; it is not authentication, and nothing
' is encrypted. Use this on a trusted network, not directly on the internet.
'
' Threads: OnClientConnect and OnClientValidated run on a background thread. OnMessage and OnClientDisconnect
' run on whichever thread calls Update, MessageClient or MessageAllClients.

Namespace Network

  ''' <summary>Where the network code reports what it is doing. Set Handler to see it; nothing is printed by default.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Module NetworkLog

    Public Property Handler As Action(Of String)

    Friend Sub Write(text As String)
      Handler?.Invoke(text)
    End Sub

  End Module

  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Module NetworkDefaults
    ''' <summary>The biggest message body that is accepted by default: 16 MiB.</summary>
    Public Const DefaultMaxMessageSize As Integer = 16 * 1024 * 1024
  End Module

  ''' <summary>Checks, once for each type, that the message id type is an Enum of 32 bits, as the wire format needs.</summary>
  Friend NotInheritable Class MessageIdCheck(Of T As Structure)

    Friend Shared ReadOnly Valid As Boolean = GetType(T).IsEnum AndAlso Unsafe.SizeOf(Of T)() = 4

    ''' <summary>Throws an ArgumentException that says what is wrong if T cannot be a message id.</summary>
    Friend Shared Sub Require()
      If Not Valid Then Throw New ArgumentException($"{GetType(T).Name} must be an Enum with a 32 bit underlying type (the default Integer, or UInteger).")
    End Sub

  End Class

  ''' <summary>A message: an id of your own Enum type and a body of bytes.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Class Message(Of T As Structure)

    Public Property Id As T
    Public ReadOnly Property Body As New List(Of Byte)

    Public Sub New()
      MessageIdCheck(Of T).Require()
    End Sub

    Public Sub New(id As T)
      Me.New()
      Me.Id = id
    End Sub

    ''' <summary>The size of the body in bytes.</summary>
    Public ReadOnly Property Size As Integer
      Get
        Return Body.Count
      End Get
    End Property

    ''' <summary>Adds a value to the end of the body. The value must be a plain value type, with no object references. Returns the message so calls can be chained.</summary>
    Public Function Push(Of D As Structure)(data As D) As Message(Of T)
      If RuntimeHelpers.IsReferenceOrContainsReferences(Of D)() Then Throw New ArgumentException($"{GetType(D).Name} contains references and cannot be pushed into a message.")
      Dim bytes(Unsafe.SizeOf(Of D)() - 1) As Byte
      MemoryMarshal.Write(bytes, data)
      Body.AddRange(bytes)
      Return Me
    End Function

    ''' <summary>Removes a value from the end of the body: values come out in the opposite order to how they went in.</summary>
    Public Function Pop(Of D As Structure)() As D
      If RuntimeHelpers.IsReferenceOrContainsReferences(Of D)() Then Throw New ArgumentException($"{GetType(D).Name} contains references and cannot be popped from a message.")
      Dim length = Unsafe.SizeOf(Of D)()
      If Body.Count < length Then Throw New InvalidOperationException($"The message holds {Body.Count} bytes, and {GetType(D).Name} needs {length}.")
      Dim bytes = Body.GetRange(Body.Count - length, length).ToArray()
      Body.RemoveRange(Body.Count - length, length)
      Return MemoryMarshal.Read(Of D)(bytes)
    End Function

    ''' <summary>Adds text as UTF-8 followed by its length, so PopString can read it back.</summary>
    Public Function PushString(text As String) As Message(Of T)
      Dim bytes = Encoding.UTF8.GetBytes(If(text, ""))
      Body.AddRange(bytes)
      Return Push(bytes.Length)
    End Function

    Public Function PopString() As String
      Dim length = Pop(Of Integer)()
      If length < 0 OrElse length > Body.Count Then Throw New InvalidOperationException("The message does not end in a string.")
      Dim bytes = Body.GetRange(Body.Count - length, length).ToArray()
      Body.RemoveRange(Body.Count - length, length)
      Return Encoding.UTF8.GetString(bytes)
    End Function

    Public Overrides Function ToString() As String
      Return $"ID:{Unsafe.BitCast(Of T, Integer)(Id)} Size:{Size}"
    End Function

    ''' <summary>The bytes that go on the wire: the header, then the body.</summary>
    Friend Function ToWire() As Byte()
      Dim wire(7 + Body.Count) As Byte
      BinaryPrimitives.WriteInt32LittleEndian(wire.AsSpan(0, 4), Unsafe.BitCast(Of T, Integer)(Id))
      BinaryPrimitives.WriteUInt32LittleEndian(wire.AsSpan(4, 4), CUInt(Body.Count))
      Body.CopyTo(wire, 8)
      Return wire
    End Function

  End Class

  ''' <summary>A message together with the connection it arrived on. On a server that is the client that sent it; on a client it is Nothing.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Class OwnedMessage(Of T As Structure)

    Public Property Remote As Connection(Of T)
    Public Property Msg As Message(Of T)

    Public Sub New(remote As Connection(Of T), msg As Message(Of T))
      Me.Remote = remote
      Me.Msg = msg
    End Sub

    Public Overrides Function ToString() As String
      Return Msg.ToString()
    End Function

  End Class

  ''' <summary>A queue that is safe to use from several threads.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Class ThreadSafeQueue(Of T)

    Private ReadOnly m_lock As New Object
    Private ReadOnly m_items As New LinkedList(Of T)

    Public Function Front() As T
      SyncLock m_lock
        If m_items.Count = 0 Then Throw New InvalidOperationException("The queue is empty.")
        Return m_items.First.Value
      End SyncLock
    End Function

    Public Function Back() As T
      SyncLock m_lock
        If m_items.Count = 0 Then Throw New InvalidOperationException("The queue is empty.")
        Return m_items.Last.Value
      End SyncLock
    End Function

    Public Function PopFront() As T
      SyncLock m_lock
        If m_items.Count = 0 Then Throw New InvalidOperationException("The queue is empty.")
        Dim item = m_items.First.Value
        m_items.RemoveFirst()
        Return item
      End SyncLock
    End Function

    Public Function PopBack() As T
      SyncLock m_lock
        If m_items.Count = 0 Then Throw New InvalidOperationException("The queue is empty.")
        Dim item = m_items.Last.Value
        m_items.RemoveLast()
        Return item
      End SyncLock
    End Function

    Public Sub PushBack(item As T)
      SyncLock m_lock
        m_items.AddLast(item)
        Monitor.PulseAll(m_lock)
      End SyncLock
    End Sub

    Public Sub PushFront(item As T)
      SyncLock m_lock
        m_items.AddFirst(item)
        Monitor.PulseAll(m_lock)
      End SyncLock
    End Sub

    Public ReadOnly Property IsEmpty As Boolean
      Get
        SyncLock m_lock
          Return m_items.Count = 0
        End SyncLock
      End Get
    End Property

    Public ReadOnly Property Count As Integer
      Get
        SyncLock m_lock
          Return m_items.Count
        End SyncLock
      End Get
    End Property

    Public Sub Clear()
      SyncLock m_lock
        m_items.Clear()
      End SyncLock
    End Sub

    ''' <summary>Waits until the queue has an item.</summary>
    Public Sub Wait()
      SyncLock m_lock
        While m_items.Count = 0
          Monitor.Wait(m_lock)
        End While
      End SyncLock
    End Sub

    ''' <summary>Waits until the queue has an item, or the time runs out; returns whether there is an item.</summary>
    Public Function Wait(timeoutMilliseconds As Integer) As Boolean
      Dim deadline = Environment.TickCount64 + timeoutMilliseconds
      SyncLock m_lock
        While m_items.Count = 0
          Dim remaining = deadline - Environment.TickCount64
          If remaining <= 0 Then Return False
          Monitor.Wait(m_lock, CInt(remaining))
        End While
        Return True
      End SyncLock
    End Function

  End Class

  Friend Enum ConnectionOwner
    Server
    Client
  End Enum

  ''' <summary>One TCP connection. On a server there is one for each client; a client has one, to the server.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Class Connection(Of T As Structure)

    Private Const HandshakeTimeoutMilliseconds As Integer = 10000

    Private ReadOnly m_owner As ConnectionOwner
    Private ReadOnly m_socket As Socket
    Private ReadOnly m_stream As NetworkStream
    Private ReadOnly m_incoming As ThreadSafeQueue(Of OwnedMessage(Of T))
    Private ReadOnly m_maxMessageSize As Integer
    Private ReadOnly m_outgoing As Channel(Of Byte()) = Channel.CreateUnbounded(Of Byte())(New UnboundedChannelOptions With {.SingleReader = True})
    Private ReadOnly m_cts As New CancellationTokenSource
    Private ReadOnly m_id As UInteger
    Private m_closed As Integer
    Private m_validated As Boolean

    Friend Sub New(owner As ConnectionOwner, socket As Socket, incoming As ThreadSafeQueue(Of OwnedMessage(Of T)), maxMessageSize As Integer, id As UInteger)
      m_owner = owner
      m_socket = socket
      m_socket.NoDelay = True ' small messages should go out at once
      m_stream = New NetworkStream(socket, False)
      m_incoming = incoming
      m_maxMessageSize = maxMessageSize
      m_id = id
    End Sub

    ''' <summary>Identifies the client across the whole system; a client of a server gets an id of 10000 or more.</summary>
    Public ReadOnly Property ID As UInteger
      Get
        Return m_id
      End Get
    End Property

    Public ReadOnly Property IsConnected As Boolean
      Get
        Return Volatile.Read(m_closed) = 0
      End Get
    End Property

    ''' <summary>True once the handshake is complete.</summary>
    Public ReadOnly Property IsValidated As Boolean
      Get
        Return Volatile.Read(m_validated)
      End Get
    End Property

    Public ReadOnly Property RemoteEndPoint As EndPoint
      Get
        Try
          Return m_socket.RemoteEndPoint
        Catch ex As Exception When TypeOf ex Is SocketException OrElse TypeOf ex Is ObjectDisposedException
          Return Nothing
        End Try
      End Get
    End Property

    ''' <summary>Queues a message to be sent. A connection is one to one, so there is no target: a client sends to the server and the reverse.</summary>
    Public Sub Send(msg As Message(Of T))
      If Not IsConnected Then Return
      m_outgoing.Writer.TryWrite(msg.ToWire())
    End Sub

    Public Sub Disconnect()
      If Interlocked.Exchange(m_closed, 1) = 1 Then Return
      m_cts.Cancel()
      m_outgoing.Writer.TryComplete()
      Try
        m_socket.Close()
      Catch ex As Exception When TypeOf ex Is SocketException OrElse TypeOf ex Is ObjectDisposedException
      End Try
    End Sub

    ' ----- starting ------------------------------------------------------------------------------------------

    ''' <summary>Server side: the client must first prove it can answer the handshake before any message is read.</summary>
    Friend Sub ConnectToClient(server As ServerInterface(Of T))
      If m_owner = ConnectionOwner.Server Then Task.Run(Function() RunServerAsync(server))
    End Sub

    ''' <summary>Client side: the server sends the handshake first, and this answers it.</summary>
    Friend Sub ConnectToServer()
      If m_owner = ConnectionOwner.Client Then Task.Run(AddressOf RunClientAsync)
    End Sub

    Private Async Function RunServerAsync(server As ServerInterface(Of T)) As Task
      Try
        Dim challenge = RandomNumberGenerator.GetBytes(8)
        Dim expected = Scramble(BinaryPrimitives.ReadUInt64LittleEndian(challenge))

        Using timeout = CancellationTokenSource.CreateLinkedTokenSource(m_cts.Token)
          timeout.CancelAfter(HandshakeTimeoutMilliseconds)
          Await m_stream.WriteAsync(challenge.AsMemory(), timeout.Token)

          Dim answer(7) As Byte
          If Not Await ReadExactAsync(answer, 8, timeout.Token) Then Throw New IO.EndOfStreamException()

          If BinaryPrimitives.ReadUInt64LittleEndian(answer) <> expected Then
            NetworkLog.Write($"[{m_id}] Client disconnected (failed validation)")
            Disconnect()
            Return
          End If
        End Using

        Volatile.Write(m_validated, True)
        Try
          server.OnClientValidated(Me)
        Catch ex As Exception
          NetworkLog.Write($"[{m_id}] OnClientValidated threw: {ex.Message}")
        End Try

        Await RunLoopsAsync()
      Catch ex As Exception
        If IsConnected Then NetworkLog.Write($"[{m_id}] Connection ended: {ex.Message}")
        Disconnect()
      End Try
    End Function

    Private Async Function RunClientAsync() As Task
      Try
        Using timeout = CancellationTokenSource.CreateLinkedTokenSource(m_cts.Token)
          timeout.CancelAfter(HandshakeTimeoutMilliseconds)

          Dim challenge(7) As Byte
          If Not Await ReadExactAsync(challenge, 8, timeout.Token) Then Throw New IO.EndOfStreamException()

          Dim answer(7) As Byte
          BinaryPrimitives.WriteUInt64LittleEndian(answer, Scramble(BinaryPrimitives.ReadUInt64LittleEndian(challenge)))
          Await m_stream.WriteAsync(answer.AsMemory(), timeout.Token)
        End Using

        Volatile.Write(m_validated, True)
        Await RunLoopsAsync()
      Catch ex As Exception
        If IsConnected Then NetworkLog.Write($"Connection to the server ended: {ex.Message}")
        Disconnect()
      End Try
    End Function

    ' Once validated, one task writes what Send queued while this one reads
    Private Async Function RunLoopsAsync() As Task
      Dim writer = Task.Run(AddressOf WriteLoopAsync)
      Await ReadLoopAsync()
      Disconnect()
      Await writer
    End Function

    ' ----- the message loops ---------------------------------------------------------------------------------

    Private Async Function WriteLoopAsync() As Task
      Try
        Dim reader = m_outgoing.Reader
        While Await reader.WaitToReadAsync(m_cts.Token)
          Dim wire As Byte() = Nothing
          While reader.TryRead(wire)
            Await m_stream.WriteAsync(wire.AsMemory(), m_cts.Token)
          End While
        End While
      Catch ex As Exception
        If IsConnected Then NetworkLog.Write($"[{m_id}] Write failed: {ex.Message}")
        Disconnect()
      End Try
    End Function

    Private Async Function ReadLoopAsync() As Task
      Try
        Dim header(7) As Byte
        While IsConnected
          If Not Await ReadExactAsync(header, 8, m_cts.Token) Then Exit While

          Dim id = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0, 4))
          Dim size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4, 4))
          If size > CUInt(m_maxMessageSize) Then
            NetworkLog.Write($"[{m_id}] A message of {size} bytes is bigger than the limit of {m_maxMessageSize}; disconnecting")
            Exit While
          End If

          Dim msg As New Message(Of T) With {.Id = Unsafe.BitCast(Of Integer, T)(id)}
          If size > 0 Then
            Dim body(CInt(size) - 1) As Byte
            If Not Await ReadExactAsync(body, CInt(size), m_cts.Token) Then Exit While
            msg.Body.AddRange(body)
          End If

          m_incoming.PushBack(New OwnedMessage(Of T)(If(m_owner = ConnectionOwner.Server, Me, Nothing), msg))
        End While
      Catch ex As Exception
        If IsConnected Then NetworkLog.Write($"[{m_id}] Read failed: {ex.Message}")
      End Try
    End Function

    Private Async Function ReadExactAsync(buffer As Byte(), count As Integer, token As CancellationToken) As Task(Of Boolean)
      Dim got = 0
      While got < count
        Dim n = Await m_stream.ReadAsync(buffer.AsMemory(got, count - got), token)
        If n = 0 Then Return False
        got += n
      End While
      Return True
    End Function

    ''' <summary>The "encryption" of the handshake. It is the original's, so the two versions can talk; it only proves the other end knows the protocol.</summary>
    Friend Shared Function Scramble(input As ULong) As ULong
      Dim out = input Xor &HDEADBEEFC0DECAFEUL
      out = ((out And &HF0F0F0F0F0F0F0UL) >> 4) Or ((out And &H0F0F0F0F0F0F0FUL) << 4)
      Return out Xor &HC0DEFACE12345678UL
    End Function

  End Class

  ''' <summary>The client end: connects to one server.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public Class ClientInterface(Of T As Structure)
    Implements IDisposable

    Private ReadOnly m_incoming As New ThreadSafeQueue(Of OwnedMessage(Of T))
    Private m_connection As Connection(Of T)

    ''' <summary>The biggest message body that will be accepted from the server.</summary>
    Public Property MaxMessageSize As Integer = DefaultMaxMessageSize

    ''' <summary>Connects to a server by name or address, and returns False if that did not work. The handshake continues in the background; messages sent meanwhile are held until it is done.</summary>
    Public Function Connect(host As String, port As UShort, Optional timeoutMilliseconds As Integer = 5000) As Boolean

      Disconnect()

      Dim socket As Socket = Nothing
      Try
        If Not MessageIdCheck(Of T).Valid Then Return False
        socket = New Socket(SocketType.Stream, ProtocolType.Tcp)
        Using cts As New CancellationTokenSource(timeoutMilliseconds)
          socket.ConnectAsync(host, port, cts.Token).AsTask().GetAwaiter().GetResult()
        End Using

        m_connection = New Connection(Of T)(ConnectionOwner.Client, socket, m_incoming, MaxMessageSize, 0UI)
        m_connection.ConnectToServer()
        Return True
      Catch ex As Exception When TypeOf ex Is SocketException OrElse TypeOf ex Is OperationCanceledException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is ObjectDisposedException
        NetworkLog.Write($"Client exception: {ex.Message}")
        socket?.Dispose()
        m_connection = Nothing
        Return False
      End Try

    End Function

    Public Sub Disconnect()
      m_connection?.Disconnect()
      m_connection = Nothing
    End Sub

    Public ReadOnly Property IsConnected As Boolean
      Get
        Dim c = m_connection
        Return c IsNot Nothing AndAlso c.IsConnected
      End Get
    End Property

    ''' <summary>Sends a message to the server, if connected.</summary>
    Public Sub Send(msg As Message(Of T))
      If IsConnected Then m_connection.Send(msg)
    End Sub

    ''' <summary>Messages from the server, in the order they arrived. The owner of each is Nothing.</summary>
    Public ReadOnly Property Incoming As ThreadSafeQueue(Of OwnedMessage(Of T))
      Get
        Return m_incoming
      End Get
    End Property

    Public Sub Dispose() Implements IDisposable.Dispose
      Disconnect()
    End Sub

  End Class

  ''' <summary>The server end: derive from this, override what you need, call Start, and call Update to receive messages.</summary>
  <System.Diagnostics.CodeAnalysis.Experimental("PGEX002")>
  Public MustInherit Class ServerInterface(Of T As Structure)
    Implements IDisposable

    Private ReadOnly m_incoming As New ThreadSafeQueue(Of OwnedMessage(Of T))
    Private ReadOnly m_connections As New List(Of Connection(Of T))
    Private ReadOnly m_lock As New Object
    Private ReadOnly m_listener As TcpListener
    Private m_cts As CancellationTokenSource
    Private m_acceptTask As Task
    Private m_idCounter As UInteger = 10000UI

    ''' <summary>The biggest message body that will be accepted from a client.</summary>
    Public Property MaxMessageSize As Integer = DefaultMaxMessageSize

    ''' <summary>Prepares a server for the port; it listens once Start is called. By default it listens on every network interface, as the original does; pass IPAddress.Loopback to accept only clients on this machine.</summary>
    Protected Sub New(port As UShort, Optional address As IPAddress = Nothing)
      m_listener = New TcpListener(If(address, IPAddress.Any), port)
    End Sub

    ''' <summary>Starts listening. Returns False if it could not, for example because the port is in use.</summary>
    Public Function Start() As Boolean
      If m_cts IsNot Nothing Then Return True
      Try
        If Not MessageIdCheck(Of T).Valid Then Return False
        m_listener.Start()
      Catch ex As Exception When TypeOf ex Is SocketException OrElse TypeOf ex Is ArgumentException
        NetworkLog.Write($"[SERVER] Exception: {ex.Message}")
        Return False
      End Try

      m_cts = New CancellationTokenSource
      Dim token = m_cts.Token
      m_acceptTask = Task.Run(Function() AcceptLoopAsync(token))
      NetworkLog.Write("[SERVER] Started!")
      Return True
    End Function

    Public Sub [Stop]()
      If m_cts Is Nothing Then Return

      m_cts.Cancel()
      m_listener.Stop()
      Try
        m_acceptTask.Wait(2000)
      Catch ex As AggregateException
      End Try
      m_cts.Dispose()
      m_cts = Nothing

      Dim all As Connection(Of T)()
      SyncLock m_lock
        all = m_connections.ToArray()
        m_connections.Clear()
      End SyncLock
      For Each c In all
        c.Disconnect()
      Next

      NetworkLog.Write("[SERVER] Stopped!")
    End Sub

    Private Async Function AcceptLoopAsync(token As CancellationToken) As Task

      While Not token.IsCancellationRequested
        Dim socket As Socket
        Try
          socket = Await m_listener.AcceptSocketAsync(token)
        Catch ex As Exception When TypeOf ex Is OperationCanceledException OrElse TypeOf ex Is ObjectDisposedException
          Exit While
        Catch ex As SocketException
          NetworkLog.Write($"[SERVER] New connection error: {ex.Message}")
          Continue While
        End Try

        Dim connection As Connection(Of T) = Nothing
        Try
          NetworkLog.Write($"[SERVER] New connection: {socket.RemoteEndPoint}")
          Dim id = Interlocked.Increment(m_idCounter) - 1UI
          connection = New Connection(Of T)(ConnectionOwner.Server, socket, m_incoming, MaxMessageSize, id)

          ' The user's server gets a chance to turn the connection away
          If OnClientConnect(connection) Then
            SyncLock m_lock
              m_connections.Add(connection)
            End SyncLock
            connection.ConnectToClient(Me)
            NetworkLog.Write($"[{connection.ID}] Connection approved")
          Else
            NetworkLog.Write("[-----] Connection denied")
            connection.Disconnect()
          End If
        Catch ex As Exception
          NetworkLog.Write($"[SERVER] Could not accept a connection: {ex.Message}")
          If connection IsNot Nothing Then connection.Disconnect() Else socket.Dispose()
        End Try
      End While

    End Function

    ''' <summary>Sends a message to one client. A client that has gone is removed and reported to OnClientDisconnect.</summary>
    Public Sub MessageClient(client As Connection(Of T), msg As Message(Of T))
      If client Is Nothing Then Return

      If client.IsConnected Then
        client.Send(msg)
      Else
        Remove(client)
      End If
    End Sub

    ''' <summary>Sends a message to every client that has finished the handshake, except <paramref name="ignoreClient"/>. Clients that have gone are removed and reported.</summary>
    Public Sub MessageAllClients(msg As Message(Of T), Optional ignoreClient As Connection(Of T) = Nothing)

      Dim snapshot As Connection(Of T)()
      SyncLock m_lock
        snapshot = m_connections.ToArray()
      End SyncLock

      For Each client In snapshot
        If client.IsConnected Then
          If client.IsValidated AndAlso client IsNot ignoreClient Then client.Send(msg)
        Else
          Remove(client)
        End If
      Next

    End Sub

    Private Sub Remove(client As Connection(Of T))
      Dim wasThere As Boolean
      SyncLock m_lock
        wasThere = m_connections.Remove(client)
      End SyncLock
      client.Disconnect()
      If wasThere AndAlso client.IsValidated Then OnClientDisconnect(client)
    End Sub

    ''' <summary>Hands the messages that have arrived to OnMessage, up to <paramref name="maxMessages"/> of them (all of them if it is negative). With <paramref name="wait"/> it first waits for a message.</summary>
    Public Sub Update(Optional maxMessages As Integer = -1, Optional wait As Boolean = False)

      If wait Then m_incoming.Wait()
      If maxMessages < 0 Then maxMessages = Integer.MaxValue

      Dim count = 0
      While count < maxMessages AndAlso Not m_incoming.IsEmpty
        Dim owned = m_incoming.PopFront()
        OnMessage(owned.Remote, owned.Msg)
        count += 1
      End While

    End Sub

    ''' <summary>The number of clients the server is holding, validated or not.</summary>
    Public ReadOnly Property ClientCount As Integer
      Get
        SyncLock m_lock
          Return m_connections.Count
        End SyncLock
      End Get
    End Property

    ' ----- override these --------------------------------------------------------------------------------------

    ''' <summary>Called when a client connects, before the handshake. Return True to accept it; the default turns everyone away.</summary>
    Protected Overridable Function OnClientConnect(client As Connection(Of T)) As Boolean
      Return False
    End Function

    ''' <summary>Called when a client that had connected properly is found to have gone.</summary>
    Protected Overridable Sub OnClientDisconnect(client As Connection(Of T))
    End Sub

    ''' <summary>Called, from Update, for each message that arrives.</summary>
    Protected Overridable Sub OnMessage(client As Connection(Of T), msg As Message(Of T))
    End Sub

    ''' <summary>Called when a client has completed the handshake and can be talked to.</summary>
    Public Overridable Sub OnClientValidated(client As Connection(Of T))
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
      [Stop]()
    End Sub

  End Class

End Namespace
