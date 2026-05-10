using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;

namespace LinearSystemsApp;

public enum SolveMethod
{
    UnitDiagonalGauss,
    GivensRotation,
    Cholesky
}

public sealed record SystemInput(double[,] Matrix, double[] RightSide);

public sealed record SolveReport(
    string MethodName,
    double[] Solution,
    double[] Residual,
    double MaxResidual,
    long OperationCount,
    TimeSpan Elapsed,
    string Steps)
{
    public string FormatForSaving(SystemInput input)
    {
        var text = new StringBuilder();
        text.AppendLine("Розв'язання системи лінійних алгебраїчних рівнянь");
        text.AppendLine($"Метод: {MethodName}");
        text.AppendLine($"Розмірність: {input.RightSide.Length} x {input.RightSide.Length}");
        text.AppendLine();
        text.AppendLine("Матриця A та вектор b:");

        for (int i = 0; i < input.RightSide.Length; i++)
        {
            for (int j = 0; j < input.RightSide.Length; j++)
            {
                text.Append($"{input.Matrix[i, j],12:0.####}");
            }

            text.AppendLine($" | {input.RightSide[i]:0.####}");
        }

        text.AppendLine();
        text.AppendLine("Розв'язок:");

        for (int i = 0; i < Solution.Length; i++)
        {
            text.AppendLine($"x{i + 1} = {Solution[i]:0.######}");
        }

        text.AppendLine();
        text.AppendLine("Вектор нев'язки r = A*x - b:");
        for (int i = 0; i < Residual.Length; i++)
        {
            text.AppendLine($"r{i + 1} = {Residual[i]:0.##########}");
        }

        text.AppendLine($"Максимальна нев'язка: {MaxResidual:0.##########}");
        text.AppendLine();
        text.AppendLine($"Кількість базових арифметичних операцій: {OperationCount}");
        text.AppendLine($"Час обчислення: {Elapsed.TotalMilliseconds:0.###} мс");
        text.AppendLine();
        text.AppendLine("Хід розв'язання:");
        text.AppendLine(Steps);
        return text.ToString();
    }
}

public static class LinearSystemSolver
{
    private const double Eps = 1e-10;

    public static SolveReport Solve(SystemInput input, SolveMethod method)
    {
        ValidateInput(input);

        var watch = Stopwatch.StartNew();
        SolveReport report = method switch
        {
            SolveMethod.UnitDiagonalGauss => SolveByUnitDiagonalGauss(input),
            SolveMethod.GivensRotation => SolveByGivens(input),
            SolveMethod.Cholesky => SolveByCholesky(input),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

        watch.Stop();
        double[] residual = CalculateResidual(input, report.Solution);
        double maxResidual = residual.Length == 0 ? 0 : residual.Max(value => Math.Abs(value));
        return report with { Residual = residual, MaxResidual = maxResidual, Elapsed = watch.Elapsed };
    }

    public static string MethodTitle(SolveMethod method) => method switch
    {
        SolveMethod.UnitDiagonalGauss => "Метод Гауса з одиничною діагоналлю",
        SolveMethod.GivensRotation => "Метод обертання",
        SolveMethod.Cholesky => "Метод Гауса-Холецького",
        _ => "Невідомий метод"
    };

    private static SolveReport SolveByUnitDiagonalGauss(SystemInput input)
    {
        int n = input.RightSide.Length;
        double[,] a = Copy(input.Matrix);
        double[] b = input.RightSide.ToArray();
        long operations = 0;
        var steps = new StringBuilder();
        steps.AppendLine("Прямий хід: обираємо опорний елемент, нормуємо рядок і занулюємо інші коефіцієнти у стовпці.");
        AppendAugmentedMatrix(steps, "Початкова розширена матриця [A|b]:", a, b);

        for (int pivot = 0; pivot < n; pivot++)
        {
            int bestRow = pivot;
            for (int row = pivot + 1; row < n; row++)
            {
                if (Math.Abs(a[row, pivot]) > Math.Abs(a[bestRow, pivot]))
                {
                    bestRow = row;
                }
            }

            if (Math.Abs(a[bestRow, pivot]) < Eps)
            {
                throw new InvalidOperationException("Система не має єдиного розв'язку: знайдено нульовий опорний елемент.");
            }

            if (bestRow != pivot)
            {
                SwapRows(a, b, bestRow, pivot);
                steps.AppendLine($"Крок {pivot + 1}: поміняно місцями рядки {pivot + 1} і {bestRow + 1}.");
                AppendAugmentedMatrix(steps, "Після перестановки рядків:", a, b);
            }

            double divisor = a[pivot, pivot];
            for (int col = pivot; col < n; col++)
            {
                a[pivot, col] /= divisor;
                operations++;
            }

            b[pivot] /= divisor;
            operations++;
            steps.AppendLine($"Крок {pivot + 1}: рядок {pivot + 1} поділено на {Format(divisor)}, на діагоналі отримано 1.");

            for (int row = 0; row < n; row++)
            {
                if (row == pivot)
                {
                    continue;
                }

                double factor = a[row, pivot];
                if (Math.Abs(factor) < Eps)
                {
                    continue;
                }

                for (int col = pivot; col < n; col++)
                {
                    a[row, col] -= factor * a[pivot, col];
                    operations += 2;
                }

                b[row] -= factor * b[pivot];
                operations += 2;
            }

            AppendAugmentedMatrix(steps, $"Матриця після кроку {pivot + 1}:", a, b);
        }

        steps.AppendLine("Матрицю зведено до одиничної, тому вектор справа є розв'язком.");
        return new SolveReport(MethodTitle(SolveMethod.UnitDiagonalGauss), b, Array.Empty<double>(), 0, operations, TimeSpan.Zero, steps.ToString());
    }

    private static SolveReport SolveByGivens(SystemInput input)
    {
        int n = input.RightSide.Length;
        double[,] r = Copy(input.Matrix);
        double[] y = input.RightSide.ToArray();
        long operations = 0;
        var steps = new StringBuilder();
        steps.AppendLine("Послідовно застосовуємо обертання Гівенса, щоб занулити елементи під головною діагоналлю.");
        AppendAugmentedMatrix(steps, "Початкова розширена матриця [A|b]:", r, y);

        for (int col = 0; col < n - 1; col++)
        {
            for (int row = col + 1; row < n; row++)
            {
                double top = r[col, col];
                double bottom = r[row, col];
                double length = Math.Sqrt(top * top + bottom * bottom);
                operations += 3;

                if (length < Eps)
                {
                    continue;
                }

                double c = top / length;
                double s = bottom / length;
                operations += 2;

                for (int k = col; k < n; k++)
                {
                    double upper = c * r[col, k] + s * r[row, k];
                    double lower = -s * r[col, k] + c * r[row, k];
                    r[col, k] = upper;
                    r[row, k] = lower;
                    operations += 6;
                }

                double newTop = c * y[col] + s * y[row];
                double newBottom = -s * y[col] + c * y[row];
                y[col] = newTop;
                y[row] = newBottom;
                operations += 6;
                steps.AppendLine($"Занулено елемент a[{row + 1},{col + 1}] обертанням c={Format(c)}, s={Format(s)}.");
                AppendAugmentedMatrix(steps, $"Матриця після обертання для a[{row + 1},{col + 1}]:", r, y);
            }
        }

        double[] x = BackSubstitution(r, y, ref operations);
        steps.AppendLine("Після обертань отримано верхню трикутну систему, виконано зворотний хід.");
        return new SolveReport(MethodTitle(SolveMethod.GivensRotation), x, Array.Empty<double>(), 0, operations, TimeSpan.Zero, steps.ToString());
    }

    private static SolveReport SolveByCholesky(SystemInput input)
    {
        int n = input.RightSide.Length;
        EnsureSymmetric(input.Matrix);

        double[,] l = new double[n, n];
        long operations = 0;
        var steps = new StringBuilder();
        steps.AppendLine("Будуємо розклад A = L * L^T. Метод застосовний для симетричних додатно визначених матриць.");
        AppendMatrix(steps, "Початкова матриця A:", input.Matrix);

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j <= i; j++)
            {
                double sum = 0;
                for (int k = 0; k < j; k++)
                {
                    sum += l[i, k] * l[j, k];
                    operations += 2;
                }

                if (i == j)
                {
                    double value = input.Matrix[i, i] - sum;
                    operations++;
                    if (value <= Eps)
                    {
                        throw new InvalidOperationException("Матриця не є додатно визначеною, тому метод Гауса-Холецького застосувати не можна.");
                    }

                    l[i, j] = Math.Sqrt(value);
                    operations++;
                }
                else
                {
                    l[i, j] = (input.Matrix[i, j] - sum) / l[j, j];
                    operations += 2;
                }
            }

            steps.AppendLine($"Обчислено {i + 1}-й рядок нижньої трикутної матриці L.");
            AppendMatrix(steps, $"Поточна матриця L після рядка {i + 1}:", l);
        }

        double[] y = ForwardSubstitution(l, input.RightSide, ref operations);
        AppendVector(steps, "Вектор y з рівняння L*y=b:", y);
        double[] x = BackSubstitution(Transpose(l), y, ref operations);
        AppendVector(steps, "Вектор x з рівняння L^T*x=y:", x);
        steps.AppendLine("Розв'язано дві трикутні системи: L*y=b та L^T*x=y.");
        return new SolveReport(MethodTitle(SolveMethod.Cholesky), x, Array.Empty<double>(), 0, operations, TimeSpan.Zero, steps.ToString());
    }

    private static double[] ForwardSubstitution(double[,] lower, double[] b, ref long operations)
    {
        int n = b.Length;
        double[] y = new double[n];

        for (int i = 0; i < n; i++)
        {
            double sum = 0;
            for (int j = 0; j < i; j++)
            {
                sum += lower[i, j] * y[j];
                operations += 2;
            }

            if (Math.Abs(lower[i, i]) < Eps)
            {
                throw new InvalidOperationException("Неможливо виконати прямий хід: нуль на діагоналі.");
            }

            y[i] = (b[i] - sum) / lower[i, i];
            operations += 2;
        }

        return y;
    }

    private static double[] BackSubstitution(double[,] upper, double[] b, ref long operations)
    {
        int n = b.Length;
        double[] x = new double[n];

        for (int i = n - 1; i >= 0; i--)
        {
            double sum = 0;
            for (int j = i + 1; j < n; j++)
            {
                sum += upper[i, j] * x[j];
                operations += 2;
            }

            if (Math.Abs(upper[i, i]) < Eps)
            {
                throw new InvalidOperationException("Система не має єдиного розв'язку: нуль на діагоналі трикутної матриці.");
            }

            x[i] = (b[i] - sum) / upper[i, i];
            operations += 2;
        }

        return x;
    }

    private static void ValidateInput(SystemInput input)
    {
        int n = input.RightSide.Length;
        if (n < 2 || n > 10)
        {
            throw new ArgumentException("Розмірність системи має бути від 2 до 10.");
        }

        if (input.Matrix.GetLength(0) != n || input.Matrix.GetLength(1) != n)
        {
            throw new ArgumentException("Матриця коефіцієнтів має бути квадратною.");
        }
    }

    private static void EnsureSymmetric(double[,] matrix)
    {
        int n = matrix.GetLength(0);
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                if (Math.Abs(matrix[i, j] - matrix[j, i]) > 1e-8)
                {
                    throw new InvalidOperationException("Для методу Гауса-Холецького матриця має бути симетричною.");
                }
            }
        }
    }

    private static double[,] Copy(double[,] source)
    {
        int rows = source.GetLength(0);
        int cols = source.GetLength(1);
        double[,] copy = new double[rows, cols];
        Array.Copy(source, copy, source.Length);
        return copy;
    }

    private static double[,] Transpose(double[,] source)
    {
        int n = source.GetLength(0);
        double[,] result = new double[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                result[i, j] = source[j, i];
            }
        }

        return result;
    }

    private static void SwapRows(double[,] matrix, double[] rightSide, int first, int second)
    {
        int n = rightSide.Length;
        for (int col = 0; col < n; col++)
        {
            (matrix[first, col], matrix[second, col]) = (matrix[second, col], matrix[first, col]);
        }

        (rightSide[first], rightSide[second]) = (rightSide[second], rightSide[first]);
    }

    private static double[] CalculateResidual(SystemInput input, double[] solution)
    {
        int n = input.RightSide.Length;
        double[] residual = new double[n];

        for (int i = 0; i < n; i++)
        {
            double sum = 0;
            for (int j = 0; j < n; j++)
            {
                sum += input.Matrix[i, j] * solution[j];
            }

            residual[i] = sum - input.RightSide[i];
        }

        return residual;
    }

    private static void AppendAugmentedMatrix(StringBuilder text, string title, double[,] matrix, double[] rightSide)
    {
        text.AppendLine();
        text.AppendLine(title);
        int n = rightSide.Length;

        for (int i = 0; i < n; i++)
        {
            text.Append("  [");
            for (int j = 0; j < n; j++)
            {
                text.Append($"{FormatWide(matrix[i, j])}");
            }

            text.Append($" | {FormatWide(rightSide[i]).TrimStart()}]");
            text.AppendLine();
        }

        text.AppendLine();
    }

    private static void AppendMatrix(StringBuilder text, string title, double[,] matrix)
    {
        text.AppendLine();
        text.AppendLine(title);
        int rows = matrix.GetLength(0);
        int cols = matrix.GetLength(1);

        for (int i = 0; i < rows; i++)
        {
            text.Append("  [");
            for (int j = 0; j < cols; j++)
            {
                text.Append($"{FormatWide(matrix[i, j])}");
            }

            text.AppendLine(" ]");
        }

        text.AppendLine();
    }

    private static void AppendVector(StringBuilder text, string title, double[] vector)
    {
        text.AppendLine();
        text.AppendLine(title);
        for (int i = 0; i < vector.Length; i++)
        {
            text.AppendLine($"  {i + 1}: {Format(vector[i])}");
        }

        text.AppendLine();
    }

    private static string Format(double value)
    {
        double cleanValue = Math.Abs(value) < Eps ? 0 : value;
        return cleanValue.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static string FormatWide(double value)
    {
        double cleanValue = Math.Abs(value) < Eps ? 0 : value;
        return string.Format(CultureInfo.InvariantCulture, "{0,12:0.####}", cleanValue);
    }
}
