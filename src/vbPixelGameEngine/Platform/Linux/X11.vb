' Interop declarations, structures and constants for Xlib, XRender and Xkb.

Imports System.Runtime.InteropServices

Friend Module X11Constants

#Region "Linux - Const"

  Friend Const XK_F1 As Integer = &HFFBE
  Friend Const XK_F2 As Integer = &HFFBF
  Friend Const XK_F3 As Integer = &HFFC0
  Friend Const XK_F4 As Integer = &HFFC1
  Friend Const XK_F5 As Integer = &HFFC2
  Friend Const XK_F6 As Integer = &HFFC3
  Friend Const XK_F7 As Integer = &HFFC4
  Friend Const XK_F8 As Integer = &HFFC5
  Friend Const XK_F9 As Integer = &HFFC6
  Friend Const XK_F10 As Integer = &HFFC7
  Friend Const XK_F11 As Integer = &HFFC8
  Friend Const XK_F12 As Integer = &HFFC9

  Friend Const XK_Down As Integer = &HFF54
  Friend Const XK_Left As Integer = &HFF51
  Friend Const XK_Right As Integer = &HFF53
  Friend Const XK_Up As Integer = &HFF52
  Friend Const XK_KP_Enter As Integer = &HFF8D
  Friend Const XK_Return As Integer = &HFF0D

  Friend Const XK_BackSpace As Integer = &HFF08
  Friend Const XK_Escape As Integer = &HFF1B
  Friend Const XK_Linefeed As Integer = &HFF0A
  Friend Const XK_Pause As Integer = &HFF13
  Friend Const XK_Scroll_Lock As Integer = &HFF14
  Friend Const XK_Tab As Integer = &HFF09
  Friend Const XK_Delete As Integer = &HFF9F
  Friend Const XK_Home As Integer = &HFF50
  Friend Const XK_End As Integer = &HFF57
  Friend Const XK_Page_Up As Integer = &HFF55
  Friend Const XK_Page_Down As Integer = &HFF56
  Friend Const XK_Insert As Integer = &HFF63
  Friend Const XK_Shift_L As Integer = &HFFE1
  Friend Const XK_Shift_R As Integer = &HFFE2
  Friend Const XK_Control_L As Integer = &HFFE3
  Friend Const XK_Control_R As Integer = &HFFE4
  Friend Const XK_Alt_L As Integer = &HFFE9
  Friend Const XK_Alt_R As Integer = &HFFEA
  Friend Const XK_space As Integer = &H20

  Friend Const XK_0 As Integer = &H30
  Friend Const XK_1 As Integer = &H31
  Friend Const XK_2 As Integer = &H32
  Friend Const XK_3 As Integer = &H33
  Friend Const XK_4 As Integer = &H34
  Friend Const XK_5 As Integer = &H35
  Friend Const XK_6 As Integer = &H36
  Friend Const XK_7 As Integer = &H37
  Friend Const XK_8 As Integer = &H38
  Friend Const XK_9 As Integer = &H39

  Friend Const XK_KP_0 As Integer = &HFFB0
  Friend Const XK_KP_1 As Integer = &HFFB1
  Friend Const XK_KP_2 As Integer = &HFFB2
  Friend Const XK_KP_3 As Integer = &HFFB3
  Friend Const XK_KP_4 As Integer = &HFFB4
  Friend Const XK_KP_5 As Integer = &HFFB5
  Friend Const XK_KP_6 As Integer = &HFFB6
  Friend Const XK_KP_7 As Integer = &HFFB7
  Friend Const XK_KP_8 As Integer = &HFFB8
  Friend Const XK_KP_9 As Integer = &HFFB9

  Friend Const XK_KP_Multiply As Integer = &HFFAA '&H1008FFAA
  Friend Const XK_KP_Add As Integer = &HFFAB '&H1008FFAB
  Friend Const XK_KP_Divide As Integer = &HFFAF '&H1008FFAF
  Friend Const XK_KP_Subtract As Integer = &HFFAD '&H1008FFAD
  Friend Const XK_KP_Decimal As Integer = &HFFAE '&H1008FFAE


  Friend Const AllocNone As Integer = 0
  Friend Const None As Integer = 0
  'Private Const ExposureMask As Integer = &H8000
  'Private Const KeyPressMask As Integer = &H1
  'Private Const KeyReleaseMask As Integer = &H2
  'Private Const ButtonPressMask As Integer = &H4
  'Private Const ButtonReleaseMask As Integer = &H8
  'Private Const PointerMotionMask As Integer = &H200
  'Private Const FocusChangeMask As Integer = &H20000
  'Private Const StructureNotifyMask As Integer = &H20000
  Friend Const InputOutput As Integer = 1

  'Private Const WEColormap As UInteger = &H2

  'Private Const CWEventMask As UInteger = &H80
  'Private Const CWColormap As UInteger = &H4

  'Private Const XInternalAtom As UInteger = &H400000
  'Private Const XMapWindowConst As Integer = 18

  'Private Const ClientMessage As Integer = 3

  Friend Const GL_TRUE As Integer = 1

#End Region

End Module

Friend Class X11

  Private Sub New()
  End Sub

#Region "Structure"

  Public Enum XKeySym

    NoSymbol = 0

    ' * TTY function keys, cleverly chosen to map to ASCII, for convenience of
    ' * programming, but could have been arbitrary (at the cost of lookup
    ' * tables in client code).

    ''' <summary>
    ''' Back space, back char 
    ''' </summary>
    XK_BackSpace = &HFF08
    XK_Tab = &HFF09
    ''' <summary>
    ''' Linefeed, LF
    ''' </summary>
    XK_Linefeed = &HFF0A
    XK_Clear = &HFF0B
    ''' <summary>
    ''' Return, enter
    ''' </summary>
    XK_Return = &HFF0D
    ''' <summary>
    ''' Pause, hold 
    ''' </summary>
    XK_Pause = &HFF13
    XK_Scroll_Lock = &HFF14
    XK_Sys_Req = &HFF15
    XK_Escape = &HFF1B
    ''' <summary>
    ''' Delete, rubout
    ''' </summary>
    XK_Delete = &HFFFF

    ' * International & multi-key character composition

    ' * Japanese keyboard support

    ' * 0xff31 thru 0xff3f are under XK_KOREAN

    ' * Cursor control & motion

    XK_Home = &HFF50
    ''' <summary>
    ''' Move left, left arrow
    ''' </summary>
    XK_Left = &HFF51
    ''' <summary>
    ''' Move up, up arrow
    ''' </summary>
    XK_Up = &HFF52
    ''' <summary>
    ''' Move right, right arrow
    ''' </summary>
    XK_Right = &HFF53
    ''' <summary>
    ''' Move down, down arrow
    ''' </summary>
    XK_Down = &HFF54
    ''' <summary>
    ''' Prior, previous
    ''' </summary>
    XK_Page_Up = &HFF55
    'XK_Prior = &HFF55
    ''' <summary>
    ''' Next
    ''' </summary>
    XK_Page_Down = &HFF56
    'XK_Next = &HFF56
    ''' <summary>
    ''' EOL
    ''' </summary>
    XK_End = &HFF57
    ''' <summary>
    ''' BOL
    ''' </summary>
    XK_Begin = &HFF58

    ' * Misc functions

    ' * Keypad functions, keypad numbers cleverly chosen to map to ASCII

    ''' <summary>
    ''' Space
    ''' </summary>
    XK_KP_Space = &HFF80
    XK_KP_Tab = &HFF89
    ''' <summary>
    ''' Enter
    ''' </summary>
    XK_KP_Enter = &HFF8D
    ''' <summary>
    ''' PF1, KP_A, ...
    ''' </summary>
    XK_KP_F1 = &HFF91
    XK_KP_F2 = &HFF92
    XK_KP_F3 = &HFF93
    XK_KP_F4 = &HFF94
    XK_KP_Home = &HFF95
    XK_KP_Left = &HFF96
    XK_KP_Up = &HFF97
    XK_KP_Right = &HFF98
    XK_KP_Down = &HFF99
    'XK_KP_Prior = &HFF9A
    XK_KP_Page_Up = &HFF9A
    'XK_KP_Next = &HFF9B
    XK_KP_Page_Down = &HFF9B
    XK_KP_End = &HFF9C
    XK_KP_Begin = &HFF9D
    XK_KP_Insert = &HFF9E
    XK_KP_Delete = &HFF9F
    ''' <summary>
    ''' Equals
    ''' </summary>
    XK_KP_Equal = &HFFBD
    XK_KP_Multiply = &HFFAA
    XK_KP_Add = &HFFAB
    ''' <summary>
    ''' Separator, often comma
    ''' </summary>
    XK_KP_Separator = &HFFAC
    XK_KP_Subtract = &HFFAD
    XK_KP_Decimal = &HFFAE
    XK_KP_Divide = &HFFAF

    XK_KP_0 = &HFFB0
    XK_KP_1 = &HFFB1
    XK_KP_2 = &HFFB2
    XK_KP_3 = &HFFB3
    XK_KP_4 = &HFFB4
    XK_KP_5 = &HFFB5
    XK_KP_6 = &HFFB6
    XK_KP_7 = &HFFB7
    XK_KP_8 = &HFFB8
    XK_KP_9 = &HFFB9

    ' * Auxiliary functions; note the duplicate definitions for left and right
    ' * function keys;  Sun keyboards And a few other manufacturers have such
    ' * function key groups on the left And/Or right sides of the keyboard.
    ' * We've not found a keyboard with more than 35 function keys total.

    XK_F1 = &HFFBE
    XK_F2 = &HFFBF
    XK_F3 = &HFFC0
    XK_F4 = &HFFC1
    XK_F5 = &HFFC2
    XK_F6 = &HFFC3
    XK_F7 = &HFFC4
    XK_F8 = &HFFC5
    XK_F9 = &HFFC6
    XK_F10 = &HFFC7
    XK_F11 = &HFFC8
    'XK_L1 = &HFFC8
    XK_F12 = &HFFC9
    'XK_L2 = &HFFC9
    XK_F13 = &HFFCA
    'XK_L3 = &HFFCA
    XK_F14 = &HFFCB
    'XK_L4 = &HFFCB
    XK_F15 = &HFFCC
    'XK_L5 = &HFFCC
    XK_F16 = &HFFCD
    'XK_L6 = &HFFCD
    XK_F17 = &HFFCE
    'XK_L7 = &HFFCE
    XK_F18 = &HFFCF
    'XK_L8 = &HFFCF
    XK_F19 = &HFFD0
    'XK_L9 = &HFFD0
    XK_F20 = &HFFD1
    'XK_L10 = &HFFD1
    XK_F21 = &HFFD2
    'XK_R1 = &HFFD2
    XK_F22 = &HFFD3
    'XK_R2 = &HFFD3
    XK_F23 = &HFFD4
    'XK_R3 = &HFFD4
    XK_F24 = &HFFD5
    'XK_R4 = &HFFD5
    XK_F25 = &HFFD6
    'XK_R5 = &HFFD6
    XK_F26 = &HFFD7
    'XK_R6 = &HFFD7
    XK_F27 = &HFFD8
    'XK_R7 = &HFFD8
    XK_F28 = &HFFD9
    'XK_R8 = &HFFD9
    XK_F29 = &HFFDA
    'XK_R9 = &HFFDA
    XK_F30 = &HFFDB
    'XK_R10 = &HFFDB
    XK_F31 = &HFFDC
    'XK_R11 = &HFFDC
    XK_F32 = &HFFDD
    'XK_R12 = &HFFDD
    XK_F33 = &HFFDE
    'XK_R13 = &HFFDE
    XK_F34 = &HFFDF
    'XK_R14 = &HFFDF
    XK_F35 = &HFFE0
    'XK_R15 = &HFFE0

    ' * Modifiers

    ''' <summary>
    ''' Left shift
    ''' </summary>
    XK_Shift_L = &HFFE1
    ''' <summary>
    ''' Right shift
    ''' </summary>
    XK_Shift_R = &HFFE2
    ''' <summary>
    ''' Left control
    ''' </summary>
    XK_Control_L = &HFFE3
    ''' <summary>
    ''' Right control
    ''' </summary>
    XK_Control_R = &HFFE4
    ''' <summary>
    ''' Caps lock
    ''' </summary>
    XK_Caps_Lock = &HFFE5
    ''' <summary>
    ''' Shift lock
    ''' </summary>
    XK_Shift_Lock = &HFFE6
    ''' <summary>
    ''' Left meta
    ''' </summary>
    XK_Meta_L = &HFFE7
    ''' <summary>
    ''' Right meta
    ''' </summary>
    XK_Meta_R = &HFFE8
    ''' <summary>
    ''' Left alt
    ''' </summary>
    XK_Alt_L = &HFFE9
    ''' <summary>
    ''' Right alt
    ''' </summary>
    XK_Alt_R = &HFFEA
    ''' <summary>
    ''' Left super
    ''' </summary>
    XK_Super_L = &HFFEB
    ''' <summary>
    ''' Right super
    ''' </summary>
    XK_Super_R = &HFFEC
    ''' <summary>
    ''' Left hyper
    ''' </summary>
    XK_Hyper_L = &HFFED
    ''' <summary>
    ''' Right hyper
    ''' </summary>
    XK_Hyper_R = &HFFEE

    ' * Latin 1
    ' * (ISO/IEC 8859-1 = Unicode U+0020..U+00FF)
    ' * Byte 3 = 0

    ''' <summary>
    ''' U+0020 SPACE
    ''' </summary>
    XK_space = &H20
    ''' <summary>
    ''' U+0021 EXCLAMATION MARK 
    ''' </summary>
    XK_exclam = &H21
    ''' <summary>
    ''' U+0022 QUOTATION MARK
    ''' </summary>
    XK_quotedbl = &H22
    ''' <summary>
    ''' U+0023 NUMBER SIGN
    ''' </summary>
    XK_numbersign = &H23
    ''' <summary>
    ''' U+0024 DOLLAR SIGN
    ''' </summary>
    XK_dollar = &H24
    ''' <summary>
    ''' U+0025 PERCENT SIGN
    ''' </summary>
    XK_percent = &H25
    ''' <summary>
    ''' U+0026 AMPERSAND
    ''' </summary>
    XK_ampersand = &H26
    ''' <summary>
    ''' U+0027 APOSTROPHE
    ''' </summary>
    XK_apostrophe = &H27
    '''' <summary>
    '''' deprecated
    '''' </summary>
    'XK_quoteright = &H27
    ''' <summary>
    ''' U+0028 LEFT PARENTHESIS
    ''' </summary>
    XK_parenleft = &H28
    ''' <summary>
    ''' U+0029 RIGHT PARENTHESIS
    ''' </summary>
    XK_parenright = &H29
    ''' <summary>
    ''' U+002A ASTERISK
    ''' </summary>
    XK_asterisk = &H2A
    ''' <summary>
    ''' U+002B PLUS SIGN
    ''' </summary>
    XK_plus = &H2B
    ''' <summary>
    ''' U+002C COMMA
    ''' </summary>
    XK_comma = &H2C
    ''' <summary>
    ''' U+002D HYPHEN-MINUS
    ''' </summary>
    XK_minus = &H2D
    ''' <summary>
    ''' U+002E FULL STOP
    ''' </summary>
    XK_period = &H2E
    ''' <summary>
    ''' U+002F SOLIDUS
    ''' </summary>
    XK_slash = &H2F
    ''' <summary>
    ''' U+0030 DIGIT ZERO
    ''' </summary>
    XK_0 = &H30
    ''' <summary>
    ''' U+0031 DIGIT ONE
    ''' </summary>
    XK_1 = &H31
    ''' <summary>
    ''' U+0032 DIGIT TWO
    ''' </summary>
    XK_2 = &H32
    ''' <summary>
    ''' U+0033 DIGIT THREE
    ''' </summary>
    XK_3 = &H33
    ''' <summary>
    ''' U+0034 DIGIT FOUR
    ''' </summary>
    XK_4 = &H34
    ''' <summary>
    ''' U+0035 DIGIT FIVE
    ''' </summary>
    XK_5 = &H35
    ''' <summary>
    ''' U+0036 DIGIT SIX
    ''' </summary>
    XK_6 = &H36
    ''' <summary>
    ''' U+0037 DIGIT SEVEN
    ''' </summary>
    XK_7 = &H37
    ''' <summary>
    ''' U+0038 DIGIT EIGHT
    ''' </summary>
    XK_8 = &H38
    ''' <summary>
    ''' U+0039 DIGIT NINE
    ''' </summary>
    XK_9 = &H39
    ''' <summary>
    ''' U+003A COLON
    ''' </summary>
    XK_colon = &H3A
    ''' <summary>
    ''' U+003B SEMICOLON
    ''' </summary>
    XK_semicolon = &H3B
    ''' <summary>
    ''' U+003C LESS-THAN SIGN
    ''' </summary>
    XK_less = &H3C
    ''' <summary>
    ''' U+003D EQUALS SIGN
    ''' </summary>
    XK_equal = &H3D
    ''' <summary>
    ''' U+003E GREATER-THAN SIGN
    ''' </summary>
    XK_greater = &H3E
    ''' <summary>
    ''' U+003F QUESTION MARK
    ''' </summary>
    XK_question = &H3F
    ''' <summary>
    ''' U+0040 COMMERCIAL AT
    ''' </summary>
    XK_at = &H40
    ''' <summary>
    ''' U+0041 LATIN CAPITAL LETTER A
    ''' </summary>
    XK_c_A = &H41
    ''' <summary>
    ''' U+0042 LATIN CAPITAL LETTER B
    ''' </summary>
    XK_c_B = &H42
    ''' <summary>
    ''' U+0043 LATIN CAPITAL LETTER C
    ''' </summary>
    XK_c_C = &H43
    ''' <summary>
    ''' U+0044 LATIN CAPITAL LETTER D
    ''' </summary>
    XK_c_D = &H44
    ''' <summary>
    ''' U+0045 LATIN CAPITAL LETTER E
    ''' </summary>
    XK_c_E = &H45
    ''' <summary>
    ''' U+0046 LATIN CAPITAL LETTER F
    ''' </summary>
    XK_c_F = &H46
    ''' <summary>
    ''' U+0047 LATIN CAPITAL LETTER G
    ''' </summary>
    XK_c_G = &H47
    ''' <summary>
    ''' U+0048 LATIN CAPITAL LETTER H
    ''' </summary>
    XK_c_H = &H48
    ''' <summary>
    ''' U+0049 LATIN CAPITAL LETTER I
    ''' </summary>
    XK_c_I = &H49
    ''' <summary>
    ''' U+004A LATIN CAPITAL LETTER J
    ''' </summary>
    XK_c_J = &H4A
    ''' <summary>
    ''' U+004B LATIN CAPITAL LETTER K
    ''' </summary>
    XK_c_K = &H4B
    ''' <summary>
    ''' U+004C LATIN CAPITAL LETTER L
    ''' </summary>
    XK_c_L = &H4C
    ''' <summary>
    ''' U+004D LATIN CAPITAL LETTER M
    ''' </summary>
    XK_c_M = &H4D
    ''' <summary>
    ''' U+004E LATIN CAPITAL LETTER N
    ''' </summary>
    XK_c_N = &H4E
    ''' <summary>
    ''' U+004F LATIN CAPITAL LETTER O
    ''' </summary>
    XK_c_O = &H4F
    ''' <summary>
    ''' U+0050 LATIN CAPITAL LETTER P
    ''' </summary>
    XK_c_P = &H50
    ''' <summary>
    ''' U+0051 LATIN CAPITAL LETTER Q
    ''' </summary>
    XK_c_Q = &H51
    ''' <summary>
    ''' U+0052 LATIN CAPITAL LETTER R
    ''' </summary>
    XK_c_R = &H52
    ''' <summary>
    ''' U+0053 LATIN CAPITAL LETTER S
    ''' </summary>
    XK_c_S = &H53
    ''' <summary>
    ''' U+0054 LATIN CAPITAL LETTER T
    ''' </summary>
    XK_c_T = &H54
    ''' <summary>
    ''' U+0055 LATIN CAPITAL LETTER U
    ''' </summary>
    XK_c_U = &H55
    ''' <summary>
    ''' U+0056 LATIN CAPITAL LETTER V
    ''' </summary>
    XK_c_V = &H56
    ''' <summary>
    ''' U+0057 LATIN CAPITAL LETTER W
    ''' </summary>
    XK_c_W = &H57
    ''' <summary>
    ''' U+0058 LATIN CAPITAL LETTER X
    ''' </summary>
    XK_c_X = &H58
    ''' <summary>
    ''' U+0059 LATIN CAPITAL LETTER Y
    ''' </summary>
    XK_c_Y = &H59
    ''' <summary>
    ''' U+005A LATIN CAPITAL LETTER Z
    ''' </summary>
    XK_c_Z = &H5A
    ''' <summary>
    ''' U+005B LEFT SQUARE BRACKET
    ''' </summary>
    XK_bracketleft = &H5B
    ''' <summary>
    ''' U+005C REVERSE SOLIDUS
    ''' </summary>
    XK_backslash = &H5C
    ''' <summary>
    ''' U+005D RIGHT SQUARE BRACKET
    ''' </summary>
    XK_bracketright = &H5D
    ''' <summary>
    ''' U+005E CIRCUMFLEX ACCENT
    ''' </summary>
    XK_asciicircum = &H5E
    ''' <summary>
    ''' U+005F LOW LINE
    ''' </summary>
    XK_underscore = &H5F
    ''' <summary>
    ''' U+0060 GRAVE ACCENT
    ''' </summary>
    XK_grave = &H60
    '''' <summary>
    '''' deprecated
    '''' </summary>
    'XK_quoteleft = &H60
    ''' <summary>
    ''' U+0061 LATIN SMALL LETTER A
    ''' </summary>
    XK_a = &H61
    ''' <summary>
    ''' U+0062 LATIN SMALL LETTER B
    ''' </summary>
    XK_b = &H62
    ''' <summary>
    ''' U+0063 LATIN SMALL LETTER C
    ''' </summary>
    XK_c = &H63
    ''' <summary>
    ''' U+0064 LATIN SMALL LETTER D
    ''' </summary>
    XK_d = &H64
    ''' <summary>
    ''' U+0065 LATIN SMALL LETTER E
    ''' </summary>
    XK_e = &H65
    ''' <summary>
    ''' U+0066 LATIN SMALL LETTER F
    ''' </summary>
    XK_f = &H66
    ''' <summary>
    ''' U+0067 LATIN SMALL LETTER G
    ''' </summary>
    XK_g = &H67
    ''' <summary>
    ''' U+0068 LATIN SMALL LETTER H
    ''' </summary>
    XK_h = &H68
    ''' <summary>
    ''' U+0069 LATIN SMALL LETTER I
    ''' </summary>
    XK_i = &H69
    ''' <summary>
    ''' U+006A LATIN SMALL LETTER J
    ''' </summary>
    XK_j = &H6A
    ''' <summary>
    ''' U+006B LATIN SMALL LETTER K
    ''' </summary>
    XK_k = &H6B
    ''' <summary>
    ''' U+006C LATIN SMALL LETTER L
    ''' </summary>
    XK_l = &H6C
    ''' <summary>
    ''' U+006D LATIN SMALL LETTER M
    ''' </summary>
    XK_m = &H6D
    ''' <summary>
    ''' U+006E LATIN SMALL LETTER N
    ''' </summary>
    XK_n = &H6E
    ''' <summary>
    ''' U+006F LATIN SMALL LETTER O
    ''' </summary>
    XK_o = &H6F
    ''' <summary>
    ''' U+0070 LATIN SMALL LETTER P
    ''' </summary>
    XK_p = &H70
    ''' <summary>
    ''' U+0071 LATIN SMALL LETTER Q
    ''' </summary>
    XK_q = &H71
    ''' <summary>
    ''' U+0072 LATIN SMALL LETTER R
    ''' </summary>
    XK_r = &H72
    ''' <summary>
    ''' U+0073 LATIN SMALL LETTER S
    ''' </summary>
    XK_s = &H73
    ''' <summary>
    ''' U+0074 LATIN SMALL LETTER T
    ''' </summary>
    XK_t = &H74
    ''' <summary>
    ''' U+0075 LATIN SMALL LETTER U
    ''' </summary>
    XK_u = &H75
    ''' <summary>
    ''' U+0076 LATIN SMALL LETTER V
    ''' </summary>
    XK_v = &H76
    ''' <summary>
    ''' U+0077 LATIN SMALL LETTER W
    ''' </summary>
    XK_w = &H77
    ''' <summary>
    ''' U+0078 LATIN SMALL LETTER X
    ''' </summary>
    XK_x = &H78
    ''' <summary>
    ''' U+0079 LATIN SMALL LETTER Y
    ''' </summary>
    XK_y = &H79
    ''' <summary>
    ''' U+007A LATIN SMALL LETTER Z
    ''' </summary>
    XK_z = &H7A
    ''' <summary>
    ''' U+007B LEFT CURLY BRACKET
    ''' </summary>
    XK_braceleft = &H7B
    ''' <summary>
    ''' U+007C VERTICAL LINE
    ''' </summary>
    XK_bar = &H7C
    ''' <summary>
    ''' U+007D RIGHT CURLY BRACKET
    ''' </summary>
    XK_braceright = &H7D
    ''' <summary>
    ''' U+007E TILDE
    ''' </summary>
    XK_asciitilde = &H7E
  End Enum

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XMotionEvent
    Public Type As XEventType
    Public Serial As Long
    Public Send_Event As Boolean
    Public Display As IntPtr
    Public Window As IntPtr
    Public Root As IntPtr
    Public Subwindow As IntPtr
    Public Time As Long
    Public X, Y As Integer
    Public X_Root, Y_Root As Integer
    Public State As Integer
    Public Is_Hint As Char
    Public Same_Screen As Boolean
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XButtonEvent
    Public Type As XEventType
    Public Serial As Long
    Public Send_Event As Boolean
    Public Display As IntPtr
    Public Window As IntPtr
    Public Root As IntPtr
    Public Subwindow As IntPtr
    Public Time As Long
    Public X, Y As Integer
    Public X_Root, Y_Root As Integer
    Public State As Integer
    Public Button As Integer
    Public Same_Screen As Boolean
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XClientMessageEvent
    Public Type As XEventType
    Public Serial As Long
    Public Send_Event As Boolean
    Public Display As IntPtr
    Public Window As IntPtr
    Public Message_Type As ULong 'XAtom
    Public Format As Integer
    'Public Data As XClientMessageEventData
    Public L0 As Long
    Public L1 As Long
    Public L2 As Long
    Public L3 As Long
    Public L4 As Long
  End Structure

  ''' <summary>The answer to XConvertSelection (used to receive dropped files).</summary>
  <StructLayout(LayoutKind.Sequential)>
  Public Structure XSelectionEvent
    Public Type As XEventType
    Public Serial As Long
    Public Send_Event As Boolean
    Public Display As IntPtr
    Public Requestor As IntPtr
    Public Selection As ULong
    Public Target As ULong
    Public [Property] As ULong
    Public Time As ULong
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XConfigureEvent
    Public Type As XEventType
    Public Serial As Long
    Public Send_Event As Boolean
    Public Display As IntPtr
    Public _Event As Integer
    Public Window As IntPtr
    Public X, Y As Integer
    Public Width, Height As Integer
    Public Border_Width As Integer
    Public Above As Integer
    Public Override_Redirect As Integer
  End Structure

  ''' <summary>
  ''' Information used by the visual utility routines to find desired visual
  ''' type from the many visuals a display may support.
  ''' </summary>
  <StructLayout(LayoutKind.Sequential)>
  Public Structure XVisualInfo
    Public Visual As IntPtr ' Visual*
    Public VisualId As ULong ' VisualID: unsigned long OR CARD32, BITS32 
    Public Screen As Integer ' int
    Public Depth As Integer ' int
    Public [Class] As Integer ' int
    Public RedMask As ULong ' unsigned long
    Public GreenMask As ULong ' unsigned long
    Public BlueMask As ULong ' unsigned long
    Public ColormapSize As Integer ' int
    Public BitsPerRgb As Integer ' int
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XKeyEvent
    Public Type As XEventType
    Public Serial As Long
    Public Send_Event As Boolean
    Public Display As IntPtr
    Public Window As IntPtr
    Public Root As IntPtr
    Public Subwindow As IntPtr
    Public Time As Long
    Public X, Y As Integer
    Public X_Root, Y_Root As Integer
    Public State As Integer
    Public Keycode As Integer
    Public Same_Screen As Boolean
  End Structure

  ''' <summary>
  ''' Data structure for setting window attributes.
  ''' </summary>
  <StructLayout(LayoutKind.Sequential)>
  Public Structure XSetWindowAttributes
    ''' <summary>
    ''' background or None or ParentRelative
    ''' </summary>
    Public Background_Pixmap As IntPtr ' Pixmap
    ''' <summary>
    ''' background pixel
    ''' </summary>
    Public Background_Pixel As Long ' unsigned long
    ''' <summary>
    ''' order of the window
    ''' </summary>
    Public Border_Pixmap As IntPtr ' Pixmap
    ''' <summary>
    ''' border pixel value
    ''' </summary>
    Public BorderPixel As Long ' unsigned long
    ''' <summary>
    ''' one of bit gravity values
    ''' </summary>
    Public Bit_Gravity As Integer ' int
    ''' <summary>
    ''' one of the window gravity values
    ''' </summary>
    Public Win_Gravity As Integer ' int
    ''' <summary>
    ''' NotUseful, WhenMapped, Always
    ''' </summary>
    Public Backing_Store As Integer ' int
    ''' <summary>
    ''' planes to be preserved if possible
    ''' </summary>
    Public Backing_Planes As Long ' unsigned long
    ''' <summary>
    ''' value to use in restoring planes
    ''' </summary>
    Public Backing_Pixel As Long ' unsigned long
    ''' <summary>
    ''' should bits under be saved? (popups)
    ''' </summary>
    Public Save_Under As Boolean ' Bool
    ''' <summary>
    ''' set of events that should be saved
    ''' </summary>
    Public EventMask As Long 'XEventMask ' long
    ''' <summary>
    ''' set of events that should not propagate
    ''' </summary>
    Public Do_Not_Propogate_Mask As Long 'XEventMask ' long
    ''' <summary>
    ''' boolean value for override-redirect
    ''' </summary>
    Public Override_Redirect As Boolean ' Bool
    ''' <summary>
    ''' color map to be associated with window
    ''' </summary>
    Public Colormap As IntPtr ' Colormap
    ''' <summary>
    ''' cursor to be displayed (or None)
    ''' </summary>
    Public Cursor As IntPtr ' Cursor
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XWindowAttributes
    ''' <summary>
    ''' location of window
    ''' </summary>
    Public X, Y As Integer ' int
    ''' <summary>
    ''' width and height of window
    ''' </summary>
    Public Width, Height As Integer ' int
    ''' <summary>
    ''' border width of window
    ''' </summary>
    Public Border_Width As Integer ' int
    ''' <summary>
    ''' depth of window
    ''' </summary>
    Public Depth As Integer ' int
    ''' <summary>
    ''' the associated visual structure
    ''' </summary>
    Public Visual As IntPtr ' Visual *
    ''' <summary>
    ''' root of screen containing window
    ''' </summary>
    Public Root As IntPtr ' Window
    ''' <summary>
    ''' InputOutput, InputOnly
    ''' </summary>
    Public [Class] As Integer ' int
    ''' <summary>
    ''' one of bit gravity values
    ''' </summary>
    Public Bit_Gravity As Integer ' int
    ''' <summary>
    ''' one of the window gravity values
    ''' </summary>
    Public Win_Gravity As Integer ' int
    ''' <summary>
    ''' NotUseful, WhenMapped, Always
    ''' </summary>
    Public Backing_Store As Integer ' int
    ''' <summary>
    ''' planes to be preserved if possible
    ''' </summary>
    Public Backing_Planes As Long ' unsigned long
    ''' <summary>
    ''' value to be used when restoring planes
    ''' </summary>
    Public Backing_Pixel As Long ' unsigned long
    ''' <summary>
    ''' boolean, should bits under be saved?
    ''' </summary>
    Public Save_Under As Boolean ' Bool
    ''' <summary>
    ''' color map to be associated with window
    ''' </summary>
    Public Colormap As IntPtr ' Colormap
    ''' <summary>
    ''' boolean, is color map currently installed
    ''' </summary>
    Public Map_Installed As Boolean ' Bool
    ''' <summary>
    ''' IsUnmapped, IsUnviewable, IsViewable
    ''' </summary>
    Public Map_State As XMapState ' int
    ''' <summary>
    ''' set of events all people have interest in
    ''' </summary>
    Public All_Event_Masks As Long ' long
    ''' <summary>
    ''' my event mask
    ''' </summary>
    Public Your_Event_Mask As Long ' long
    ''' <summary>
    ''' set of events that should not propagate
    ''' </summary>
    Public Do_Not_Propagate_Mask As Long ' long
    ''' <summary>
    ''' boolean value for override-redirect
    ''' </summary>
    Public Override_Redirect As Boolean ' Bool
    ''' <summary>
    ''' back pointer to correct screen
    ''' </summary>
    Public Screen As IntPtr ' Screen *
  End Structure

  <StructLayout(LayoutKind.Sequential, Size:=192)>
  Public Structure XEvent
    Public Type As XEventType
  End Structure

#End Region

#Region "Enum"

  Public Enum XMapState
    IsUnmapped = 0
    IsUnviewable = 1
    IsViewable = 2
  End Enum

  <Flags()>
  Public Enum XEventType
    KeyPress = 2
    KeyRelease = 3
    ButtonPress = 4
    ButtonRelease = 5
    MotionNotify = 6
    EnterNotify = 7
    LeaveNotify = 8
    FocusIn = 9
    FocusOut = 10
    KeymapNotify = 11
    Expose = 12
    GraphicsExpose = 13
    NoExpose = 14
    VisibilityNotify = 15
    CreateNotify = 16
    DestroyNotify = 17
    UnmapNotify = 18
    MapNotify = 19
    MapRequest = 20
    ReparentNotify = 21
    ConfigureNotify = 22
    ConfigureRequest = 23
    GravityNotify = 24
    ResizeRequest = 25
    CirculateNotify = 26
    CirculateRequest = 27
    PropertyNotify = 28
    SelectionClear = 29
    SelectionRequest = 30
    SelectionNotify = 31
    ColormapNotify = 32
    ClientMessage = 33
    MappingNotify = 34
  End Enum

  <Flags()>
  Public Enum XWindowAttributeFlags
    CWBackPixel = (1 << 1)
    CWBorderPixmap = (1 << 2)
    CWBorderPixel = (1 << 3)
    CWBitGravity = (1 << 4)
    CWWinGravity = (1 << 5)
    CWBackingStore = (1 << 6)
    CWBackingPlanes = (1 << 7)
    CWBackingPixel = (1 << 8)
    CWOverrideRedirect = (1 << 9)
    CWSaveUnder = (1 << 10)
    CWEventMask = (1 << 11)
    CWDontPropagate = (1 << 12)
    CWColormap = (1 << 13)
    CWCursor = (1 << 14)
  End Enum

  <Flags()>
  Public Enum XEventMask
    KeyPressMask = (1 << 0)
    KeyReleaseMask = (1 << 1)
    ButtonPressMask = (1 << 2)
    ButtonReleaseMask = (1 << 3)
    EnterWindowMask = (1 << 4)
    LeaveWindowMask = (1 << 5)
    PointerMotionMask = (1 << 6)
    PointerMotionHintMask = (1 << 7)
    Button1MotionMask = (1 << 8)
    Button2MotionMask = (1 << 9)
    Button3MotionMask = (1 << 10)
    Button4MotionMask = (1 << 11)
    Button5MotionMask = (1 << 12)
    ButtonMotionMask = (1 << 13)
    KeymapStateMask = (1 << 14)
    ExposureMask = (1 << 15)
    VisibilityChangeMask = (1 << 16)
    StructureNotifyMask = (1 << 17)
    ResizeRedirectMask = (1 << 18)
    SubstructureNotifyMask = (1 << 19)
    SubstructureRedirectMask = (1 << 20)
    FocusChangeMask = (1 << 21)
    PropertyChangeMask = (1 << 22)
    ColormapChangeMask = (1 << 23)
  End Enum

#End Region

#Region "Linux P/Invoke - X11"

  Friend Declare Sub XCloseDisplay Lib "libX11.so.6" (display As IntPtr)
  Friend Declare Function XCreateColormap Lib "libX11.so.6" (display As IntPtr,
                                                             window As IntPtr,
                                                             visual As IntPtr,
                                                             alloc As Integer) As IntPtr
  Friend Declare Function XCreateWindow Lib "libX11.so.6" (display As IntPtr, ' Display*
                                                           parent As IntPtr, ' Window
                                                           x As Integer, ' int
                                                           y As Integer, ' int
                                                           width As Integer, ' unsigned int
                                                           height As Integer, ' unsigned int
                                                           borderWidth As Integer, ' unsigned int
                                                           depth As Integer, ' int
                                                           [class] As Integer, ' unsigned int
                                                           visual As IntPtr, ' Visual*
                                                           valueMask As XWindowAttributeFlags, ' unsigned long
                                                           ByRef attributes As XSetWindowAttributes ' XSetWindowAttributes*
                                                           ) As IntPtr ' Window
  Friend Declare Function XDefaultRootWindow Lib "libX11.so.6" (display As IntPtr) As IntPtr
  Friend Const TrueColor As Integer = 4
  Friend Declare Function XMatchVisualInfo Lib "libX11.so.6" (display As IntPtr, screen As Integer, depth As Integer, visualClass As Integer, ByRef vinfo As XVisualInfo) As Integer
  Friend Declare Function XDefaultScreen Lib "libX11.so.6" (display As IntPtr) As Integer
  Friend Declare Function XMoveResizeWindow Lib "libX11.so.6" (display As IntPtr, window As IntPtr, x As Integer, y As Integer, width As UInteger, height As UInteger) As Integer
  Friend Declare Function XResizeWindow Lib "libX11.so.6" (display As IntPtr, window As IntPtr, width As UInteger, height As UInteger) As Integer
  Friend Declare Function XTranslateCoordinates Lib "libX11.so.6" (display As IntPtr, srcWindow As IntPtr, destWindow As IntPtr, srcX As Integer, srcY As Integer,
                                                                   ByRef destX As Integer, ByRef destY As Integer, ByRef child As IntPtr) As Integer
  Friend Declare Function XSync Lib "libX11.so.6" (display As IntPtr, discard As Boolean) As Integer
  Friend Declare Function XDisplayWidth Lib "libX11.so.6" (display As IntPtr, screenNumber As Integer) As Integer
  Friend Declare Function XDisplayHeight Lib "libX11.so.6" (display As IntPtr, screenNumber As Integer) As Integer
  Friend Declare Function XDefaultVisual Lib "libX11.so.6" (display As IntPtr, screen As Integer) As IntPtr
  Friend Declare Function XDefaultDepth Lib "libX11.so.6" (display As IntPtr, screen As Integer) As Integer
  Friend Declare Function XCreatePixmap Lib "libX11.so.6" (display As IntPtr, drawable As IntPtr, width As UInteger, height As UInteger, depth As UInteger) As IntPtr
  Friend Declare Function XDestroyWindow Lib "libX11.so.6" (display As IntPtr, window As IntPtr) As Integer
  Friend Declare Sub XPutImage Lib "libX11.so.6" (display As IntPtr, drawable As IntPtr, gc As IntPtr, image As IntPtr, src_x As Integer, src_y As Integer, dest_x As Integer, dest_y As Integer, width As UInteger, height As UInteger)
  Friend Declare Function XFreePixmap Lib "libX11.so.6" (display As IntPtr, pixmap As IntPtr) As Integer
  Friend Declare Function XCreateImage Lib "libX11.so.6" (display As IntPtr, visual As IntPtr, depth As UInteger, format As Integer, offset As Integer, data As IntPtr, width As UInteger, height As UInteger, bitmap_pad As Integer, bytes_per_line As Integer) As IntPtr
  Friend Declare Sub XDestroyImage Lib "libX11.so.6" (image As IntPtr)
  Friend Declare Function XCreateGC Lib "libX11.so.6" (display As IntPtr, drawable As IntPtr, valuemask As ULong, values As IntPtr) As IntPtr
  Friend Declare Function XFreeGC Lib "libX11.so.6" (display As IntPtr, gc As IntPtr) As Integer
  Friend Declare Function XQueryExtension Lib "libX11.so.6" (display As IntPtr, <MarshalAs(UnmanagedType.LPStr)> name As String, ByRef major As Integer, ByRef minor As Integer, ByRef firstEvent As Integer, ByRef firstError As Integer) As Integer
  Friend Declare Function XFlush Lib "libX11.so.6" (display As IntPtr) As Integer
  Friend Declare Function XGetWindowAttributes Lib "libX11.so.6" (display As IntPtr, w As IntPtr, <Out> ByRef windowAttributesReturn As XWindowAttributes) As Integer
  Friend Declare Function XInitThreads Lib "libX11.so.6" () As Integer
#Disable Warning CA2101 ' Specify marshaling for P/Invoke string arguments
  Friend Declare Function XInternAtom Lib "libX11.so.6" (display As IntPtr, <MarshalAs(UnmanagedType.LPStr)> atomName As String, onlyIfExists As Boolean) As Integer
#Enable Warning CA2101 ' Specify marshaling for P/Invoke string arguments
  ''' <summary>KeySym is an unsigned long in C, so it is 64 bits here; the result honors modifier state such as NumLock.</summary>
  Friend Declare Function XLookupString Lib "libX11.so.6" (ByRef keyEvent As XKeyEvent, buffer As IntPtr, bytesBuffer As Integer, ByRef keysym As Long, status As IntPtr) As Integer
  Friend Declare Function XLookupKeysym Lib "libX11.so.6" (ByRef keyEvent As XKeyEvent, index As Integer) As XKeySym
  Friend Declare Sub XMapWindow Lib "libX11.so.6" (display As IntPtr, window As IntPtr)
  Friend Declare Function XNextEvent Lib "libX11.so.6" (display As IntPtr, handle As IntPtr) As Integer
#Disable Warning CA2101 ' Specify marshaling for P/Invoke string arguments
  Friend Declare Function XOpenDisplay Lib "libX11.so.6" (<MarshalAs(UnmanagedType.LPStr)> display As String) As IntPtr
#Enable Warning CA2101 ' Specify marshaling for P/Invoke string arguments
  Friend Declare Function XPending Lib "libX11.so.6" (display As IntPtr) As Integer
  Friend Declare Function XSendEvent Lib "libX11.so.6" (display As IntPtr, ' Display *
                                                        window As IntPtr, ' Window
                                                        propagate As Boolean, ' Bool
                                                        eventMask As Long, ' long
                                                        eventSend As IntPtr ' XEvent *
                                                        ) As Integer ' Status
  ''' <summary>XSizeHints of Xlib: what the program asks of the window manager about the window's place and size.</summary>
  <StructLayout(LayoutKind.Sequential)>
  Friend Structure XSizeHints
    Public Flags As IntPtr ' a C long
    Public X As Integer
    Public Y As Integer
    Public Width As Integer
    Public Height As Integer
    Public MinWidth As Integer
    Public MinHeight As Integer
    Public MaxWidth As Integer
    Public MaxHeight As Integer
    Public WidthInc As Integer
    Public HeightInc As Integer
    Public MinAspectX As Integer
    Public MinAspectY As Integer
    Public MaxAspectX As Integer
    Public MaxAspectY As Integer
    Public BaseWidth As Integer
    Public BaseHeight As Integer
    Public WinGravity As Integer
  End Structure

  Friend Const USPosition As Long = 1
  Friend Const USSize As Long = 2

  Friend Declare Sub XSetWMNormalHints Lib "libX11.so.6" (display As IntPtr, window As IntPtr, ByRef hints As XSizeHints)
  Friend Declare Sub XSetWMProtocols Lib "libX11.so.6" (display As IntPtr, window As IntPtr,
                                                        protocols As Integer(), count As Integer)
#Disable Warning CA2101 ' Specify marshaling for P/Invoke string arguments
  Friend Declare Function XChangeProperty Lib "libX11.so.6" (display As IntPtr, window As IntPtr, [property] As UIntPtr, type As UIntPtr, format As Integer, mode As Integer, data As UIntPtr(), nelements As Integer) As Integer
  Friend Declare Sub XStoreName Lib "libX11.so.6" (display As IntPtr, window As IntPtr, <MarshalAs(UnmanagedType.LPStr)> title As String)

  ' Drag and drop (the XDND protocol): ask the source for the dropped data, read it, free it. Atoms and times are unsigned longs.
  Friend Declare Function XConvertSelection Lib "libX11.so.6" (display As IntPtr, selection As ULong, target As ULong, [property] As ULong, requestor As IntPtr, time As ULong) As Integer
  Friend Declare Function XGetWindowProperty Lib "libX11.so.6" (display As IntPtr, window As IntPtr, [property] As ULong, longOffset As Long, longLength As Long, [delete] As Boolean,
                                                                requestedType As ULong, ByRef actualType As ULong, ByRef actualFormat As Integer, ByRef itemCount As ULong,
                                                                ByRef bytesAfter As ULong, ByRef data As IntPtr) As Integer
  Friend Declare Function XFree Lib "libX11.so.6" (data As IntPtr) As Integer

  ' Xkb declarations for CapsLock state
  Friend Declare Function XkbQueryExtension Lib "libX11.so.6" (display As IntPtr, ByRef majorOpcode As Short, ByRef minorOpcode As Short, ByRef majorVersion As Short, ByRef minorVersion As Short) As Integer
  Friend Declare Function XkbGetIndicatorState Lib "libX11.so.6" (display As IntPtr, deviceSpec As UInteger, statePtr As IntPtr) As Integer
  Public Const XkbUseCoreKbd As UInteger = &H100

  ' Additional X11 functions for CapsLock detection
  Friend Declare Function XGetKeyboardMapping Lib "libX11.so.6" (display As IntPtr, firstKeyCode As Integer, count As Integer) As IntPtr
  Friend Declare Function XGetModifierMapping Lib "libX11.so.6" (display As IntPtr) As IntPtr

#End Region

#Region "Linux P/Invoke - XRender"

  Public Const PictOpSrc As Integer = 1

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XRenderPictFormat
    Public id As UInteger
    Public type As Integer
    Public depth As Integer
    ' Simplified; add more fields if needed
  End Structure

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XTransform
    Public m11 As Integer
    Public m12 As Integer
    Public m13 As Integer
    Public m21 As Integer
    Public m22 As Integer
    Public m23 As Integer
    Public m31 As Integer
    Public m32 As Integer
    Public m33 As Integer
  End Structure

  Friend Declare Function XRenderFindVisualFormat Lib "libXrender.so.1" (display As IntPtr, visual As IntPtr) As IntPtr
  Friend Declare Function XRenderCreatePicture Lib "libXrender.so.1" (display As IntPtr, drawable As IntPtr, format As IntPtr, valuemask As UInteger, attributes As IntPtr) As UInteger
  Friend Declare Sub XRenderComposite Lib "libXrender.so.1" (display As IntPtr, op As Integer, src As UInteger, mask As UInteger, dst As UInteger, src_x As Integer, src_y As Integer, mask_x As Integer, mask_y As Integer, dst_x As Integer, dst_y As Integer, width As UInteger, height As UInteger)
  Friend Declare Sub XRenderFreePicture Lib "libXrender.so.1" (display As IntPtr, picture As UInteger)
  Friend Declare Sub XRenderSetPictureTransform Lib "libXrender.so.1" (display As IntPtr, picture As UInteger, transform As IntPtr)
  Friend Declare Sub XRenderFillRectangle Lib "libXrender.so.1" (display As IntPtr, op As Integer, dst As UInteger, color As IntPtr, x As Integer, y As Integer, width As UInteger, height As UInteger)

  <StructLayout(LayoutKind.Sequential)>
  Public Structure XRenderColor
    Public red As UShort
    Public green As UShort
    Public blue As UShort
    Public alpha As UShort
  End Structure

#End Region

End Class
