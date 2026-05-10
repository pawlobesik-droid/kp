using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace LinearSystemsApp;

public sealed class MainForm : Form
{
    private readonly NumericUpDown sizeInput = new();
    private readonly DataGridView matrixGrid = new();
    private readonly ComboBox methodBox = new();
    private readonly TextBox resultBox = new();
    private readonly TextBox stepsBox = new();
    private readonly Label statsLabel = new();
    private readonly EquationPlotPanel plotPanel = new();
    private readonly Button saveButton = new();

    private SystemInput? lastInput;
    private SolveReport? lastReport;

    public MainForm()
    {
        Text = "Розв'язання СЛАР точними методами";
        MinimumSize = new Size(1080, 720);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(245, 247, 250);

        BuildLayout();
        RebuildGrid(3);
        FillDemoSystem();
    }

    private void BuildLayout()
    {
        var header = new Label
        {
            Text = "СЛАР: метод Гауса, обертання та Гауса-Холецького",
            Dock = DockStyle.Top,
            Height = 54,
            Padding = new Padding(18, 14, 18, 8),
            Font = new Font(Font.FontFamily, 15F, FontStyle.Bold),
            ForeColor = Color.FromArgb(28, 38, 52)
        };

        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(16),
            BackColor = BackColor
        };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));

        main.Controls.Add(CreateInputPanel(), 0, 0);
        main.Controls.Add(CreateOutputPanel(), 1, 0);

        Controls.Add(main);
        Controls.Add(header);
    }

    private Control CreateInputPanel()
    {
        var panel = CreateSectionPanel();
        panel.RowCount = 4;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

        var title = new Label
        {
            Text = "Вхідні дані",
            Dock = DockStyle.Fill,
            Font = new Font(Font.FontFamily, 12F, FontStyle.Bold),
            ForeColor = Color.FromArgb(28, 38, 52),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var settings = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };

        sizeInput.Minimum = 2;
        sizeInput.Maximum = 10;
        sizeInput.Value = 3;
        sizeInput.Width = 64;
        sizeInput.ValueChanged += (_, _) => RebuildGrid((int)sizeInput.Value);

        methodBox.DropDownStyle = ComboBoxStyle.DropDownList;
        methodBox.Width = 250;
        methodBox.Items.AddRange(new object[]
        {
            "Метод Гауса з одиничною діагоналлю",
            "Метод обертання",
            "Метод Гауса-Холецького"
        });
        methodBox.SelectedIndex = 0;

        settings.Controls.Add(new Label { Text = "Розмірність:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
        settings.Controls.Add(sizeInput);
        settings.Controls.Add(new Label { Text = "Метод:", AutoSize = true, Padding = new Padding(18, 6, 4, 0) });
        settings.Controls.Add(methodBox);

        matrixGrid.Dock = DockStyle.Fill;
        matrixGrid.AllowUserToAddRows = false;
        matrixGrid.AllowUserToDeleteRows = false;
        matrixGrid.AllowUserToResizeRows = false;
        matrixGrid.RowHeadersWidth = 62;
        matrixGrid.BackgroundColor = Color.White;
        matrixGrid.BorderStyle = BorderStyle.None;
        matrixGrid.GridColor = Color.FromArgb(219, 224, 232);
        matrixGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        matrixGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        matrixGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        var solveButton = CreateButton("Розв'язати", Color.FromArgb(32, 105, 201), Color.White);
        solveButton.Click += (_, _) => SolveCurrentSystem();

        var demoButton = CreateButton("Приклад", Color.FromArgb(236, 240, 245), Color.FromArgb(28, 38, 52));
        demoButton.Click += (_, _) => FillDemoSystem();

        var clearButton = CreateButton("Очистити", Color.FromArgb(236, 240, 245), Color.FromArgb(28, 38, 52));
        clearButton.Click += (_, _) => ClearGrid();

        actions.Controls.Add(solveButton);
        actions.Controls.Add(demoButton);
        actions.Controls.Add(clearButton);

        panel.Controls.Add(title, 0, 0);
        panel.Controls.Add(settings, 0, 1);
        panel.Controls.Add(matrixGrid, 0, 2);
        panel.Controls.Add(actions, 0, 3);
        return panel;
    }

    private Control CreateOutputPanel()
    {
        var panel = CreateSectionPanel();
        panel.RowCount = 4;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 152));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var title = new Label
        {
            Text = "Результат і перевірка",
            Dock = DockStyle.Fill,
            Font = new Font(Font.FontFamily, 12F, FontStyle.Bold),
            ForeColor = Color.FromArgb(28, 38, 52),
            TextAlign = ContentAlignment.MiddleLeft
        };

        resultBox.Dock = DockStyle.Fill;
        resultBox.Multiline = true;
        resultBox.ReadOnly = true;
        resultBox.ScrollBars = ScrollBars.Vertical;
        resultBox.BackColor = Color.White;
        resultBox.BorderStyle = BorderStyle.FixedSingle;
        resultBox.Font = new Font("Consolas", 10F);

        var outputActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };

        saveButton.Text = "Зберегти у файл";
        saveButton.Enabled = false;
        saveButton.Width = 150;
        saveButton.Height = 31;
        saveButton.FlatStyle = FlatStyle.Flat;
        saveButton.FlatAppearance.BorderColor = Color.FromArgb(198, 205, 216);
        saveButton.Click += (_, _) => SaveResult();

        statsLabel.AutoSize = true;
        statsLabel.Padding = new Padding(18, 7, 0, 0);
        statsLabel.ForeColor = Color.FromArgb(73, 82, 94);

        outputActions.Controls.Add(saveButton);
        outputActions.Controls.Add(statsLabel);

        stepsBox.Dock = DockStyle.Fill;
        stepsBox.Multiline = true;
        stepsBox.ReadOnly = true;
        stepsBox.ScrollBars = ScrollBars.Vertical;
        stepsBox.BackColor = Color.White;
        stepsBox.BorderStyle = BorderStyle.FixedSingle;
        stepsBox.Font = new Font("Consolas", 9.5F);

        plotPanel.Dock = DockStyle.Fill;

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 8, 0, 0)
        };

        var stepsTab = new TabPage("Проміжні матриці");
        stepsTab.Controls.Add(stepsBox);

        var graphTab = new TabPage("Графік 2x2");
        graphTab.Controls.Add(plotPanel);

        tabs.TabPages.Add(stepsTab);
        tabs.TabPages.Add(graphTab);

        panel.Controls.Add(title, 0, 0);
        panel.Controls.Add(resultBox, 0, 1);
        panel.Controls.Add(outputActions, 0, 2);
        panel.Controls.Add(tabs, 0, 3);
        return panel;
    }

    private static TableLayoutPanel CreateSectionPanel() => new()
    {
        Dock = DockStyle.Fill,
        ColumnCount = 1,
        Padding = new Padding(16),
        Margin = new Padding(8),
        BackColor = Color.White
    };

    private static Button CreateButton(string text, Color backColor, Color foreColor)
    {
        var button = new Button
        {
            Text = text,
            Width = 112,
            Height = 34,
            BackColor = backColor,
            ForeColor = foreColor,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(8, 0, 0, 0)
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(198, 205, 216);
        return button;
    }

    private void RebuildGrid(int size)
    {
        matrixGrid.Columns.Clear();
        matrixGrid.Rows.Clear();

        for (int i = 0; i < size; i++)
        {
            matrixGrid.Columns.Add($"x{i + 1}", $"x{i + 1}");
        }

        matrixGrid.Columns.Add("b", "b");

        for (int row = 0; row < size; row++)
        {
            int index = matrixGrid.Rows.Add();
            matrixGrid.Rows[index].HeaderCell.Value = $"R{row + 1}";
            for (int col = 0; col <= size; col++)
            {
                matrixGrid.Rows[index].Cells[col].Value = "0";
            }
        }

        ClearResult();
    }

    private void FillDemoSystem()
    {
        int size = (int)sizeInput.Value;
        SolveMethod method = methodBox.SelectedIndex >= 0
            ? (SolveMethod)methodBox.SelectedIndex
            : SolveMethod.UnitDiagonalGauss;

        (double[,] matrix, double[] rightSide) = GenerateDemoSystem(size, method);
        PutSystemIntoGrid(matrix, rightSide);
    }

    private static (double[,] Matrix, double[] RightSide) GenerateDemoSystem(int size, SolveMethod method)
    {
        return method == SolveMethod.Cholesky
            ? GenerateCholeskyDemo(size)
            : GenerateGeneralDemo(size);
    }

    private static (double[,] Matrix, double[] RightSide) GenerateGeneralDemo(int size)
    {
        if (size == 2)
        {
            double[,] matrix2 =
            {
                { 2, 1 },
                { -1, 3 }
            };
            double[] solution = { 2, -1 };
            return (matrix2, Multiply(matrix2, solution));
        }

        double[,] matrix = new double[size, size];
        for (int i = 0; i < size; i++)
        {
            for (int j = 0; j < size; j++)
            {
                matrix[i, j] = i == j
                    ? size + 4 + i
                    : ((i + j) % 2 == 0 ? 1 : -1);
            }
        }

        return (matrix, Multiply(matrix, BuildDemoSolution(size)));
    }

    private static (double[,] Matrix, double[] RightSide) GenerateCholeskyDemo(int size)
    {
        if (size == 2)
        {
            double[,] matrix2 =
            {
                { 5, 2 },
                { 2, 3 }
            };
            double[] solution = { 1, 2 };
            return (matrix2, Multiply(matrix2, solution));
        }

        double[,] matrix = new double[size, size];
        for (int i = 0; i < size; i++)
        {
            matrix[i, i] = size + 4;

            if (i + 1 < size)
            {
                matrix[i, i + 1] = 1;
                matrix[i + 1, i] = 1;
            }
        }

        return (matrix, Multiply(matrix, BuildDemoSolution(size)));
    }

    private static double[] BuildDemoSolution(int size)
    {
        double[] solution = new double[size];
        for (int i = 0; i < size; i++)
        {
            solution[i] = i % 2 == 0 ? i + 1 : -(i + 1);
        }

        return solution;
    }

    private static double[] Multiply(double[,] matrix, double[] vector)
    {
        int size = vector.Length;
        double[] result = new double[size];

        for (int i = 0; i < size; i++)
        {
            double sum = 0;
            for (int j = 0; j < size; j++)
            {
                sum += matrix[i, j] * vector[j];
            }

            result[i] = sum;
        }

        return result;
    }

    private void ClearGrid()
    {
        foreach (DataGridViewRow row in matrixGrid.Rows)
        {
            foreach (DataGridViewCell cell in row.Cells)
            {
                cell.Value = "0";
            }
        }

        ClearResult();
    }

    private void PutSystemIntoGrid(double[,] matrix, double[] rightSide)
    {
        for (int i = 0; i < rightSide.Length; i++)
        {
            for (int j = 0; j < rightSide.Length; j++)
            {
                matrixGrid.Rows[i].Cells[j].Value = matrix[i, j].ToString("0.####", CultureInfo.InvariantCulture);
            }

            matrixGrid.Rows[i].Cells[rightSide.Length].Value = rightSide[i].ToString("0.####", CultureInfo.InvariantCulture);
        }

        ClearResult();
    }

    private void SolveCurrentSystem()
    {
        try
        {
            lastInput = ReadSystem();
            SolveMethod method = (SolveMethod)methodBox.SelectedIndex;
            lastReport = LinearSystemSolver.Solve(lastInput, method);

            resultBox.Text = BuildResultText(lastReport);
            stepsBox.Text = lastReport.Steps;
            statsLabel.Text = $"Операції: {lastReport.OperationCount:N0}    Час: {lastReport.Elapsed.TotalMilliseconds:0.###} мс";
            saveButton.Enabled = true;
            plotPanel.ShowSystem(lastInput.RightSide.Length == 2 ? lastInput : null, lastReport.Solution);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Помилка розв'язання", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private SystemInput ReadSystem()
    {
        int n = (int)sizeInput.Value;
        double[,] matrix = new double[n, n];
        double[] rightSide = new double[n];

        for (int row = 0; row < n; row++)
        {
            for (int col = 0; col < n; col++)
            {
                matrix[row, col] = ReadCell(row, col, $"a[{row + 1},{col + 1}]");
            }

            rightSide[row] = ReadCell(row, n, $"b[{row + 1}]");
        }

        return new SystemInput(matrix, rightSide);
    }

    private double ReadCell(int row, int col, string name)
    {
        string raw = Convert.ToString(matrixGrid.Rows[row].Cells[col].Value, CultureInfo.InvariantCulture) ?? "";
        raw = raw.Trim().Replace(',', '.');

        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
        {
            throw new FormatException($"Некоректне число в клітинці {name}.");
        }

        if (Math.Abs(value) > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(name, "Занадто велике значення. Введіть число в межах від -1 000 000 до 1 000 000.");
        }

        return value;
    }

    private static string BuildResultText(SolveReport report)
    {
        var builder = new StringBuilder();
        builder.AppendLine(report.MethodName);
        builder.AppendLine();

        for (int i = 0; i < report.Solution.Length; i++)
        {
            builder.AppendLine($"x{i + 1} = {report.Solution[i]:0.######}");
        }

        builder.AppendLine();
        builder.AppendLine("Перевірка: r = A*x - b");
        for (int i = 0; i < report.Residual.Length; i++)
        {
            builder.AppendLine($"r{i + 1} = {report.Residual[i]:0.##########}");
        }

        builder.AppendLine($"max |r| = {report.MaxResidual:0.##########}");
        return builder.ToString();
    }

    private void SaveResult()
    {
        if (lastInput is null || lastReport is null)
        {
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Зберегти результат",
            Filter = "Текстовий файл (*.txt)|*.txt",
            FileName = "slar-result.txt"
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllText(dialog.FileName, lastReport.FormatForSaving(lastInput), Encoding.UTF8);
            MessageBox.Show("Результат збережено.", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void ClearResult()
    {
        lastInput = null;
        lastReport = null;
        resultBox.Clear();
        stepsBox.Clear();
        statsLabel.Text = "";
        saveButton.Enabled = false;
        plotPanel.ShowSystem(null, null);
    }
}
