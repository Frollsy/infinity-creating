using System;
using System.Collections.Generic;
using System.Globalization;

namespace InfinityCreating.Play.Cmpf
{
    public enum CmpfTokenKind
    {
        Number = 0,
        String = 1,
        Keyword = 2,
        Identifier = 3,
        Operator = 4,
        End = 5,
    }

    public readonly struct CmpfToken
    {
        public CmpfToken(CmpfTokenKind kind, string text, double number, int line)
        {
            Kind = kind;
            Text = text;
            Number = number;
            Line = line;
        }

        public readonly CmpfTokenKind Kind;
        public readonly string Text;
        public readonly double Number;
        public readonly int Line;

        public bool IsOperator(string value)
            => Kind == CmpfTokenKind.Operator && Text == value;

        public bool IsKeyword(string value)
            => Kind == CmpfTokenKind.Keyword && Text == value;

        public override string ToString() => Kind + " '" + Text + "'@" + Line;
    }

    /// <summary>
    /// Tokenizer for .vsmpf scripts. Mirrors mpfTokenize in the reference mod: decimal numbers with
    /// at most one dot (no exponent, no hex), double-quoted strings with the five documented
    /// escapes, eight keywords, twelve two-character operators, fourteen single-character
    /// operators, and <c>//</c> line comments.
    /// </summary>
    public static class CmpfLexer
    {
        public const int ErrorLine = 0;

        static readonly string[] TwoCharOperators =
        {
            "==", "!=", "<=", ">=", "&&", "||", "+=", "-=", "*=", "/=", "%=", "\\=",
        };

        const string OneCharOperators = "+-*/%\\=<>!(){}[],;";

        static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal)
        {
            "var", "if", "else", "while", "for", "break", "continue", "true", "false",
        };

        /// <summary>
        /// Tokenizes <paramref name="text"/>. <paramref name="lineOffset"/> lets the caller report
        /// line numbers relative to the whole file when only one section is tokenized.
        /// </summary>
        public static List<CmpfToken> Tokenize(string text, int lineOffset = 0)
        {
            var tokens = new List<CmpfToken>();
            string source = text ?? string.Empty;
            int index = 0;
            int line = 1 + lineOffset;

            while (index < source.Length)
            {
                char c = source[index];
                if (c == '\n') { line++; index++; continue; }
                if (c == ' ' || c == '\t' || c == '\r') { index++; continue; }

                if (c == '/' && index + 1 < source.Length && source[index + 1] == '/')
                {
                    while (index < source.Length && source[index] != '\n') index++;
                    continue;
                }

                int startLine = line;

                if (IsDigit(c) || (c == '.' && index + 1 < source.Length && IsDigit(source[index + 1])))
                {
                    int cursor = index;
                    bool seenDot = false;
                    while (cursor < source.Length)
                    {
                        char d = source[cursor];
                        if (d == '.' && !seenDot) { seenDot = true; cursor++; continue; }
                        if (IsDigit(d)) { cursor++; continue; }
                        break;
                    }
                    string literal = source.Substring(index, cursor - index);
                    if (!double.TryParse(literal, NumberStyles.Float,
                            CultureInfo.InvariantCulture, out double value))
                        throw CmpfException.Syntax_("invalid number '" + literal + "'", startLine);
                    tokens.Add(new CmpfToken(CmpfTokenKind.Number, literal, value, startLine));
                    index = cursor;
                    continue;
                }

                if (c == '"')
                {
                    int cursor = index + 1;
                    var builder = new System.Text.StringBuilder();
                    bool closed = false;
                    while (cursor < source.Length)
                    {
                        char d = source[cursor];
                        if (d == '\n') break;
                        if (d == '\\')
                        {
                            if (cursor + 1 >= source.Length)
                                throw CmpfException.Syntax_("unterminated escape", startLine);
                            char escape = source[cursor + 1];
                            switch (escape)
                            {
                                case 'n': builder.Append('\n'); break;
                                case 't': builder.Append('\t'); break;
                                case 'r': builder.Append('\r'); break;
                                case '"': builder.Append('"'); break;
                                case '\\': builder.Append('\\'); break;
                                default: builder.Append(escape); break;
                            }
                            cursor += 2;
                            continue;
                        }
                        if (d == '"') { closed = true; cursor++; break; }
                        builder.Append(d);
                        cursor++;
                    }
                    if (!closed)
                        throw CmpfException.Syntax_("unterminated string literal", startLine);
                    tokens.Add(new CmpfToken(CmpfTokenKind.String, builder.ToString(), 0.0,
                        startLine));
                    index = cursor;
                    continue;
                }

                if (IsIdentifierStart(c))
                {
                    int cursor = index;
                    while (cursor < source.Length && IsIdentifierChar(source[cursor])) cursor++;
                    string word = source.Substring(index, cursor - index);
                    tokens.Add(new CmpfToken(
                        Keywords.Contains(word) ? CmpfTokenKind.Keyword : CmpfTokenKind.Identifier,
                        word, 0.0, startLine));
                    index = cursor;
                    continue;
                }

                if (index + 1 < source.Length)
                {
                    string pair = source.Substring(index, 2);
                    if (Array.IndexOf(TwoCharOperators, pair) >= 0)
                    {
                        tokens.Add(new CmpfToken(CmpfTokenKind.Operator, pair, 0.0, startLine));
                        index += 2;
                        continue;
                    }
                }

                if (OneCharOperators.IndexOf(c) >= 0)
                {
                    tokens.Add(new CmpfToken(CmpfTokenKind.Operator, c.ToString(), 0.0, startLine));
                    index++;
                    continue;
                }

                throw CmpfException.Syntax_("unexpected character '" + c + "'", startLine);
            }

            tokens.Add(new CmpfToken(CmpfTokenKind.End, string.Empty, 0.0, line));
            return tokens;
        }

        static bool IsDigit(char c) => c >= '0' && c <= '9';

        static bool IsIdentifierStart(char c)
            => c == '_' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        static bool IsIdentifierChar(char c) => IsIdentifierStart(c) || IsDigit(c);
    }
}
