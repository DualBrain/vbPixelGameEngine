Imports System.Runtime.InteropServices.JavaScript

' The calls from the program into the page's JavaScript (wwwroot/pge.js). C# programs write these as [JSImport] methods and a
' source generator writes the code that passes the arguments; Visual Basic has no source generators, so this module does by
' hand what the generated code does: bind each JavaScript function once, then to call it fill in an array of arguments
' (the first two slots are for an exception and the result) and invoke the binding.
'
' Nothing goes the other way: the page queues its events and the program collects them with DrainEvents, and the program
' waits for the next displayed frame with a promise, so no [JSExport] is needed either.

Public Module BrowserInterop

  Private ReadOnly m_init As JSFunctionBinding = Bind("init", JSMarshalerType.Void, JSMarshalerType.Int32, JSMarshalerType.Int32)
  Private ReadOnly m_present As JSFunctionBinding = Bind("present", JSMarshalerType.Void, JSMarshalerType.Array(JSMarshalerType.Byte),
                                                         JSMarshalerType.Int32, JSMarshalerType.Int32, JSMarshalerType.Int32,
                                                         JSMarshalerType.Int32, JSMarshalerType.Int32, JSMarshalerType.Int32)
  Private ReadOnly m_clear As JSFunctionBinding = Bind("clear", JSMarshalerType.Void)
  Private ReadOnly m_setTitle As JSFunctionBinding = Bind("setTitle", JSMarshalerType.Void, JSMarshalerType.String)
  Private ReadOnly m_setIcon As JSFunctionBinding = Bind("setIcon", JSMarshalerType.Void, JSMarshalerType.Array(JSMarshalerType.Byte), JSMarshalerType.Int32)
  Private ReadOnly m_drainEvents As JSFunctionBinding = Bind("drainEvents", JSMarshalerType.Array(JSMarshalerType.Int32))
  Private ReadOnly m_progress As JSFunctionBinding = Bind("progress", JSMarshalerType.Void, JSMarshalerType.String, JSMarshalerType.Double)
  Private ReadOnly m_loadSample As JSFunctionBinding = Bind("loadSample", JSMarshalerType.Int32, JSMarshalerType.Array(JSMarshalerType.Byte))
  Private ReadOnly m_loadMusic As JSFunctionBinding = Bind("loadMusic", JSMarshalerType.Int32, JSMarshalerType.Array(JSMarshalerType.Byte))
  Private ReadOnly m_audioOpen As JSFunctionBinding = Bind("audioOpen", JSMarshalerType.Void, JSMarshalerType.Int32, JSMarshalerType.Int32)
  Private ReadOnly m_audioWrite As JSFunctionBinding = Bind("audioWrite", JSMarshalerType.Void, JSMarshalerType.Array(JSMarshalerType.Byte))
  Private ReadOnly m_audioQueued As JSFunctionBinding = Bind("audioQueued", JSMarshalerType.Double)
  Private ReadOnly m_waitForFiles As JSFunctionBinding = Bind("waitForFiles", JSMarshalerType.Task())
  Private ReadOnly m_pickedCount As JSFunctionBinding = Bind("pickedCount", JSMarshalerType.Int32)
  Private ReadOnly m_pickedName As JSFunctionBinding = Bind("pickedName", JSMarshalerType.String, JSMarshalerType.Int32)
  Private ReadOnly m_pickedBytes As JSFunctionBinding = Bind("pickedBytes", JSMarshalerType.Array(JSMarshalerType.Byte), JSMarshalerType.Int32)
  Private ReadOnly m_takeDropped As JSFunctionBinding = Bind("takeDropped", JSMarshalerType.Int32)
  Private ReadOnly m_droppedName As JSFunctionBinding = Bind("droppedName", JSMarshalerType.String, JSMarshalerType.Int32)
  Private ReadOnly m_droppedBytes As JSFunctionBinding = Bind("droppedBytes", JSMarshalerType.Array(JSMarshalerType.Byte), JSMarshalerType.Int32)
  Private ReadOnly m_play As JSFunctionBinding = Bind("play", JSMarshalerType.Void, JSMarshalerType.Int32, JSMarshalerType.Boolean, JSMarshalerType.Double)
  Private ReadOnly m_stopSound As JSFunctionBinding = Bind("stopSound", JSMarshalerType.Void, JSMarshalerType.Int32)
  Private ReadOnly m_stopAllSounds As JSFunctionBinding = Bind("stopAllSounds", JSMarshalerType.Void)
  Private ReadOnly m_nextFrame As JSFunctionBinding = Bind("nextFrame", JSMarshalerType.Task())
  Private ReadOnly m_viewport As JSFunctionBinding = Bind("viewport", JSMarshalerType.Array(JSMarshalerType.Int32))
  Private ReadOnly m_canvasSize As JSFunctionBinding = Bind("canvasSize", JSMarshalerType.Array(JSMarshalerType.Int32))
  Private ReadOnly m_isFullscreen As JSFunctionBinding = Bind("isFullscreen", JSMarshalerType.Int32)

  ' The first type is the result's, the others are the arguments'
  Private Function Bind(name As String, ParamArray types As JSMarshalerType()) As JSFunctionBinding
    Return JSFunctionBinding.BindJSFunction("globalThis.pge." & name, Nothing, types)
  End Function

  ' Slots 0 (exception) and 1 (result) come first, then one for each argument
  Private Function Arguments(count As Integer) As JSMarshalerArgument()
    Dim slots(count + 1) As JSMarshalerArgument
    For i = 0 To slots.Length - 1
      slots(i).Initialize()
    Next
    Return slots
  End Function

  Private Sub Invoke(binding As JSFunctionBinding, slots As JSMarshalerArgument())
    JSFunctionBinding.InvokeJS(binding, slots.AsSpan())
  End Sub

  ''' <summary>Sizes the canvas and starts listening for input.</summary>
  Public Sub Init(width As Integer, height As Integer)
    Dim a = Arguments(2)
    a(2).ToJS(width)
    a(3).ToJS(height)
    Invoke(m_init, a)
  End Sub

  ''' <summary>Shows a frame of RGBA bytes inside the given rectangle of the canvas.</summary>
  Public Sub Present(bytes As Byte(), width As Integer, height As Integer, viewX As Integer, viewY As Integer, viewWidth As Integer, viewHeight As Integer)
    Dim a = Arguments(7)
    a(2).ToJS(bytes)
    a(3).ToJS(width)
    a(4).ToJS(height)
    a(5).ToJS(viewX)
    a(6).ToJS(viewY)
    a(7).ToJS(viewWidth)
    a(8).ToJS(viewHeight)
    Invoke(m_present, a)
  End Sub

  Public Sub Clear()
    Invoke(m_clear, Arguments(0))
  End Sub

  Public Sub SetTitle(title As String)
    Dim a = Arguments(1)
    a(2).ToJS(title)
    Invoke(m_setTitle, a)
  End Sub

  ''' <summary>Shows a square image of RGBA bytes as the tab's icon; an empty array goes back to the page's own.</summary>
  Public Sub SetIcon(rgba As Byte(), size As Integer)
    Dim a = Arguments(2)
    a(2).ToJS(rgba)
    a(3).ToJS(size)
    Invoke(m_setIcon, a)
  End Sub

  ''' <summary>Tells the page how far a program's loading has got (0 to 1) and what it is loading. The page gets it as a
  ''' 'pge-progress' event on window.</summary>
  Public Sub Progress(what As String, fraction As Double)
    Dim a = Arguments(2)
    a(2).ToJS(what)
    a(3).ToJS(fraction)
    Invoke(m_progress, a)
  End Sub

  Private Function Pair(binding As JSFunctionBinding) As (Width As Integer, Height As Integer)
    Dim a = Arguments(0)
    Invoke(binding, a)
    Dim values As Integer() = Nothing
    a(1).ToManaged(values)
    If values Is Nothing OrElse values.Length < 2 Then Return (0, 0)
    Return (values(0), values(1))
  End Function

  ''' <summary>The size of the page's visible area, in page pixels.</summary>
  Public Function Viewport() As (Width As Integer, Height As Integer)
    Return Pair(m_viewport)
  End Function

  ''' <summary>The size the canvas is shown at in the page, in page pixels.</summary>
  Public Function CanvasSize() As (Width As Integer, Height As Integer)
    Return Pair(m_canvasSize)
  End Function

  ''' <summary>True while the browser shows the page full screen.</summary>
  Public Function IsFullscreen() As Boolean
    Dim a = Arguments(0)
    Invoke(m_isFullscreen, a)
    Dim value As Integer
    a(1).ToManaged(value)
    Return value <> 0
  End Function

  ''' <summary>The events since the last call, as a flat list of (type, a, b).</summary>
  Public Function DrainEvents() As Integer()
    Dim a = Arguments(0)
    Invoke(m_drainEvents, a)
    Dim events As Integer() = Nothing
    a(1).ToManaged(events)
    Return If(events, Array.Empty(Of Integer)())
  End Function

  ''' <summary>Gives the browser a short sound to decode; returns its id.</summary>
  Public Function LoadSample(data As Byte()) As Integer
    Return LoadSound(m_loadSample, data)
  End Function

  ''' <summary>Gives the browser a long sound to stream; returns its id.</summary>
  Public Function LoadMusic(data As Byte()) As Integer
    Return LoadSound(m_loadMusic, data)
  End Function

  Private Function LoadSound(binding As JSFunctionBinding, data As Byte()) As Integer
    Dim a = Arguments(1)
    a(2).ToJS(data)
    Invoke(binding, a)
    Dim id As Integer
    a(1).ToManaged(id)
    Return id
  End Function

  '''<summary>Starts a stream of sound that the program mixes itself: 16-bit samples, interleaved by channel.</summary>
  Public Sub AudioOpen(sampleRate As Integer, channels As Integer)
    Dim a = Arguments(2)
    a(2).ToJS(sampleRate)
    a(3).ToJS(channels)
    Invoke(m_audioOpen, a)
  End Sub

  '''<summary>Queues a block of the stream (16-bit samples, little endian, interleaved).</summary>
  Public Sub AudioWrite(data As Byte())
    Dim a = Arguments(1)
    a(2).ToJS(data)
    Invoke(m_audioWrite, a)
  End Sub

  '''<summary>How many seconds of the stream are queued and not yet played.</summary>
  Public Function AudioQueued() As Double
    Dim a = Arguments(0)
    Invoke(m_audioQueued, a)
    Dim seconds As Double
    a(1).ToManaged(seconds)
    Return seconds
  End Function

  Public Sub Play(id As Integer, looping As Boolean, volume As Double)
    Dim a = Arguments(3)
    a(2).ToJS(id)
    a(3).ToJS(looping)
    a(4).ToJS(volume)
    Invoke(m_play, a)
  End Sub

  Public Sub StopSound(id As Integer)
    Dim a = Arguments(1)
    a(2).ToJS(id)
    Invoke(m_stopSound, a)
  End Sub

  Public Sub StopAllSounds()
    Invoke(m_stopAllSounds, Arguments(0))
  End Sub

  ''' <summary>A task that completes once the person has picked files in the page (the page hands them over with pge.offerFiles).</summary>
  Public Function WaitForFiles() As Task
    Dim a = Arguments(0)
    Invoke(m_waitForFiles, a)
    Dim picked As Task = Nothing
    a(1).ToManaged(picked)
    Return picked
  End Function

  ''' <summary>How many files the person has picked so far.</summary>
  Public Function PickedCount() As Integer
    Dim a = Arguments(0)
    Invoke(m_pickedCount, a)
    Dim count As Integer
    a(1).ToManaged(count)
    Return count
  End Function

  Public Function PickedName(index As Integer) As String
    Dim a = Arguments(1)
    a(2).ToJS(index)
    Invoke(m_pickedName, a)
    Dim name As String = Nothing
    a(1).ToManaged(name)
    Return If(name, "")
  End Function

  Public Function PickedBytes(index As Integer) As Byte()
    Dim a = Arguments(1)
    a(2).ToJS(index)
    Invoke(m_pickedBytes, a)
    Dim data As Byte() = Nothing
    a(1).ToManaged(data)
    Return If(data, Array.Empty(Of Byte)())
  End Function

  ''' <summary>Takes the files dropped on the page since the last call: how many (then <see cref="DroppedName"/> and <see cref="DroppedBytes"/> for each).</summary>
  Public Function TakeDropped() As Integer
    Dim a = Arguments(0)
    Invoke(m_takeDropped, a)
    Dim count As Integer
    a(1).ToManaged(count)
    Return count
  End Function

  Public Function DroppedName(index As Integer) As String
    Dim a = Arguments(1)
    a(2).ToJS(index)
    Invoke(m_droppedName, a)
    Dim name As String = Nothing
    a(1).ToManaged(name)
    Return If(name, "")
  End Function

  Public Function DroppedBytes(index As Integer) As Byte()
    Dim a = Arguments(1)
    a(2).ToJS(index)
    Invoke(m_droppedBytes, a)
    Dim data As Byte() = Nothing
    a(1).ToManaged(data)
    Return If(data, Array.Empty(Of Byte)())
  End Function

  ''' <summary>A task that completes at the browser's next frame.</summary>
  Public Function NextFrame() As Task
    Dim a = Arguments(0)
    Invoke(m_nextFrame, a)
    Dim frame As Task = Nothing
    a(1).ToManaged(frame)
    Return frame
  End Function

End Module
