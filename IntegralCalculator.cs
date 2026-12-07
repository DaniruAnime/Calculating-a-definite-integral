using System;
using System.Collections.Generic;
using System.Globalization;

namespace DefiniteIntegralCalculator
{
    public enum IntegrationMethod
    {
        MidpointRectangles,
        Trapezoids,
        Simpson
    }

    public sealed class IntegrationHistoryEntry
    {
        public IntegrationMethod Method { get; internal set; }
        public int Subdivisions { get; internal set; }
        public double Value { get; internal set; }
        public double EstimatedError { get; internal set; }
        public bool HasErrorEstimate { get; internal set; }
        // IsFinal marks the result row for this run. MeetsTolerance is reserved for
        // the automatically selected N that satisfies the Runge criterion.
        public bool IsFinal { get; internal set; }
        public bool MeetsTolerance { get; internal set; }
    }

    public sealed class IntegrationResult
    {
        private readonly List<IntegrationHistoryEntry> history;

        public IntegrationMethod Method { get; private set; }
        public double Value { get; private set; }
        public double EstimatedError { get; private set; }
        public int Subdivisions { get; private set; }
        public bool IsManual { get; private set; }
        public IList<IntegrationHistoryEntry> History { get { return history.AsReadOnly(); } }

        internal IntegrationResult(IntegrationMethod method, double value,
            double estimatedError, int subdivisions, List<IntegrationHistoryEntry> entries,
            bool isManual)
        {
            Method = method;
            Value = value;
            EstimatedError = estimatedError;
            Subdivisions = subdivisions;
            IsManual = isManual;
            history = entries;
        }
    }

    public sealed class IntegrationException : Exception
    {
        public IntegrationException(string message) : base(message) { }
        public IntegrationException(string message, Exception innerException) : base(message, innerException) { }
    }

    /// <summary>
    /// Composite numerical integration. The midpoint rectangle and trapezoidal
    /// rules use second-order Richardson estimates; Simpson's rule uses fourth order.
    /// The number of subintervals is doubled until the estimated absolute error
    /// does not exceed the requested tolerance.
    /// </summary>
    public static class IntegralCalculator
    {
        public const int MaximumSubdivisions = 1048576;
        private const double MachineEpsilon = 2.2204460492503131e-16;

        public static IntegrationResult Calculate(CompiledFunction function, double a,
            double b, double tolerance, IntegrationMethod method)
        {
            if (function == null) throw new ArgumentNullException("function");
            ValidateMethod(method);
            if (!NumericValidation.IsFinite(a) || !NumericValidation.IsFinite(b))
                throw new IntegrationException("Границы интегрирования должны быть конечными числами.");
            if (!NumericValidation.IsFinite(tolerance) || tolerance <= 0.0)
                throw new IntegrationException("Точность должна быть конечным числом больше нуля.");
            if (!NumericValidation.IsFinite(b - a))
                throw new IntegrationException("Разность границ слишком велика для вычислений double.");

            List<IntegrationHistoryEntry> history = new List<IntegrationHistoryEntry>();
            if (a == b)
            {
                history.Add(new IntegrationHistoryEntry
                {
                    Method = method,
                    Subdivisions = 0,
                    Value = 0.0,
                    EstimatedError = 0.0,
                    HasErrorEstimate = true,
                    IsFinal = true,
                    MeetsTolerance = false
                });
                return new IntegrationResult(method, 0.0, 0.0, 0, history, false);
            }


            int subdivisions = method == IntegrationMethod.Simpson ? 2 : 1;
            double previous = EvaluateComposite(function, a, b, subdivisions, method);
            history.Add(new IntegrationHistoryEntry
            {
                Method = method,
                Subdivisions = subdivisions,
                Value = previous,
                HasErrorEstimate = false,
                MeetsTolerance = false
            });

            while (subdivisions <= MaximumSubdivisions / 2)
            {
                int nextSubdivisions = subdivisions * 2;
                double current = EvaluateComposite(function, a, b, nextSubdivisions, method);
                double estimatedError = EstimateError(previous, current,
                    subdivisions, nextSubdivisions, method);
                if (!NumericValidation.IsFinite(estimatedError))
                    throw new IntegrationException("Не удалось оценить погрешность: переполнение чисел.");

                IntegrationHistoryEntry entry = new IntegrationHistoryEntry();
                entry.Method = method;
                entry.Subdivisions = nextSubdivisions;
                entry.Value = current;
                entry.EstimatedError = estimatedError;
                entry.HasErrorEstimate = true;
                history.Add(entry);

                double roundoffLimit = GetRoundoffLimit(current);
                if (tolerance < roundoffLimit)
                    throw new IntegrationException("Заданная точность меньше предела надёжной точности double (примерно " +
                        roundoffLimit.ToString("G6", CultureInfo.CurrentCulture) + "). Увеличьте ε.");

                if (estimatedError <= tolerance)
                {
                    entry.IsFinal = true;
                    entry.MeetsTolerance = true;
                    return new IntegrationResult(method, current, estimatedError,
                        nextSubdivisions, history, false);
                }

                if (nextSubdivisions >= MaximumSubdivisions)
                    break;

                subdivisions = nextSubdivisions;
                previous = current;
            }

            throw new IntegrationException("Не удалось достичь точности ε = " +
                tolerance.ToString("G6", CultureInfo.CurrentCulture) +
                " до предельного числа разбиений " + MaximumSubdivisions.ToString(CultureInfo.CurrentCulture) +
                ". Последняя оценка погрешности: " +
                history[history.Count - 1].EstimatedError.ToString("G6", CultureInfo.CurrentCulture) + ".");
        }

        /// <summary>
        /// Calculates the integral using exactly the requested number of subdivisions.
        /// The error estimate is obtained by comparing this result with a coarser grid.
        /// For Simpson's rule, both grids must have an even number of subdivisions.
        /// </summary>
        public static IntegrationResult CalculateFixed(CompiledFunction function, double a,
            double b, int subdivisions, IntegrationMethod method)
        {
            if (function == null) throw new ArgumentNullException("function");
            ValidateMethod(method);
            if (!NumericValidation.IsFinite(a) || !NumericValidation.IsFinite(b))
                throw new IntegrationException("Границы интегрирования должны быть конечными числами.");
            if (!NumericValidation.IsFinite(b - a))
                throw new IntegrationException("Разность границ слишком велика для вычислений double.");
            if (subdivisions < 1 || subdivisions > MaximumSubdivisions)
                throw new IntegrationException("Количество разбиений N должно быть от 1 до " +
                    MaximumSubdivisions.ToString(CultureInfo.CurrentCulture) + ".");

            List<IntegrationHistoryEntry> history = new List<IntegrationHistoryEntry>();
            if (a == b)
            {
                history.Add(new IntegrationHistoryEntry
                {
                    Method = method,
                    Subdivisions = subdivisions,
                    Value = 0.0,
                    EstimatedError = 0.0,
                    HasErrorEstimate = true,
                    IsFinal = true,
                    MeetsTolerance = false
                });
                return new IntegrationResult(method, 0.0, 0.0, subdivisions, history, true);
            }

            if (method == IntegrationMethod.Simpson && (subdivisions < 4 || subdivisions % 2 != 0))
                throw new IntegrationException("Для ручного расчёта методом Симпсона укажите чётное N не меньше 4. " +
                    "Это нужно, чтобы оценить погрешность сравнением с более грубым разбиением.");
            if (method != IntegrationMethod.Simpson && subdivisions < 2)
                throw new IntegrationException("Для оценки погрешности укажите N не меньше 2.");

            int coarseSubdivisions;
            if (method == IntegrationMethod.Simpson)
            {
                // Simpson's rule needs an even count on both grids.
                coarseSubdivisions = (subdivisions / 2) / 2 * 2;
                if (coarseSubdivisions < 2) coarseSubdivisions = 2;
            }
            else
            {
                coarseSubdivisions = Math.Max(1, subdivisions / 2);
            }

            double coarseValue = EvaluateComposite(function, a, b, coarseSubdivisions, method);
            double fineValue = EvaluateComposite(function, a, b, subdivisions, method);
            double estimatedError = EstimateError(coarseValue, fineValue,
                coarseSubdivisions, subdivisions, method);
            if (!NumericValidation.IsFinite(estimatedError))
                throw new IntegrationException("Не удалось оценить погрешность: переполнение чисел.");

            history.Add(new IntegrationHistoryEntry
            {
                Method = method,
                Subdivisions = coarseSubdivisions,
                Value = coarseValue,
                HasErrorEstimate = false,
                MeetsTolerance = false
            });
            history.Add(new IntegrationHistoryEntry
            {
                Method = method,
                Subdivisions = subdivisions,
                Value = fineValue,
                EstimatedError = estimatedError,
                HasErrorEstimate = true,
                IsFinal = true,
                MeetsTolerance = false
            });

            return new IntegrationResult(method, fineValue, estimatedError,
                subdivisions, history, true);
        }

        private static double EstimateError(double coarseValue, double fineValue,
            int coarseSubdivisions, int fineSubdivisions, IntegrationMethod method)
        {
            double difference = Math.Abs(fineValue - coarseValue);
            double scale = Math.Max(1.0,
                Math.Max(Math.Abs(coarseValue), Math.Abs(fineValue)));
            double roundoffLimit = 64.0 * MachineEpsilon * scale;

            // Some functions are integrated exactly by the selected rule (in particular,
            // Simpson's rule is exact for polynomials up to degree 3). Floating-point
            // arithmetic can still leave a tiny difference between the two approximations.
            // Treat differences at the scale of machine round-off as zero.
            if (difference <= roundoffLimit) return 0.0;

            double refinementRatio = (double)fineSubdivisions / coarseSubdivisions;
            double divisor = Math.Pow(refinementRatio, GetOrder(method)) - 1.0;
            if (!NumericValidation.IsFinite(divisor) || divisor <= 0.0)
                throw new IntegrationException("Некорректное отношение разбиений при оценке погрешности.");
            return difference / divisor;
        }

        private static double EvaluateComposite(CompiledFunction function, double a,
            double b, int n, IntegrationMethod method)
        {
            double h = (b - a) / n;
            if (!NumericValidation.IsFinite(h) || h == 0.0)
                throw new IntegrationException("Шаг разбиения вышел за пределы точности double.");

            double sum = 0.0;
            double compensation = 0.0;
            int i;

            if (method == IntegrationMethod.MidpointRectangles)
            {
                for (i = 0; i < n; i++)
                {
                    double x = a + (i + 0.5) * h;
                    AddCompensated(ref sum, ref compensation, EvaluateAt(function, x));
                }
                return EnsureFinite(sum * h, "метод прямоугольников");
            }

            if (method == IntegrationMethod.Trapezoids)
            {
                AddCompensated(ref sum, ref compensation, EvaluateAt(function, a) * 0.5);
                for (i = 1; i < n; i++)
                    AddCompensated(ref sum, ref compensation, EvaluateAt(function, a + i * h));
                AddCompensated(ref sum, ref compensation, EvaluateAt(function, b) * 0.5);
                return EnsureFinite(sum * h, "метод трапеций");
            }

            // Composite Simpson rule. n is always even.
            AddCompensated(ref sum, ref compensation, EvaluateAt(function, a));
            for (i = 1; i < n; i++)
            {
                double weight = (i % 2 == 0) ? 2.0 : 4.0;
                AddCompensated(ref sum, ref compensation,
                    weight * EvaluateAt(function, a + i * h));
            }
            AddCompensated(ref sum, ref compensation, EvaluateAt(function, b));
            return EnsureFinite(sum * h / 3.0, "метод Симпсона");
        }

        private static double EvaluateAt(CompiledFunction function, double x)
        {
            try
            {
                return function.Evaluate(x);
            }
            catch (ExpressionException ex)
            {
                throw new IntegrationException("Функция не определена при x = " +
                    x.ToString("G10", CultureInfo.CurrentCulture) + ": " + ex.Message, ex);
            }
        }

        private static void AddCompensated(ref double sum, ref double compensation, double value)
        {
            double adjusted = value - compensation;
            double next = sum + adjusted;
            compensation = (next - sum) - adjusted;
            sum = next;
            if (!NumericValidation.IsFinite(sum))
                throw new IntegrationException("Переполнение при суммировании значений функции.");
        }

        private static double EnsureFinite(double value, string methodName)
        {
            if (!NumericValidation.IsFinite(value))
                throw new IntegrationException("Результат " + methodName + " вышел за пределы double.");
            return value;
        }

        public static string GetMethodName(IntegrationMethod method)
        {
            switch (method)
            {
                case IntegrationMethod.MidpointRectangles: return "Средние прямоугольники";
                case IntegrationMethod.Trapezoids: return "Трапеции";
                case IntegrationMethod.Simpson: return "Параболы (Симпсон)";
                default: return "Неизвестный метод";
            }
        }

        public static int GetOrder(IntegrationMethod method)
        {
            switch (method)
            {
                case IntegrationMethod.MidpointRectangles:
                case IntegrationMethod.Trapezoids:
                    return 2;
                case IntegrationMethod.Simpson:
                    return 4;
                default:
                    throw new ArgumentOutOfRangeException("method");
            }
        }

        internal static double GetRoundoffLimit(double value)
        {
            return 64.0 * MachineEpsilon * Math.Max(1.0, Math.Abs(value));
        }

        private static void ValidateMethod(IntegrationMethod method)
        {
            if (method != IntegrationMethod.MidpointRectangles &&
                method != IntegrationMethod.Trapezoids &&
                method != IntegrationMethod.Simpson)
                throw new IntegrationException("Выбран неизвестный метод интегрирования.");
        }
    }

    internal static class NumericValidation
    {
        public static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
