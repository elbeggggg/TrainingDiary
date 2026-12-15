using System.Drawing.Drawing2D;

namespace TrainingDiary.Client;

internal sealed class ProgressChart : Control
{
    private IReadOnlyList<ProgressPoint> _points = [];

    public ProgressChart()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.White;
    }

    public void SetPoints(IReadOnlyList<ProgressPoint> points)
    {
        _points = points;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_points.Count == 0)
        {
            TextRenderer.DrawText(e.Graphics, "Нет данных для графика", Font, ClientRectangle, DiaryUi.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var plot = RectangleF.FromLTRB(66, 30, ClientSize.Width - 42, ClientSize.Height - 40);
        if (plot.Width <= 0 || plot.Height <= 0)
        {
            return;
        }

        var drawing = e.Graphics;
        drawing.SmoothingMode = SmoothingMode.AntiAlias;
        var maximum = Math.Max(0.01, (double)_points.Max(point => point.MaxWeightKg) * 1.12);
        var firstDay = _points[0].Date.DayNumber;
        var daySpan = _points[^1].Date.DayNumber - firstDay;

        using var grid = new Pen(DiaryUi.Line);
        using var series = new Pen(DiaryUi.Accent, 2);
        using var pointBrush = new SolidBrush(DiaryUi.Accent);
        using var textBrush = new SolidBrush(DiaryUi.Muted);
        using var center = new StringFormat { Alignment = StringAlignment.Center };
        using var right = new StringFormat { Alignment = StringAlignment.Far };

        drawing.DrawString("Вес, кг", Font, textBrush, new PointF(plot.Left, 6));
        for (var tick = 0; tick <= 4; tick++)
        {
            var y = plot.Bottom - tick * plot.Height / 4f;
            drawing.DrawLine(grid, plot.Left, y, plot.Right, y);
            var label = (maximum * tick / 4).ToString("0.##", DiaryUi.Russian);
            drawing.DrawString(label, Font, textBrush, new PointF(plot.Left - 7, y - Font.Height / 2f), right);
        }

        var coordinates = new PointF[_points.Count];
        for (var index = 0; index < _points.Count; index++)
        {
            var item = _points[index];
            var x = daySpan == 0
                ? plot.Left + plot.Width / 2
                : plot.Left + (item.Date.DayNumber - firstDay) * plot.Width / daySpan;
            var y = plot.Bottom - (float)((double)item.MaxWeightKg / maximum * plot.Height);
            coordinates[index] = new PointF(x, y);
        }

        if (coordinates.Length > 1)
        {
            drawing.DrawLines(series, coordinates);
        }

        foreach (var point in coordinates)
        {
            drawing.FillEllipse(pointBrush, point.X - 4, point.Y - 4, 8, 8);
        }

        if (_points.Count == 1)
        {
            drawing.DrawString(_points[0].MaxWeightKg.ToString("0.##", DiaryUi.Russian), Font,
                textBrush, new PointF(coordinates[0].X, coordinates[0].Y - Font.Height - 5), center);
        }

        drawing.DrawString(_points[0].Date.ToString("dd.MM.yyyy"), Font, textBrush,
            new PointF(coordinates[0].X, plot.Bottom + 7), center);
        if (_points.Count > 1)
        {
            drawing.DrawString(_points[^1].Date.ToString("dd.MM.yyyy"), Font, textBrush,
                new PointF(coordinates[^1].X, plot.Bottom + 7), center);
        }
    }
}
