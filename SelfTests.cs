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

            Test("Постоянная функция 5 на [0; 5], ручное N = 10", delegate
            {
                IntegrationMethod[] methods = new IntegrationMethod[]
                {
                    IntegrationMethod.MidpointRectangles,
                    IntegrationMethod.Trapezoids,
                    IntegrationMethod.Simpson
                };
                for (int i = 0; i < methods.Length; i++)
                {
                    IntegrationResult result = IntegralCalculator.CalculateFixed(
                        Compile("5"), 0, 5, 10, methods[i]);
                    Require(Math.Abs(result.Value - 25.0) <= 1e-12,
                        "Для f(x)=5 на [0;5] интеграл должен быть равен 25.");
                    Require(result.Subdivisions == 10,
                        "В ручном режиме должно использоваться ровно N=10.");
                    Require(result.EstimatedError == 0.0,
                        "Постоянная функция должна интегрироваться точно всеми тремя методами.");
                }
            }, ref passed, ref failed);

            Test("Линейная функция точно интегрируется прямоугольниками и трапециями", delegate
            {
                Check("2*x + 3", -2, 5, 1e-10,
                    IntegrationMethod.MidpointRectangles, 42.0, 1e-10);
                Check("2*x + 3", -2, 5, 1e-10,
                    IntegrationMethod.Trapezoids, 42.0, 1e-10);
            }, ref passed, ref failed);

            Test("Нечётная функция на симметричном интервале", delegate
            {
                Check("x", -1, 1, 1e-10,
                    IntegrationMethod.MidpointRectangles, 0.0, 1e-10);
                Check("x", -1, 1, 1e-10,
                    IntegrationMethod.Trapezoids, 0.0, 1e-10);
                Check("x", -1, 1, 1e-10,
                    IntegrationMethod.Simpson, 0.0, 1e-10);
            }, ref passed, ref failed);

            Test("Отрицательное направление интегрирования", delegate
            {
                Check("x^2", 3, 0, 0.000001, IntegrationMethod.MidpointRectangles, -9.0, 0.000001);
                Check("x^2", 3, 0, 0.000001, IntegrationMethod.Trapezoids, -9.0, 0.000001);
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

            Test("Симпсон точно интегрирует линейную функцию", delegate
            {
                IntegrationResult result = IntegralCalculator.Calculate(Compile("2*x + 3"),
                    -2, 5, 1e-8, IntegrationMethod.Simpson);
                Require(Math.Abs(result.Value - 42.0) <= 1e-12,
                    "Неверное значение интеграла линейной функции.");
                Require(result.EstimatedError == 0.0,
                    "Для линейной функции оценка погрешности Симпсона должна быть нулевой с учётом округления.");
            }, ref passed, ref failed);

            Test("Симпсон точно интегрирует кубический многочлен", delegate
            {
                // Integral of 2*x^3 - 3*x^2 + 5*x - 7 over [-2, 3] is -25.
                Check("2*x^3 - 3*x^2 + 5*x - 7", -2, 3, 1e-10,
                    IntegrationMethod.Simpson, -25.0, 1e-10);
            }, ref passed, ref failed);

            Test("Ручное число разбиений", delegate
            {
                IntegrationResult result = IntegralCalculator.CalculateFixed(Compile("2*x + 3"),
                    -2, 5, 20, IntegrationMethod.Simpson);
                Require(result.Subdivisions == 20 && result.IsManual,
                    "Ручной режим должен использовать заданное число разбиений.");
                Require(Math.Abs(result.Value - 42.0) <= 1e-12,
                    "Неверный результат в ручном режиме.");
                Require(result.EstimatedError == 0.0,
                    "Для прямой оценка погрешности должна быть нулевой.");
            }, ref passed, ref failed);

            Test("Оценка Рунге при ручном N для Симпсона", delegate
            {
                IntegrationResult result = IntegralCalculator.CalculateFixed(Compile("x^4"),
                    -1, 1, 100, IntegrationMethod.Simpson);
                double actualError = Math.Abs(result.Value - 0.4);
                Require(result.EstimatedError > 0.0,
                    "Для x^4 оценка погрешности должна быть положительной.");
                Require(Math.Abs(result.EstimatedError - actualError) < 1e-10,
                    "Оценка Рунге должна соответствовать ошибке уточнённого результата.");
            }, ref passed, ref failed);

            Test("Оценка Рунге при ручном N = 6 для Симпсона", delegate
            {
                IntegrationResult result = IntegralCalculator.CalculateFixed(Compile("x^4"),
                    -1, 1, 6, IntegrationMethod.Simpson);
                double actualError = Math.Abs(result.Value - 0.4);
                Require(Math.Abs(result.EstimatedError - actualError) < 1e-12,
                    "При N=6 отношение шагов 3; обобщённая формула Рунге должна учитывать это отношение.");
            }, ref passed, ref failed);

            Test("Ручной Симпсон отклоняет нечётное число разбиений", delegate
            {
                bool thrown = false;
                try
                {
                    IntegralCalculator.CalculateFixed(Compile("x^2"), 0, 1, 5,
                        IntegrationMethod.Simpson);
                }
                catch (IntegrationException) { thrown = true; }
                Require(thrown, "Для ручного метода Симпсона должно требоваться чётное N.");
            }, ref passed, ref failed);

            Test("Оценка погрешности не превышает ε", delegate
            {
                double epsilon = 1e-5;
                IntegrationResult result = IntegralCalculator.Calculate(Compile("exp(x)"), -1, 1,
                    epsilon, IntegrationMethod.MidpointRectangles);
                Require(result.EstimatedError <= epsilon,
                    "Оценка погрешности выше запрошенной точности.");
                Require(result.History.Count > 1, "История подбора N должна содержать несколько шагов.");
                Require(result.History[result.History.Count - 1].MeetsTolerance,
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
