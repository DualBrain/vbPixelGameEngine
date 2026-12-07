''' <summary>
''' Optional: a renderer that draws with OpenGL 3.3 and lets an extension do some OpenGL of its own on the thread that runs the game
''' (the <c>Shade</c> extension, for one). The extension makes its own shaders, buffers and frame buffers, then calls
''' <see cref="RestoreState"/> so the renderer carries on as if nothing had happened.
''' </summary>
Public Interface IGlHost

  ''' <summary>The address of an OpenGL function (the context's <c>wglGetProcAddress</c> or <c>glXGetProcAddress</c>).</summary>
  Function GetProcAddress(name As String) As IntPtr

  ''' <summary>The OpenGL texture that holds a decal's picture, made (and filled from its sprite) if it is not yet. The texture stays the decal's.</summary>
  Function GetTexture(decal As Decal) As UInteger

  ''' <summary>Puts back what the renderer relies on (its shader program, vertex array and buffer, and texture unit 0) after the extension used OpenGL.</summary>
  Sub RestoreState()

End Interface
