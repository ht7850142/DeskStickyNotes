using Color = System.Windows.Media.Color;

namespace DeskStickyNotes.Themes;

// The WPF windows and the WinForms tray both draw from these colors.
public static class PaperColors
{
    public static Color Surface => Color.FromRgb(252, 252, 248);
    public static Color Border => Color.FromRgb(215, 224, 213);
    public static Color Divider => Color.FromRgb(223, 228, 219);
    public static Color Ink => Color.FromRgb(41, 54, 47);
    public static Color Disabled => Color.FromRgb(119, 129, 117);
    public static Color Accent => Color.FromRgb(52, 93, 80);
    public static Color Highlight => Color.FromRgb(228, 237, 229);
    public static Color Pressed => Color.FromRgb(212, 227, 215);
}
