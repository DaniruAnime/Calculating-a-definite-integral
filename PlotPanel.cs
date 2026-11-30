using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DefiniteIntegralCalculator
{
    /// <summary>График функции и визуализация выбранного шага численного интегрирования.</summary>
    public sealed class PlotPanel : Panel
    {
        private CompiledFunction function;
        private string formulaText;
        private double boundA;
        private double boundB;
        private IntegrationHistoryEntry selectedEntry;
        private IntegrationMethod selectedMethod;
        private bool hasSelectedMethod;

        private const int Samples = 1600;
        private const int MaximumVisualSegments = 240;

        public PlotPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
            BorderStyle = BorderStyle.FixedSingle;
        }

        public void SetFunctionOnly(CompiledFunction compiled, string formula, double a, double b)
        {
            function = compiled;
            formulaText = formula;
            boundA = a;
            boundB = b;
            selectedEntry = null;
            hasSelectedMethod = false;
            Invalidate();
        }

        public void SetVisualization(CompiledFunction compiled, string formula, double a, double b,
            IntegrationMethod method, IntegrationHistoryEntry entry)
        {
            function = compiled;
            formulaText = formula;
            boundA = a;
            boundB = b;
            selectedMethod = method;
            selectedEntry = entry;
            hasSelectedMethod = entry != null;
            Invalidate();
        }

        public void ClearPlot()
        {
            function = null;
            formulaText = null;
            selectedEntry = null;
            hasSelectedMethod = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle plot = new Rectangle(76, 48, Math.Max(1, Width - 108), Math.Max(1, Height - 115));
            if (plot.Width < 100 || plot.Height < 80) return;

            if (function == null)
            {
                using (Brush brush = new SolidBrush(Color.Gray))
                    g.DrawString("Введите f(x), границы и точность, затем выберите «Вычисление → Рассчитать».",
                        Font, brush, 16, 16);
                return;
            }

            try
            {
                DrawPlot(g, plot);
            }
            catch (Exception ex)
            {
                using (Brush brush = new SolidBrush(Color.DarkRed))
                    g.DrawString("Не удалось построить график: " + ex.Message, Font, brush, 12, 12);
            }
        }

        private void DrawPlot(Graphics g, Rectangle r)
        {
            double xMin = Math.Min(boundA, boundB);
            double xMax = Math.Max(boundA, boundB);
            if (xMin == xMax)
            {
                double delta = Math.Max(1.0, Math.Abs(xMin)) * 0.05;
                xMin -= delta;
                xMax += delta;
            }
            if (!NumericValidation.IsFinite(xMax - xMin) || !(xMax > xMin)) return;

            GraphData graph = GraphSampler.Sample(function, xMin, xMax, Samples);
            if (graph.ValidCount == 0)
            {
                g.DrawString("На выбранном интервале нет допустимых значений функции.",
                    Font, Brushes.DarkRed, r.Left, r.Top);
                return;
            }

            double yMin = Math.Min(0.0, graph.YMin);
            double yMax = Math.Max(0.0, graph.YMax);
            double range = yMax - yMin;
            if (!NumericValidation.IsFinite(range) || !(range > 0.0))
            {
                range = Math.Max(1.0, Math.Max(Math.Abs(yMin), Math.Abs(yMax)));
                yMin -= range * 0.5;
                yMax += range * 0.5;
            }
            double padding = range * 0.10;
            yMin -= padding;
            yMax += padding;
            if (!NumericValidation.IsFinite(yMin) || !NumericValidation.IsFinite(yMax) || !(yMax > yMin)) return;

            using (Pen gridPen = new Pen(Color.FromArgb(229, 234, 239), 1f))
            using (Pen axisPen = new Pen(Color.FromArgb(82, 94, 106), 1.4f))
            using (Pen curvePen = new Pen(Color.FromArgb(34, 96, 185), 2f))
            using (Pen boundPen = new Pen(Color.FromArgb(195, 126, 35), 1.5f))
            using (Pen approximationPen = new Pen(Color.FromArgb(185, 87, 45), 1.35f))
            using (Brush labelBrush = new SolidBrush(Color.FromArgb(65, 73, 82)))
            using (Brush headerBrush = new SolidBrush(Color.FromArgb(42, 49, 57)))
            {
                boundPen.DashStyle = DashStyle.Dash;
                approximationPen.DashStyle = DashStyle.Solid;

                string header = "f(x) = " + (formulaText ?? String.Empty);
                g.DrawString(header, Font, headerBrush, 76, 5);
                string bounds = "Интервал интегрирования: [" + Format(boundA) + "; " + Format(boundB) + "]";
                g.DrawString(bounds, Font, headerBrush, 76, 24);
                DrawTicks(g, r, xMin, xMax, yMin, yMax, gridPen, labelBrush);

                float yZero = ToPixelY(0.0, yMin, yMax, r);
                g.DrawLine(axisPen, r.Left, yZero, r.Right, yZero);
                if (xMin <= 0.0 && xMax >= 0.0)
                {
                    float xZero = ToPixelX(0.0, xMin, xMax, r);
                    g.DrawLine(axisPen, xZero, r.Top, xZero, r.Bottom);
                }

                GraphicsState state = g.Save();
                g.SetClip(r);

                if (hasSelectedMethod && selectedEntry != null)
                {
                    DrawSubdivision(g, r, xMin, xMax, yMin, yMax, approximationPen);
                    DrawVerticalBound(g, boundA, xMin, xMax, r, boundPen);
                    DrawVerticalBound(g, boundB, xMin, xMax, r, boundPen);
                }
                else
                {
                    DrawVerticalBound(g, boundA, xMin, xMax, r, boundPen);
                    DrawVerticalBound(g, boundB, xMin, xMax, r, boundPen);
                }

                // Сам график рисуется поверх геометрии приближения.
                for (int i = 1; i < graph.XValues.Length; i++)
                {
                    if (!graph.ConnectFromPrevious[i]) continue;
                    float x1 = ToPixelX(graph.XValues[i - 1], xMin, xMax, r);
                    float x2 = ToPixelX(graph.XValues[i], xMin, xMax, r);
                    float y1 = ToPixelY(graph.YValues[i - 1], yMin, yMax, r);
                    float y2 = ToPixelY(graph.YValues[i], yMin, yMax, r);
                    g.DrawLine(curvePen, x1, y1, x2, y2);
                }

                g.Restore(state);
                g.DrawRectangle(Pens.DarkGray, r);
                g.DrawString("f(x)", Font, labelBrush, 12, r.Top - 5);
                SizeF xLabelSize = g.MeasureString("x", Font);
                g.DrawString("x", Font, labelBrush, r.Right - xLabelSize.Width, r.Bottom + 24);

                if (hasSelectedMethod && selectedEntry != null)
                {
                    string methodText = IntegralCalculator.GetMethodName(selectedMethod) +
                        ", N = " + selectedEntry.Subdivisions.ToString(CultureInfo.CurrentCulture);
                    if (selectedEntry.IsOptimal) methodText += " (оптимальное разбиение)";
                    g.DrawString(methodText, Font, headerBrush, r.Left + 8, r.Top + 7);
                    string resultText = "I ≈ " + Format(selectedEntry.Value);
                    if (selectedEntry.HasErrorEstimate)
                        resultText += "; оценка ошибки ≈ " + Format(selectedEntry.EstimatedError);
                    g.DrawString(resultText, Font, headerBrush, r.Left + 8, r.Top + 25);
                    if (selectedEntry.Subdivisions > MaximumVisualSegments)
                    {
                        string note = "Для отображения показана часть реальных интервалов сетки; расчёт выполнен по N = " +
                            selectedEntry.Subdivisions + ".";
                        g.DrawString(note, Font, labelBrush, r.Left + 8, r.Bottom - 21);
                    }
                }

                DrawLegend(g, r, labelBrush);
            }
        }

        private void DrawSubdivision(Graphics g, Rectangle r, double xMin, double xMax,
            double yMin, double yMax, Pen linePen)
        {
            int n = selectedEntry.Subdivisions;
            if (n <= 0) return;

            double h = (boundB - boundA) / n;
            float yZero = ToPixelY(0.0, yMin, yMax, r);
            using (Brush fill = new SolidBrush(Color.FromArgb(42, 222, 125, 72)))
            using (Pen partition = new Pen(Color.FromArgb(145, 130, 140, 150), 0.7f))
            {
                partition.DashStyle = DashStyle.Dot;

                if (selectedMethod == IntegrationMethod.Simpson)
                {
                    int pairCount = n / 2;
                    int pairStride = Math.Max(1, (int)Math.Ceiling(pairCount / (double)(MaximumVisualSegments / 2)));
                    for (int pair = 0; pair < pairCount; pair += pairStride)
                    {
                        double x0 = boundA + (pair * 2) * h;
                        double xm = x0 + h;
                        double x2 = x0 + 2.0 * h;
                        double y0 = EvaluateForDrawing(x0);
                        double ym = EvaluateForDrawing(xm);
                        double y2 = EvaluateForDrawing(x2);
                        if (!NumericValidation.IsFinite(y0) || !NumericValidation.IsFinite(ym) ||
                            !NumericValidation.IsFinite(y2)) continue;

                        DrawPartitionLine(g, partition, x0, xMin, xMax, r);
                        DrawPartitionLine(g, partition, xm, xMin, xMax, r);
                        DrawPartitionLine(g, partition, x2, xMin, xMax, r);

                        PointF[] polygon = new PointF[18];
                        polygon[0] = new PointF(ToPixelX(x0, xMin, xMax, r), yZero);
                        for (int j = 0; j <= 15; j++)
                        {
                            double t = 2.0 * j / 15.0;
                            double py = y0 * ((t - 1.0) * (t - 2.0) / 2.0) -
                                ym * (t * (t - 2.0)) + y2 * (t * (t - 1.0) / 2.0);
                            double px = x0 + t * h;
                            polygon[j + 1] = new PointF(ToPixelX(px, xMin, xMax, r),
                                ToPixelY(py, yMin, yMax, r));
                        }
                        polygon[17] = new PointF(ToPixelX(x2, xMin, xMax, r), yZero);
                        g.FillPolygon(fill, polygon);
                        PointF previous = polygon[1];
                        for (int j = 2; j <= 16; j++)
                        {
                            g.DrawLine(linePen, previous, polygon[j]);
                            previous = polygon[j];
                        }
                    }
                }
                else
                {
                    int stride = Math.Max(1, (int)Math.Ceiling(n / (double)MaximumVisualSegments));
                    for (int i = 0; i < n; i += stride)
                    {
                        // Рисуются реальные интервалы исходной сетки, а не новая
                        // сетка с меньшим N. При большом N часть тонких сегментов
                        // пропускается только для скорости отрисовки.
                        double x0 = boundA + i * h;
                        double x1 = boundA + (i + 1) * h;
                        DrawPartitionLine(g, partition, x0, xMin, xMax, r);
                        DrawPartitionLine(g, partition, x1, xMin, xMax, r);

                        if (selectedMethod == IntegrationMethod.MidpointRectangles)
                        {
                            double y = EvaluateForDrawing((x0 + x1) * 0.5);
                            if (!NumericValidation.IsFinite(y)) continue;
                            PointF[] polygon = new PointF[]
                            {
                                new PointF(ToPixelX(x0, xMin, xMax, r), yZero),
                                new PointF(ToPixelX(x0, xMin, xMax, r), ToPixelY(y, yMin, yMax, r)),
                                new PointF(ToPixelX(x1, xMin, xMax, r), ToPixelY(y, yMin, yMax, r)),
                                new PointF(ToPixelX(x1, xMin, xMax, r), yZero)
                            };
                            g.FillPolygon(fill, polygon);
                            g.DrawPolygon(linePen, polygon);
                        }
                        else
                        {
                            double y0 = EvaluateForDrawing(x0);
                            double y1 = EvaluateForDrawing(x1);
                            if (!NumericValidation.IsFinite(y0) || !NumericValidation.IsFinite(y1)) continue;
                            PointF[] polygon = new PointF[]
                            {
                                new PointF(ToPixelX(x0, xMin, xMax, r), yZero),
                                new PointF(ToPixelX(x0, xMin, xMax, r), ToPixelY(y0, yMin, yMax, r)),
                                new PointF(ToPixelX(x1, xMin, xMax, r), ToPixelY(y1, yMin, yMax, r)),
                                new PointF(ToPixelX(x1, xMin, xMax, r), yZero)
                            };
                            g.FillPolygon(fill, polygon);
                            g.DrawLine(linePen, polygon[1], polygon[2]);
                        }
                    }
                }
            }
        }

        private static void DrawPartitionLine(Graphics g, Pen pen, double x,
            double xMin, double xMax, Rectangle r)
        {
            float px = ToPixelX(x, xMin, xMax, r);
            g.DrawLine(pen, px, r.Top, px, r.Bottom);
        }

        private double EvaluateForDrawing(double x)
        {
            try { return function.Evaluate(x); }
            catch (ExpressionException) { return double.NaN; }
        }

        private static void DrawVerticalBound(Graphics g, double x, double xMin, double xMax,
            Rectangle r, Pen pen)
        {
            if (x < xMin || x > xMax) return;
            float px = ToPixelX(x, xMin, xMax, r);
            g.DrawLine(pen, px, r.Top, px, r.Bottom);
        }

        private static void DrawTicks(Graphics g, Rectangle r, double xMin, double xMax,
            double yMin, double yMax, Pen gridPen, Brush labelBrush)
        {
            for (int i = 0; i <= 5; i++)
            {
                double ratio = i / 5.0;
                double x = xMin + (xMax - xMin) * ratio;
                float px = r.Left + (float)(r.Width * ratio);
                g.DrawLine(gridPen, px, r.Top, px, r.Bottom);
                string label = x.ToString("G4", CultureInfo.CurrentCulture);
                SizeF size = g.MeasureString(label, SystemFonts.DefaultFont);
                g.DrawString(label, SystemFonts.DefaultFont, labelBrush, px - size.Width / 2f, r.Bottom + 4);
            }
            for (int i = 0; i <= 5; i++)
            {
                double ratio = i / 5.0;
                double y = yMax - (yMax - yMin) * ratio;
                float py = r.Top + (float)(r.Height * ratio);
                g.DrawLine(gridPen, r.Left, py, r.Right, py);
                string label = y.ToString("G4", CultureInfo.CurrentCulture);
                SizeF size = g.MeasureString(label, SystemFonts.DefaultFont);
                g.DrawString(label, SystemFonts.DefaultFont, labelBrush, Math.Max(1, r.Left - size.Width - 7), py - size.Height / 2f);
            }
        }

        private static void DrawLegend(Graphics g, Rectangle r, Brush textBrush)
        {
            float y = r.Bottom + 42;
            using (Pen functionPen = new Pen(Color.FromArgb(34, 96, 185), 2f))
            using (Pen methodPen = new Pen(Color.FromArgb(195, 112, 62), 1.4f))
            using (Pen boundPen = new Pen(Color.FromArgb(195, 126, 35), 1.4f))
            {
                boundPen.DashStyle = DashStyle.Dash;
                g.DrawLine(functionPen, r.Left + 5, y + 5, r.Left + 27, y + 5);
                g.DrawString("f(x)", SystemFonts.DefaultFont, textBrush, r.Left + 32, y - 2);
                g.DrawLine(methodPen, r.Left + 85, y + 5, r.Left + 107, y + 5);
                g.DrawString("приближение", SystemFonts.DefaultFont, textBrush, r.Left + 112, y - 2);
                g.DrawLine(boundPen, r.Left + 235, y + 5, r.Left + 257, y + 5);
                g.DrawString("границы", SystemFonts.DefaultFont, textBrush, r.Left + 262, y - 2);
            }
        }

        private static float ToPixelX(double x, double min, double max, Rectangle r)
        {
            return r.Left + (float)((x - min) / (max - min) * r.Width);
        }

        private static float ToPixelY(double y, double min, double max, Rectangle r)
        {
            return r.Bottom - (float)((y - min) / (max - min) * r.Height);
        }

        private static string Format(double value)
        {
            return value.ToString("G10", CultureInfo.CurrentCulture);
        }
    }
}
