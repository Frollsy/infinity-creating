using System;
using System.Collections.Generic;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>
    /// The side-effect free half of the whitelist. These are the functions an mpf script can call
    /// without touching game state, so they live in the language core.
    ///
    /// <para>Function names, arities and semantics follow the reference mod. Anything that reads or
    /// writes the chart (set_mod_val, call_callback_mod, judge stats, input) is registered by the
    /// script host instead, because it needs the game state.</para>
    /// </summary>
    public static class CmpfBuiltins
    {
        public static void RegisterPure(CmpfFunctionTable table)
        {
            if (table == null) return;

            // ------------------------------------------------------------- maths
            table.Register("sin", call =>
            {
                call.RequireArgs(1, "sin");
                return CmpfValue.FromNumber(Math.Sin(call.Number(0)));
            });
            table.Register("cos", call =>
            {
                call.RequireArgs(1, "cos");
                return CmpfValue.FromNumber(Math.Cos(call.Number(0)));
            });
            table.Register("tan", call =>
            {
                call.RequireArgs(1, "tan");
                return CmpfValue.FromNumber(Math.Tan(call.Number(0)));
            });
            table.Register("abs", call =>
            {
                call.RequireArgs(1, "abs");
                return CmpfValue.FromNumber(Math.Abs(call.Number(0)));
            });
            table.Register("floor", call =>
            {
                call.RequireArgs(1, "floor");
                return CmpfValue.FromNumber(Math.Floor(call.Number(0)));
            });
            table.Register("ceil", call =>
            {
                call.RequireArgs(1, "ceil");
                return CmpfValue.FromNumber(Math.Ceiling(call.Number(0)));
            });
            table.Register("min", call =>
            {
                call.RequireArgs(2, "min");
                return CmpfValue.FromNumber(Math.Min(call.Number(0), call.Number(1)));
            });
            table.Register("max", call =>
            {
                call.RequireArgs(2, "max");
                return CmpfValue.FromNumber(Math.Max(call.Number(0), call.Number(1)));
            });
            table.Register("clamp", call =>
            {
                call.RequireArgs(3, "clamp");
                double value = call.Number(0);
                double low = call.Number(1);
                double high = call.Number(2);
                if (low > high) (low, high) = (high, low);
                return CmpfValue.FromNumber(Math.Clamp(value, low, high));
            });

            // ----------------------------------------------------------- strings
            table.Register("to_str", call =>
            {
                call.RequireArgs(1, "to_str");
                return CmpfValue.FromString(call.Args[0].Display());
            });
            table.Register("str_cat", call =>
            {
                call.RequireArgs(2, "str_cat");
                return CmpfValue.FromString(call.Text(0) + call.Text(1));
            });

            // ------------------------------------------------------------ arrays
            table.Register("array_create", call =>
            {
                call.RequireArgs(1, "array_create");
                int size = (int)Math.Round(call.Number(0), MidpointRounding.AwayFromZero);
                if (size < 0) size = 0;
                var array = new CmpfArray(size);
                for (int i = 0; i < size; i++) array.Items.Add(CmpfValue.FromNumber(0.0));
                return CmpfValue.FromArray(array);
            });
            table.Register("array_length", call =>
            {
                call.RequireArgs(1, "array_length");
                return CmpfValue.FromNumber(call.Array(0).Length);
            });
            table.Register("array_contains", call =>
            {
                call.RequireArgs(2, "array_contains");
                CmpfArray array = call.Array(0);
                for (int i = 0; i < array.Length; i++)
                    if (CmpfValue.AreEqual(array.Items[i], call.Args[1], call.Line))
                        return CmpfValue.FromBool(true);
                return CmpfValue.FromBool(false);
            });
            table.Register("array_push", call =>
            {
                call.RequireArgs(2, "array_push");
                CmpfArray array = call.Array(0);
                array.Items.Add(call.Args[1]);
                return CmpfValue.Undefined;
            });
            table.Register("array_insert", call =>
            {
                call.RequireArgs(3, "array_insert");
                CmpfArray array = call.Array(0);
                double position = call.Number(2);
                if (!double.IsFinite(position) || position < 0 || position > array.Length)
                    throw CmpfException.IndexError("cannot insert out of array", call.Line);
                array.Items.Insert((int)position, call.Args[1]);
                return CmpfValue.FromArray(array);
            });
            table.Register("array_pop", call =>
            {
                call.RequireArgs(1, "array_pop");
                CmpfArray array = call.Array(0);
                if (array.Length == 0) return CmpfValue.Undefined;
                int last = array.Length - 1;
                CmpfValue value = array.Items[last];
                array.Items.RemoveAt(last);
                return value;
            });
            table.Register("array_sort", call =>
            {
                call.RequireArgs(2, "array_sort");
                CmpfArray array = call.Array(0);
                bool ascending = call.Number(1) != 0.0;
                array.Items.Sort((a, b) =>
                {
                    double left = a.AsNumber(call.Line);
                    double right = b.AsNumber(call.Line);
                    return ascending ? left.CompareTo(right) : right.CompareTo(left);
                });
                return CmpfValue.FromArray(array);
            });

            // ----------------------------------------------------------- structs
            table.Register("struct_create", call =>
            {
                call.RequireArgs(0, "struct_create");
                return CmpfValue.FromStruct(new CmpfStruct());
            });
            table.Register("struct_get", call =>
            {
                call.RequireArgs(2, "struct_get");
                CmpfStruct target = call.Struct(0);
                string name = call.Text(1);
                return target.Fields.TryGetValue(name, out CmpfValue value)
                    ? value
                    : CmpfValue.Undefined;
            });
            table.Register("struct_set", call =>
            {
                call.RequireArgs(3, "struct_set");
                CmpfStruct target = call.Struct(0);
                target.Fields[call.Text(1)] = call.Args[2];
                return CmpfValue.FromStruct(target);
            });
            table.Register("struct_exists", call =>
            {
                call.RequireArgs(2, "struct_exists");
                return CmpfValue.FromBool(call.Struct(0).Fields.ContainsKey(call.Text(1)));
            });
            table.Register("struct_get_names", call =>
            {
                // The reference's unused second parameter can receive the implicit environment.
                call.RequireAtLeast(1, "struct_get_names");
                var names = new CmpfArray();
                foreach (string key in call.Struct(0).Fields.Keys)
                    names.Items.Add(CmpfValue.FromString(key));
                return CmpfValue.FromArray(names);
            });

            // ------------------------------------------------------------ random
            table.Register("random", call =>
            {
                call.RequireArgs(1, "random");
                return CmpfValue.FromNumber(call.Random.NextDouble() * call.Number(0));
            });
            table.Register("irandom", call =>
            {
                call.RequireArgs(1, "irandom");
                double upper = call.Number(0);
                int max = (int)Math.Round(upper, MidpointRounding.AwayFromZero);
                if (max <= 0) return CmpfValue.FromNumber(0.0);
                return CmpfValue.FromNumber(call.Random.Next(max + 1));
            });
            table.Register("random_set_seed", call =>
            {
                call.RequireArgs(1, "random_set_seed");
                call.State.Reseed((int)Math.Round(call.Number(0),
                    MidpointRounding.AwayFromZero));
                return CmpfValue.Undefined;
            });

            // -------------------------------------------------------------- ease
            table.Register("ease", call =>
            {
                call.RequireArgs(4, "ease");
                string easing = call.Text(0);
                double start = call.Number(1);
                double end = call.Number(2);
                double progress = Math.Clamp(call.Number(3), 0.0, 1.0);
                double eased = ModEasing.Eval(easing, progress);
                return CmpfValue.FromNumber(start + (end - start) * eased);
            });
        }

        /// <summary>Convenience for tools: a table with only the pure functions registered.</summary>
        public static CmpfFunctionTable CreatePureTable()
        {
            var table = new CmpfFunctionTable();
            RegisterPure(table);
            return table;
        }

    }
}
