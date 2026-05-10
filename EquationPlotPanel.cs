using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LinearSystemsApp;

public sealed class EquationPlotPanel : Panel
{
    private SystemInput? input;
    private double[]? solution;

    public EquationPlotPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
    }

    public void ShowSystem(SystemInput? newInput, double[]? newSolution)
    {
        input = newInput;
        solution = newSolution;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.White);

        Rectangle area = Rectangle.Inflate(ClientRectangle, -36, -28);
        if (area.Width <= 10 || area.Height <= 10)
        {
            return;
        }

        DrawFrame(e.Graphics, area);

        if (input is null || input.RightSide.Length != 2)
        {
            DrawCentered(e.Graphics, "Графік доступний для системи 2x2", area);
            return;
        }

        double scale = SuggestedScale(input, solution);
        PointF ToScreen(double x, double y) => new(
            (float)(area.Left + area.Width * (x + scale) / (2 * scale)),
            (float)(area.Bottom - area.Height * (y + scale) / (2 * scale)));

        DrawAxes(e.Graphics, area, scale, ToScreen);
        DrawLine(e.Graphics, input.Matrix[0, 0], input.Matrix[0, 1], input.RightSide[0], ToScreen, Color.FromArgb(32, 105, 201), "1");
        DrawLine(e.Graphics, input.Matrix[1, 0], input.Matrix[1, 1], input.RightSide[1], ToScreen, Color.FromArgb(219, 91, 57), "2");

        if (solution is { Length: 2 })
        {
            PointF p = ToScreen(solution[0], solution[1]);
            using var brush = new SolidBrush(Color.FromArgb(28, 137, 82));
            using var pen = new Pen(Color.White, 2);
            e.Graphics.FillEllipse(brush, p.X - 6, p.Y - 6, 12, 12);
            e.Graphics.DrawEllipse(pen, p.X - 6, p.Y - 6, 12, 12);
            e.Graphics.DrawString($"({solution[0]:0.###}; {solution[1]:0.###})", Font ?? SystemFonts.MessageBoxFont!, brush, p.X + 8, p.Y - 20);
        }
    }

    private static void DrawFrame(Graphics graphics, Rectangle area)
    {
        using var border = new Pen(Color.FromArgb(219, 224, 232));
        graphics.DrawRectangle(border, area);
    }

    private static void DrawCentered(Graphics graphics, string text, Rectangle area)
    {
        using var brush = new SolidBrush(Color.FromArgb(88, 96, 105));
        var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        graphics.DrawString(text, SystemFonts.MessageBoxFont!, brush, area, format);
    }

    private static void DrawAxes(Graphics graphics, Rectangle area, double scale, Func<double, double, PointF> toScreen)
    {
        using var axisPen = new Pen(Color.FromArgb(120, 128, 140));
        using var gridPen = new Pen(Color.FromArgb(232, 236, 242));
        using var labelBrush = new SolidBrush(Color.FromArgb(88, 96, 105));

        for (int tick = (int)Math.Ceiling(-scale); tick <= scale; tick++)
        {
            PointF verticalTop = toScreen(tick, scale);
            PointF verticalBottom = toScreen(tick, -scale);
            PointF horizontalLeft = toScreen(-scale, tick);
            PointF horizontalRight = toScreen(scale, tick);
            graphics.DrawLine(gridPen, verticalTop, verticalBottom);
            graphics.DrawLine(gridPen, horizontalLeft, horizontalRight);
        }

        graphics.DrawLine(axisPen, toScreen(-scale, 0), toScreen(scale, 0));
        graphics.DrawLine(axisPen, toScreen(0, -scale), toScreen(0, scale));
        graphics.DrawString("x1", SystemFonts.MessageBoxFont!, labelBrush, area.Right - 22, toScreen(0, 0).Y + 4);
        graphics.DrawString("x2", SystemFonts.MessageBoxFont!, labelBrush, toScreen(0, scale).X + 4, area.Top + 2);
    }

    private void DrawLine(Graphics graphics, double a, double b, double c, Func<double, double, PointF> toScreen, Color color, string label)
    {
        double scale = SuggestedScale(input!, solution);
        using var pen = new Pen(color, 2.2f);
        using var brush = new SolidBrush(color);

        PointF p1;
        PointF p2;
        if (Math.Abs(b) > 1e-10)
        {
            p1 = toScreen(-scale, (c - a * -scale) / b);
            p2 = toScreen(scale, (c - a * scale) / b);
        }
        else if (Math.Abs(a) > 1e-10)
        {
            double x = c / a;
            p1 = toScreen(x, -scale);
            p2 = toScreen(x, scale);
        }
        else
        {
            return;
        }

        graphics.DrawLine(pen, p1, p2);
        graphics.DrawString($"L{label}", Font ?? SystemFonts.MessageBoxFont!, brush, p2.X - 24, p2.Y - 18);
    }

    private static double SuggestedScale(SystemInput input, double[]? solution)
    {
        double max = 5;
        if (solution is { Length: 2 })
        {
            max = Math.Max(max, Math.Max(Math.Abs(solution[0]), Math.Abs(solution[1])) + 2);
        }

        for (int row = 0; row < 2; row++)
        {
            double a = input.Matrix[row, 0];
            double b = input.Matrix[row, 1];
            double c = input.RightSide[row];

            if (Math.Abs(a) > 1e-10)
            {
                max = Math.Max(max, Math.Abs(c / a) + 2);
            }

            if (Math.Abs(b) > 1e-10)
            {
                max = Math.Max(max, Math.Abs(c / b) + 2);
            }
        }

        return Math.Min(50, Math.Ceiling(max));
    }
}
