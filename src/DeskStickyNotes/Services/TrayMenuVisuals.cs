using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using DeskStickyNotes.Themes;

namespace DeskStickyNotes.Services;

internal static class TrayMenuVisuals
{
    private static Drawing.Color ToDrawing(System.Windows.Media.Color color) =>
        Drawing.Color.FromArgb(color.A, color.R, color.G, color.B);

    internal enum Glyph { New, Notes, Show, Hide, Pin, PinAll, Settings, Exit }

    public static Forms.ToolStripRenderer CreateRenderer() => Forms.SystemInformation.HighContrast
        ? new Forms.ToolStripSystemRenderer()
        : new Renderer();

    public static Drawing.Bitmap CreateGlyph(Glyph glyph)
    {
        // Render at display density, while ToolStrip owns the logical image size.
        var scale = Math.Max(1f, Forms.SystemInformation.SmallIconSize.Width / 16f);
        var bitmap = new Drawing.Bitmap((int)(16 * scale), (int)(16 * scale));
        using var graphics = Drawing.Graphics.FromImage(bitmap);
        graphics.ScaleTransform(scale, scale);
        graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var color = Forms.SystemInformation.HighContrast ? Drawing.SystemColors.MenuText : ToDrawing(PaperColors.Accent);
        using var pen = new Drawing.Pen(color, 1.5f)
        {
            StartCap = Drawing.Drawing2D.LineCap.Round,
            EndCap = Drawing.Drawing2D.LineCap.Round,
            LineJoin = Drawing.Drawing2D.LineJoin.Round
        };
        switch (glyph)
        {
            case Glyph.New:
                graphics.DrawLine(pen, 8, 3, 8, 13); graphics.DrawLine(pen, 3, 8, 13, 8);
                break;
            case Glyph.Notes:
                graphics.DrawRectangle(pen, 3, 2, 10, 11); graphics.DrawLine(pen, 6, 6, 10, 6);
                graphics.DrawLine(pen, 6, 9, 9, 9); graphics.DrawLine(pen, 1, 5, 1, 15); graphics.DrawLine(pen, 1, 15, 10, 15);
                break;
            case Glyph.Show:
                graphics.DrawEllipse(pen, 2, 4, 12, 8); graphics.DrawEllipse(pen, 6, 6, 4, 4);
                break;
            case Glyph.Hide:
                graphics.DrawArc(pen, 2, 4, 12, 8, 15, 150); graphics.DrawArc(pen, 2, 4, 12, 8, 195, 150);
                graphics.DrawLine(pen, 2, 14, 14, 2);
                break;
            case Glyph.Pin:
            case Glyph.PinAll:
                if (glyph == Glyph.PinAll)
                {
                    graphics.DrawLine(pen, 1, 4, 1, 13);
                    graphics.DrawLine(pen, 1, 13, 5, 13);
                    graphics.TranslateTransform(2, 0);
                }
                graphics.DrawLines(pen, new Drawing.Point[] { new(5, 2), new(11, 2), new(10, 4), new(10, 7),
                    new(12, 9), new(12, 10), new(4, 10), new(4, 9), new(6, 7), new(6, 4), new(5, 2) });
                graphics.DrawLine(pen, 8, 10, 8, 14);
                break;
            case Glyph.Settings:
                graphics.DrawEllipse(pen, 3, 3, 10, 10); graphics.DrawEllipse(pen, 6, 6, 4, 4);
                for (var angle = 0; angle < 360; angle += 60)
                {
                    var radians = angle * Math.PI / 180;
                    graphics.DrawLine(pen, 8 + (float)Math.Cos(radians) * 5, 8 + (float)Math.Sin(radians) * 5,
                        8 + (float)Math.Cos(radians) * 7, 8 + (float)Math.Sin(radians) * 7);
                }
                break;
            case Glyph.Exit:
                graphics.DrawLine(pen, 8, 2, 3, 2); graphics.DrawLine(pen, 3, 2, 3, 14); graphics.DrawLine(pen, 3, 14, 8, 14);
                graphics.DrawLine(pen, 7, 8, 14, 8);
                graphics.DrawLines(pen, new Drawing.Point[] { new(11, 5), new(14, 8), new(11, 11) });
                break;
        }
        return bitmap;
    }

    private sealed class Colors : Forms.ProfessionalColorTable
    {
        private static readonly Drawing.Color Surface = ToDrawing(PaperColors.Surface);
        private static readonly Drawing.Color Selection = ToDrawing(PaperColors.Highlight);
        public override Drawing.Color ToolStripDropDownBackground => Surface;
        public override Drawing.Color ImageMarginGradientBegin => Surface;
        public override Drawing.Color ImageMarginGradientMiddle => Surface;
        public override Drawing.Color ImageMarginGradientEnd => Surface;
        public override Drawing.Color MenuItemSelected => Selection;
        public override Drawing.Color MenuItemSelectedGradientBegin => Selection;
        public override Drawing.Color MenuItemSelectedGradientEnd => Selection;
        public override Drawing.Color MenuItemPressedGradientBegin => Selection;
        public override Drawing.Color MenuItemPressedGradientMiddle => Selection;
        public override Drawing.Color MenuItemPressedGradientEnd => Selection;
        public override Drawing.Color MenuItemBorder => Selection;
        public override Drawing.Color MenuBorder => ToDrawing(PaperColors.Border);
        public override Drawing.Color SeparatorDark => ToDrawing(PaperColors.Divider);
        public override Drawing.Color SeparatorLight => Surface;
        public override Drawing.Color CheckBackground => Selection;
        public override Drawing.Color CheckSelectedBackground => Selection;
        public override Drawing.Color CheckPressedBackground => Selection;
    }

    private sealed class Renderer() : Forms.ToolStripProfessionalRenderer(new Colors())
    {
        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Enabled || !(e.Item.Selected || e.Item.Pressed)) return;
            var scale = (e.ToolStrip?.DeviceDpi ?? 96) / 96f;
            var inset = 2 * scale;
            var diameter = 10 * scale;
            var right = e.Item.Width - inset - diameter;
            var bottom = e.Item.Height - inset - diameter;
            using var path = new Drawing.Drawing2D.GraphicsPath();
            path.AddArc(inset, inset, diameter, diameter, 180, 90);
            path.AddArc(right, inset, diameter, diameter, 270, 90);
            path.AddArc(right, bottom, diameter, diameter, 0, 90);
            path.AddArc(inset, bottom, diameter, diameter, 90, 90);
            path.CloseFigure();
            var state = e.Graphics.Save();
            e.Graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var fill = new Drawing.SolidBrush(ToDrawing(e.Item.Pressed ? PaperColors.Pressed : PaperColors.Highlight));
            e.Graphics.FillPath(fill, path);
            e.Graphics.Restore(state);
        }

        protected override void OnRenderArrow(Forms.ToolStripArrowRenderEventArgs e)
        {
            if (e.Direction is not (Forms.ArrowDirection.Left or Forms.ArrowDirection.Right))
            {
                base.OnRenderArrow(e);
                return;
            }
            var centerX = e.ArrowRectangle.Left + e.ArrowRectangle.Width / 2f;
            var centerY = e.ArrowRectangle.Top + e.ArrowRectangle.Height / 2f;
            var scale = (e.Item?.Owner?.DeviceDpi ?? 96) / 96f;
            var dx = (e.Direction == Forms.ArrowDirection.Right ? 2 : -2) * scale;
            using var pen = new Drawing.Pen(ToDrawing(e.Item?.Enabled == false ? PaperColors.Disabled : PaperColors.Ink), 1.4f * scale);
            var state = e.Graphics.Save();
            e.Graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(pen, new Drawing.PointF[] { new(centerX - dx, centerY - 4 * scale), new(centerX + dx, centerY), new(centerX - dx, centerY + 4 * scale) });
            e.Graphics.Restore(state);
        }

        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled || e.Item is Forms.ToolStripLabel
                ? ToDrawing(PaperColors.Ink) : ToDrawing(PaperColors.Disabled);
            base.OnRenderItemText(e);
        }
    }
}
