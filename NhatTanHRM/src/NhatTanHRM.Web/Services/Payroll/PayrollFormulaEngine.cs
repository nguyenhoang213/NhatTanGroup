using System.Globalization;

namespace NhatTanHRM.Services.Payroll;

public sealed class PayrollFormulaException(string message) : Exception(message);

/// <summary>Closed decimal expression language. No runtime code evaluation or external access.</summary>
public sealed class PayrollFormulaEngine
{
    public const int MaxLength = 2048;
    public const int MaxNodes = 256;
    public const int MaxDepth = 32;
    public const decimal MaxValue = 1_000_000_000_000_000_000m;
    public static readonly IReadOnlySet<string> Functions = new HashSet<string>(
        ["IF", "AND", "OR", "NOT", "MIN", "MAX", "ROUND", "ROUNDUP", "ROUNDDOWN", "ABS", "SUM", "LOOKUP"], StringComparer.Ordinal);

    public CompiledPayrollFormula Compile(string formula)
    {
        if (string.IsNullOrWhiteSpace(formula) || formula.Length > MaxLength)
            throw new PayrollFormulaException($"Công thức phải có từ 1 đến {MaxLength} ký tự.");
        var parser = new Parser(formula);
        var root = parser.Parse();
        return new(root, parser.Variables.ToHashSet(StringComparer.Ordinal));
    }

    internal static decimal Checked(decimal value) => Math.Abs(value) <= MaxValue ? value
        : throw new PayrollFormulaException("Giá trị tính toán vượt giới hạn.");

    internal abstract record Node
    {
        public abstract decimal Eval(IReadOnlyDictionary<string, decimal> values, CancellationToken ct);
    }
    private sealed record Number(decimal Value) : Node
    {
        public override decimal Eval(IReadOnlyDictionary<string, decimal> values, CancellationToken ct) => Checked(Value);
    }
    private sealed record Variable(string Name) : Node
    {
        public override decimal Eval(IReadOnlyDictionary<string, decimal> values, CancellationToken ct) =>
            values.TryGetValue(Name, out var value) ? Checked(value) : throw new PayrollFormulaException($"Thiếu dữ liệu biến {Name}.");
    }
    private sealed record Unary(string Op, Node Child) : Node
    {
        public override decimal Eval(IReadOnlyDictionary<string, decimal> values, CancellationToken ct) =>
            Checked(Op == "-" ? -Child.Eval(values, ct) : Child.Eval(values, ct));
    }
    private sealed record Binary(string Op, Node Left, Node Right) : Node
    {
        public override decimal Eval(IReadOnlyDictionary<string, decimal> values, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var a = Left.Eval(values, ct); var b = Right.Eval(values, ct);
            return Checked(Op switch
            {
                "+" => a + b, "-" => a - b, "*" => a * b,
                "/" => b == 0 ? throw new PayrollFormulaException("Không được chia cho 0.") : a / b,
                "=" or "==" => a == b ? 1m : 0m, "!=" or "<>" => a != b ? 1m : 0m,
                ">" => a > b ? 1m : 0m, "<" => a < b ? 1m : 0m,
                ">=" => a >= b ? 1m : 0m, "<=" => a <= b ? 1m : 0m,
                _ => throw new PayrollFormulaException("Phép toán không được hỗ trợ.")
            });
        }
    }
    private sealed record Call(string Name, Node[] Args) : Node
    {
        public override decimal Eval(IReadOnlyDictionary<string, decimal> values, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            decimal At(int index) => Args[index].Eval(values, ct);
            // Conditional branches are lazy: unused missing inputs and divisions are not evaluated.
            if (Name == "IF") return At(0) != 0 ? At(1) : At(2);
            if (Name == "AND") return Args.All(a => a.Eval(values, ct) != 0) ? 1m : 0m;
            if (Name == "OR") return Args.Any(a => a.Eval(values, ct) != 0) ? 1m : 0m;
            if (Name == "NOT") return At(0) == 0 ? 1m : 0m;
            if (Name == "LOOKUP")
            {
                // LOOKUP(value, threshold1, result1, ..., default): ordered lower-bound tiers.
                var input = At(0); var result = At(Args.Length - 1); decimal? previous = null;
                for (var i = 1; i < Args.Length - 1; i += 2)
                {
                    var threshold = At(i);
                    if (previous.HasValue && threshold <= previous) throw new PayrollFormulaException("Bậc LOOKUP phải tăng dần và không trùng.");
                    if (input >= threshold) result = At(i + 1);
                    previous = threshold;
                }
                return Checked(result);
            }
            var numbers = Args.Select(a => a.Eval(values, ct)).ToArray();
            if (Name is "ROUND" or "ROUNDUP" or "ROUNDDOWN")
            {
                var digits = numbers.Length == 1 ? 0m : numbers[1];
                if (digits != decimal.Truncate(digits) || digits < 0 || digits > 12)
                    throw new PayrollFormulaException("Số chữ số làm tròn phải là số nguyên từ 0 đến 12.");
                var places = (int)digits; var scale = 1m;
                for (var i = 0; i < places; i++) scale *= 10m;
                var scaled = numbers[0] * scale;
                return Checked(Name switch
                {
                    "ROUND" => decimal.Round(numbers[0], places, MidpointRounding.AwayFromZero),
                    "ROUNDUP" => (scaled >= 0 ? decimal.Ceiling(scaled) : decimal.Floor(scaled)) / scale,
                    _ => decimal.Truncate(scaled) / scale
                });
            }
            return Checked(Name switch
            {
                "MIN" => numbers.Min(), "MAX" => numbers.Max(), "SUM" => numbers.Sum(),
                "ABS" => Math.Abs(numbers[0]), _ => throw new PayrollFormulaException("Hàm không được hỗ trợ.")
            });
        }
    }

    private sealed class Parser(string text)
    {
        private int position, nodes;
        public HashSet<string> Variables { get; } = new(StringComparer.Ordinal);
        private string token = "";
        private void Next()
        {
            while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
            if (position == text.Length) { token = ""; return; }
            var start = position++; var c = text[start];
            if (char.IsAsciiLetter(c) || c == '_')
                while (position < text.Length && (char.IsAsciiLetterOrDigit(text[position]) || text[position] == '_')) position++;
            else if (char.IsAsciiDigit(c) || c == '.')
                while (position < text.Length && (char.IsAsciiDigit(text[position]) || text[position] == '.')) position++;
            else if ("+-*/(),=<>!".Contains(c))
            {
                if (position < text.Length && (("=<>!".Contains(c) && text[position] == '=') || (c == '<' && text[position] == '>'))) position++;
            }
            else throw Error("Ký tự không hợp lệ");
            token = text[start..position];
        }
        private PayrollFormulaException Error(string message) => new($"{message} tại vị trí {position}.");
        private T Add<T>(T node) where T : Node
        {
            if (++nodes > MaxNodes) throw Error("Công thức quá phức tạp");
            return node;
        }
        public Node Parse()
        {
            Next(); var node = Expression(0, 0);
            if (token != "") throw Error("Cú pháp không hợp lệ");
            return node;
        }
        private static int Precedence(string op) => op switch
        { "=" or "==" or "!=" or "<>" or ">" or "<" or ">=" or "<=" => 1, "+" or "-" => 2, "*" or "/" => 3, _ => -1 };
        private Node Expression(int minimum, int depth)
        {
            if (depth > MaxDepth) throw Error("Công thức lồng quá sâu");
            Node left;
            if (token is "+" or "-") { var op = token; Next(); left = Add(new Unary(op, Expression(4, depth + 1))); }
            else if (token == "(") { Next(); left = Expression(0, depth + 1); Expect(")"); }
            else if (token.Length > 0 && (char.IsAsciiDigit(token[0]) || token[0] == '.'))
            {
                if (!decimal.TryParse(token, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)) throw Error("Số thập phân không hợp lệ");
                left = Add(new Number(Checked(value))); Next();
            }
            else if (token.Length > 0 && (char.IsAsciiLetter(token[0]) || token[0] == '_'))
            {
                var name = token; Next();
                if (token != "(") { Variables.Add(name); left = Add(new Variable(name)); }
                else
                {
                    if (!Functions.Contains(name)) throw Error($"Hàm {name} không được hỗ trợ");
                    Next(); var args = new List<Node>();
                    if (token != ")")
                    {
                        while (true) { args.Add(Expression(0, depth + 1)); if (token != ",") break; Next(); }
                    }
                    Expect(")");
                    var valid = name switch
                    {
                        "IF" => args.Count == 3, "NOT" or "ABS" => args.Count == 1,
                        "ROUND" or "ROUNDUP" or "ROUNDDOWN" => args.Count is 1 or 2,
                        "LOOKUP" => args.Count >= 4 && args.Count % 2 == 0, _ => args.Count >= 1
                    };
                    if (!valid) throw Error($"Số đối số của {name} không hợp lệ");
                    left = Add(new Call(name, args.ToArray()));
                }
            }
            else throw Error("Thiếu biểu thức");
            while (Precedence(token) >= minimum)
            {
                var op = token; var priority = Precedence(op); Next();
                left = Add(new Binary(op, left, Expression(priority + 1, depth + 1)));
            }
            return left;
        }
        private void Expect(string expected) { if (token != expected) throw Error($"Cần ký tự {expected}"); Next(); }
    }
}

public sealed class CompiledPayrollFormula
{
    private readonly PayrollFormulaEngine.Node root;
    public IReadOnlySet<string> Variables { get; }
    internal CompiledPayrollFormula(PayrollFormulaEngine.Node root, IReadOnlySet<string> variables)
    { this.root = root; Variables = variables; }
    public decimal Evaluate(IReadOnlyDictionary<string, decimal> values, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        try { return root.Eval(values, ct); }
        catch (OverflowException) { throw new PayrollFormulaException("Giá trị tính toán vượt giới hạn decimal."); }
    }
}
