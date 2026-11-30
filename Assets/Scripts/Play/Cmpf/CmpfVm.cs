using System;
using System.Collections.Generic;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>Arguments handed to a whitelist function.</summary>
    public sealed class CmpfInvocation
    {
        public CmpfValue[] Args = System.Array.Empty<CmpfValue>();
        public int Line;
        public CmpfState State;
        public CmpfScript Script;

        public Random Random => State.Random;

        public void RequireArgs(int count, string name)
        {
            if (Args.Length != count)
                throw CmpfException.FuncError(
                    name + " expects " + count + " argument(s), got " + Args.Length, Line);
        }

        public void RequireAtLeast(int count, string name)
        {
            if (Args.Length < count)
                throw CmpfException.FuncError(
                    name + " expects at least " + count + " argument(s), got " + Args.Length, Line);
        }

        public double Number(int index) => Args[index].AsNumber(Line);
        public string Text(int index) => Args[index].AsString(Line);
        public CmpfArray Array(int index) => Args[index].AsArray(Line);
        public CmpfStruct Struct(int index) => Args[index].AsStruct(Line);
    }

    public delegate CmpfValue CmpfFunction(CmpfInvocation call);

    /// <summary>
    /// Permission tier of a whitelist function, mirroring the reference's <c>RISK_LEVEL</c> enum.
    /// A script may call a function whose tier is at or below its own <c>#RISK_LEVEL</c> metadata.
    /// </summary>
    public enum CmpfRisk
    {
        Safe = 0,
        Risk = 1,
        HighRisk = 2,
        CriticalRisk = 3,
    }

    public static class CmpfRiskLevels
    {
        public const string Safe = "SAFE";
        public const string Risk = "RISK";
        public const string HighRisk = "HIGH_RISK";
        public const string CriticalRisk = "CRITICAL_RISK";

        /// <summary>Unknown names fall back to SAFE, like mpfRiskToLevel.</summary>
        public static CmpfRisk Parse(string name)
        {
            switch ((name ?? string.Empty).Trim().ToUpperInvariant())
            {
                case Risk: return CmpfRisk.Risk;
                case HighRisk: return CmpfRisk.HighRisk;
                case CriticalRisk: return CmpfRisk.CriticalRisk;
                default: return CmpfRisk.Safe;
            }
        }

        public static string Name(CmpfRisk risk)
        {
            switch (risk)
            {
                case CmpfRisk.Risk: return Risk;
                case CmpfRisk.HighRisk: return HighRisk;
                case CmpfRisk.CriticalRisk: return CriticalRisk;
                default: return Safe;
            }
        }
    }

    /// <summary>One whitelist entry: the function plus the permissions it needs.</summary>
    public sealed class CmpfFunctionEntry
    {
        public CmpfFunction Function;
        public CmpfRisk MinRisk = CmpfRisk.Safe;
        public bool InitOnly;
    }

    /// <summary>Name to function map. Later stages register the game-facing functions here.</summary>
    public sealed class CmpfFunctionTable
    {
        readonly Dictionary<string, CmpfFunctionEntry> table =
            new Dictionary<string, CmpfFunctionEntry>(StringComparer.Ordinal);

        public void Register(string name, CmpfFunction function,
            CmpfRisk minRisk = CmpfRisk.Safe, bool initOnly = false)
        {
            if (string.IsNullOrEmpty(name) || function == null) return;
            table[name] = new CmpfFunctionEntry
            {
                Function = function,
                MinRisk = minRisk,
                InitOnly = initOnly,
            };
        }

        public bool TryGet(string name, out CmpfFunction function)
        {
            if (table.TryGetValue(name ?? string.Empty, out CmpfFunctionEntry entry))
            {
                function = entry.Function;
                return true;
            }
            function = null;
            return false;
        }

        public bool TryGetEntry(string name, out CmpfFunctionEntry entry)
            => table.TryGetValue(name ?? string.Empty, out entry);

        public int Count => table.Count;
    }

    /// <summary>
    /// Per-script runtime state: the variable slots, the RNG, and the death flag the scheduler
    /// uses to stop running a script that raised an error.
    /// </summary>
    public sealed class CmpfState
    {
        internal readonly List<CmpfValue> Stack = new List<CmpfValue>(64);
        internal readonly List<int> LoopCounters = new List<int>(8);

        public CmpfState(int slotCount, int randomSeed = 0)
        {
            Slots = new CmpfValue[Math.Max(slotCount, CmpfScript.BuiltinSlots)];
            Random = new Random(randomSeed);
        }

        public CmpfValue[] Slots { get; }

        public Random Random { get; private set; }

        public bool Dead { get; set; }

        /// <summary>
        /// Clears every non-builtin slot. Builtins are rewritten on every run by the caller, so
        /// leaving them untouched keeps <c>::Init::</c> able to read the current beat.
        /// </summary>
        public void ResetVariables()
        {
            for (int i = CmpfScript.BuiltinSlots; i < Slots.Length; i++)
                Slots[i] = CmpfValue.Undefined;
        }

        public void SetBuiltins(double beat, double beatStart, double beatEnd)
        {
            Slots[CmpfScript.BeatSlot] = CmpfValue.FromNumber(beat);
            Slots[CmpfScript.BeatStartSlot] = CmpfValue.FromNumber(beatStart);
            Slots[CmpfScript.BeatEndSlot] = CmpfValue.FromNumber(beatEnd);
            Slots[CmpfScript.PiSlot] = CmpfValue.FromNumber(Math.PI);
        }

        public void Reseed(int seed) => Random = new Random(seed);
    }

    /// <summary>
    /// Stack machine for compiled .vsmpf code. Every failure surfaces as a <see cref="CmpfException"/>
    /// carrying one of the documented error types and the source line.
    /// </summary>
    public static class CmpfInterpreter
    {
        /// <summary>Checks every compiled call site, including branches a run might not reach.</summary>
        public static void ValidateCalls(CmpfScript script, CmpfFunctionTable functions)
        {
            ValidateSection(script, script.Init, functions);
            ValidateSection(script, script.Main, functions);
            ValidateSection(script, script.Finish, functions);
        }

        static void ValidateSection(CmpfScript script, CmpfCode code, CmpfFunctionTable functions)
        {
            if (code == null) return;
            foreach (CmpfInstruction ins in code.Instructions)
                if (ins.Op == CmpfOp.Call)
                    ResolveCall(functions, script, code, script.Constants[ins.A].Display(), ins.Line);
        }

        static CmpfFunction ResolveCall(CmpfFunctionTable functions, CmpfScript script,
            CmpfCode code, string name, int line)
        {
            if (!functions.TryGetEntry(name, out CmpfFunctionEntry entry))
                throw CmpfException.Name_("unknown function '" + name + "'", line);
            if (entry.MinRisk > CmpfRiskLevels.Parse(script.Meta.RiskLevel))
                throw CmpfException.PermissionError(
                    "function '" + name + "' needs a higher RISK_LEVEL ("
                    + CmpfRiskLevels.Name(entry.MinRisk) + ")", line);
            if (entry.InitOnly && code.Section != "Init")
                throw CmpfException.PermissionError(
                    "function '" + name + "' can only be used in the ::Init:: block", line);
            return entry.Function;
        }

        public static void Execute(CmpfScript script, CmpfCode code, CmpfState state,
            CmpfFunctionTable functions)
        {
            if (script == null || code == null || state == null) return;
            functions ??= new CmpfFunctionTable();

            List<CmpfValue> stack = state.Stack;
            List<int> loops = state.LoopCounters;
            stack.Clear();
            loops.Clear();

            List<CmpfInstruction> instructions = code.Instructions;
            int ip = 0;
            while (ip < instructions.Count)
            {
                CmpfInstruction ins = instructions[ip++];
                switch (ins.Op)
                {
                    case CmpfOp.PushConst:
                        stack.Add(script.Constants[ins.A]);
                        break;

                    case CmpfOp.PushVar:
                        stack.Add(state.Slots[ins.A]);
                        break;

                    case CmpfOp.PushIndex:
                    {
                        int index = ReadIndex(Pop(stack, ins.Line), ins.Line);
                        CmpfValue target = Pop(stack, ins.Line);
                        CmpfArray array = target.AsArray(ins.Line);
                        if (index < 0 || index >= array.Length)
                            throw CmpfException.IndexError(
                                "index " + index + " outside array of length " + array.Length,
                                ins.Line);
                        stack.Add(array.Items[index]);
                        break;
                    }

                    case CmpfOp.Pop:
                        Pop(stack, ins.Line);
                        break;

                    case CmpfOp.StoreVar:
                        state.Slots[ins.A] = Pop(stack, ins.Line);
                        break;

                    case CmpfOp.SetIndex:
                    {
                        CmpfValue value = Pop(stack, ins.Line);
                        int index = ReadIndex(Pop(stack, ins.Line), ins.Line);
                        CmpfValue target = Pop(stack, ins.Line);
                        CmpfArray array = target.AsArray(ins.Line);
                        if (index < 0 || index >= array.Length)
                            throw CmpfException.IndexError(
                                "index " + index + " outside array of length " + array.Length,
                                ins.Line);
                        array.Items[index] = value;
                        break;
                    }

                    case CmpfOp.Dup2:
                    {
                        CmpfValue second = Pop(stack, ins.Line);
                        CmpfValue first = Pop(stack, ins.Line);
                        stack.Add(first);
                        stack.Add(second);
                        stack.Add(first);
                        stack.Add(second);
                        break;
                    }

                    case CmpfOp.ArrayNew:
                    {
                        int count = Math.Max(0, ins.A);
                        var array = new CmpfArray(count);
                        int start = stack.Count - count;
                        if (start < 0)
                            throw CmpfException.FuncError("stack underflow building an array",
                                ins.Line);
                        for (int i = start; i < stack.Count; i++) array.Items.Add(stack[i]);
                        stack.RemoveRange(start, count);
                        stack.Add(CmpfValue.FromArray(array));
                        break;
                    }

                    case CmpfOp.Negate:
                        stack.Add(CmpfValue.Negate(Pop(stack, ins.Line), ins.Line));
                        break;

                    case CmpfOp.Not:
                        stack.Add(CmpfValue.Not(Pop(stack, ins.Line), ins.Line));
                        break;

                    case CmpfOp.Add:
                    case CmpfOp.Sub:
                    case CmpfOp.Mul:
                    case CmpfOp.Div:
                    case CmpfOp.IntDiv:
                    case CmpfOp.Mod:
                    case CmpfOp.Eq:
                    case CmpfOp.Neq:
                    case CmpfOp.Lt:
                    case CmpfOp.Le:
                    case CmpfOp.Gt:
                    case CmpfOp.Ge:
                    {
                        CmpfValue right = Pop(stack, ins.Line);
                        CmpfValue left = Pop(stack, ins.Line);
                        stack.Add(Binary(ins.Op, left, right, ins.Line));
                        break;
                    }

                    case CmpfOp.Call:
                    {
                        int argc = Math.Max(0, ins.B);
                        string name = script.Constants[ins.A].Display();
                        var args = new CmpfValue[argc];
                        for (int i = argc - 1; i >= 0; i--) args[i] = Pop(stack, ins.Line);
                        CmpfFunction function = ResolveCall(functions, script, code, name, ins.Line);
                        var call = new CmpfInvocation
                        {
                            Args = args,
                            Line = ins.Line,
                            State = state,
                            Script = script,
                        };
                        CmpfValue result;
                        try
                        {
                            result = function(call);
                        }
                        catch (CmpfException)
                        {
                            throw;
                        }
                        catch (Exception exception)
                        {
                            throw CmpfException.FuncError(
                                name + " failed: " + exception.Message, ins.Line);
                        }
                        stack.Add(result);
                        break;
                    }

                    case CmpfOp.Jump:
                        ip = ins.A;
                        break;

                    case CmpfOp.JumpIfZero:
                        if (!Pop(stack, ins.Line).Truthy(ins.Line)) ip = ins.A;
                        break;

                    case CmpfOp.JumpIfZeroPeek:
                        if (stack.Count == 0)
                            throw CmpfException.FuncError("stack underflow", ins.Line);
                        if (!stack[stack.Count - 1].Truthy(ins.Line)) ip = ins.A;
                        break;

                    case CmpfOp.JumpIfNotZeroPeek:
                        if (stack.Count == 0)
                            throw CmpfException.FuncError("stack underflow", ins.Line);
                        if (stack[stack.Count - 1].Truthy(ins.Line)) ip = ins.A;
                        break;

                    case CmpfOp.LoopEnter:
                        loops.Add(0);
                        break;

                    case CmpfOp.LoopTick:
                    {
                        if (loops.Count == 0)
                            throw CmpfException.FuncError("loop counter underflow", ins.Line);
                        int slot = loops.Count - 1;
                        loops[slot]++;
                        if (loops[slot] > script.Meta.MaxLoopTimes)
                            throw CmpfException.MaxLoopReached(
                                "loop exceeded " + script.Meta.MaxLoopTimes + " iterations",
                                ins.Line);
                        break;
                    }

                    case CmpfOp.LoopExit:
                        if (loops.Count > 0) loops.RemoveAt(loops.Count - 1);
                        break;

                    case CmpfOp.Halt:
                        return;
                }
            }
        }

        static CmpfValue Pop(List<CmpfValue> stack, int line)
        {
            if (stack.Count == 0)
                throw CmpfException.FuncError("stack underflow", line);
            int last = stack.Count - 1;
            CmpfValue value = stack[last];
            stack.RemoveAt(last);
            return value;
        }

        static int ReadIndex(CmpfValue value, int line)
        {
            double number = value.AsNumber(line);
            if (!double.IsFinite(number))
                throw CmpfException.IndexError("invalid array index", line);
            return (int)Math.Round(number, MidpointRounding.AwayFromZero);
        }

        static CmpfValue Binary(CmpfOp op, CmpfValue left, CmpfValue right, int line)
        {
            switch (op)
            {
                case CmpfOp.Add: return CmpfValue.Add(left, right, line);
                case CmpfOp.Sub: return CmpfValue.Subtract(left, right, line);
                case CmpfOp.Mul: return CmpfValue.Multiply(left, right, line);
                case CmpfOp.Div: return CmpfValue.Divide(left, right, line);
                case CmpfOp.IntDiv: return CmpfValue.IntegerDivide(left, right, line);
                case CmpfOp.Mod: return CmpfValue.Modulo(left, right, line);
                case CmpfOp.Eq: return CmpfValue.FromBool(CmpfValue.AreEqual(left, right, line));
                case CmpfOp.Neq: return CmpfValue.FromBool(
                    !CmpfValue.AreEqual(left, right, line));
                case CmpfOp.Lt: return CmpfValue.FromBool(CmpfValue.Less(left, right, line));
                case CmpfOp.Le: return CmpfValue.FromBool(CmpfValue.LessOrEqual(left, right, line));
                case CmpfOp.Gt: return CmpfValue.FromBool(CmpfValue.Greater(left, right, line));
                case CmpfOp.Ge: return CmpfValue.FromBool(
                    CmpfValue.GreaterOrEqual(left, right, line));
                default:
                    throw CmpfException.FuncError("unsupported operator " + op, line);
            }
        }
    }
}
