using System;

namespace DefiniteIntegralCalculator
{
    internal static class SelfTests
    {
        public static int Run()
        {
            int passed = 0;
            int failed = 0;

            Test("Интеграл x^2 на [0; 3]", delegate
            {
                Check("x^2", 0, 3, 0.000001, IntegrationMethod.MidpointRectangles, 9.0, 0.000001);
                Check("x^2", 0, 3, 0.000001, IntegrationMethod.Trapezoids, 9.0, 0.000001);
                Check("x^2", 0, 3, 0.000001, IntegrationMethod.Simpson, 9.0, 0.000001);
            }, ref passed, ref failed);

            Test("Интеграл sin(x) на [0; pi]", delegate
            {
                Check("sin(x)", 0, Math.PI, 0.000001, IntegrationMethod.MidpointRectangles, 2.0, 0.000001);
                Check("sin(x)", 0, Math.PI, 0.000001, IntegrationMethod.Trapezoids, 2.0, 0.000001);
                Check("sin(x)", 0, Math.PI, 0.000001, IntegrationMethod.Simpson, 2.0, 0.000001);
            }, ref passed, ref failed);

            Test("Отрицательное направление интегрирования", delegate
            {
                Check("x^2", 3, 0, 0.000001, IntegrationMethod.Simpson, -9.0, 0.000001);
            }, ref passed, ref failed);

            Test("Нулевой интервал", delegate
            {
                CompiledFunction f = Compile("exp(x)");
                IntegrationResult result = IntegralCalculator.Calculate(f, 2, 2, 1e-8, IntegrationMethod.Trapezoids);
                Require(result.Value == 0.0 && result.Subdivisions == 0,
                    "Интеграл на интервале нулевой длины должен быть равен нулю.");
            }, ref passed, ref failed);

            Test("Полиномиальный интеграл четвёртой степени", delegate
            {
                // Integral of x^4 from -1 to 1 is 2/5.
                Check("x^4", -1, 1, 0.000001, IntegrationMethod.Simpson, 0.4, 0.000001);
            }, ref passed, ref failed);

            Test("Десятичная запятая в формуле", delegate
            {
                Check("1,5*x", 0, 2, 0.000001, IntegrationMethod.Simpson, 3.0, 0.000001);
            }, ref passed, ref failed);

            Test("Ошибка области определения функции", delegate
            {
                bool thrown = false;
                try
                {
                    IntegralCalculator.Calculate(Compile("ln(x)"), -1, 2, 0.0001,
                        IntegrationMethod.Trapezoids);
                }
                catch (IntegrationException) { thrown = true; }
                Require(thrown, "Ожидалась ошибка для ln(x) при отрицательном x.");
            }, ref passed, ref failed);

            Test("Некорректная формула", delegate
            {
                bool thrown = false;
                try { Compile("sin("); }
                catch (ExpressionException) { thrown = true; }
                Require(thrown, "Парсер должен отклонить незакрытую скобку.");
            }, ref passed, ref failed);

            Test("Проверка порядка Симпсона", delegate
            {
                Require(IntegralCalculator.GetOrder(IntegrationMethod.Simpson) == 4,
                    "Для метода Симпсона должен использоваться порядок 4.");
                IntegrationResult result = IntegralCalculator.Calculate(Compile("x^3"), -2, 3,
                    1e-8, IntegrationMethod.Simpson);
                Require(result.Subdivisions >= 4 && result.Subdivisions % 2 == 0,
                    "Метод Симпсона должен использовать чётное число разбиений.");
            }, ref passed, ref failed);

            Test("Оценка погрешности не превышает ε", delegate
            {
                double epsilon = 1e-5;
                IntegrationResult result = IntegralCalculator.Calculate(Compile("exp(x)"), -1, 1,
                    epsilon, IntegrationMethod.MidpointRectangles);
                Require(result.EstimatedError <= epsilon,
                    "Оценка погрешности выше запрошенной точности.");
                Require(result.History.Count > 1, "История подбора N должна содержать несколько шагов.");
                Require(result.History[result.History.Count - 1].IsOptimal,
                    "Последний шаг должен быть помечен как оптимальный.");
            }, ref passed, ref failed);

            Test("Предел точности double", delegate
            {
                bool thrown = false;
                try
                {
                    IntegralCalculator.Calculate(Compile("x^2"), 0, 1, 1e-300,
                        IntegrationMethod.Simpson);
                }
                catch (IntegrationException) { thrown = true; }
                Require(thrown, "Сверхмалая точность должна завершаться контролируемой ошибкой.");
            }, ref passed, ref failed);

            Test("График разрыва tan(x)", delegate
            {
                GraphData graph = GraphSampler.Sample(Compile("tan(x)"), -2, 10, 1600);
                int breaks = 0;
                for (int i = 1; i < graph.ConnectFromPrevious.Length; i++)
                    if (!graph.ConnectFromPrevious[i] && graph.Valid[i - 1] && graph.Valid[i]) breaks++;
                Require(breaks >= 3, "График должен разрываться около вертикальных асимптот.");
            }, ref passed, ref failed);

            Console.WriteLine("ИТОГО: пройдено " + passed + ", ошибок " + failed + ".");
            return failed == 0 ? 0 : 1;
        }

        private static void Check(string formula, double a, double b, double epsilon,
            IntegrationMethod method, double expected, double allowedDifference)
        {
            IntegrationResult result = IntegralCalculator.Calculate(Compile(formula), a, b, epsilon, method);
            Require(Math.Abs(result.Value - expected) <= allowedDifference,
                "Неверный результат для " + formula + ": " + result.Value + ", ожидалось " + expected + ".");
            Require(result.EstimatedError <= epsilon,
                "Оценка погрешности превышает запрошенную точность для " + formula + ".");
        }

        private static CompiledFunction Compile(string formula)
        {
            return new FunctionParser().Compile(formula);
        }

        private static void Test(string name, Action action, ref int passed, ref int failed)
        {
            try
            {
                action();
                passed++;
                Console.WriteLine("[OK] " + name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("[ОШИБКА] " + name + ": " + ex.Message);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
