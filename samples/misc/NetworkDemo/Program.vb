Imports System.Net
Imports VbPixelGameEngine.Network

' A small chat over the Network extension. It is a console program, because the extension does not need the engine.
'
'   NetworkDemo                          runs a server and two clients inside this one program, and prints what happens
'   NetworkDemo server [port] [all]      runs a chat server (default port 60000); type a line to send it to every client, an empty line to stop it. It only accepts
'                                        clients on this machine unless you add "all", and it has no passwords, so be careful
'   NetworkDemo client host port name    joins a server; type a line and press Enter to chat, an empty line to leave
'
' The messages: the server welcomes each client, tells the others when someone joins, passes chat lines on to
' everyone else, and answers a Ping with the same Ping so a client can time the round trip.

Public Enum ChatMessage As Integer
  ServerAccept
  ClientJoined
  Chat
  Ping
End Enum

Friend Module Program

  Sub Main(args As String())

    If args.Length = 0 Then
      RunBoth()
    ElseIf args(0) = "server" Then
      RunServer(If(args.Length > 1, UShort.Parse(args(1)), CUShort(60000)), args.Contains("all"))
    ElseIf args(0) = "client" AndAlso args.Length >= 4 Then
      RunClient(args(1), UShort.Parse(args(2)), args(3))
    Else
      Console.WriteLine("Usage: NetworkDemo | NetworkDemo server [port] | NetworkDemo client host port name")
    End If

  End Sub

  ' ----- the server --------------------------------------------------------------------------------------------

  Private Class ChatServer
    Inherits ServerInterface(Of ChatMessage)

    Public Sub New(port As UShort, address As IPAddress)
      MyBase.New(port, address)
    End Sub

    ' Anybody may connect; a real server would decide here
    Protected Overrides Function OnClientConnect(client As Connection(Of ChatMessage)) As Boolean
      Return True
    End Function

    ' The handshake is done, so the client can be talked to
    Public Overrides Sub OnClientValidated(client As Connection(Of ChatMessage))
      Dim welcome As New Message(Of ChatMessage)(ChatMessage.ServerAccept)
      welcome.Push(client.ID)
      client.Send(welcome)

      Dim joined As New Message(Of ChatMessage)(ChatMessage.ClientJoined)
      joined.Push(client.ID)
      MessageAllClients(joined, client)
    End Sub

    Protected Overrides Sub OnClientDisconnect(client As Connection(Of ChatMessage))
      Console.WriteLine($"[server] client {client.ID} has gone")
    End Sub

    Protected Overrides Sub OnMessage(client As Connection(Of ChatMessage), msg As Message(Of ChatMessage))
      Select Case msg.Id
        Case ChatMessage.Ping
          MessageClient(client, msg) ' send it straight back

        Case ChatMessage.Chat
          Dim text = msg.PopString()
          Console.WriteLine($"[server] {client.ID}: {text}")
          Dim relay As New Message(Of ChatMessage)(ChatMessage.Chat)
          relay.PushString(text).Push(client.ID) ' the sender goes on last, so it comes off first
          MessageAllClients(relay, client)
      End Select
    End Sub

  End Class

  Private Sub RunServer(port As UShort, allInterfaces As Boolean)
    NetworkLog.Handler = AddressOf Console.WriteLine

    Using server As New ChatServer(port, If(allInterfaces, IPAddress.Any, IPAddress.Loopback))
      If Not server.Start() Then
        Console.WriteLine($"Could not listen on port {port}.")
        Return
      End If

      Console.WriteLine($"Chat server on port {port}, {If(allInterfaces, "open to the network", "this machine only")}.")
      Console.WriteLine("Type a line to send it to every client. An empty line stops the server.")

      ' Lines typed here are collected on another thread and sent from this one, between Update calls
      Dim typed As New Concurrent.ConcurrentQueue(Of String)
      Dim reader = Task.Run(Sub()
                              Dim line As String
                              Do
                                line = Console.ReadLine()
                                typed.Enqueue(If(line, ""))
                              Loop While Not String.IsNullOrEmpty(line)
                            End Sub)

      Dim stopping = False
      While Not stopping
        server.Update(-1, False)

        Dim text As String = Nothing
        While typed.TryDequeue(text)
          If text.Length = 0 Then
            stopping = True
          Else
            Dim announce As New Message(Of ChatMessage)(ChatMessage.Chat)
            announce.PushString("server: " & text).Push(0UI) ' an id of 0 is the server
            server.MessageAllClients(announce)
          End If
        End While

        Threading.Thread.Sleep(10)
      End While
    End Using
  End Sub

  ' ----- a client ----------------------------------------------------------------------------------------------

  ' Prints whatever has arrived; returns after the queue is empty
  Private Sub ShowIncoming(client As ClientInterface(Of ChatMessage), name As String)
    While Not client.Incoming.IsEmpty
      Dim msg = client.Incoming.PopFront().Msg
      Select Case msg.Id
        Case ChatMessage.ServerAccept
          Console.WriteLine($"[{name}] welcome; the server calls me {msg.Pop(Of UInteger)()}")
        Case ChatMessage.ClientJoined
          Console.WriteLine($"[{name}] client {msg.Pop(Of UInteger)()} joined")
        Case ChatMessage.Chat
          Dim from = msg.Pop(Of UInteger)()
          Console.WriteLine($"[{name}] {If(from = 0UI, "the server", CStr(from))} says: {msg.PopString()}")
        Case ChatMessage.Ping
          Dim sent = msg.Pop(Of Long)()
          Console.WriteLine($"[{name}] round trip {(Diagnostics.Stopwatch.GetTimestamp() - sent) * 1000.0 / Diagnostics.Stopwatch.Frequency:0.00} ms")
      End Select
    End While
  End Sub

  Private Sub RunClient(host As String, port As UShort, name As String)
    Using client As New ClientInterface(Of ChatMessage)
      If Not client.Connect(host, port) Then
        Console.WriteLine($"Could not connect to {host}:{port}.")
        Return
      End If

      Console.WriteLine($"Connected as {name}. Type a line to chat, an empty line to leave.")
      Dim listener = Task.Run(Sub()
                                While client.IsConnected
                                  ShowIncoming(client, name)
                                  Threading.Thread.Sleep(10)
                                End While
                                Console.WriteLine("[disconnected]")
                              End Sub)

      Do
        Dim line = Console.ReadLine()
        If String.IsNullOrEmpty(line) OrElse Not client.IsConnected Then Exit Do
        Dim msg As New Message(Of ChatMessage)(ChatMessage.Chat)
        msg.PushString($"{name}: {line}")
        client.Send(msg)
      Loop
    End Using
  End Sub

  ' ----- both in one program ---------------------------------------------------------------------------------

  Private Sub RunBoth()

    Using server As New ChatServer(60000, IPAddress.Loopback)
      If Not server.Start() Then
        Console.WriteLine("Could not listen on port 60000.")
        Return
      End If

      Using ada As New ClientInterface(Of ChatMessage), grace As New ClientInterface(Of ChatMessage)
        ada.Connect("127.0.0.1", 60000)
        grace.Connect("127.0.0.1", 60000)

        ' Run for a while: the server and the clients each take their turn, as they would in a game loop
        Dim step1 = Diagnostics.Stopwatch.StartNew()
        Dim said = 0
        While step1.ElapsedMilliseconds < 1500
          server.Update()
          ShowIncoming(ada, "Ada")
          ShowIncoming(grace, "Grace")

          If said = 0 AndAlso step1.ElapsedMilliseconds > 300 Then
            Dim hello As New Message(Of ChatMessage)(ChatMessage.Chat)
            hello.PushString("Ada: hello, is anybody there?")
            ada.Send(hello)
            said = 1
          ElseIf said = 1 AndAlso step1.ElapsedMilliseconds > 600 Then
            Dim reply As New Message(Of ChatMessage)(ChatMessage.Chat)
            reply.PushString("Grace: yes, loud and clear")
            grace.Send(reply)
            said = 2
          ElseIf said = 2 AndAlso step1.ElapsedMilliseconds > 900 Then
            Dim p As New Message(Of ChatMessage)(ChatMessage.Ping)
            p.Push(Diagnostics.Stopwatch.GetTimestamp())
            ada.Send(p)
            said = 3
          End If

          Threading.Thread.Sleep(5)
        End While
      End Using
    End Using

    Console.WriteLine("Done.")

  End Sub

End Module
