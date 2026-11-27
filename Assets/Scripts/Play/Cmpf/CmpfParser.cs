using System;
using System.Collections.Generic;
using System.Globalization;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>Bytecode ops. The numbering matches the reference mod's MPF_OP_* macros.</summary>
    public enum CmpfOp
    {
        PushConst = 0,
        PushVar = 1,
        PushIndex = 2,
        Pop = 3,
        StoreVar = 4,
        SetIndex = 5,
        Dup2 = 6,
        ArrayNew = 7,
        Add = 8,
        Sub = 9,
        Mul = 10,
        Div = 11,
        IntDiv = 12,
        Mod = 13,
        Negate = 14,
        Not = 15,
        Eq = 16,
        Neq = 17,
        Lt = 18,
        Le = 19,
        Gt = 20,
        Ge = 21,
        Call = 22,
        Jump = 23,
        JumpIfZero = 24,
        JumpIfZeroPeek = 25,
        JumpIfNotZeroPeek = 26,
        LoopTick = 27,
        LoopEnter = 28,
        LoopExit = 29,
        Halt = 30,
    }

    public readonly struct CmpfInstruction
    {
        public CmpfInstruction(CmpfOp op, int a, int b, int line)
        {
            Op = op;
            A = a;
            B = b;
            Line = line;
        }

        public readonly CmpfOp Op;
        public readonly int A;
        public readonly int B;
        public readonly int Line;
    }

    public sealed class CmpfCode
    {
        public readonly List<CmpfInstruction> Instructions = new List<CmpfInstruction>();

        /// <summary>
        /// Section this block came from: <c>Init</c>, <c>Main</c> or <c>Finish</c>. Permission checks
        /// use it for the reference's <c>::Init::</c>-only functions.
        /// </summary>
        public string Section;
    }

    public sealed class CmpfMeta
    {
        public const string DefaultRisk = "SAFE";
        public const int DefaultMaxLoopTimes = 65536;

        public string RiskLevel = DefaultRisk;
        public int MaxLoopTimes = DefaultMaxLoopTimes;
        public bool RefreshOnEachRun = true;
    }

    /// <summary>One parsed .vsmpf file.</summary>
    public sealed class CmpfScript
    {
        public string Name = string.Empty;
        public CmpfMeta Meta = new CmpfMeta();
        public CmpfCode Init;
        public CmpfCode Main;
        public CmpfCode Finish;
        public readonly List<CmpfValue> Constants = new List<CmpfValue>();
        public readonly List<string> SlotNames = new List<string>();

        public const int BeatSlot = 0;
        public const int BeatStartSlot = 1;
        public const int BeatEndSlot = 2;
        public const int PiSlot = 3;
        public const int BuiltinSlots = 4;

        public int SlotCount => SlotNames.Count;
        public bool HasMain => Main != null;
        public bool HasInit => Init != null;
        public bool HasFinish => Finish != null;
    }

    // ------------------------------------------------------------------ AST

    abstract class Stmt
    {
        public int Line;
    }

    sealed class BlockStmt : Stmt
    {
        public readonly List<Stmt> Body = new List<Stmt>();
    }

    sealed class VarStmt : Stmt
    {
        public string Name;
        public Expr Init;
    }

    sealed class AssignStmt : Stmt
    {
        public Expr Target;
        public string Op;
        public Expr Value;
    }

    sealed class ExprStmt : Stmt
    {
        public Expr Value;
    }

    sealed class IfStmt : Stmt
    {
        public Expr Cond;
        public Stmt Then;
        public Stmt Else;
    }

    sealed class WhileStmt : Stmt
    {
        public Expr Cond;
        public Stmt Body;
    }

    sealed class ForStmt : Stmt
    {
        public Stmt Init;
        public Expr Cond;
        public Stmt Step;
        public Stmt Body;
    }

    sealed class BreakStmt : Stmt
    {
    }

    sealed class ContinueStmt : Stmt
    {
    }

    abstract class Expr
    {
        public int Line;
    }

    sealed class NumberExpr : Expr
    {
        public double Value;
    }

    sealed class StringExpr : Expr
    {
        public string Value;
    }

    sealed class VarExpr : Expr
    {
        public string Name;
    }

    sealed class IndexExpr : Expr
    {
        public Expr Base;
        public Expr Index;
    }

    sealed class CallExpr : Expr
    {
        public string Name;
        public readonly List<Expr> Args = new List<Expr>();
    }

    sealed class UnaryExpr : Expr
    {
        public string Op;
        public Expr Operand;
    }

    sealed class BinaryExpr : Expr
    {
        public string Op;
        public Expr Left;
        public Expr Right;
    }

    sealed class ArrayExpr : Expr
    {
        public readonly List<Expr> Items = new List<Expr>();
    }

    // ------------------------------------------------------------------ parser

    /// <summary>
    /// Recursive-descent parser for .vsmpf files. All sections share one symbol table, so a
    /// <c>var</c> declared in <c>::Init::</c> resolves inside <c>::Main::</c> and <c>::Finish::</c>
    /// exactly like the reference environment.
    /// </summary>
    public sealed class CmpfParser
    {
        readonly CmpfScript script;
        readonly Dictionary<string, int> slots =
            new Dictionary<string, int>(StringComparer.Ordinal);
        readonly List<LoopContext> loops = new List<LoopContext>();

        List<CmpfToken> tokens = new List<CmpfToken>();
        int position;
        CmpfCode code;

        sealed class LoopContext
        {
            public int ContinueTarget = -1;
            public readonly List<int> ContinueJumps = new List<int>();
            public readonly List<int> BreakJumps = new List<int>();
        }

        CmpfParser(CmpfScript script)
        {
            this.script = script;
            DeclareBuiltin("beat", CmpfScript.BeatSlot);
            DeclareBuiltin("beatStart", CmpfScript.BeatStartSlot);
            DeclareBuiltin("beatEnd", CmpfScript.BeatEndSlot);
            DeclareBuiltin("pi", CmpfScript.PiSlot);
        }

        void DeclareBuiltin(string name, int slot)
        {
            slots[name] = slot;
            while (script.SlotNames.Count <= slot) script.SlotNames.Add(string.Empty);
            script.SlotNames[slot] = name;
        }

        // ---------------------------------------------------------------- entry

        public static CmpfScript Parse(string text, string name)
        {
            string source = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
            var script = new CmpfScript { Name = name ?? string.Empty };
            List<Section> sections = ExtractSections(source);
            ParseMeta(source, script);
            if (sections.Count == 0)
                throw CmpfException.Syntax_("no ::Main:: section", 1);

            var parser = new CmpfParser(script);
            foreach (Section section in sections)
            {
                parser.tokens = CmpfLexer.Tokenize(section.Body, section.FirstLine - 1);
                parser.position = 0;
                parser.code = new CmpfCode { Section = section.Name };
                while (!parser.AtEnd) parser.ParseStatementTop();
                switch (section.Name)
                {
                    case "Init":
                        if (script.Init != null)
                            throw CmpfException.Syntax_("duplicate ::Init:: section",
                                section.MarkerLine);
                        script.Init = parser.code;
                        break;
                    case "Main":
                        if (script.Main != null)
                            throw CmpfException.Syntax_("duplicate ::Main:: section",
                                section.MarkerLine);
                        script.Main = parser.code;
                        break;
                    case "Finish":
                        if (script.Finish != null)
                            throw CmpfException.Syntax_("duplicate ::Finish:: section",
                                section.MarkerLine);
                        script.Finish = parser.code;
                        break;
                }
            }
            if (script.Main == null)
                throw CmpfException.Syntax_("missing ::Main:: section", 1);
            return script;
        }

        readonly struct Section
        {
            public Section(string name, int markerLine, int firstLine, string body)
            {
                Name = name;
                MarkerLine = markerLine;
                FirstLine = firstLine;
                Body = body;
            }

            public readonly string Name;
            public readonly int MarkerLine;
            public readonly int FirstLine;
            public readonly string Body;
        }

        static readonly string[] SectionNames = { "Init", "Main", "Finish", "MetaData" };

        /// <summary>
        /// Splits the file into <c>::Init::</c> / <c>::Main::</c> / <c>::Finish::</c> blocks. A
        /// marker has to occupy a whole line and is case sensitive; anything before the first
        /// marker is metadata territory.
        /// </summary>
        static List<Section> ExtractSections(string source)
        {
            string[] lines = source.Split('\n');
            var sections = new List<Section>();
            string currentName = null;
            int currentMarker = 0;
            int currentFirst = 0;
            var body = new List<string>();

            void Flush()
            {
                if (currentName == null) return;
                sections.Add(new Section(currentName, currentMarker, currentFirst,
                    string.Join("\n", body)));
                body.Clear();
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                string matched = null;
                if (trimmed.Length >= 4 && trimmed.StartsWith("::", StringComparison.Ordinal) &&
                    trimmed.EndsWith("::", StringComparison.Ordinal))
                {
                    string inner = trimmed.Substring(2, trimmed.Length - 4);
                    if (Array.IndexOf(SectionNames, inner) >= 0) matched = inner;
                }
                if (matched != null)
                {
                    Flush();
                    currentName = matched == "MetaData" ? null : matched;
                    currentMarker = i + 1;
                    currentFirst = i + 2;
                    continue;
                }
                if (currentName != null) body.Add(lines[i]);
            }
            Flush();
            return sections;
        }

        // ---------------------------------------------------------- meta parsing

        /// <summary>
        /// Reads <c>#NAME = VALUE</c> attributes. They only count before the first code section or
        /// inside <c>::MetaData::</c>; reaching a code section ends the metadata region.
        /// </summary>
        static void ParseMeta(string source, CmpfScript script)
        {
            string[] lines = source.Split('\n');
            bool inMetaBlock = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed == "::MetaData::") { inMetaBlock = true; continue; }
                if (trimmed.Length >= 4 && trimmed.StartsWith("::", StringComparison.Ordinal) &&
                    trimmed.EndsWith("::", StringComparison.Ordinal))
                {
                    if (!inMetaBlock) return;   // reached Init/Main/Finish: metadata is over
                    inMetaBlock = false;
                    continue;
                }
                if (!trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
                int equals = trimmed.IndexOf('=');
                if (equals <= 1) continue;
                string key = trimmed.Substring(1, equals - 1).Trim();
                string value = trimmed.Substring(equals + 1).Trim();
                ApplyMeta(script, key, value, i + 1);
            }
        }

        static void ApplyMeta(CmpfScript script, string key, string value, int line)
        {
            switch (key.ToUpperInvariant())
            {
                case "RISK_LEVEL":
                    string risk = value.ToUpperInvariant();
                    if (risk != "SAFE" && risk != "RISK" && risk != "HIGH_RISK" &&
                        risk != "CRITICAL_RISK")
                        throw CmpfException.ValueError("unknown RISK_LEVEL '" + value + "'", line);
                    script.Meta.RiskLevel = risk;
                    break;
                case "MAX_LOOP_TIMES":
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture,
                            out int loopLimit) || loopLimit <= 0)
                        throw CmpfException.ValueError(
                            "MAX_LOOP_TIMES must be a positive integer", line);
                    script.Meta.MaxLoopTimes = loopLimit;
                    break;
                case "REFRESH_ON_EACH_RUN":
                    if (!bool.TryParse(value, out bool refresh))
                        throw CmpfException.ValueError(
                            "REFRESH_ON_EACH_RUN must be true or false", line);
                    script.Meta.RefreshOnEachRun = refresh;
                    break;
            }
        }

        // ------------------------------------------------------------ statements

        bool AtEnd => Peek().Kind == CmpfTokenKind.End;

        CmpfToken Peek() => tokens[Math.Min(position, tokens.Count - 1)];

        CmpfToken Advance() => tokens[Math.Min(position++, tokens.Count - 1)];

        void ExpectOperator(string value)
        {
            CmpfToken token = Peek();
            if (!token.IsOperator(value))
                throw CmpfException.Syntax_("expected '" + value + "'", token.Line);
            position++;
        }

        void ParseStatementTop()
        {
            Stmt statement = ParseStatement();
            if (statement != null) EmitStatement(statement);
        }

        Stmt ParseStatement()
        {
            CmpfToken token = Peek();
            if (token.IsOperator("{")) return ParseBlock();
            if (token.Kind == CmpfTokenKind.Keyword)
            {
                switch (token.Text)
                {
                    case "var":
                    {
                        Stmt declared = ParseVar();
                        ExpectOperator(";");
                        return declared;
                    }
                    case "if": return ParseIf();
                    case "while": return ParseWhile();
                    case "for": return ParseFor();
                    case "break":
                        Advance();
                        ExpectOperator(";");
                        return new BreakStmt { Line = token.Line };
                    case "continue":
                        Advance();
                        ExpectOperator(";");
                        return new ContinueStmt { Line = token.Line };
                }
            }
            Stmt simple = ParseSimpleStatement();
            ExpectOperator(";");
            return simple;
        }

        BlockStmt ParseBlock()
        {
            CmpfToken open = Advance();
            var block = new BlockStmt { Line = open.Line };
            while (!Peek().IsOperator("}"))
            {
                if (AtEnd) throw CmpfException.Syntax_("missing '}'", open.Line);
                Stmt statement = ParseStatement();
                if (statement != null) block.Body.Add(statement);
            }
            Advance();
            return block;
        }

        Stmt ParseVar()
        {
            CmpfToken keyword = Advance();
            CmpfToken name = Peek();
            if (name.Kind != CmpfTokenKind.Identifier)
                throw CmpfException.Syntax_("expected a variable name", name.Line);
            Advance();
            if (slots.ContainsKey(name.Text))
                throw CmpfException.Name_(
                    "variable '" + name.Text + "' declared twice", name.Line);
            slots[name.Text] = script.SlotNames.Count;
            script.SlotNames.Add(name.Text);
            var statement = new VarStmt { Line = keyword.Line, Name = name.Text };
            if (Peek().IsOperator("="))
            {
                Advance();
                statement.Init = ParseExpression();
            }
            return statement;
        }

        /// <summary>Assignment or bare expression, without the trailing semicolon.</summary>
        Stmt ParseSimpleStatement()
        {
            CmpfToken start = Peek();
            Expr target = ParseExpression();
            CmpfToken next = Peek();
            if (next.Kind == CmpfTokenKind.Operator && IsAssignOperator(next.Text))
            {
                Advance();
                Expr value = ParseExpression();
                return new AssignStmt
                {
                    Line = start.Line, Target = target, Op = next.Text, Value = value,
                };
            }
            return new ExprStmt { Line = start.Line, Value = target };
        }

        static bool IsAssignOperator(string text)
            => text == "=" || text == "+=" || text == "-=" || text == "*="
               || text == "/=" || text == "\\=" || text == "%=";

        Stmt ParseIf()
        {
            CmpfToken keyword = Advance();
            ExpectOperator("(");
            Expr condition = ParseExpression();
            ExpectOperator(")");
            Stmt then = ParseEmbeddedStatement();
            Stmt otherwise = null;
            if (Peek().IsKeyword("else"))
            {
                Advance();
                otherwise = ParseEmbeddedStatement();
            }
            return new IfStmt
            {
                Line = keyword.Line, Cond = condition, Then = then, Else = otherwise,
            };
        }

        Stmt ParseWhile()
        {
            CmpfToken keyword = Advance();
            ExpectOperator("(");
            Expr condition = ParseExpression();
            ExpectOperator(")");
            return new WhileStmt
            {
                Line = keyword.Line, Cond = condition, Body = ParseEmbeddedStatement(),
            };
        }

        Stmt ParseFor()
        {
            CmpfToken keyword = Advance();
            ExpectOperator("(");
            Stmt init = null;
            if (!Peek().IsOperator(";"))
                init = Peek().IsKeyword("var") ? ParseVar() : ParseSimpleStatement();
            ExpectOperator(";");
            Expr condition = Peek().IsOperator(";") ? null : ParseExpression();
            ExpectOperator(";");
            Stmt step = Peek().IsOperator(")") ? null : ParseSimpleStatement();
            ExpectOperator(")");
            return new ForStmt
            {
                Line = keyword.Line,
                Init = init,
                Cond = condition,
                Step = step,
                Body = ParseEmbeddedStatement(),
            };
        }

        Stmt ParseEmbeddedStatement()
        {
            if (Peek().IsOperator("{")) return ParseBlock();
            Stmt single = ParseStatement();
            var block = new BlockStmt { Line = single.Line };
            if (single != null) block.Body.Add(single);
            return block;
        }

        // ----------------------------------------------------------- expressions

        Expr ParseExpression() => ParseOr();

        Expr ParseOr()
        {
            Expr left = ParseAnd();
            while (Peek().IsOperator("||"))
            {
                CmpfToken op = Advance();
                left = new BinaryExpr
                {
                    Line = op.Line, Op = "||", Left = left, Right = ParseAnd(),
                };
            }
            return left;
        }

        Expr ParseAnd()
        {
            Expr left = ParseEquality();
            while (Peek().IsOperator("&&"))
            {
                CmpfToken op = Advance();
                left = new BinaryExpr
                {
                    Line = op.Line, Op = "&&", Left = left, Right = ParseEquality(),
                };
            }
            return left;
        }

        Expr ParseEquality()
        {
            Expr left = ParseRelational();
            while (Peek().IsOperator("==") || Peek().IsOperator("!="))
            {
                CmpfToken op = Advance();
                left = new BinaryExpr
                {
                    Line = op.Line, Op = op.Text, Left = left, Right = ParseRelational(),
                };
            }
            return left;
        }

        Expr ParseRelational()
        {
            Expr left = ParseAdditive();
            while (true)
            {
                CmpfToken token = Peek();
                if (token.Kind != CmpfTokenKind.Operator) break;
                if (token.Text != "<" && token.Text != "<=" && token.Text != ">" &&
                    token.Text != ">=") break;
                position++;
                left = new BinaryExpr
                {
                    Line = token.Line, Op = token.Text, Left = left,
                    Right = ParseAdditive(),
                };
            }
            return left;
        }

        Expr ParseAdditive()
        {
            Expr left = ParseMultiplicative();
            while (true)
            {
                CmpfToken token = Peek();
                if (token.Kind != CmpfTokenKind.Operator) break;
                if (token.Text != "+" && token.Text != "-") break;
                position++;
                left = new BinaryExpr
                {
                    Line = token.Line, Op = token.Text, Left = left,
                    Right = ParseMultiplicative(),
                };
            }
            return left;
        }

        Expr ParseMultiplicative()
        {
            Expr left = ParseUnary();
            while (true)
            {
                CmpfToken token = Peek();
                if (token.Kind != CmpfTokenKind.Operator) break;
                if (token.Text != "*" && token.Text != "/" && token.Text != "\\" &&
                    token.Text != "%") break;
                position++;
                left = new BinaryExpr
                {
                    Line = token.Line, Op = token.Text, Left = left, Right = ParseUnary(),
                };
            }
            return left;
        }

        Expr ParseUnary()
        {
            CmpfToken token = Peek();
            if (token.IsOperator("!") || token.IsOperator("-"))
            {
                position++;
                return new UnaryExpr
                {
                    Line = token.Line, Op = token.Text, Operand = ParseUnary(),
                };
            }
            return ParsePostfix();
        }

        Expr ParsePostfix()
        {
            Expr expression = ParsePrimary();
            while (Peek().IsOperator("["))
            {
                CmpfToken bracket = Advance();
                Expr index = ParseExpression();
                ExpectOperator("]");
                expression = new IndexExpr
                {
                    Line = bracket.Line, Base = expression, Index = index,
                };
            }
            return expression;
        }

        Expr ParsePrimary()
        {
            CmpfToken token = Peek();
            switch (token.Kind)
            {
                case CmpfTokenKind.Number:
                    Advance();
                    return new NumberExpr { Line = token.Line, Value = token.Number };

                case CmpfTokenKind.String:
                    Advance();
                    return new StringExpr { Line = token.Line, Value = token.Text };

                case CmpfTokenKind.Keyword:
                    if (token.Text == "true" || token.Text == "false")
                    {
                        Advance();
                        return new NumberExpr
                        {
                            Line = token.Line, Value = token.Text == "true" ? 1.0 : 0.0,
                        };
                    }
                    break;

                case CmpfTokenKind.Identifier:
                    Advance();
                    if (Peek().IsOperator("("))
                    {
                        var call = new CallExpr { Line = token.Line, Name = token.Text };
                        Advance();
                        if (!Peek().IsOperator(")"))
                        {
                            while (true)
                            {
                                call.Args.Add(ParseExpression());
                                if (Peek().IsOperator(",")) { Advance(); continue; }
                                break;
                            }
                        }
                        ExpectOperator(")");
                        return call;
                    }
                    return new VarExpr { Line = token.Line, Name = token.Text };

                case CmpfTokenKind.Operator:
                    if (token.Text == "(")
                    {
                        Advance();
                        Expr inner = ParseExpression();
                        ExpectOperator(")");
                        return inner;
                    }
                    if (token.Text == "[")
                    {
                        var literal = new ArrayExpr { Line = token.Line };
                        Advance();
                        if (!Peek().IsOperator("]"))
                        {
                            while (true)
                            {
                                literal.Items.Add(ParseExpression());
                                if (Peek().IsOperator(",")) { Advance(); continue; }
                                break;
                            }
                        }
                        ExpectOperator("]");
                        return literal;
                    }
                    break;
            }
            throw CmpfException.Syntax_(
                "unexpected token '" + (token.Text.Length == 0 ? "end of file" : token.Text) + "'",
                token.Line);
        }

        // ---------------------------------------------------------------- emit

        int AddConstant(CmpfValue value)
        {
            script.Constants.Add(value);
            return script.Constants.Count - 1;
        }

        int AddInstruction(CmpfOp op, int a, int b, int line)
        {
            code.Instructions.Add(new CmpfInstruction(op, a, b, line));
            return code.Instructions.Count - 1;
        }

        void Patch(int index, int target)
            => code.Instructions[index] = new CmpfInstruction(
                code.Instructions[index].Op, target, code.Instructions[index].B,
                code.Instructions[index].Line);

        int ResolveSlot(string name, int line)
        {
            if (slots.TryGetValue(name, out int slot)) return slot;
            throw CmpfException.Name_("unknown variable '" + name + "'", line);
        }

        void EmitStatement(Stmt statement)
        {
            switch (statement)
            {
                case BlockStmt block:
                    foreach (var child in block.Body) EmitStatement(child);
                    return;

                case VarStmt declared:
                    if (declared.Init == null)
                        AddInstruction(CmpfOp.PushConst,
                            AddConstant(CmpfValue.FromNumber(0.0)), 0, declared.Line);
                    else
                        EmitExpression(declared.Init);
                    AddInstruction(CmpfOp.StoreVar,
                        ResolveSlot(declared.Name, declared.Line), 0, declared.Line);
                    return;

                case ExprStmt expressionStatement:
                    EmitExpression(expressionStatement.Value);
                    AddInstruction(CmpfOp.Pop, 0, 0, expressionStatement.Line);
                    return;

                case AssignStmt assignment:
                    EmitAssignment(assignment);
                    return;

                case IfStmt conditional:
                {
                    EmitExpression(conditional.Cond);
                    int toElse = AddInstruction(CmpfOp.JumpIfZero, 0, 0, conditional.Line);
                    EmitStatement(conditional.Then);
                    if (conditional.Else == null)
                    {
                        Patch(toElse, code.Instructions.Count);
                        return;
                    }
                    int toEnd = AddInstruction(CmpfOp.Jump, 0, 0, conditional.Line);
                    Patch(toElse, code.Instructions.Count);
                    EmitStatement(conditional.Else);
                    Patch(toEnd, code.Instructions.Count);
                    return;
                }

                case WhileStmt loop:
                {
                    // LoopEnter has to run once, before the iteration label. Inside the loop body it
                    // would push a fresh counter on every pass and the limit would never be reached.
                    var context = new LoopContext();
                    loops.Add(context);
                    AddInstruction(CmpfOp.LoopEnter, 0, 0, loop.Line);
                    int conditionStart = code.Instructions.Count;
                    EmitExpression(loop.Cond);
                    int toEnd = AddInstruction(CmpfOp.JumpIfZero, 0, 0, loop.Line);
                    EmitStatement(loop.Body);
                    context.ContinueTarget = code.Instructions.Count;
                    AddInstruction(CmpfOp.LoopTick, 0, 0, loop.Line);
                    AddInstruction(CmpfOp.Jump, conditionStart, 0, loop.Line);
                    int exit = AddInstruction(CmpfOp.LoopExit, 0, 0, loop.Line);
                    loops.RemoveAt(loops.Count - 1);
                    Patch(toEnd, exit);
                    PatchLoopExits(context, exit);
                    return;
                }

                case ForStmt loop:
                {
                    if (loop.Init != null) EmitStatement(loop.Init);
                    var context = new LoopContext();
                    loops.Add(context);
                    AddInstruction(CmpfOp.LoopEnter, 0, 0, loop.Line);
                    int conditionStart = code.Instructions.Count;
                    int toEnd = -1;
                    if (loop.Cond != null)
                    {
                        EmitExpression(loop.Cond);
                        toEnd = AddInstruction(CmpfOp.JumpIfZero, 0, 0, loop.Line);
                    }
                    EmitStatement(loop.Body);
                    context.ContinueTarget = code.Instructions.Count;
                    if (loop.Step != null) EmitStatement(loop.Step);
                    AddInstruction(CmpfOp.LoopTick, 0, 0, loop.Line);
                    AddInstruction(CmpfOp.Jump, conditionStart, 0, loop.Line);
                    int exit = AddInstruction(CmpfOp.LoopExit, 0, 0, loop.Line);
                    loops.RemoveAt(loops.Count - 1);
                    if (toEnd >= 0) Patch(toEnd, exit);
                    PatchLoopExits(context, exit);
                    return;
                }

                case BreakStmt breakStatement:
                    if (loops.Count == 0)
                        throw CmpfException.Syntax_("break outside of a loop", breakStatement.Line);
                    loops[loops.Count - 1].BreakJumps.Add(
                        AddInstruction(CmpfOp.Jump, 0, 0, breakStatement.Line));
                    return;

                case ContinueStmt continueStatement:
                    if (loops.Count == 0)
                        throw CmpfException.Syntax_("continue outside of a loop",
                            continueStatement.Line);
                    loops[loops.Count - 1].ContinueJumps.Add(
                        AddInstruction(CmpfOp.Jump, 0, 0, continueStatement.Line));
                    return;
            }
        }

        void PatchLoopExits(LoopContext context, int exitIndex)
        {
            foreach (int jump in context.BreakJumps) Patch(jump, exitIndex);
            foreach (int jump in context.ContinueJumps) Patch(jump, context.ContinueTarget);
        }

        void EmitAssignment(AssignStmt assign)
        {
            if (assign.Target is VarExpr variable)
            {
                int slot = ResolveSlot(variable.Name, variable.Line);
                if (assign.Op == "=")
                {
                    EmitExpression(assign.Value);
                    AddInstruction(CmpfOp.StoreVar, slot, 0, assign.Line);
                    return;
                }
                AddInstruction(CmpfOp.PushVar, slot, 0, assign.Line);
                EmitExpression(assign.Value);
                AddInstruction(BinaryOpcodeFor(assign.Op), 0, 0, assign.Line);
                AddInstruction(CmpfOp.StoreVar, slot, 0, assign.Line);
                return;
            }

            if (assign.Target is IndexExpr index)
            {
                EmitExpression(index.Base);
                EmitExpression(index.Index);
                if (assign.Op != "=")
                {
                    AddInstruction(CmpfOp.Dup2, 0, 0, assign.Line);
                    AddInstruction(CmpfOp.PushIndex, 0, 0, assign.Line);
                }
                EmitExpression(assign.Value);
                if (assign.Op != "=")
                    AddInstruction(BinaryOpcodeFor(assign.Op), 0, 0, assign.Line);
                AddInstruction(CmpfOp.SetIndex, 0, 0, assign.Line);
                return;
            }

            throw CmpfException.Syntax_("cannot assign to this expression", assign.Line);
        }

        static CmpfOp BinaryOpcodeFor(string op)
        {
            switch (op)
            {
                case "+": case "+=": return CmpfOp.Add;
                case "-": case "-=": return CmpfOp.Sub;
                case "*": case "*=": return CmpfOp.Mul;
                case "/": case "/=": return CmpfOp.Div;
                case "\\": case "\\=": return CmpfOp.IntDiv;
                case "%": case "%=": return CmpfOp.Mod;
                case "==": return CmpfOp.Eq;
                case "!=": return CmpfOp.Neq;
                case "<": return CmpfOp.Lt;
                case "<=": return CmpfOp.Le;
                case ">": return CmpfOp.Gt;
                case ">=": return CmpfOp.Ge;
                default: throw new ArgumentOutOfRangeException(nameof(op));
            }
        }

        void EmitExpression(Expr expression)
        {
            switch (expression)
            {
                case NumberExpr number:
                    AddInstruction(CmpfOp.PushConst,
                        AddConstant(CmpfValue.FromNumber(number.Value)), 0, number.Line);
                    return;

                case StringExpr text:
                    AddInstruction(CmpfOp.PushConst,
                        AddConstant(CmpfValue.FromString(text.Value)), 0, text.Line);
                    return;

                case VarExpr variable:
                    AddInstruction(CmpfOp.PushVar,
                        ResolveSlot(variable.Name, variable.Line), 0, variable.Line);
                    return;

                case IndexExpr index:
                    EmitExpression(index.Base);
                    EmitExpression(index.Index);
                    AddInstruction(CmpfOp.PushIndex, 0, 0, index.Line);
                    return;

                case ArrayExpr array:
                    foreach (var item in array.Items) EmitExpression(item);
                    AddInstruction(CmpfOp.ArrayNew, array.Items.Count, 0, array.Line);
                    return;

                case UnaryExpr unary:
                    EmitExpression(unary.Operand);
                    AddInstruction(unary.Op == "!" ? CmpfOp.Not : CmpfOp.Negate, 0, 0,
                        unary.Line);
                    return;

                case BinaryExpr binary when binary.Op == "&&":
                    EmitShortCircuit(binary, jumpIfZero: true);
                    return;

                case BinaryExpr binary when binary.Op == "||":
                    EmitShortCircuit(binary, jumpIfZero: false);
                    return;

                case BinaryExpr binary:
                    EmitExpression(binary.Left);
                    EmitExpression(binary.Right);
                    AddInstruction(BinaryOpcodeFor(binary.Op), 0, 0, binary.Line);
                    return;

                case CallExpr call:
                    foreach (var argument in call.Args) EmitExpression(argument);
                    AddInstruction(CmpfOp.Call,
                        AddConstant(CmpfValue.FromString(call.Name)), call.Args.Count, call.Line);
                    return;
            }
        }

        /// <summary>
        /// <c>a &amp;&amp; b</c> / <c>a || b</c> compile to a peeking jump so the left operand can stay
        /// on the stack as the result when it decides the outcome, which is exactly what the
        /// reference pushes with JumpIfZeroPeek / JumpIfNotZeroPeek.
        /// </summary>
        void EmitShortCircuit(BinaryExpr binary, bool jumpIfZero)
        {
            EmitExpression(binary.Left);
            int test = AddInstruction(
                jumpIfZero ? CmpfOp.JumpIfZeroPeek : CmpfOp.JumpIfNotZeroPeek,
                0, 0, binary.Line);
            AddInstruction(CmpfOp.Pop, 0, 0, binary.Line);
            EmitExpression(binary.Right);
            Patch(test, code.Instructions.Count);
        }
    }
}
