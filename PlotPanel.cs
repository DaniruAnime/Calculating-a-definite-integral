using System;
using System.Collections.Generic;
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
        private bool selectedEntryIsManual;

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
            selectedEntryIsManual = false;
            Invalidate();
        }

        public void SetVisualization(CompiledFunction compiled, string formula, double a, double b,
            IntegrationMethod method, IntegrationHistoryEntry entry, bool isManual)
        {
            function = compiled;
            formulaText = formula;
            boundA = a;
            boundB = b;
            selectedMethod = method;
            selectedEntry = entry;
            hasSelectedMethod = entry != null;
            selectedEntryIsManual = isManual;
            Invalidate();
        }

        public void ClearPlot()
        {
            function = null;
            formulaText = null;
            selectedEntry = null;
            hasSelectedMethod = false;
            selectedEntryIsManual = false;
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
            IncludeApproximationRange(ref yMin, ref yMax);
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
                approximationPen.DashStyle = DashStyle.Dash;

                string header = "f(x) = " + (formulaText ?? String.Empty);
                g.DrawString(header, Font, headerBrush, 76, 5);
                string bounds = "Интервал интегрирования: [" + Format(boundA) + "; " + Format(boundB) + "]";
                if (boundA > boundB) bounds += " (обратное направление)";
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

                // Сначала показываем исходную функцию, затем заливку и штриховую
                // аппроксимацию. Так приближающая кривая остаётся различимой даже
                // когда метод точно совпадает с исходной функцией.
                for (int i = 1; i < graph.XValues.Length; i++)
                {
                    if (!graph.ConnectFromPrevious[i]) continue;
                    float x1 = ToPixelX(graph.XValues[i - 1], xMin, xMax, r);
                    float x2 = ToPixelX(graph.XValues[i], xMin, xMax, r);
                    float y1 = ToPixelY(graph.YValues[i - 1], yMin, yMax, r);
                    float y2 = ToPixelY(graph.YValues[i], yMin, yMax, r);
                    g.DrawLine(curvePen, x1, y1, x2, y2);
                }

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

                g.Restore(state);
                g.DrawRectangle(Pens.DarkGray, r);
                g.DrawString("f(x)", Font, labelBrush, 12, r.Top - 5);
                SizeF xLabelSize = g.MeasureString("x", Font);
                g.DrawString("x", Font, labelBrush, r.Right - xLabelSize.Width, r.Bottom + 24);

                if (hasSelectedMethod && selectedEntry != null)
                {
                    string methodText = IntegralCalculator.GetMethodName(selectedMethod) +
                        ", N = " + selectedEntry.Subdivisions.ToString(CultureInfo.CurrentCulture);
                    if (boundA == boundB)
                        methodText += " (нулевой интервал)";
                    else if (selectedEntryIsManual)
                        methodText += selectedEntry.IsFinal
                            ? " (заданное разбиение)"
                            : " (сравнительное разбиение)";
                    else if (selectedEntry.MeetsTolerance)
                        methodText += " (подобранное N)";
                    else if (selectedEntry.Subdivisions == 0)
                        methodText += " (нулевой интервал)";
                    g.DrawString(methodText, Font, headerBrush, r.Left + 8, r.Top + 7);
                    string resultText = "I ≈ " + Format(selectedEntry.Value);
                    if (selectedEntry.HasErrorEstimate)
                        resultText += "; оценка Рунге ≈ " + Format(selectedEntry.EstimatedError);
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

        // Include the visible approximation in the vertical scale. A coarse Simpson
        // parabola may overshoot the sampled function between its three interpolation
        // points; clipping that curve would make the displayed area geometrically false.
        private void IncludeApproximationRange(ref double yMin, ref double yMax)
        {
            if (!hasSelectedMethod || selectedEntry == null || selectedEntry.Subdivisions <= 0 ||
                boundA == boundB) return;

            int n = selectedEntry.Subdivisions;
            double h = (boundB - boundA) / n;
            if (!NumericValidation.IsFinite(h) || h == 0.0) return;

            if (selectedMethod == IntegrationMethod.Simpson)
            {
                int pairCount = n / 2;
                int pairStride = Math.Max(1, (int)Math.Ceiling(pairCount / (double)(MaximumVisualSegments / 2)));
                for (int pair = 0; pair < pairCount; pair += pairStride)
                {
                    double x0 = boundA + (pair * 2) * h;
                    double y0 = EvaluateForDrawing(x0);
                    double ym = EvaluateForDrawing(x0 + h);
                    double y2 = EvaluateForDrawing(x0 + 2.0 * h);
                    if (!NumericValidation.IsFinite(y0) || !NumericValidation.IsFinite(ym) ||
                        !NumericValidation.IsFinite(y2)) continue;
                    for (int sample = 0; sample <= 32; sample++)
                    {
                        double y = EvaluateParabola(2.0 * sample / 32.0, y0, ym, y2);
                        IncludeFiniteY(y, ref yMin, ref yMax);
                    }
                }
            }
            else
            {
                int stride = Math.Max(1, (int)Math.Ceiling(n / (double)MaximumVisualSegments));
                for (int i = 0; i < n; i += stride)
                {
                    double x0 = boundA + i * h;
                    double x1 = boundA + (i + 1) * h;
                    if (selectedMethod == IntegrationMethod.MidpointRectangles)
                    {
                        IncludeFiniteY(EvaluateForDrawing((x0 + x1) * 0.5), ref yMin, ref yMax);
                    }
                    else
                    {
                        IncludeFiniteY(EvaluateForDrawing(x0), ref yMin, ref yMax);
                        IncludeFiniteY(EvaluateForDrawing(x1), ref yMin, ref yMax);
                    }
                }
            }
        }

        private static void IncludeFiniteY(double value, ref double yMin, ref double yMax)
        {
            if (!NumericValidation.IsFinite(value)) return;
            yMin = Math.Min(yMin, value);
            yMax = Math.Max(yMax, value);
        }

        private void DrawSubdivision(Graphics g, Rectangle r, double xMin, double xMax,
            double yMin, double yMax, Pen linePen)
        {
            int n = selectedEntry.Subdivisions;
            if (n <= 0 || boundA == boundB) return;

            double h = (boundB - boundA) / n;
            float yZero = ToPixelY(0.0, yMin, yMax, r);
            using (Brush positiveFill = new SolidBrush(Color.FromArgb(48, 222, 125, 72)))
            using (Brush negativeFill = new SolidBrush(Color.FromArgb(48, 65, 112, 190)))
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

                        // Simpson's parabola is sampled for display only. Add its exact
                        // real roots to the polyline so the shaded polygons do not
                        // self-intersect when the parabola crosses the x-axis.
                        List<double> parameters = new List<double>();
                        const int curveSegments = 32;
                        for (int j = 0; j <= curveSegments; j++)
                            parameters.Add(2.0 * j / curveSegments);
                        AddParabolaRoots(parameters, y0, ym, y2);
                        parameters.Sort();

                        for (int j = 0; j < parameters.Count - 1; j++)
                        {
                            double t0 = parameters[j];
                            double t1 = parameters[j + 1];
                            double py0 = EvaluateParabola(t0, y0, ym, y2);
                            double py1 = EvaluateParabola(t1, y0, ym, y2);
                            if (!NumericValidation.IsFinite(py0) || !NumericValidation.IsFinite(py1))
                                continue;

                            double px0 = x0 + t0 * h;
                            double px1 = x0 + t1 * h;
                            DrawAreaSegment(g, positiveFill, negativeFill, px0, py0, px1, py1,
                                xMin, xMax, yMin, yMax, yZero, r);

                            PointF p0 = new PointF(ToPixelX(px0, xMin, xMax, r),
                                ToPixelY(py0, yMin, yMax, r));
                            PointF p1 = new PointF(ToPixelX(px1, xMin, xMax, r),
                                ToPixelY(py1, yMin, yMax, r));
                            g.DrawLine(linePen, p0, p1);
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
                            DrawAreaSegment(g, positiveFill, negativeFill, x0, y, x1, y,
                                xMin, xMax, yMin, yMax, yZero, r);

                            PointF[] rectangle = new PointF[]
                            {
                                new PointF(ToPixelX(x0, xMin, xMax, r), yZero),
                                new PointF(ToPixelX(x0, xMin, xMax, r), ToPixelY(y, yMin, yMax, r)),
                                new PointF(ToPixelX(x1, xMin, xMax, r), ToPixelY(y, yMin, yMax, r)),
                                new PointF(ToPixelX(x1, xMin, xMax, r), yZero)
                            };
                            g.DrawPolygon(linePen, rectangle);
                        }
                        else
                        {
                            double y0 = EvaluateForDrawing(x0);
                            double y1 = EvaluateForDrawing(x1);
                            if (!NumericValidation.IsFinite(y0) || !NumericValidation.IsFinite(y1)) continue;
                            DrawAreaSegment(g, positiveFill, negativeFill, x0, y0, x1, y1,
                                xMin, xMax, yMin, yMax, yZero, r);
                            PointF p0 = new PointF(ToPixelX(x0, xMin, xMax, r),
                                ToPixelY(y0, yMin, yMax, r));
                            PointF p1 = new PointF(ToPixelX(x1, xMin, xMax, r),
                                ToPixelY(y1, yMin, yMax, r));
                            g.DrawLine(linePen, p0, p1);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Fills the area between one straight approximation segment and the x-axis.
        /// If the segment changes sign, it is split at its x-intercept instead of
        /// filling a self-intersecting quadrilateral.
        /// </summary>
        private static void DrawAreaSegment(Graphics g, Brush positiveFill, Brush negativeFill,
            double x0, double y0, double x1, double y1,
            double xMin, double xMax, double yMin, double yMax,
            float yZero, Rectangle r)
        {
            PointF base0 = new PointF(ToPixelX(x0, xMin, xMax, r), yZero);
            PointF base1 = new PointF(ToPixelX(x1, xMin, xMax, r), yZero);
            PointF curve0 = new PointF(ToPixelX(x0, xMin, xMax, r), ToPixelY(y0, yMin, yMax, r));
            PointF curve1 = new PointF(ToPixelX(x1, xMin, xMax, r), ToPixelY(y1, yMin, yMax, r));

            bool crossesAxis = (y0 < 0.0 && y1 > 0.0) || (y0 > 0.0 && y1 < 0.0);
            if (crossesAxis)
            {
                double ratio = -y0 / (y1 - y0);
                double rootX = x0 + (x1 - x0) * ratio;
                PointF root = new PointF(ToPixelX(rootX, xMin, xMax, r), yZero);
                if (y0 > 0.0)
                {
                    g.FillPolygon(positiveFill, new PointF[] { base0, curve0, root });
                    g.FillPolygon(negativeFill, new PointF[] { root, curve1, base1 });
                }
                else
                {
                    g.FillPolygon(negativeFill, new PointF[] { base0, curve0, root });
                    g.FillPolygon(positiveFill, new PointF[] { root, curve1, base1 });
                }
            }
            else
            {
                Brush fill = (y0 < 0.0 || y1 < 0.0) ? negativeFill : positiveFill;
                g.FillPolygon(fill, new PointF[] { base0, curve0, curve1, base1 });
            }
        }

        private static double EvaluateParabola(double t, double y0, double ym, double y2)
        {
            return y0 * ((t - 1.0) * (t - 2.0) / 2.0) -
                ym * (t * (t - 2.0)) + y2 * (t * (t - 1.0) / 2.0);
        }

        private static void AddParabolaRoots(List<double> parameters,
            double y0, double ym, double y2)
        {
            double scale = Math.Max(Math.Abs(y0), Math.Max(Math.Abs(ym), Math.Abs(y2)));
            if (scale == 0.0 || !NumericValidation.IsFinite(scale)) return;

            // Normalize first to avoid overflow in the quadratic discriminant.
            y0 /= scale;
            ym /= scale;
            y2 /= scale;
            double a = 0.5 * y0 - ym + 0.5 * y2;
            double b = -1.5 * y0 + 2.0 * ym - 0.5 * y2;
            double c = y0;

            if (Math.Abs(a) <= 1e-14)
            {
                if (Math.Abs(b) > 1e-14)
                    AddRootIfInside(parameters, -c / b);
                return;
            }

            double discriminant = b * b - 4.0 * a * c;
            if (discriminant < -1e-14) return;
            if (discriminant < 0.0) discriminant = 0.0;
            double squareRoot = Math.Sqrt(discriminant);
            double q = -0.5 * (b + (b >= 0.0 ? squareRoot : -squareRoot));
            if (q == 0.0)
            {
                AddRootIfInside(parameters, -b / (2.0 * a));
            }
            else
            {
                AddRootIfInside(parameters, q / a);
                AddRootIfInside(parameters, c / q);
            }
        }

        private static void AddRootIfInside(List<double> parameters, double root)
        {
            if (!NumericValidation.IsFinite(root) || root <= 0.0 || root >= 2.0) return;
            for (int i = 0; i < parameters.Count; i++)
                if (Math.Abs(parameters[i] - root) <= 1e-10) return;
            parameters.Add(root);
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
                methodPen.DashStyle = DashStyle.Dash;
                g.DrawLine(functionPen, r.Left + 5, y + 5, r.Left + 27, y + 5);
                g.DrawString("f(x)", SystemFonts.DefaultFont, textBrush, r.Left + 32, y - 2);
                g.DrawLine(methodPen, r.Left + 85, y + 5, r.Left + 107, y + 5);
                g.DrawString("приближение", SystemFonts.DefaultFont, textBrush, r.Left + 112, y - 2);
                g.DrawLine(boundPen, r.Left + 235, y + 5, r.Left + 257, y + 5);
                g.DrawString("границы", SystemFonts.DefaultFont, textBrush, r.Left + 262, y - 2);
                using (Brush positiveFill = new SolidBrush(Color.FromArgb(150, 222, 125, 72)))
                using (Brush negativeFill = new SolidBrush(Color.FromArgb(150, 65, 112, 190)))
                {
                    g.FillRectangle(positiveFill, r.Left + 342, y, 13, 10);
                    g.DrawString("y > 0", SystemFonts.DefaultFont, textBrush, r.Left + 360, y - 2);
                    g.FillRectangle(negativeFill, r.Left + 420, y, 13, 10);
                    g.DrawString("y < 0", SystemFonts.DefaultFont, textBrush, r.Left + 438, y - 2);
                }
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
