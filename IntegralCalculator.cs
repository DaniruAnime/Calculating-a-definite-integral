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
        public bool IsOptimal { get; internal set; }
    }

    public sealed class IntegrationResult
    {
        private readonly List<IntegrationHistoryEntry> history;

        public IntegrationMethod Method { get; private set; }
        public double Value { get; private set; }
        public double EstimatedError { get; private set; }
        public int Subdivisions { get; private set; }
        public IList<IntegrationHistoryEntry> History { get { return history.AsReadOnly(); } }

        internal IntegrationResult(IntegrationMethod method, double value,
            double estimatedError, int subdivisions, List<IntegrationHistoryEntry> entries)
        {
            Method = method;
            Value = value;
            EstimatedError = estimatedError;
            Subdivisions = subdivisions;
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
                    IsOptimal = true
                });
                return new IntegrationResult(method, 0.0, 0.0, 0, history);
            }


            double divisor = method == IntegrationMethod.Simpson ? 15.0 : 3.0;
            int subdivisions = method == IntegrationMethod.Simpson ? 2 : 1;
            double previous = EvaluateComposite(function, a, b, subdivisions, method);
            history.Add(new IntegrationHistoryEntry
            {
                Method = method,
                Subdivisions = subdivisions,
                Value = previous,
                HasErrorEstimate = false,
                IsOptimal = false
            });

            while (subdivisions <= MaximumSubdivisions / 2)
            {
                int nextSubdivisions = subdivisions * 2;
                double current = EvaluateComposite(function, a, b, nextSubdivisions, method);
                double estimatedError = Math.Abs(current - previous) / divisor;
                if (!NumericValidation.IsFinite(estimatedError))
                    throw new IntegrationException("Не удалось оценить погрешность: переполнение чисел.");

                IntegrationHistoryEntry entry = new IntegrationHistoryEntry();
                entry.Method = method;
                entry.Subdivisions = nextSubdivisions;
                entry.Value = current;
                entry.EstimatedError = estimatedError;
                entry.HasErrorEstimate = true;
                history.Add(entry);

                double roundoffLimit = 64.0 * MachineEpsilon * Math.Max(1.0, Math.Abs(current));
                if (tolerance < roundoffLimit)
                    throw new IntegrationException("Заданная точность меньше предела надёжной точности double (примерно " +
                        roundoffLimit.ToString("G6", CultureInfo.CurrentCulture) + "). Увеличьте ε.");

                if (estimatedError <= tolerance)
                {
                    entry.IsOptimal = true;
                    return new IntegrationResult(method, current, estimatedError,
                        nextSubdivisions, history);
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
            return method == IntegrationMethod.Simpson ? 4 : 2;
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
