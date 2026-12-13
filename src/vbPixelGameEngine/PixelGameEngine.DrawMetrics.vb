' Draw metrics: counts of the work the engine hands the renderer, so a program can see where a slow frame goes.
'
' They are taken in the core, where the layers and decal tasks are put together, so they mean the same on every backend (including a
' custom one) and cost a few additions a frame. They count what the engine submits, not what a driver or GPU then does with it: a
' renderer is free to merge pieces.

''' <summary>
''' What the engine handed the renderer since <see cref="PixelGameEngine.ResetDrawMetrics"/> (see <see cref="PixelGameEngine.GetDrawMetrics"/>).
''' A frame's numbers are in once the frame has been shown, so to read one frame, read them at the start of the next update and reset them there.
''' </summary>
Public Structure DrawMetrics

  ''' <summary>Frames shown.</summary>
  Public Frames As Integer

  ''' <summary>Of those frames, the ones the engine put together itself, in software, because the renderer cannot draw decals or was told not to (<see cref="PixelGameEngine.HardwareDecals"/>).</summary>
  Public SoftwareFrames As Integer

  ''' <summary>Layer pictures drawn: the canvas (layer 0) once a frame, and each other layer that is shown.</summary>
  Public LayersDrawn As Integer

  ''' <summary>Decal and 3D pieces (<see cref="GPUTask"/>s) drawn.</summary>
  Public DecalTasks As Integer

  ''' <summary>Vertices in those pieces.</summary>
  Public Vertices As Long

  ''' <summary>Times the decal picture changed from one piece to the next (the first piece of a frame counts, and a piece of plain color does not).</summary>
  Public TextureChanges As Integer

  ''' <summary>Times the blend mode, vertex layout or 3D setup (depth test, culling) changed from one piece to the next (a frame starts as normal, fan, 2D).</summary>
  Public StateChanges As Integer

  ''' <summary>Times pixels were sent to the renderer: the canvas every frame and another layer when it was changed, or, when the engine put the frame together in software, that one picture.</summary>
  Public LayerUploads As Integer

  ''' <summary>Decals made or <see cref="Decal.Update"/>d, which a GPU renderer answers by sending the picture again. Counted for the whole process, not one engine.</summary>
  Public DecalUpdates As Integer

  ''' <summary>Pieces handed over to be drawn: layers drawn plus decal pieces.</summary>
  Public ReadOnly Property DrawCalls As Integer
    Get
      Return LayersDrawn + DecalTasks
    End Get
  End Property

End Structure

Partial Public MustInherit Class PixelGameEngine

  Private m_metrics As DrawMetrics
  Private m_metricsDecalBase As Integer = Decal.UpdateCount
  Private m_metricsPrev As GPUTask
  Private m_metricsPrevDecal As Decal

  ''' <summary>
  ''' The draw metrics gathered since the last <see cref="ResetDrawMetrics"/> (or since the engine was made). They include the frame just
  ''' shown, so read them at the start of an update to see the last frame, and call <see cref="ResetDrawMetrics"/> there to start the next.
  ''' </summary>
  Public Function GetDrawMetrics() As DrawMetrics
    Dim m = m_metrics
    m.DecalUpdates = Decal.UpdateCount - m_metricsDecalBase
    Return m
  End Function

  ''' <summary>Sets all the draw metrics back to zero.</summary>
  Public Sub ResetDrawMetrics()
    m_metrics = Nothing
    m_metricsDecalBase = Decal.UpdateCount
    StartMetricsRun()
  End Sub

  ' A run of pieces is compared piece to piece, so each frame (or manual flush after a viewport change) starts from the engine's defaults
  Private Sub StartMetricsRun()
    m_metricsPrev = Nothing
    m_metricsPrevDecal = Nothing
  End Sub

  Private Sub CountTasks(tasks As IReadOnlyList(Of GPUTask))
    For Each task In tasks
      m_metrics.DecalTasks += 1
      m_metrics.Vertices += task.Vertices.Count
      If task.Decal IsNot Nothing AndAlso task.Decal IsNot m_metricsPrevDecal Then
        m_metrics.TextureChanges += 1
        m_metricsPrevDecal = task.Decal
      End If
      Dim p = m_metricsPrev
      If p Is Nothing Then
        If task.Mode <> DecalMode.Normal OrElse task.Layout <> DecalStructure.Fan OrElse task.Is3D Then m_metrics.StateChanges += 1
      ElseIf task.Mode <> p.Mode OrElse task.Layout <> p.Layout OrElse task.Is3D <> p.Is3D OrElse task.Depth <> p.Depth OrElse task.Cull <> p.Cull Then
        m_metrics.StateChanges += 1
      End If
      m_metricsPrev = task
    Next
  End Sub

  ' The frame about to be shown through the layers: what each shown layer and piece will cost
  Private Sub CountFrame(software As Boolean)
    m_metrics.Frames += 1
    If software Then m_metrics.SoftwareFrames += 1
    StartMetricsRun()
    ' Put together in software, the whole frame is sent as one picture; otherwise the canvas goes every frame and any other layer when it changed
    If software Then m_metrics.LayerUploads += 1
    For i = 0 To m_layers.Count - 1
      Dim layer = m_layers(i)
      If i = 0 Then
        m_metrics.LayersDrawn += 1
        If Not software Then m_metrics.LayerUploads += 1
      ElseIf layer.Show Then
        m_metrics.LayersDrawn += 1
        If layer.Update AndAlso Not software Then m_metrics.LayerUploads += 1
      Else
        Continue For
      End If
      CountTasks(layer.Tasks)
    Next
  End Sub

End Class
