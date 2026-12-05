using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace DefiniteIntegralCalculator
{
    public sealed class MainForm : Form
    {
        private readonly TextBox formulaBox;
        private readonly TextBox aBox;
        private readonly TextBox bBox;
        private readonly TextBox epsilonBox;
        private readonly CheckBox rectanglesCheckBox;
        private readonly CheckBox trapezoidsCheckBox;
        private readonly CheckBox simpsonCheckBox;
        private readonly PlotPanel plotPanel;
        private readonly DataGridView historyGrid;
        private readonly Label resultLabel;
        private readonly ToolStripStatusLabel statusLabel;
        private readonly Timer playbackTimer;
        private readonly List<HistoryRow> historyRows;
        private readonly Random random;

        private ToolStripMenuItem firstItem;
        private ToolStripMenuItem previousItem;
        private ToolStripMenuItem nextItem;
        private ToolStripMenuItem playItem;
        private ToolStripMenuItem pauseItem;

        private CompiledFunction compiledFunction;
        private int currentHistoryIndex;
        private bool updatingGrid;
        private bool calculationReady;

        private sealed class HistoryRow
        {
            public IntegrationMethod Method;
            public IntegrationHistoryEntry Entry;
        }

        public MainForm()
        {
            Text = "Вычисление определённого интеграла";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(920, 680);
            Size = new Size(1280, 900);

            formulaBox = new TextBox();
            aBox = new TextBox();
            bBox = new TextBox();
            epsilonBox = new TextBox();
            rectanglesCheckBox = new CheckBox();
            trapezoidsCheckBox = new CheckBox();
            simpsonCheckBox = new CheckBox();
            plotPanel = new PlotPanel();
            historyGrid = CreateHistoryGrid();
            resultLabel = new Label();
            statusLabel = new ToolStripStatusLabel();
            playbackTimer = new Timer();
            playbackTimer.Interval = 350;
            historyRows = new List<HistoryRow>();
            random = new Random();

            formulaBox.Text = "x^2";
            aBox.Text = "0";
            bBox.Text = "3";
            epsilonBox.Text = "0,0001";
            rectanglesCheckBox.Text = "Метод средних прямоугольников";
            rectanglesCheckBox.Checked = true;
            trapezoidsCheckBox.Text = "Метод трапеций";
            trapezoidsCheckBox.Checked = true;
            simpsonCheckBox.Text = "Метод парабол (Симпсона)";
            simpsonCheckBox.Checked = true;
            rectanglesCheckBox.AutoSize = true;
            trapezoidsCheckBox.AutoSize = true;
            simpsonCheckBox.AutoSize = true;
            rectanglesCheckBox.Margin = new Padding(3, 3, 14, 3);
            trapezoidsCheckBox.Margin = new Padding(3, 3, 14, 3);
            simpsonCheckBox.Margin = new Padding(3, 3, 14, 3);

            MenuStrip menu = BuildMenu();
            Panel inputPanel = BuildInputPanel();
            SplitContainer split = BuildMainSplit();
            StatusStrip statusStrip = new StatusStrip();
            statusStrip.SizingGrip = true;
            statusLabel.Spring = true;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.Text = "Введите функцию, границы и точность. Команды находятся в меню.";
            statusStrip.Items.Add(statusLabel);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Name = "rootLayout";
            root.Dock = DockStyle.Fill;
            root.Margin = Padding.Empty;
            root.Padding = Padding.Empty;
            root.ColumnCount = 1;
            root.RowCount = 4;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 27f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 132f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));

            menu.Dock = DockStyle.Fill;
            inputPanel.Dock = DockStyle.Fill;
            split.Dock = DockStyle.Fill;
            statusStrip.Dock = DockStyle.Fill;
            root.Controls.Add(menu, 0, 0);
            root.Controls.Add(inputPanel, 0, 1);
            root.Controls.Add(split, 0, 2);
            root.Controls.Add(statusStrip, 0, 3);
            Controls.Add(root);
            MainMenuStrip = menu;

            playbackTimer.Tick += PlaybackTimerTick;
            historyGrid.CellClick += HistoryGridCellClick;
            formulaBox.TextChanged += InputChanged;
            aBox.TextChanged += InputChanged;
            bBox.TextChanged += InputChanged;
            epsilonBox.TextChanged += InputChanged;
            rectanglesCheckBox.CheckedChanged += InputChanged;
            trapezoidsCheckBox.CheckedChanged += InputChanged;
            simpsonCheckBox.CheckedChanged += InputChanged;
            UpdateMenuState();
        }

        private MenuStrip BuildMenu()
        {
            MenuStrip menu = new MenuStrip();

            ToolStripMenuItem dataMenu = new ToolStripMenuItem("Данные");
            ToolStripMenuItem randomItem = new ToolStripMenuItem("Сгенерировать случайный пример");
            randomItem.Click += delegate { GenerateRandomExample(); };
            ToolStripMenuItem clearItem = new ToolStripMenuItem("Очистить результаты");
            clearItem.ShortcutKeys = Keys.Control | Keys.L;
            clearItem.Click += delegate { ClearResults(); };
            ToolStripMenuItem exitItem = new ToolStripMenuItem("Выход");
            exitItem.Click += delegate { Close(); };
            dataMenu.DropDownItems.Add(randomItem);
            dataMenu.DropDownItems.Add(new ToolStripSeparator());
            dataMenu.DropDownItems.Add(clearItem);
            dataMenu.DropDownItems.Add(new ToolStripSeparator());
            dataMenu.DropDownItems.Add(exitItem);

            ToolStripMenuItem calculationMenu = new ToolStripMenuItem("Вычисление");
            ToolStripMenuItem calculateItem = new ToolStripMenuItem("Рассчитать");
            calculateItem.ShortcutKeys = Keys.F5;
            calculateItem.Click += delegate { Calculate(); };
            calculationMenu.DropDownItems.Add(calculateItem);

            ToolStripMenuItem viewMenu = new ToolStripMenuItem("Просмотр разбиений");
            firstItem = new ToolStripMenuItem("К первому шагу");
            firstItem.ShortcutKeys = Keys.Alt | Keys.Home;
            firstItem.Click += delegate { GoToFirstStep(); };
            previousItem = new ToolStripMenuItem("Предыдущий шаг");
            previousItem.ShortcutKeys = Keys.Alt | Keys.Left;
            previousItem.Click += delegate { PreviousStep(); };
            nextItem = new ToolStripMenuItem("Следующий шаг");
            nextItem.ShortcutKeys = Keys.Alt | Keys.Right;
            nextItem.Click += delegate { NextStep(); };
            playItem = new ToolStripMenuItem("Автовоспроизведение");
            playItem.ShortcutKeys = Keys.Control | Keys.Space;
            playItem.Click += delegate { StartPlayback(); };
            pauseItem = new ToolStripMenuItem("Пауза");
            pauseItem.ShortcutKeys = Keys.Escape;
            pauseItem.Click += delegate { StopPlayback(); };
            viewMenu.DropDownItems.Add(firstItem);
            viewMenu.DropDownItems.Add(previousItem);
            viewMenu.DropDownItems.Add(nextItem);
            viewMenu.DropDownItems.Add(new ToolStripSeparator());
            viewMenu.DropDownItems.Add(playItem);
            viewMenu.DropDownItems.Add(pauseItem);

            menu.Items.Add(dataMenu);
            menu.Items.Add(calculationMenu);
            menu.Items.Add(viewMenu);
            return menu;
        }

        private Panel BuildInputPanel()
        {
            Panel panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.Padding = new Padding(10, 4, 10, 3);
            panel.BackColor = SystemColors.Control;

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Margin = Padding.Empty;
            layout.Padding = Padding.Empty;
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 59f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            TableLayoutPanel fields = new TableLayoutPanel();
            fields.Dock = DockStyle.Fill;
            fields.Margin = Padding.Empty;
            fields.Padding = Padding.Empty;
            fields.ColumnCount = 4;
            fields.RowCount = 1;
            fields.GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            fields.Controls.Add(CreateInputField("Функция f(x)", formulaBox), 0, 0);
            fields.Controls.Add(CreateInputField("Левая граница a", aBox), 1, 0);
            fields.Controls.Add(CreateInputField("Правая граница b", bBox), 2, 0);
            fields.Controls.Add(CreateInputField("Точность ε", epsilonBox), 3, 0);

            FlowLayoutPanel methods = new FlowLayoutPanel();
            methods.Dock = DockStyle.Fill;
            methods.FlowDirection = FlowDirection.LeftToRight;
            methods.WrapContents = false;
            methods.AutoScroll = true;
            methods.Padding = new Padding(3, 5, 3, 0);
            methods.Controls.Add(rectanglesCheckBox);
            methods.Controls.Add(trapezoidsCheckBox);
            methods.Controls.Add(simpsonCheckBox);

            Label hint = new Label();
            hint.Dock = DockStyle.Fill;
            hint.Margin = new Padding(3, 0, 3, 0);
            hint.TextAlign = ContentAlignment.MiddleLeft;
            hint.ForeColor = Color.FromArgb(95, 101, 108);
            hint.Text = "Можно отметить несколько методов. Для визуализации истории выберите строку в таблице; числа вводятся с точкой или запятой.";

            layout.Controls.Add(fields, 0, 0);
            layout.Controls.Add(methods, 0, 1);
            layout.Controls.Add(hint, 0, 2);
            panel.Controls.Add(layout);
            return panel;
        }

        private static Control CreateInputField(string caption, TextBox textBox)
        {
            TableLayoutPanel field = new TableLayoutPanel();
            field.Dock = DockStyle.Fill;
            field.Margin = new Padding(3, 0, 8, 0);
            field.Padding = Padding.Empty;
            field.ColumnCount = 1;
            field.RowCount = 2;
            field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            field.RowStyles.Add(new RowStyle(SizeType.Absolute, 23f));
            field.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label label = new Label();
            label.Text = caption;
            label.Dock = DockStyle.Fill;
            label.Margin = Padding.Empty;
            label.TextAlign = ContentAlignment.MiddleLeft;

            textBox.Dock = DockStyle.Fill;
            textBox.Margin = new Padding(0, 1, 0, 0);
            textBox.MinimumSize = new Size(0, 26);
            textBox.Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 10f);

            field.Controls.Add(label, 0, 0);
            field.Controls.Add(textBox, 0, 1);
            return field;
        }

        private SplitContainer BuildMainSplit()
        {
            SplitContainer split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.Size = new Size(1200, 650);
            split.Orientation = Orientation.Horizontal;
            split.SplitterWidth = 6;
            split.Panel1MinSize = 230;
            split.Panel2MinSize = 190;
            split.SplitterDistance = 380;
            split.Panel1.Controls.Add(plotPanel);
            plotPanel.Dock = DockStyle.Fill;

            TableLayoutPanel lower = new TableLayoutPanel();
            lower.Dock = DockStyle.Fill;
            lower.RowCount = 2;
            lower.ColumnCount = 1;
            lower.RowStyles.Add(new RowStyle(SizeType.Absolute, 52f));
            lower.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            resultLabel.Dock = DockStyle.Fill;
            resultLabel.Padding = new Padding(9, 5, 9, 4);
            resultLabel.TextAlign = ContentAlignment.MiddleLeft;
            resultLabel.BackColor = Color.FromArgb(246, 248, 250);
            resultLabel.ForeColor = Color.FromArgb(50, 58, 65);
            resultLabel.Text = "После расчёта здесь появятся значения интеграла и найденное число разбиений.";

            historyGrid.Dock = DockStyle.Fill;
            lower.Controls.Add(resultLabel, 0, 0);
            lower.Controls.Add(historyGrid, 0, 1);
            split.Panel2.Controls.Add(lower);
            return split;
        }

        private static DataGridView CreateHistoryGrid()
        {
            DataGridView grid = new DataGridView();
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.ReadOnly = true;
            grid.MultiSelect = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.Columns.Add("method", "Метод");
            grid.Columns.Add("iteration", "Шаг");
            grid.Columns.Add("n", "Число разбиений N");
            grid.Columns.Add("value", "Приближение Iₙ");
            grid.Columns.Add("error", "Оценка погрешности");
            grid.Columns.Add("state", "Статус");
            grid.Columns[0].FillWeight = 145;
            grid.Columns[1].FillWeight = 45;
            grid.Columns[2].FillWeight = 85;
            grid.Columns[3].FillWeight = 105;
            grid.Columns[4].FillWeight = 115;
            grid.Columns[5].FillWeight = 70;
            return grid;
        }

        private void Calculate()
        {
            StopPlayback();
            ClearOutputState();
            try
            {
                double a = ParseDouble(aBox.Text, "a");
                double b = ParseDouble(bBox.Text, "b");
                double tolerance = ParseDouble(epsilonBox.Text, "ε");
                if (tolerance <= 0.0)
                    throw new ArgumentException("Точность ε должна быть больше нуля.");
                if (!NumericValidation.IsFinite(b - a))
                    throw new ArgumentException("Разность границ слишком велика для вычислений double.");

                List<IntegrationMethod> selectedMethods = new List<IntegrationMethod>();
                if (rectanglesCheckBox.Checked) selectedMethods.Add(IntegrationMethod.MidpointRectangles);
                if (trapezoidsCheckBox.Checked) selectedMethods.Add(IntegrationMethod.Trapezoids);
                if (simpsonCheckBox.Checked) selectedMethods.Add(IntegrationMethod.Simpson);
                if (selectedMethods.Count == 0)
                    throw new ArgumentException("Отметьте хотя бы один метод интегрирования.");

                compiledFunction = new FunctionParser().Compile(formulaBox.Text);
                plotPanel.SetFunctionOnly(compiledFunction, formulaBox.Text, a, b);

                List<IntegrationResult> successfulResults = new List<IntegrationResult>();
                List<string> errors = new List<string>();
                for (int i = 0; i < selectedMethods.Count; i++)
                {
                    IntegrationMethod method = selectedMethods[i];
                    try
                    {
                        IntegrationResult result = IntegralCalculator.Calculate(
                            compiledFunction, a, b, tolerance, method);
                        successfulResults.Add(result);
                        AppendHistory(result);
                    }
                    catch (IntegrationException ex)
                    {
                        errors.Add(IntegralCalculator.GetMethodName(method) + ": " + ex.Message);
                    }
                    catch (ArithmeticException ex)
                    {
                        errors.Add(IntegralCalculator.GetMethodName(method) + ": " + ex.Message);
                    }
                }

                if (successfulResults.Count == 0)
                {
                    calculationReady = false;
                    resultLabel.ForeColor = Color.DarkRed;
                    resultLabel.Text = "Не удалось вычислить интеграл ни одним из выбранных методов.";
                    statusLabel.Text = JoinErrors(errors);
                    MessageBox.Show(this, JoinErrors(errors), "Ошибка вычисления",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    UpdateMenuState();
                    return;
                }

                ShowResults(successfulResults, errors);
                calculationReady = historyRows.Count > 0;
                if (calculationReady)
                {
                    currentHistoryIndex = historyRows.Count - 1;
                    RenderCurrentHistoryEntry();
                }

                statusLabel.Text = errors.Count == 0
                    ? "Расчёт завершён. Щёлкните по строкам истории, чтобы просмотреть разбиения."
                    : "Часть методов завершилась с ошибкой. Успешные результаты сохранены; подробности показаны отдельно.";
                if (errors.Count > 0)
                    MessageBox.Show(this, JoinErrors(errors), "Не все методы завершились успешно",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                UpdateMenuState();
            }
            catch (ArgumentException ex)
            {
                ShowInputError(ex.Message);
            }
            catch (ExpressionException ex)
            {
                ShowInputError(ex.Message);
            }
        }

        private void AppendHistory(IntegrationResult result)
        {
            IList<IntegrationHistoryEntry> history = result.History;
            for (int i = 0; i < history.Count; i++)
            {
                IntegrationHistoryEntry entry = history[i];
                HistoryRow row = new HistoryRow();
                row.Method = result.Method;
                row.Entry = entry;
                historyRows.Add(row);

                string error = entry.HasErrorEstimate ? Format(entry.EstimatedError) : "—";
                string state = entry.IsOptimal ? "Оптимум" : (entry.HasErrorEstimate ? "Проверка" : "Старт");
                int gridIndex = historyGrid.Rows.Add(
                    IntegralCalculator.GetMethodName(result.Method),
                    (i + 1).ToString(CultureInfo.CurrentCulture),
                    entry.Subdivisions.ToString(CultureInfo.CurrentCulture),
                    Format(entry.Value), error, state);
                if (entry.IsOptimal)
                    historyGrid.Rows[gridIndex].DefaultCellStyle.Font = new Font(historyGrid.Font, FontStyle.Bold);
            }
        }

        private void ShowResults(IList<IntegrationResult> results, IList<string> errors)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("Результаты: ");
            for (int i = 0; i < results.Count; i++)
            {
                IntegrationResult result = results[i];
                if (i > 0) builder.Append("   |   ");
                builder.Append(IntegralCalculator.GetMethodName(result.Method));
                builder.Append(": I ≈ ");
                builder.Append(Format(result.Value));
                builder.Append("; N = ");
                builder.Append(result.Subdivisions.ToString(CultureInfo.CurrentCulture));
                builder.Append("; ошибка ≈ ");
                builder.Append(Format(result.EstimatedError));
            }
            if (errors.Count > 0)
            {
                builder.Append("   |   Ошибок: ");
                builder.Append(errors.Count.ToString(CultureInfo.CurrentCulture));
            }
            resultLabel.ForeColor = errors.Count == 0 ? Color.FromArgb(35, 91, 62) : Color.DarkRed;
            resultLabel.Text = builder.ToString();
        }

        private static string JoinErrors(IList<string> errors)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < errors.Count; i++)
            {
                if (i > 0) builder.AppendLine();
                builder.Append("• ");
                builder.Append(errors[i]);
            }
            return builder.ToString();
        }

        private static double ParseDouble(string text, string fieldName)
        {
            string normalized = (text ?? String.Empty).Trim().Replace(',', '.');
            double value;
            if (!double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                !NumericValidation.IsFinite(value))
                throw new ArgumentException("Поле «" + fieldName + "» должно содержать конечное вещественное число.");
            return value;
        }

        private void ShowInputError(string message)
        {
            statusLabel.Text = message;
            resultLabel.ForeColor = Color.DarkRed;
            resultLabel.Text = "Проверьте входные данные: " + message;
            MessageBox.Show(this, message, "Некорректные данные",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            UpdateMenuState();
        }

        private void RenderCurrentHistoryEntry()
        {
            if (!calculationReady || currentHistoryIndex < 0 || currentHistoryIndex >= historyRows.Count)
                return;

            HistoryRow row = historyRows[currentHistoryIndex];
            double a = ParseDouble(aBox.Text, "a");
            double b = ParseDouble(bBox.Text, "b");
            plotPanel.SetVisualization(compiledFunction, formulaBox.Text, a, b,
                row.Method, row.Entry);

            updatingGrid = true;
            if (currentHistoryIndex < historyGrid.Rows.Count)
            {
                historyGrid.ClearSelection();
                historyGrid.Rows[currentHistoryIndex].Selected = true;
                historyGrid.CurrentCell = historyGrid.Rows[currentHistoryIndex].Cells[0];
                try
                {
                    historyGrid.FirstDisplayedScrollingRowIndex = Math.Max(0,
                        Math.Min(currentHistoryIndex, Math.Max(0, historyGrid.Rows.Count - 1)));
                }
                catch (InvalidOperationException) { }
            }
            updatingGrid = false;

            statusLabel.Text = "История: " + IntegralCalculator.GetMethodName(row.Method) +
                ", N = " + row.Entry.Subdivisions.ToString(CultureInfo.CurrentCulture) +
                (row.Entry.IsOptimal ? " — оптимальное разбиение." : " — промежуточное разбиение.");
            UpdateMenuState();
        }

        private void HistoryGridCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (updatingGrid || e.RowIndex < 0 || e.RowIndex >= historyRows.Count || !calculationReady)
                return;
            StopPlayback();
            currentHistoryIndex = e.RowIndex;
            RenderCurrentHistoryEntry();
        }

        private void NextStep()
        {
            if (!calculationReady || currentHistoryIndex >= historyRows.Count - 1)
            {
                StopPlayback();
                return;
            }
            currentHistoryIndex++;
            RenderCurrentHistoryEntry();
        }

        private void PreviousStep()
        {
            if (!calculationReady || currentHistoryIndex <= 0) return;
            currentHistoryIndex--;
            RenderCurrentHistoryEntry();
        }

        private void GoToFirstStep()
        {
            if (!calculationReady || historyRows.Count == 0) return;
            StopPlayback();
            currentHistoryIndex = 0;
            RenderCurrentHistoryEntry();
        }

        private void StartPlayback()
        {
            if (!calculationReady || currentHistoryIndex >= historyRows.Count - 1) return;
            playbackTimer.Start();
            statusLabel.Text = "Автовоспроизведение истории разбиений...";
            UpdateMenuState();
        }

        private void StopPlayback()
        {
            playbackTimer.Stop();
            UpdateMenuState();
        }

        private void PlaybackTimerTick(object sender, EventArgs e)
        {
            if (currentHistoryIndex >= historyRows.Count - 1)
            {
                StopPlayback();
                return;
            }
            NextStep();
            if (currentHistoryIndex >= historyRows.Count - 1)
                StopPlayback();
        }

        private void InputChanged(object sender, EventArgs e)
        {
            if (historyRows.Count == 0 && compiledFunction == null && !calculationReady) return;
            StopPlayback();
            ClearOutputState();
            resultLabel.ForeColor = Color.FromArgb(50, 58, 65);
            resultLabel.Text = "Параметры изменены. Выполните расчёт заново.";
            statusLabel.Text = "Ожидание новых параметров.";
        }

        private void ClearOutputState()
        {
            calculationReady = false;
            compiledFunction = null;
            currentHistoryIndex = 0;
            historyRows.Clear();
            historyGrid.Rows.Clear();
            plotPanel.ClearPlot();
            UpdateMenuState();
        }

        private void ClearResults()
        {
            StopPlayback();
            ClearOutputState();
            resultLabel.ForeColor = Color.FromArgb(50, 58, 65);
            resultLabel.Text = "Результаты очищены. Введённые параметры сохранены.";
            statusLabel.Text = "Готово к новому расчёту.";
        }

        private void GenerateRandomExample()
        {
            string[] formulas = new string[]
            {
                "x^2",
                "sin(x)",
                "x^3 - 2*x",
                "exp(x)",
                "cos(x) + x/3",
                "2*x^2 - 3*x + 1",
                "sqrt(x + 4)",
                "ln(x + 5)"
            };
            int selected = random.Next(formulas.Length);
            formulaBox.Text = formulas[selected];

            if (selected == 6)
            {
                aBox.Text = "-3";
                bBox.Text = "4";
            }
            else if (selected == 7)
            {
                aBox.Text = "-4";
                bBox.Text = "3";
            }
            else
            {
                int left = random.Next(-4, 1);
                int right = random.Next(2, 7);
                aBox.Text = left.ToString(CultureInfo.InvariantCulture);
                bBox.Text = right.ToString(CultureInfo.InvariantCulture);
            }

            epsilonBox.Text = random.Next(2) == 0 ? "0,0001" : "0,00001";
            statusLabel.Text = "Сгенерирован пример. При необходимости измените параметры и нажмите F5.";
        }

        private void UpdateMenuState()
        {
            bool ready = calculationReady && historyRows.Count > 0;
            if (firstItem == null) return;
            firstItem.Enabled = ready && currentHistoryIndex > 0;
            previousItem.Enabled = ready && currentHistoryIndex > 0;
            nextItem.Enabled = ready && currentHistoryIndex < historyRows.Count - 1;
            playItem.Enabled = ready && currentHistoryIndex < historyRows.Count - 1 && !playbackTimer.Enabled;
            pauseItem.Enabled = playbackTimer.Enabled;
        }

        private static string Format(double value)
        {
            return value.ToString("G10", CultureInfo.CurrentCulture);
        }
    }
}
