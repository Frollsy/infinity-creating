using System;
using System.Collections.Generic;
using System.Globalization;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>
    /// Runtime error raised by the custom mpf script engine. The type string matches the error
    /// names the original mod reports, because charts and the mod's own docs refer to them.
    /// </summary>
    public sealed class CmpfException : Exception
    {
        public CmpfException(string type, string message, int line) : base(message)
        {
            Type = type ?? "Error";
            Line = line;
        }

        public string Type { get; }

        /// <summary>One-based line number inside the .vsmpf file.</summary>
        public int Line { get; }

        public const string Syntax = "SyntaxError";
        public const string Name = "NameError";
        public const string TypeMismatch = "TypeError";
        public const string ZeroDivision = "ZeroDivisionError";
        public const string Index = "IndexError";
        public const string MaxLoop = "MaxLoopReached";
        public const string Permission = "PermissionError";
        public const string FuncExec = "FuncExecError";
        public const string Value = "ValueError";

        public static CmpfException Syntax_(string message, int line)
            => new CmpfException(Syntax, message, line);

        public static CmpfException Name_(string message, int line)
            => new CmpfException(Name, message, line);

        public static CmpfException TypeError(string message, int line)
            => new CmpfException(TypeMismatch, message, line);

        public static CmpfException ZeroDiv(string message, int line)
            => new CmpfException(ZeroDivision, message, line);

        public static CmpfException IndexError(string message, int line)
            => new CmpfException(Index, message, line);

        public static CmpfException MaxLoopReached(string message, int line)
            => new CmpfException(MaxLoop, message, line);

        public static CmpfException PermissionError(string message, int line)
            => new CmpfException(Permission, message, line);

        public static CmpfException FuncError(string message, int line)
            => new CmpfException(FuncExec, message, line);

        public static CmpfException ValueError(string message, int line)
            => new CmpfException(Value, message, line);

        /// <summary>Formats like the in-game error line: <c>[TypeError] at line 12.</c></summary>
        public string Describe() => "[" + Type + "] at line " + Line + ". " + Message;
    }

    public enum CmpfKind
    {
        Undefined = 0,
        Number = 1,
        String = 2,
        Array = 3,
        Struct = 4,
    }

    /// <summary>Array value. Arrays are references, exactly like the original game's arrays.</summary>
    public sealed class CmpfArray
    {
        public CmpfArray(int capacity = 0)
        {
            Items = new List<CmpfValue>(capacity);
        }

        public readonly List<CmpfValue> Items;

        public int Length => Items.Count;
    }

    /// <summary>Struct value. Fields are ordinal-named and only reachable through struct_* calls.</summary>
    public sealed class CmpfStruct
    {
        public readonly Dictionary<string, CmpfValue> Fields =
            new Dictionary<string, CmpfValue>(StringComparer.Ordinal);
    }

    /// <summary>
    /// One script value. Booleans are numbers (true is 1, false is 0) and <see cref="Undefined"/>
    /// only ever comes out of <c>struct_get</c> for a missing field, so arithmetic on it fails with
    /// TypeError just like the reference implementation.
    /// </summary>
    public readonly struct CmpfValue
    {
        readonly double number;
        readonly string text;

        CmpfValue(CmpfKind kind, double number, string text, CmpfArray array, CmpfStruct strct)
        {
            Kind = kind;
            this.number = number;
            this.text = text;
            Array = array;
            Struct = strct;
        }

        public readonly CmpfKind Kind;
        public readonly CmpfArray Array;
        public readonly CmpfStruct Struct;

        public static CmpfValue Undefined => default;

        public static CmpfValue FromNumber(double value)
            => new CmpfValue(CmpfKind.Number, value, null, null, null);

        public static CmpfValue FromBool(bool value)
            => FromNumber(value ? 1.0 : 0.0);

        public static CmpfValue FromString(string value)
            => new CmpfValue(CmpfKind.String, 0.0, value ?? string.Empty, null, null);

        public static CmpfValue FromArray(CmpfArray value)
            => value == null ? Undefined : new CmpfValue(CmpfKind.Array, 0.0, null, value, null);

        public static CmpfValue FromStruct(CmpfStruct value)
            => value == null ? Undefined : new CmpfValue(CmpfKind.Struct, 0.0, null, null, value);

        public bool IsNumber => Kind == CmpfKind.Number;

        public double AsNumber(int line)
            => Kind == CmpfKind.Number
                ? number
                : throw CmpfException.TypeError(
                    "expected a number, got " + KindName(), line);

        public string AsString(int line)
            => Kind == CmpfKind.String
                ? text
                : throw CmpfException.TypeError(
                    "expected a string, got " + KindName(), line);

        public CmpfArray AsArray(int line)
            => Kind == CmpfKind.Array
                ? Array
                : throw CmpfException.TypeError(
                    "expected an array, got " + KindName(), line);

        public CmpfStruct AsStruct(int line)
            => Kind == CmpfKind.Struct
                ? Struct
                : throw CmpfException.TypeError(
                    "expected a struct, got " + KindName(), line);

        /// <summary>Condition truthiness: greater than zero is true, everything else is false.</summary>
        public bool Truthy(int line) => AsNumber(line) > 0.0;

        /// <summary>String form used by <c>to_str</c> and <c>write_log</c>.</summary>
        public string Display()
        {
            switch (Kind)
            {
                case CmpfKind.Number:
                    if (number == Math.Truncate(number) && Math.Abs(number) < 1e15)
                        return ((long)number).ToString(CultureInfo.InvariantCulture);
                    return number.ToString("0.##########", CultureInfo.InvariantCulture);
                case CmpfKind.String:
                    return text;
                case CmpfKind.Array:
                    return "[array]";
                case CmpfKind.Struct:
                    return "[struct]";
                default:
                    return "undefined";
            }
        }

        public string KindName()
        {
            switch (Kind)
            {
                case CmpfKind.Number: return "number";
                case CmpfKind.String: return "string";
                case CmpfKind.Array: return "array";
                case CmpfKind.Struct: return "struct";
                default: return "undefined";
            }
        }

        // ---------------------------------------------------------------- operators

        public static CmpfValue Add(CmpfValue a, CmpfValue b, int line)
            => FromNumber(a.AsNumber(line) + b.AsNumber(line));

        public static CmpfValue Subtract(CmpfValue a, CmpfValue b, int line)
            => FromNumber(a.AsNumber(line) - b.AsNumber(line));

        public static CmpfValue Multiply(CmpfValue a, CmpfValue b, int line)
            => FromNumber(a.AsNumber(line) * b.AsNumber(line));

        public static CmpfValue Divide(CmpfValue a, CmpfValue b, int line)
        {
            double divisor = b.AsNumber(line);
            if (divisor == 0.0) throw CmpfException.ZeroDiv("division by zero", line);
            return FromNumber(a.AsNumber(line) / divisor);
        }

        public static CmpfValue IntegerDivide(CmpfValue a, CmpfValue b, int line)
        {
            double divisor = b.AsNumber(line);
            if (divisor == 0.0) throw CmpfException.ZeroDiv("integer division by zero", line);
            return FromNumber(Math.Truncate(a.AsNumber(line) / divisor));
        }

        public static CmpfValue Modulo(CmpfValue a, CmpfValue b, int line)
        {
            double divisor = b.AsNumber(line);
            if (divisor == 0.0) throw CmpfException.ZeroDiv("modulo by zero", line);
            return FromNumber(a.AsNumber(line) % divisor);
        }

        public static CmpfValue Negate(CmpfValue a, int line) => FromNumber(-a.AsNumber(line));

        public static CmpfValue Not(CmpfValue a, int line) => FromBool(!a.Truthy(line));

        /// <summary>Equality is only defined inside one kind; mixing kinds is a TypeError.</summary>
        public static bool AreEqual(CmpfValue a, CmpfValue b, int line)
        {
            if (a.Kind != b.Kind)
                throw CmpfException.TypeError(
                    "cannot compare " + a.KindName() + " with " + b.KindName(), line);
            switch (a.Kind)
            {
                case CmpfKind.Number: return a.number == b.number;
                case CmpfKind.String: return string.Equals(a.text, b.text, StringComparison.Ordinal);
                case CmpfKind.Array: return ReferenceEquals(a.Array, b.Array);
                case CmpfKind.Struct: return ReferenceEquals(a.Struct, b.Struct);
                default: return true;
            }
        }

        public static bool Less(CmpfValue a, CmpfValue b, int line)
        {
            RequireOrderable(a, b, line);
            return a.Kind == CmpfKind.String
                ? string.CompareOrdinal(a.text, b.text) < 0
                : a.number < b.number;
        }

        public static bool LessOrEqual(CmpfValue a, CmpfValue b, int line)
        {
            RequireOrderable(a, b, line);
            return a.Kind == CmpfKind.String
                ? string.CompareOrdinal(a.text, b.text) <= 0
                : a.number <= b.number;
        }

        public static bool Greater(CmpfValue a, CmpfValue b, int line)
        {
            RequireOrderable(a, b, line);
            return a.Kind == CmpfKind.String
                ? string.CompareOrdinal(a.text, b.text) > 0
                : a.number > b.number;
        }

        public static bool GreaterOrEqual(CmpfValue a, CmpfValue b, int line)
        {
            RequireOrderable(a, b, line);
            return a.Kind == CmpfKind.String
                ? string.CompareOrdinal(a.text, b.text) >= 0
                : a.number >= b.number;
        }

        static void RequireOrderable(CmpfValue a, CmpfValue b, int line)
        {
            if (a.Kind != b.Kind)
                throw CmpfException.TypeError(
                    "cannot compare " + a.KindName() + " with " + b.KindName(), line);
            if (a.Kind != CmpfKind.Number && a.Kind != CmpfKind.String)
                throw CmpfException.TypeError("cannot order " + a.KindName(), line);
        }
    }
}
