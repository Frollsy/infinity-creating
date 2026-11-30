using System;
using System.Collections.Generic;
using System.IO;
using InfinityCreating.App;
using InfinityCreating.Play;
using InfinityCreating.Play.Cmpf;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    /// <summary>
    /// Language-core, host and runner checks for the custom mpf scripts. Everything here runs
    /// headless: the language tests use the pure function table, the host tests drive the real
    /// ModValueStore, and the runner tests build a temporary chart folder with real .vsmpf files.
    /// </summary>
    public static class CmpfDiagnostics
    {
        static CmpfFunctionTable functions;

        static CmpfFunctionTable Functions => functions ??= CmpfBuiltins.CreatePureTable();

        public static void Run()
        {
            CheckLexer();
            CheckArithmetic();
            CheckStringsAndUnity();
            CheckControlFlow();
            CheckArrays();
            CheckStructs();
            CheckShortCircuit();
            CheckMeta();
            CheckSections();
            CheckBuiltinVariables();
            CheckErrors();
            CheckScriptHost();
            CheckScheduler();
            CheckDebugFunctions();
            CheckCallbackConsumers();
            CheckInputAndJudge();
            CheckRecolor();
            CheckSkinChange();
            CheckRunner();
            CheckKeyMap();
            CheckChartShiftHandler();
            CheckChartRandomSlash();
            CheckPermissions();
            CheckGameVariables();
            Debug.Log("CMPF PASS lexer/arith/strings/flow/arrays/structs/shortcircuit/meta/"
                + "sections/builtins/errors/host/scheduler/debug/callbacks/input/recolor/skin/runner/"
                + "keymap/permissions/gamevars=PASS");
        }

        // ------------------------------------------------------------- helpers

        static CmpfScript Compile(string body) => CmpfParser.Parse(body, "test");

        static CmpfState NewState(CmpfScript script, double beat = 0, double beatStart = 0,
            double beatEnd = 1)
        {
            var state = new CmpfState(script.SlotCount);
            state.SetBuiltins(beat, beatStart, beatEnd);
            return state;
        }

        /// <summary>Runs Init (when present) then Main and returns the slot named <paramref name="name"/>.</summary>
        static double Value(string body, string name, double beat = 0)
        {
            CmpfScript script = Compile(body);
            CmpfState state = NewState(script, beat);
            if (script.Init != null)
                CmpfInterpreter.Execute(script, script.Init, state, Functions);
            CmpfInterpreter.Execute(script, script.Main, state, Functions);
            return Slot(script, state, name);
        }

        static double Slot(CmpfScript script, CmpfState state, string name)
        {
            int index = script.SlotNames.IndexOf(name);
            if (index < 0) throw new Exception("slot '" + name + "' was never declared");
            return state.Slots[index].AsNumber(0);
        }

        static void Throws(string body, string expectedType, string label)
        {
            try
            {
                CmpfScript script = Compile(body);
                CmpfState state = NewState(script);
                if (script.Init != null)
                    CmpfInterpreter.Execute(script, script.Init, state, Functions);
                CmpfInterpreter.Execute(script, script.Main, state, Functions);
            }
            catch (CmpfException error)
            {
                Require(error.Type == expectedType,
                    label + ": expected " + expectedType + ", got " + error.Type + " (" +
                    error.Message + ")");
                return;
            }
            throw new Exception("CMPF diagnostic failed: " + label + " did not raise " +
                expectedType);
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception("CMPF diagnostic failed: " + message);
        }

        static void RequireEqual(double actual, double expected, string label)
        {
            if (Math.Abs(actual - expected) > 1e-9)
                throw new Exception("CMPF diagnostic failed: " + label + " expected " +
                    expected + ", got " + actual);
        }

        // --------------------------------------------------------------- lexer

        static void CheckLexer()
        {
            var tokens = CmpfLexer.Tokenize("var a = 1.5; // tail\nb\\=2");
            Require(tokens[0].IsKeyword("var"), "keyword token");
            Require(tokens[1].Kind == CmpfTokenKind.Identifier && tokens[1].Text == "a",
                "identifier token");
            Require(tokens[3].Kind == CmpfTokenKind.Number && Math.Abs(tokens[3].Number - 1.5) < 1e-9,
                "number token");
            Require(tokens[4].IsOperator(";"), "semicolon token");
            Require(tokens[5].Text == "b", "token after comment");
            Require(tokens[6].IsOperator("\\="), "two character operator");
            Require(tokens[tokens.Count - 1].Kind == CmpfTokenKind.End, "end token");

            var escapes = CmpfLexer.Tokenize("\"a\\nb\\t\\\"c\\\\\"");
            Require(escapes[0].Kind == CmpfTokenKind.String, "string token");
            Require(escapes[0].Text == "a\nb\t\"c\\", "string escapes: '" + escapes[0].Text + "'");

            try
            {
                CmpfLexer.Tokenize("\"unterminated");
                throw new Exception("CMPF diagnostic failed: unterminated string accepted");
            }
            catch (CmpfException error)
            {
                Require(error.Type == CmpfException.Syntax, "unterminated string type");
            }
        }

        // ---------------------------------------------------------- expressions

        static void CheckArithmetic()
        {
            RequireEqual(Value("::Main::\nvar out = 1 + 2 * 3;\n", "out"), 7, "precedence");
            RequireEqual(Value("::Main::\nvar out = (1 + 2) * 3;\n", "out"), 9, "parentheses");
            RequireEqual(Value("::Main::\nvar out = 7 \\ 2;\n", "out"), 3, "integer divide");
            RequireEqual(Value("::Main::\nvar out = 7 % 3;\n", "out"), 1, "modulo");
            RequireEqual(Value("::Main::\nvar out = -2 + 5;\n", "out"), 3, "unary minus");
            RequireEqual(Value("::Main::\nvar a = 2; a += 3; a *= 4; var out = a;\n", "out"),
                20, "compound assignment");
            RequireEqual(Value("::Main::\nvar out = 3 < 4;\n", "out"), 1, "comparison true");
            RequireEqual(Value("::Main::\nvar out = 3 >= 4;\n", "out"), 0, "comparison false");
            RequireEqual(Value("::Main::\nvar out = !0;\n", "out"), 1, "not");
        }

        static void CheckStringsAndUnity()
        {
            RequireEqual(Value("::Main::\nvar out = str_cat(\"a\", \"b\") == \"ab\";\n", "out"), 1,
                "str_cat");
            RequireEqual(Value("::Main::\nvar out = to_str(3) == \"3\";\n", "out"), 1, "to_str");
            RequireEqual(Value("::Main::\nvar out = floor(2.7) + ceil(2.1);\n", "out"), 5,
                "floor and ceil");
            RequireEqual(Value("::Main::\nvar out = clamp(5, 0, 1);\n", "out"), 1, "clamp high");
            RequireEqual(Value("::Main::\nvar out = clamp(-5, 0, 1);\n", "out"), 0, "clamp low");
            RequireEqual(Value("::Main::\nvar out = min(2, 3) + max(2, 3);\n", "out"), 5,
                "min and max");
            RequireEqual(Value("::Main::\nvar out = sin(0);\n", "out"), 0, "sin");
            RequireEqual(Value("::Main::\nvar out = ease(\"linear\", 0, 10, 0.5);\n", "out"), 5,
                "ease");
        }

        // ------------------------------------------------------------- control

        static void CheckControlFlow()
        {
            RequireEqual(Value("::Main::\nvar out = 0;\nif (1 < 2) { out = 1; } else { out = 2; }\n",
                "out"), 1, "if true branch");
            RequireEqual(Value("::Main::\nvar out = 0;\nif (1 > 2) { out = 1; } else { out = 2; }\n",
                "out"), 2, "else branch");

            RequireEqual(Value(
                "::Main::\nvar total = 0;\nfor (var i = 0; i < 4; i = i + 1) { total += i; }\nvar out = total;\n",
                "out"), 6, "for loop");

            RequireEqual(Value(
                "::Main::\nvar total = 0;\nvar i = 0;\nwhile (i < 3) { total += 1; i += 1; }\nvar out = total;\n",
                "out"), 3, "while loop");

            RequireEqual(Value(
                "::Main::\nvar total = 0;\nfor (var i = 0; i < 10; i += 1) { if (i == 3) { break; } total += 1; }\nvar out = total;\n",
                "out"), 3, "break");

            RequireEqual(Value(
                "::Main::\nvar total = 0;\nfor (var i = 0; i < 5; i += 1) { if (i == 2) { continue; } total += 1; }\nvar out = total;\n",
                "out"), 4, "continue");

            RequireEqual(Value(
                "::Main::\nvar total = 0;\nfor (var i = 0; i < 3; i += 1) { for (var j = 0; j < 2; j += 1) { total += 1; } }\nvar out = total;\n",
                "out"), 6, "nested loops");
        }

        static void CheckArrays()
        {
            RequireEqual(Value("::Main::\nvar a = [10, 20, 30];\nvar out = a[1];\n", "out"),
                20, "array literal read");
            RequireEqual(Value("::Main::\nvar a = [1, 2, 3];\na[0] = 9;\nvar out = a[0];\n", "out"),
                9, "array index assign");
            RequireEqual(Value("::Main::\nvar a = [1, 2, 3];\na[1] += 5;\nvar out = a[1];\n", "out"),
                7, "array compound assign");
            RequireEqual(Value(
                "::Main::\nvar a = array_create(3);\nvar result = array_push(a, 4);\n"
                + "var out = to_str(result) == \"undefined\" && array_length(a) == 4 && a[3] == 4;\n",
                "out"), 1, "array_push mutates and returns undefined");
            RequireEqual(Value(
                "::Main::\nvar a = [3, 1, 2];\nvar sorted = array_sort(a, 1);\n"
                + "var out = sorted == a && a[0] == 1 && a[2] == 3;\n",
                "out"), 1, "array_sort sorts ascending and returns the same array");
            RequireEqual(Value(
                "::Main::\nvar a = [2];\nvar inserted = array_insert(a, 1, 0);\n"
                + "array_insert(a, 3, array_length(a));\n"
                + "var out = inserted == a && a[0] == 1 && a[2] == 3;\n",
                "out"), 1, "array_insert accepts both ends and returns the same array");
            Throws("::Main::\narray_insert([1], 2, -0.1);\n",
                CmpfException.Index, "array_insert checks the lower bound before conversion");
            Throws("::Main::\narray_insert([1], 2, 1.1);\n",
                CmpfException.Index, "array_insert checks the upper bound before conversion");
            RequireEqual(Value("::Main::\nvar a = [1, 2];\nvar out = array_contains(a, 2);\n", "out"),
                1, "array_contains");
            RequireEqual(Value(
                "::Main::\nvar a = [1, 2];\nvar last = array_pop(a);\nvar out = last + array_length(a);\n",
                "out"), 3, "array_pop");
        }

        static void CheckStructs()
        {
            RequireEqual(Value(
                "::Main::\nvar s = struct_create();\nstruct_set(s, \"a\", 4);\nvar out = struct_get(s, \"a\");\n",
                "out"), 4, "struct get after set");
            RequireEqual(Value(
                "::Main::\nvar s = struct_create();\nstruct_set(s, \"a\", 4);\nvar out = struct_exists(s, \"a\") + struct_exists(s, \"b\");\n",
                "out"), 1, "struct exists");
            RequireEqual(Value(
                "::Main::\nvar s = struct_create();\nstruct_set(s, \"a\", 1);\nvar names = struct_get_names(s);\nvar out = array_length(names);\n",
                "out"), 1, "struct get names");
            RequireEqual(Value(
                "::Main::\nvar s = struct_create();\nstruct_set(s, \"a\", 1);\n"
                + "var names = struct_get_names(s, \"unused\");\n"
                + "var out = array_length(names) == 1 && names[0] == \"a\";\n",
                "out"), 1, "struct_get_names accepts the unused argument");
            RequireEqual(Value(
                "::Main::\nvar s = struct_create();\nvar t = s;\nstruct_set(t, \"a\", 7);\nvar out = struct_get(s, \"a\");\n",
                "out"), 7, "struct reference semantics");
        }

        static void CheckShortCircuit()
        {
            RequireEqual(Value(
                "::Main::\nvar hits = 0;\nif (0 == 1 && 1 == 1) { hits += 1; }\nvar out = hits;\n",
                "out"), 0, "and short circuit");
            RequireEqual(Value(
                "::Main::\nvar hits = 0;\nif (1 == 1 || 1 == 1) { hits += 1; }\nvar out = hits;\n",
                "out"), 1, "or short circuit");
            RequireEqual(Value("::Main::\nvar out = (1 == 1) && (2 < 3);\n", "out"), 1,
                "and value");
            RequireEqual(Value("::Main::\nvar out = (1 == 2) || (2 < 3);\n", "out"), 1, "or value");
            RequireEqual(Value("::Main::\nvar out = (1 == 2) && (2 < 3);\n", "out"), 0,
                "and false value");
        }

        static void CheckMeta()
        {
            CmpfScript script = Compile(
                "#RISK_LEVEL = HIGH_RISK\n#MAX_LOOP_TIMES = 1024\n#REFRESH_ON_EACH_RUN = false\n::Main::\nvar out = 1;\n");
            Require(script.Meta.RiskLevel == "HIGH_RISK", "risk level parsed");
            Require(script.Meta.MaxLoopTimes == 1024, "max loop parsed");
            Require(!script.Meta.RefreshOnEachRun, "refresh flag parsed");

            CmpfScript defaults = Compile("::Main::\nvar out = 1;\n");
            Require(defaults.Meta.RiskLevel == "SAFE", "default risk");
            Require(defaults.Meta.MaxLoopTimes == 65536, "default loop limit");
            Require(defaults.Meta.RefreshOnEachRun, "default refresh");

            CmpfScript metaBlock = Compile(
                "::MetaData::\n#RISK_LEVEL = RISK\n::Main::\nvar out = 1;\n");
            Require(metaBlock.Meta.RiskLevel == "RISK", "metadata block parsed");

            Throws("#RISK_LEVEL = NOPE\n::Main::\nvar out = 1;\n", CmpfException.Value,
                "invalid risk level");
        }

        static void CheckSections()
        {
            CmpfScript script = Compile(
                "::Init::\nvar timer = 5;\n\n::Main::\ntimer = timer + 1;\nvar out = timer;\n\n::Finish::\ntimer = 0;\n");
            Require(script.HasInit && script.HasMain && script.HasFinish, "three sections parsed");

            CmpfState state = NewState(script);
            CmpfInterpreter.Execute(script, script.Init, state, Functions);
            CmpfInterpreter.Execute(script, script.Main, state, Functions);
            RequireEqual(Slot(script, state, "timer"), 6, "init variable visible in main");

            CmpfInterpreter.Execute(script, script.Finish, state, Functions);
            RequireEqual(Slot(script, state, "timer"), 0, "finish runs");

            Throws("var a = 1;\n", CmpfException.Syntax, "missing main section");
        }

        static void CheckBuiltinVariables()
        {
            RequireEqual(Value("::Main::\nvar out = beat;\n", "out", beat: 12.5), 12.5, "beat");
            CmpfScript script = Compile(
                "::Main::\nvar out = beatStart + beatEnd + floor(pi * 100);\n");
            var state = NewState(script, 0, 32, 64);
            CmpfInterpreter.Execute(script, script.Main, state, Functions);
            RequireEqual(Slot(script, state, "out"), 410, "beatStart + beatEnd + pi");
        }

        static void CheckErrors()
        {
            Throws("::Main::\nvar out = missing + 1;\n", CmpfException.Name, "unknown variable");
            Throws("::Main::\nvar a = 1;\nvar a = 2;\n", CmpfException.Name, "duplicate variable");
            Throws("::Main::\nvar out = 1 / 0;\n", CmpfException.ZeroDivision, "divide by zero");
            Throws("::Main::\nvar a = [1];\nvar out = a[3];\n", CmpfException.Index,
                "index out of range");
            Throws("::Main::\nvar out = 1 + \"a\";\n", CmpfException.TypeMismatch,
                "number plus string");
            Throws("::Main::\nvar out = nope(1);\n", CmpfException.Name, "unknown function");
            Throws("#MAX_LOOP_TIMES = 5\n::Main::\nvar i = 0;\nwhile (i < 10) { i = i + 1; }\n",
                CmpfException.MaxLoop, "loop limit is enforced");
            Throws("::Main::\nbreak;\n", CmpfException.Syntax, "break outside loop");
            Throws("::Main::\nvar out = struct_get(1, \"a\");\n", CmpfException.TypeMismatch,
                "struct_get on a number");

            RequireEqual(Value(
                "::Main::\nvar total = 0;\nfor (var i = 0; i < 100; i += 1) { total += 1; }\nvar out = total;\n",
                "out"), 100, "loop under the limit");
        }

        // ---------------------------------------------------------------- host

        static VsmTimeline TimelineOf(string rows)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            return VsmTimeline.Parse("!obj:obj_custom_gimmick\n" + rows, chart, 120);
        }

        static double ValueWith(CmpfScriptHost host, string body, string name)
        {
            CmpfScript script = Compile(body);
            CmpfState state = NewState(script);
            CmpfInterpreter.Execute(script, script.Main, state, host.Functions);
            return Slot(script, state, name);
        }

        static void ThrowsWith(CmpfFunctionTable table, string body, string expectedType,
            string label)
        {
            try
            {
                CmpfScript script = Compile(body);
                CmpfInterpreter.Execute(script, script.Main, NewState(script), table);
            }
            catch (CmpfException error)
            {
                Require(error.Type == expectedType,
                    label + ": expected " + expectedType + ", got " + error.Type + " (" +
                    error.Message + ")");
                return;
            }
            throw new Exception("CMPF diagnostic failed: " + label + " did not raise " +
                expectedType);
        }

        static void CheckScriptHost()
        {
            // set_mod_val lands in the store.
            var store = new ModValueStore();
            var host = new CmpfScriptHost(store);
            CmpfScript script = Compile("::Main::\nset_mod_val(\"cover1\", 0.5);\n");
            CmpfInterpreter.Execute(script, script.Main, NewState(script), host.Functions);
            Require(store.TryRead("cover1", out double cover), "set_mod_val wrote the store");
            RequireEqual(cover, 0.5, "set_mod_val value");

            // The documented progress formula.
            script = Compile(
                "::Main::\nset_mod_val(\"df_grid_alpha\", (beat - beatStart) / (beatEnd - beatStart));\n");
            CmpfInterpreter.Execute(script, script.Main,
                NewState(script, beat: 1.0, beatStart: 0.0, beatEnd: 2.0), host.Functions);
            store.TryRead("df_grid_alpha", out double progress);
            RequireEqual(progress, 0.5, "beat progress formula");

            // Proxy writes are keyed per proxy.
            script = Compile("::Main::\nset_mod_val(\"prx\", 42, 2);\n");
            CmpfInterpreter.Execute(script, script.Main, NewState(script), host.Functions);
            Require(store.TryRead("prx", out double proxied, 2), "proxy write stored");
            RequireEqual(proxied, 42, "proxy write value");
            Require(!store.TryRead("prx", out _, CmpfScriptHost.GlobalProxy),
                "proxy write did not touch the global key");

            ThrowsWith(host.Functions, "::Main::\nset_mod_val(\"prx\", 1, 9);\n",
                CmpfException.FuncExec, "proxy index out of range");

            // get_mod_val reads back what the script wrote.
            RequireEqual(ValueWith(host,
                "::Main::\nset_mod_val(\"a\", 3);\nvar out = get_mod_val(\"a\");\n", "out"),
                3, "get_mod_val reads the store");

            // Falls back to the timeline at the host's time.
            var timeline = TimelineOf("0,2,linear,0,10,bgalph,-1\n");
            host.Timeline = timeline;
            host.TimeMs = 500;
            RequireEqual(ValueWith(host, "::Main::\nvar out = get_mod_val(\"bgalph\");\n", "out"),
                5, "get_mod_val falls back to the timeline");

            // Proxy fields read their own track; fresh store so the write above cannot shadow it.
            var proxyHost = new CmpfScriptHost(new ModValueStore())
            {
                Timeline = TimelineOf("!proxies:3\n0,2,linear,0,10,prx,2\n"),
                TimeMs = 500,
            };
            RequireEqual(ValueWith(proxyHost, "::Main::\nvar out = get_mod_val(\"prx\", 2);\n",
                "out"), 5, "get_mod_val reads a proxy track");

            // Unknown names are reported, not silently zero.
            host.Timeline = timeline;
            ThrowsWith(host.Functions, "::Main::\nvar out = get_mod_val(\"nope\");\n",
                CmpfException.FuncExec, "unknown gimmick read");

            // End to end: script -> store -> a real sampler.
            var chainStore = new ModValueStore();
            var chainHost = new CmpfScriptHost(chainStore);
            var chainScript = Compile("::Main::\nset_mod_val(\"cover1\", 0.25);\n");
            CmpfInterpreter.Execute(chainScript, chainScript.Main,
                NewState(chainScript), chainHost.Functions);
            GimmickScreenCoverState screen = GimmickScreenCover.Sample(timeline, 500, 1.0,
                chainStore);
            RequireEqual(screen.FullCover, 0.25, "sampler sees the script value");

            // A script value shadows the timeline for that name.
            RequireEqual(ValueWith(host,
                "::Main::\nset_mod_val(\"bgalph\", 99);\nvar out = get_mod_val(\"bgalph\");\n",
                "out"), 99, "store shadows the timeline");
        }

        // ----------------------------------------------------------- scheduler

        /// <summary>Runs a host script: ::Init:: first when present, then ::Main::.</summary>
        static void RunScript(CmpfScriptHost host, string body)
        {
            CmpfScript script = Compile(body);
            CmpfState state = NewState(script);
            if (script.Init != null)
                CmpfInterpreter.Execute(script, script.Init, state, host.Functions);
            CmpfInterpreter.Execute(script, script.Main, state, host.Functions);
        }

        static void CheckScheduler()
        {
            VsmTimeline timeline = TimelineOf("");
            var store = new ModValueStore();
            var host = new CmpfScriptHost(store) { Timeline = timeline, TimeMs = 0 };

            // register_mod seeds a mod the timeline knows nothing about. It is an ::Init::-only
            // function, exactly like the reference's MPF_SCOPE.INIT registration.
            RunScript(host,
                "::Init::\nregister_mod(\"custom\", 5);\n::Main::\nvar idle = 1;\n");
            Require(store.TryRead("custom", out double custom), "register_mod seeded the store");
            RequireEqual(custom, 5, "register_mod default");
            RequireEqual(ValueWith(host, "::Main::\nvar out = get_mod_val(\"custom\");\n", "out"),
                5, "registered mod readable");

            // set_mod_val_at waits for its beat (120 BPM: beat 20 is 10000ms).
            RunScript(host, "::Main::\nset_mod_val_at(\"cover1\", 20, 7);\n");
            Require(host.Scheduler.PlannedWriteCount == 1, "write scheduled");
            host.Update(9000);
            Require(!store.TryRead("cover1", out _), "write not applied early");
            host.Update(10000);
            Require(store.TryRead("cover1", out double cover1), "write applied on time");
            RequireEqual(cover1, 7, "scheduled write value");
            Require(host.Scheduler.PlannedWriteCount == 0, "write removed after firing");

            // tween_mod_val starts at the current beat and eases over its duration.
            host.Reset();
            host.Update(0);
            RunScript(host, "::Main::\ntween_mod_val(\"cover2\", 2, \"linear\", 0, 10, -1);\n");
            host.Update(500);
            Require(store.TryRead("cover2", out double tweened), "tween wrote mid-way");
            RequireEqual(tweened, 5, "tween halfway value");
            host.Update(1000);
            store.TryRead("cover2", out tweened);
            RequireEqual(tweened, 10, "tween endpoint");
            Require(host.Scheduler.ActiveTweenCount == 0, "tween retired after its end");

            // tween_mod_val_at anchors on an explicit beat.
            host.Reset();
            var lateStore = new ModValueStore();
            var lateHost = new CmpfScriptHost(lateStore) { Timeline = timeline, TimeMs = 0 };
            RunScript(lateHost, "::Main::\ntween_mod_val_at(\"cover3\", 4, 2, \"linear\", 0, 10, -1);\n");
            lateHost.Update(1000);
            Require(!lateStore.TryRead("cover3", out _), "tween waits for its start beat");
            lateHost.Update(2500);   // beats 4..6 map to 2000..3000ms, so this is half way
            Require(lateStore.TryRead("cover3", out double late), "tween started");
            RequireEqual(late, 5, "tween value after start");

            // Tweens can target one proxy only.
            var proxyStore = new ModValueStore();
            var proxyHost = new CmpfScriptHost(proxyStore) { Timeline = timeline, TimeMs = 0 };
            RunScript(proxyHost,
                "::Main::\ntween_mod_val(\"prx\", 2, \"linear\", 0, 8, 2);\n");
            proxyHost.Update(500);
            Require(proxyStore.TryRead("prx", out double proxied, 2), "proxy tween wrote proxy 2");
            RequireEqual(proxied, 4, "proxy tween value");
            Require(!proxyStore.TryRead("prx", out _, CmpfScriptHost.GlobalProxy),
                "proxy tween left the global key alone");

            // An unknown easing is a NameError, like the reference raises.
            ThrowsWith(host.Functions,
                "::Main::\ntween_mod_val(\"cover1\", 2, \"nope\", 0, 1, -1);\n",
                CmpfException.Name, "unknown easing");

            // call_callback_mod queues a start trigger and an end trigger.
            var triggerHost = new CmpfScriptHost(new ModValueStore())
            {
                Timeline = timeline,
                TimeMs = 0,
            };
            RunScript(triggerHost, "::Main::\ncall_callback_mod(\"slash_anycol\", 1, 3, 4);\n");
            triggerHost.Update(0);
            Require(triggerHost.Scheduler.TryTakeTrigger(out CmpfTrigger trigger),
                "start trigger fired");
            Require(trigger.Name == "slash_anycol", "trigger name");
            Require(trigger.Phase == CmpfTriggerPhase.Start, "trigger phase");
            RequireEqual(trigger.DurationMs, 500, "trigger duration from beats");
            RequireEqual(trigger.Val1, 3, "trigger val1");
            RequireEqual(trigger.Val2, 4, "trigger val2");
            triggerHost.Update(500);                      // the end trigger is armed for start+duration
            Require(triggerHost.Scheduler.TryTakeTrigger(out CmpfTrigger end),
                "end trigger fired");
            Require(end.Phase == CmpfTriggerPhase.End, "end trigger phase");
            RequireEqual(end.TimeMs, 500, "end trigger time");

            // Unknown callback names are rejected.
            ThrowsWith(host.Functions,
                "::Main::\ncall_callback_mod(\"not_a_gimmick\", 1, 0, 0);\n",
                CmpfException.Name, "unknown callback mod");

            // R8 ordering: the scheduler writes first, the script wins afterwards.
            var orderStore = new ModValueStore();
            var orderHost = new CmpfScriptHost(orderStore) { Timeline = timeline, TimeMs = 0 };
            RunScript(orderHost, "::Main::\ntween_mod_val(\"cover1\", 4, \"linear\", 0, 10, -1);\n");
            orderHost.Update(500);                       // tween writes 2.5
            RunScript(orderHost, "::Main::\nset_mod_val(\"cover1\", 99);\n");
            orderStore.TryRead("cover1", out double ordered);
            RequireEqual(ordered, 99, "script write wins over the tween in the same frame");
        }

        // --------------------------------------------------------------- debug

        static void CheckDebugFunctions()
        {
            VsmTimeline timeline = TimelineOf("");
            var store = new ModValueStore();
            var host = new CmpfScriptHost(store) { Timeline = timeline, TimeMs = 1000 };
            var lines = new List<string>();
            host.LogLine = lines.Add;

            // write_log forwards the value through the host sink, formatting numbers like to_str.
            RunScript(host, "::Main::\nwrite_log(str_cat(\"value=\", to_str(2.5)));\n");
            Require(lines.Count == 1, "write_log produced one line, got " + lines.Count);
            Require(lines[0] == "value=2.5", "write_log text, got '" + lines[0] + "'");

            // short_msg queues messages and expires them.
            RunScript(host, "::Main::\nshort_msg(\"hello\");\n");
            Require(host.Messages.Count == 1, "short_msg queued a message");
            Require(host.Messages[0].Text == "hello", "short_msg text");
            RequireEqual(host.Messages[0].OffscreenFraction(1150), 0.125, "cubic slide in");
            host.Update(1500);
            RequireEqual(host.Messages[0].OffscreenFraction(1500), 0, "dialog stays at its destination");
            host.Update(4550);
            RequireEqual(host.Messages[0].OffscreenFraction(4550), 0.125, "cubic slide out");
            host.Update(4800);
            Require(host.Messages.Count == 0, "dialog expired after the slide out");

            // Later messages wait for a slot instead of evicting visible dialogs.
            RunScript(host, "::Main::\nshort_msg(\"m0\");\n");
            host.Update(4900);
            for (int i = 1; i < 6; i++)
                RunScript(host, "::Main::\nshort_msg(\"m" + i + "\");\n");
            Require(host.Messages.Count == CmpfMessageQueue.MaxMessages,
                "message window is capped at " + CmpfMessageQueue.MaxMessages);
            Require(host.Messages[0].Text == "m0", "first visible dialog stays in place");
            host.Update(8600);
            Require(host.Messages[0].Text == "m1" && host.Messages[0].Slot == 1,
                "other dialogs keep their slots");
            var next = host.Messages[host.Messages.Count - 1];
            Require(next.Text == "m4" && next.Slot == 0 && next.StartedAtMs == 8600,
                "first waiting message gets the free slot and starts its own animation");
            host.Reset();
            host.Update(13000);
            Require(host.Messages.Count == 0, "chart reset clears visible and waiting messages");
        }
        // ----------------------------------------------------------- callbacks

        static void CheckCallbackConsumers()
        {
            VsmTimeline timeline = TimelineOf("");

            // sc_firework: value1 is the climb in beats, value2 the burst height.
            FireworkPlan immediate = FireworkGimmick.CreateScripted(timeline, 1000, 0, 50, 7u);
            RequireEqual(immediate.LaunchMs, 1000, "firework launch time");
            RequireEqual(immediate.BurstMs, 1000, "climb 0 bursts immediately");
            RequireEqual(immediate.TargetY, 50, "burst height comes from value2");
            Require(immediate.X >= 10 && immediate.X <= 310, "launch x inside the strip");

            FireworkPlan climbing = FireworkGimmick.CreateScripted(timeline, 1000, 1, 0, 9u);
            RequireEqual(climbing.FlightEndMs, 1500, "one beat of flight at 120 BPM");
            Require(climbing.BurstMs >= 1500, "burst happens after the flight ends");
            Require(climbing.TargetY >= 20 && climbing.TargetY <= 90,
                "non-positive value2 picks the random height range");

            // sg_endblip: a script spawn lights the curtain, a later destroy clears it.
            Require(GimmickEndBlip.TrySample(timeline, 1500, out float scale, 1000),
                "scripted spawn is visible");
            Require(scale > 0f, "curtain has height right after the spawn");
            Require(!GimmickEndBlip.TrySample(timeline, 1500, out _, 1000, 1200),
                "a later destroy hides the curtain");
            Require(!GimmickEndBlip.TrySample(timeline, 1500, out _),
                "no trigger means no curtain");
            Require(GimmickEndBlip.TrySample(timeline, 2500, out float late, 1000),
                "still sampled after the close");
            Require(late < 1f, "curtain has collapsed by then, got " + late);
        }
        // ------------------------------------------------------------- input

        sealed class FakeInput : ICmpfInput
        {
            public bool Pressed, Released, Held;
            public bool Key, Mouse, Wheel;
            public int LastLane = -1, LastKey = -1, LastState = -1, LastButton = -1;

            public bool LanePressed(int lane) { LastLane = lane; return Pressed; }
            public bool LaneReleased(int lane) { LastLane = lane; return Released; }
            public bool LaneHeld(int lane) { LastLane = lane; return Held; }

            public bool KeyState(int keyCode, int state)
            {
                LastKey = keyCode;
                LastState = state;
                return Key;
            }

            public bool MouseButton(int button, int state)
            {
                LastButton = button;
                LastState = state;
                return Mouse;
            }

            public bool WheelUp() => Wheel;
            public bool WheelDown() => Wheel;

            public void MousePosition(out double x, out double y)
            {
                x = 12;
                y = 34;
            }
        }

        sealed class FakeJudge : ICmpfJudge
        {
            public readonly int[] Counts = new int[5];
            public readonly PlaySession Session = new PlaySession();
            public int LastType = -1, LastCount;
            public bool LastEarly;

            public double JudgeCount(int type) => Counts[Math.Clamp(type, 0, 4)];

            public void AddJudgeCount(int type, int count, bool early)
            {
                LastType = type;
                LastCount = count;
                LastEarly = early;
                Counts[Math.Clamp(type, 0, 4)] += count;
            }

            public double Combo { get; set; } = 7;
            public double MaxCombo { get; set; } = 9;

            public double Score(bool minus) => minus ? 2 : 1;
            public double ScoreEx => 3 * Counts[0] + 2 * Counts[1] + Counts[2];

            public void SetJudgeWindow(int slot, double milliseconds)
                => Session.SetJudgeWindow(slot, milliseconds);

            public void ResetJudgeWindows() => Session.ResetJudgeWindows();
        }

        static void CheckInputAndJudge()
        {
            VsmTimeline timeline = TimelineOf("");
            var store = new ModValueStore();
            var host = new CmpfScriptHost(store) { Timeline = timeline, TimeMs = 0 };

            // Without a session the calls fail loudly instead of returning zero.
            ThrowsWith(host.Functions, "::Main::\nvar out = input_lane_check(0);\n",
                CmpfException.FuncExec, "no input available");
            ThrowsWith(host.Functions, "::Main::\nvar out = get_combo();\n",
                CmpfException.FuncExec, "no judge available");

            var input = new FakeInput
            {
                Pressed = true, Released = true, Held = true,
                Key = true, Mouse = true, Wheel = true,
            };
            var judge = new FakeJudge();
            host.Input = input;
            host.Judge = judge;

            RequireEqual(ValueWith(host, "::Main::\nvar out = input_lane_check_pressed(2);\n",
                "out"), 1, "lane pressed");
            Require(input.LastLane == 2, "lane index forwarded");
            RequireEqual(ValueWith(host, "::Main::\nvar out = input_lane_check(3);\n", "out"), 1,
                "lane held");

            RequireEqual(ValueWith(host,
                "::Main::\nvar out = input_keyboard_check_key(2, 32);\n", "out"), 1, "raw key");
            Require(input.LastKey == 32 && input.LastState == 2, "key code and state forwarded");

            RequireEqual(ValueWith(host, "::Main::\nvar out = input_check_mouse(0, 1);\n", "out"),
                1, "mouse button");
            Require(input.LastButton == 1, "mouse button forwarded");

            RequireEqual(ValueWith(host,
                "::Main::\nvar p = get_mouse_pos();\nvar out = p[0] + p[1];\n", "out"), 46,
                "mouse position array");
            RequireEqual(ValueWith(host, "::Main::\nvar out = mouse_wheel_up();\n", "out"), 1,
                "wheel up");

            // Judge reads and writes.
            judge.Counts[1] = 4;
            RequireEqual(ValueWith(host, "::Main::\nvar out = get_judge_cnt(1);\n", "out"), 4,
                "judge count");
            RequireEqual(ValueWith(host, "::Main::\nvar out = get_combo() + get_max_combo();\n",
                "out"), 16, "combo and max combo");
            RequireEqual(ValueWith(host, "::Main::\nvar out = get_score(0) + get_score(1);\n",
                "out"), 3, "score and deducted score");
            RequireEqual(ValueWith(host, "::Main::\nvar out = get_score_ex();\n", "out"), 8,
                "score ex");

            // The judge writers are HIGH_RISK, so the script has to declare that tier.
            const string highRisk = "#RISK_LEVEL = HIGH_RISK\n";
            RunScript(host, highRisk + "::Main::\nadd_judge_cnt(1, 2, 1);\n");
            Require(judge.LastType == 1 && judge.LastCount == 2 && judge.LastEarly,
                "add_judge_cnt forwards type, count and side");
            RequireEqual(judge.Counts[1], 6, "add_judge_cnt applied");

            RunScript(host, highRisk + "::Main::\nset_judge_timing(1.9, 55);\n"
                + "set_judge_timing(0, 0);\nset_judge_timing(3, -1);\nset_judge_timing(5, 99);\n");
            RequireEqual(judge.Session.JudgeWindow(0), 0, "set_judge_timing keeps a zero window");
            RequireEqual(judge.Session.JudgeWindow(1), 55, "set_judge_timing uses an integer index");
            RequireEqual(judge.Session.JudgeWindow(2), 110, "set_judge_timing only writes its slot");
            RequireEqual(judge.Session.JudgeWindow(3), -1, "set_judge_timing keeps a negative window");
            RequireEqual(judge.Session.JudgeWindow(4), 200, "slot 5 does not widen the miss window");
            ThrowsWith(host.Functions, highRisk + "::Main::\nset_judge_timing(-1, 55);\n",
                CmpfException.FuncExec, "negative timing array index");

            RunScript(host, highRisk + "::Main::\nset_judge_timing(1, 0);\nset_judge_timing(2, 0);\n"
                + "set_judge_timing(3, 0);\nset_judge_timing(4, 1);\n");
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 500, Type = 0, Lane = 0 });
            chart.Events.Add(new VscEvent { Ms = 500, Type = 2, Lane = 1, End = 750 });
            judge.Session.Build(chart, 120);
            judge.Session.Autoplay = true;
            judge.Session.Update(516, null, null);
            judge.Session.Update(766, null, null);
            Require(judge.Session.Acrit == judge.Session.NoteCount && judge.Session.Miss == 0,
                "autoplay still hits notes when a frame crosses a zero or one millisecond window");

            RunScript(host, highRisk + "::Main::\nreset_judge_timing();\n");
            RequireEqual(judge.Session.JudgeWindow(0), 35, "reset_judge_timing restores acrit");
            RequireEqual(judge.Session.JudgeWindow(1), 70, "reset_judge_timing restores crit");
            RequireEqual(judge.Session.JudgeWindow(3), 150, "reset_judge_timing restores good");

            ThrowsWith(host.Functions, "::Main::\nvar out = get_judge_cnt(9);\n",
                CmpfException.FuncExec, "judge type out of range");
            ThrowsWith(host.Functions, "::Main::\nvar out = input_lane_check(5);\n",
                CmpfException.FuncExec, "lane out of range");
        }
        // ------------------------------------------------------------- recolor

        static void CheckRecolor()
        {
            var store = new ModValueStore();
            var random = new System.Random(1234);

            Require(Play.GimmickRecolor.Trigger(store, random), "recolor trigger accepted");
            Require(store.TryRead(Play.GimmickRecolor.ScriptHueKey, out double hue),
                "trigger wrote the hue key");
            Require(hue >= 0 && hue <= 255, "hue in range, got " + hue);

            // The stored hue wins over the chart value and over the default.
            VsmTimeline timeline = TimelineOf("0,0,linear,0,1,recolor,-1\n");
            RequireEqual(Play.GimmickRecolor.HueAt(timeline, 100, store), hue,
                "stored hue wins");
            Require(Play.GimmickRecolor.HueAt(timeline, 100) != -1,
                "chart-driven hue still resolves without a store");

            // Two triggers with different seeds generally differ; both stay in range.
            var other = new ModValueStore();
            Play.GimmickRecolor.Trigger(other, new System.Random(99));
            other.TryRead(Play.GimmickRecolor.ScriptHueKey, out double second);
            Require(second >= 0 && second <= 255, "second hue in range");
        }
        // ---------------------------------------------------------------- skin

        static void CheckSkinChange()
        {
            var view = new InfinityCreating.View.NoteSkinView();
            VsmTimeline timeline = TimelineOf("");

            // Baseline: no chart events, no script trigger.
            view.Sample(timeline, 0, true);
            Require(view.Skin == 0, "skin starts at 0");

            // A script trigger applies on the next sample.
            Require(view.TriggerSkinChange(2, 100, true), "script trigger accepted");
            view.Sample(timeline, 200, true);
            Require(view.Skin == 2, "script skin applied, got " + view.Skin);

            // ENABLE_SKIN_CHANGE off means the trigger is refused.
            Require(!view.TriggerSkinChange(3, 300, false), "disabled skin change is refused");

            // A newer chart event wins over the earlier script write.
            VsmTimeline chartSkinned = TimelineOf("10,0,linear,0,1,changeskin,-1\n");
            view.Sample(chartSkinned, 6000, true);
            Require(view.Skin == 1, "chart event wins after the script, got " + view.Skin);

            // Out of range ids are refused.
            Require(!view.TriggerSkinChange(9, 200, true), "skin id out of range is refused");
            Require(!view.TriggerSkinChange(-1, 200, true), "negative skin id is refused");

            const string allison = "chorus_greenleft_overlay";
            view.Mods = new ModValueStore();
            view.Mods.Write(allison, 0.001);
            view.Sample(chartSkinned, 6000, true);
            Require(view.Green > 0 && view.AllisonMix == 0,
                "lane overlay uses raw alpha while notes stay normal below the first mark");
            view.Mods.Write(allison, 0.5);
            view.Sample(chartSkinned, 6010, true);
            view.Mods.Write(allison, 0.501);
            view.Sample(chartSkinned, 6020, true);
            Require(view.Green > 0.5f && view.AllisonMix == 0.5f,
                "note bake keeps its alpha until the quantized mark changes");
            view.Mods.Write(allison, 0.999);
            view.Sample(chartSkinned, 6030, true);
            Require(view.Green < 1 && view.AllisonMix == 1,
                "mark 255 switches to native Allison sprites");
            view.Mods.Write(allison, 0);
            view.Sample(chartSkinned, 6040, true);
            Require(view.Green == 0 && view.AllisonMix == 0 && view.Skin == 1,
                "zero restores the selected chart skin");
        }
        // -------------------------------------------------------------- runner

        static string WriteScript(string directory, string fileName, string body)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, fileName);
            File.WriteAllText(path, body);
            return path;
        }

        static VsmTimeline MpfTimeline(string rows)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            return VsmTimeline.Parse("!obj:obj_custom_gimmick\nmpf\n" + rows + "\n", chart, 120);
        }

        static void CheckRunner()
        {
            Require(CmpfScriptLibrary.TrySplitName("ENCORE.wave.vsmpf", out string diff,
                out string name) && diff == "ENCORE" && name == "wave", "split difficulty file");
            Require(CmpfScriptLibrary.TrySplitName("GLOBAL.a.vsmpf", out diff, out name)
                && diff == "GLOBAL" && name == "a", "split global file");
            Require(!CmpfScriptLibrary.TrySplitName("wave.vsmpf", out _, out _),
                "reject a file without a difficulty");
            Require(!CmpfScriptLibrary.TrySplitName(".wave.vsmpf", out _, out _),
                "reject an empty difficulty");
            Require(!CmpfScriptLibrary.TrySplitName("ENCORE.wave.txt", out _, out _),
                "reject a non-vsmpf file");

            string root = Path.Combine(Path.GetTempPath(),
                "cmpf-diag-" + Guid.NewGuid().ToString("N"));
            string scriptDir = Path.Combine(root, CmpfScriptLibrary.FolderName);
            try
            {
                WriteScript(scriptDir, "GLOBAL.pulse.vsmpf",
                    "::Main::\nset_mod_val(\"cover1\", -999);\n");
                WriteScript(scriptDir, "ENCORE.pulse.vsmpf",
                    "::Main::\nset_mod_val(\"cover1\", 999);\n");
                WriteScript(scriptDir, "GLOBAL.lifecycle.vsmpf",
                    "::Init::\nset_mod_val(\"cover2\", get_mod_val(\"cover2\") + 1);\n"
                    + "::Main::\nset_mod_val(\"cover1\", beat);\n"
                    + "::Finish::\nset_mod_val(\"cover1\", -1);\n");
                WriteScript(scriptDir, "GLOBAL.once.vsmpf",
                    "#REFRESH_ON_EACH_RUN = false\n"
                    + "::Init::\nset_mod_val(\"cover2\", get_mod_val(\"cover2\") + 1);\n"
                    + "::Main::\nset_mod_val(\"cover1\", beat);\n");
                WriteScript(scriptDir, "GLOBAL.onlyglobal.vsmpf",
                    "::Main::\nset_mod_val(\"cover3\", 7);\n");
                WriteScript(scriptDir, "OTHER.other.vsmpf",
                    "::Main::\nset_mod_val(\"cover3\", 8);\n");

                CmpfScriptLibrary library = CmpfScriptLibrary.Load(root, "ENCORE");
                Require(library.TryGet("pulse", out CmpfScriptLibrary.Entry pulse),
                    "script looked up by name");
                Require(pulse.Path.EndsWith("ENCORE.pulse.vsmpf", StringComparison.Ordinal),
                    "difficulty file overrides GLOBAL");
                Require(library.TryGet("onlyglobal", out _), "GLOBAL file is available");
                Require(!library.TryGet("other", out _), "other difficulty is not registered");

                // Interval gating, Init on entry and Finish on exit.
                var store = new ModValueStore();
                store.Write("cover2", 0);
                var runner = new CmpfRunner(library, new CmpfScriptHost(store));
                VsmTimeline timeline = MpfTimeline("10,20,lifecycle");

                runner.Update(timeline, 2500);      // beat 5: before the window
                Require(runner.ActiveIntervals == 0, "no interval before the window");
                Require(!store.TryRead("cover1", out _), "script did not run before the window");

                runner.Update(timeline, 7500);      // beat 15: inside
                Require(runner.ActiveIntervals == 1, "interval active inside the window");
                Require(store.TryRead("cover2", out double inits), "init counter present");
                RequireEqual(inits, 1, "init ran on entry");
                Require(store.TryRead("cover1", out double cover1), "main wrote");
                RequireEqual(cover1, 15, "main saw the current beat");

                runner.Update(timeline, 12500);     // beat 25: after the window
                Require(runner.ActiveIntervals == 0, "interval inactive after the window");
                Require(store.TryRead("cover1", out cover1), "finish wrote");
                RequireEqual(cover1, -1, "finish ran on exit");

                runner.Update(timeline, 7500);      // re-enter
                store.TryRead("cover2", out inits);
                RequireEqual(inits, 2, "default refresh re-runs init on every entry");

                // REFRESH_ON_EACH_RUN=false initialises once and keeps the variables.
                var onceStore = new ModValueStore();
                onceStore.Write("cover2", 0);
                var onceRunner = new CmpfRunner(library, new CmpfScriptHost(onceStore));
                VsmTimeline onceTimeline = MpfTimeline("10,20,once");
                onceRunner.Update(onceTimeline, 7500);
                onceRunner.Update(onceTimeline, 12500);
                onceRunner.Update(onceTimeline, 7500);
                onceStore.TryRead("cover2", out inits);
                RequireEqual(inits, 1, "REFRESH_ON_EACH_RUN=false initialises once");

                // The difficulty override actually reaches the store.
                var pulseStore = new ModValueStore();
                var pulseRunner = new CmpfRunner(library, new CmpfScriptHost(pulseStore));
                pulseRunner.Update(MpfTimeline("10,20,pulse"), 7500);
                Require(pulseStore.TryRead("cover1", out cover1), "pulse wrote");
                RequireEqual(cover1, 999, "difficulty script ran");

                var missHost = new CmpfScriptHost(new ModValueStore());
                var missingLog = new List<string>();
                var missRunner = new CmpfRunner(library, missHost) { Log = missingLog.Add };
                VsmTimeline missTimeline = MpfTimeline("0,100,absent\n0,100,quake");
                missRunner.Update(missTimeline, 1000);
                missRunner.Update(missTimeline, 1500);
                Require(missRunner.Errors.Count == 0, "a missing script is not a runtime error");
                Require(missingLog.Count == 1 && missingLog[0] ==
                    "[Infinity/Creating] cmpf: no script file for 'absent'", "missing file log format");
                Require(missHost.Messages.Count == 1 && missHost.Messages[0].Text ==
                    "script absent: [NameError] at line 0.", "one dialog for a missing script");

                // An erroring script is disabled, reported once, logged to the runtime log and
                // shown as the reference's on-screen dialog line.
                WriteScript(scriptDir, "GLOBAL.boom.vsmpf", "::Main::\nvar bad = 1 / 0;\n");
                CmpfScriptLibrary boomLibrary = CmpfScriptLibrary.Load(root, "ENCORE");
                var boomHost = new CmpfScriptHost(new ModValueStore());
                var runtimeLog = new List<string>();
                var boomRunner = new CmpfRunner(boomLibrary, boomHost) { ErrorLog = runtimeLog.Add };
                VsmTimeline boomTimeline = MpfTimeline("0,100,boom");
                boomRunner.Update(boomTimeline, 1000);
                boomRunner.Update(boomTimeline, 1500);
                Require(boomRunner.Errors.Count == 1,
                    "error reported once, got " + boomRunner.Errors.Count);
                Require(boomRunner.DisabledScripts == 1, "script disabled after the error");
                Require(runtimeLog.Count == 1, "runtime log got one line, got " + runtimeLog.Count);
                Require(runtimeLog[0].Contains("[ZeroDivisionError]"),
                    "runtime log names the error type: " + runtimeLog[0]);
                Require(boomHost.Messages.Count == 1, "error raised one on-screen message, got "
                    + boomHost.Messages.Count);
                Require(boomHost.Messages[0].Text ==
                    "script boom: [ZeroDivisionError] at line 2.",
                    "dialog text, got '" + boomHost.Messages[0].Text + "'");

                WriteScript(scriptDir, "GLOBAL.invalid.vsmpf", "::Main::\nvar = 1;\n");
                var invalidHost = new CmpfScriptHost(new ModValueStore());
                var invalidRunner = new CmpfRunner(CmpfScriptLibrary.Load(root, "ENCORE"), invalidHost);
                VsmTimeline invalidTimeline = MpfTimeline("0,100,invalid");
                invalidRunner.Update(invalidTimeline, 1000);
                invalidRunner.Update(invalidTimeline, 1500);
                Require(invalidRunner.DisabledScripts == 1 && invalidHost.Messages.Count == 1
                    && invalidHost.Messages[0].Text == "script invalid: [SyntaxError] at line 2.",
                    "a parse failure raises a one-time dialog without running the script");
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch { /* the assertion result is what matters */ }
            }
        }
        // ------------------------------------------------------------ key mapping

        /// <summary>
        /// Charts pass GameMaker key codes, so every one of them has to land on a Unity key.
        /// These are the codes the shipped charts actually use (vk_shift, ord("M"), arrows).
        /// </summary>
        static void CheckKeyMap()
        {
            RequireKey(16, KeyCode.LeftShift, "vk_shift");
            RequireKey(16, KeyCode.RightShift, "vk_shift right");
            RequireKey(77, KeyCode.M, "ord(\"M\")");
            RequireKey(76, KeyCode.L, "ord(\"L\")");
            RequireKey(80, KeyCode.P, "ord(\"P\")");
            RequireKey(65, KeyCode.A, "ord(\"A\")");
            RequireKey(48, KeyCode.Alpha0, "ord(\"0\")");
            RequireKey(32, KeyCode.Space, "vk_space");
            RequireKey(38, KeyCode.UpArrow, "vk_up");
            RequireKey(40, KeyCode.DownArrow, "vk_down");
            RequireKey(13, KeyCode.Return, "vk_return");
            RequireKey(112, KeyCode.F1, "vk_f1");
            RequireKey(123, KeyCode.F12, "vk_f12");
            RequireKey(96, KeyCode.Keypad0, "vk_numpad0");
            RequireKey(110, KeyCode.KeypadPeriod, "vk_decimal");
            RequireKey(273, KeyCode.UpArrow, "a Unity-native code still maps");

            Require(!CmpfKeyMap.TryMap(-1, out _, out _), "vk_nokey maps to nothing");
            Require(!CmpfKeyMap.TryMap(9999, out _, out _), "an unknown code maps to nothing");
        }

        static void RequireKey(int code, KeyCode expected, string label)
        {
            Require(CmpfKeyMap.TryMap(code, out KeyCode primary, out KeyCode secondary),
                label + ": no mapping for " + code);
            Require(primary == expected || secondary == expected,
                label + ": expected " + expected + ", got " + primary + "/" + secondary);
        }

        /// <summary>
        /// Runs a shipped chart's Shift+key handler end to end when that chart is on this machine:
        /// parse the real .vsmpf, feed a held Shift and a pressed M, and expect a message queued.
        /// Skipped (not failed) when the chart is absent.
        /// </summary>
        static void CheckChartShiftHandler()
        {
            const string path =
                @"D:\Steam\steamapps\common\vividstasis\Custom Songs\blastprocessing_davidjiang\cmpf\GLOBAl.randmsg.vsmpf";
            if (!File.Exists(path)) return;

            CmpfScript script = CmpfParser.Parse(File.ReadAllText(path), "randmsg");
            var host = new CmpfScriptHost(new ModValueStore())
            {
                // Shift held, M pressed: exactly what the chart's Shift+M branch asks for.
                Input = new FakeShiftInput(),
                GameVars = new FakeGameVars(),
                Judge = new FakeJudge(),
                Timeline = TimelineOf(""),
                TimeMs = 0,
                // The script reads scrollspeed on entry; the game supplies it the same way.
                ModDefault = name => string.Equals(name, "scrollspeed",
                    StringComparison.OrdinalIgnoreCase)
                    ? Play.NoteMotion.SpeedToScroll(1)
                    : (double?)null,
            };
            CmpfState state = NewState(script);
            CmpfInterpreter.Execute(script, script.Init, state, host.Functions);
            CmpfInterpreter.Execute(script, script.Main, state, host.Functions);

            Require(host.Messages.Count > 0,
                "the chart's Shift+M branch produced a message");
        }

        static void CheckChartRandomSlash()
        {
            const string song = "blastprocessing_davidjiang";
            if (!File.Exists(Path.Combine(ChartLibrary.DefaultRoot, song, "Finale.vsm"))) return;

            var clock = new SongClock();
            var app = new AppController(ChartLibrary.DefaultRoot, clock);
            app.CmpfHost.Input = new FakeShiftInput();
            app.Boot(song, "Finale");
            Require(app.StartPlay(), "blastprocessing chart loaded for randomslash");
            Require(!app.Vsm.HasTrack(SlashGimmick.AnyColorFlag),
                "randomslash fixture has no slash_anycol timeline track");

            var parent = new GameObject("randomslash-test");
            try
            {
                var layer = new View.GimmickSlashLayer(parent.transform) { Mods = app.Mods };
                layer.SetVisible(true);
                var noInput = new bool[4];
                void Step(double beat)
                {
                    clock.Seek(app.Vsm.TimeAtBeat(beat));
                    app.Update(0, noInput, noInput);
                    layer.Render(app.Vsm, app.VisualTimeMs, app.AnyColorSlashRequested);
                }

                Step(133.01);
                Require(!app.AnyColorSlashRequested, "randomslash initially waits for the next frame");
                Step(133.02);
                Require(app.AnyColorSlashRequested && layer.ActiveCount == 1,
                    "randomslash spawns a slash from set_mod_val without a VSM track");
                Require(app.Mods.TryRead("set_slash_col", out double color)
                    && parent.GetComponentInChildren<LineRenderer>().startColor ==
                        (Color)SlashGimmick.Color((int)color, false),
                    "the slash uses the same frame's scripted color");
                Step(133.1);
                Require(!app.AnyColorSlashRequested && layer.ActiveCount == 1
                    && app.Mods.TryRead(SlashGimmick.AnyColorFlag, out double flag) && flag == 0,
                    "the flag is consumed once between script writes");
                Step(133.52);
                Require(app.AnyColorSlashRequested && layer.ActiveCount == 2,
                    "writing 1 again can spawn a second slash");

                Require(app.Restart(), "blastprocessing restarted in the low-detail fixture");
                app.Mods.Write("textY_text1", 133);
                Step(133.01);
                Step(133.52);
                Require(!app.AnyColorSlashRequested && layer.ActiveCount == 0
                    && app.Mods.TryRead("notealp", out double alpha) && alpha == 0.95,
                    "the original low-detail branch still skips the slashes");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        /// <summary>Reports Shift held and M pressed, everything else up.</summary>
        sealed class FakeShiftInput : ICmpfInput
        {
            public bool LanePressed(int lane) => false;
            public bool LaneReleased(int lane) => false;
            public bool LaneHeld(int lane) => false;

            public bool KeyState(int keyCode, int state)
                => CmpfKeyMap.TryMap(keyCode, out KeyCode primary, out KeyCode secondary)
                   && (primary == KeyCode.LeftShift || secondary == KeyCode.LeftShift
                       || primary == KeyCode.RightShift)
                       ? state == 2
                       : state == 0 && primary == KeyCode.M;

            public bool MouseButton(int button, int state) => false;
            public bool WheelUp() => false;
            public bool WheelDown() => false;

            public void MousePosition(out double x, out double y)
            {
                x = 160;
                y = 90;
            }
        }

        // ------------------------------------------------------------ permissions

        sealed class FakeGameVars : ICmpfGameVars
        {
            public bool TryReadGlobal(string name, out CmpfValue value)
            {
                value = name == "music_speed" ? CmpfValue.FromNumber(1.5) : CmpfValue.Undefined;
                return name == "music_speed";
            }

            public bool TryReadInstance(string objectName, string name, int index,
                out CmpfValue value)
            {
                value = CmpfValue.Undefined;
                return false;
            }
        }

        static void CheckPermissions()
        {
            var host = new CmpfScriptHost(new ModValueStore())
            {
                Timeline = TimelineOf(""),
                Judge = new FakeJudge(),
                GameVars = new FakeGameVars(),
            };

            // register_mod is ::Init::-only.
            ThrowsWith(host.Functions, "::Main::\nregister_mod(\"a\", 1);\n",
                CmpfException.Permission, "register_mod outside ::Init::");
            RunScript(host, "::Init::\nregister_mod(\"b\", 2);\n::Main::\nvar idle = 1;\n");

            // HIGH_RISK functions need the matching metadata.
            ThrowsWith(host.Functions, "::Main::\nadd_judge_cnt(1, 1, 0);\n",
                CmpfException.Permission, "add_judge_cnt without RISK_LEVEL");
            ThrowsWith(host.Functions, "::Main::\nset_judge_timing(0, 40);\n",
                CmpfException.Permission, "set_judge_timing without RISK_LEVEL");
            RunScript(host, "#RISK_LEVEL = HIGH_RISK\n::Main::\nset_judge_timing(0, 40);\n");

            // RISK functions need RISK, and SAFE cannot reach them either way.
            ThrowsWith(host.Functions, "::Main::\nvar out = get_game_var_global(\"x\");\n",
                CmpfException.Permission, "get_game_var_global without RISK_LEVEL");
            RequireEqual(ValueWith(host,
                "#RISK_LEVEL = RISK\n::Main::\nvar out = get_game_var_global(\"music_speed\");\n",
                "out"), 1.5, "get_game_var_global with RISK_LEVEL = RISK");

            // SAFE functions stay callable from every script.
            RunScript(host, "#RISK_LEVEL = SAFE\n::Main::\nshort_msg(\"safe\");\n");
            Require(host.Messages.Count == 1, "SAFE script may call short_msg");
            Require(host.Messages[0].Text == "safe", "SAFE message text");
        }

        static void CheckGameVariables()
        {
            string root = Path.Combine(Path.GetTempPath(), "cmpf-vars-" + Guid.NewGuid().ToString("N"));
            string song = Path.Combine(root, "Pack", "Probe");
            try
            {
                Directory.CreateDirectory(song);
                File.WriteAllText(Path.Combine(song, "info.json"), "{\"chart_id\":\"probe-id\"}");
                File.WriteAllText(Path.Combine(song, "shatterinfo.json"),
                    "{\"chart_id\":\"probe-shatter-id\",\"difficulty_name\":\"SHATTER\"}");
                File.WriteAllText(Path.Combine(song, "ENCORE.vsc"),
                    "0,3,0,b:120\n100,0,0\n1000,3,0,b:180\n3000,0,1\n");
                File.WriteAllText(Path.Combine(song, "SHATTER.vsc"), "100,0,0\n");
                File.WriteAllText(Path.Combine(song, "ENCORE.vsm"),
                    "!obj:obj_custom_gimmick\n1,0,linear,0.4,0.4,bgalph,-1\n");
                File.WriteAllText(Path.Combine(song, "ENCORE_cgmk_config.json"),
                    "{\"ENABLE_SKIN_CHANGE\":true}");
                var clock = new SongClock();
                var log = new List<string>();
                var app = new AppController(root, clock) { Log = log.Add };
                app.ApplyPlaySettings(new AppSettings
                {
                    TimingOffsetMs = 50,
                    VisualOffsetMs = 25,
                    MusicVolume = 38,
                    NoteSpeed = 7,
                    FrameRateIndex = 5,
                });
                app.Boot();
                Require(app.StartPlay(), "game variables fixture loaded");
                const string risk = "#RISK_LEVEL = RISK\n::Main::\n";
                var host = app.CmpfHost;
                RequireEqual(ValueWith(host, risk
                    + "var out = get_game_var_global(\"gamefps\") == 144"
                    + " && get_game_var_global(\"op_fpscap\") == 5"
                    + " && get_game_var_global(\"op_music_volume\") == 0.38"
                    + " && get_game_var_global(\"op_note_speed\") == 7"
                    + " && get_game_var_global(\"ch_load\") == \"probe-id\""
                    + " && get_game_var_global(\"df_load\") == \"ENCORE\";\n", "out"),
                    1, "game variables use applied settings and the loaded chart");

                clock.Seek(1050);
                RequireEqual(ValueWith(host, risk
                    + "var out = get_game_var_instance(\"cc\", \"currentms\", 0);\n", "out"),
                    1050, "cc.currentms uses the raw song clock");
                RequireEqual(ValueWith(host, risk
                    + "var out = get_game_var_instance(\"cc\", \"currentbeataccurate\", 0);\n", "out"),
                    1.95, "cc.currentbeataccurate uses the offset-adjusted beat");
                RequireEqual(ValueWith(host, risk
                    + "var out = get_game_var_instance(\"cc\", \"bpm\", 0) == 120"
                    + " && get_game_var_instance(\"cc\", \"ENABLE_SKIN_CHANGE\", 0) == 1"
                    + " && get_game_var_instance(\"cc\", \"mod_bgalph\", 0) == 0.4;\n", "out"),
                    1, "cc exposes visual BPM, configuration and timeline mods");
                app.Mods.Write("bgalph", 0.65);
                RequireEqual(ValueWith(host, risk
                    + "var out = get_game_var_instance(\"cc\", \"mod_bgalph\", 0);\n", "out"),
                    0.65, "cc.mod_ reads the script override before the timeline");

                app.AddJudgeCount(0, 1, false);
                app.AddJudgeCount(2, 1, true);
                app.SetJudgeWindow(0, 20);
                RequireEqual(ValueWith(host, risk
                    + "var windows = get_game_var_instance(\"cc\", \"timings\", 0);\n"
                    + "var original = windows[0];\nwindows[0] = 3;\n"
                    + "var accuracy = get_game_var_global(\"accuracy\");\n"
                    + "var out = original == 20 && array_length(windows) == 5"
                    + " && struct_get(accuracy, \"value\") == 87.5"
                    + " && get_game_var_global(\"currentcombo\") == 2"
                    + " && get_game_var_global(\"count_early_great\") == 1"
                    + " && get_game_var_global(\"currentscore\") == 880000;\n", "out"),
                    1, "game variables expose live judgement and scoring data");
                RequireEqual(app.Session.JudgeWindow(0), 20, "timings is a read-only snapshot");

                string fallback = risk + "var out = get_game_var_global(\"profile_field\")"
                    + " + get_game_var_global(\"PROFILE_FIELD\")"
                    + " + get_game_var_instance(\"cc\", \"song_speed\", 1) + 1;\n";
                log.Clear();
                RequireEqual(ValueWith(host, fallback, "out"), 1,
                    "unavailable variables return zero without stopping the script");
                Require(log.Count == 2 && log[0].Contains("global.profile_field")
                    && log[1].Contains("cc[1].song_speed"), "one warning per unavailable lookup");
                RequireEqual(ValueWith(host, risk
                    + "var out = str_cat(\"x\", get_game_var_global(\"name\")) == \"x\""
                    + " && get_game_var_global(\"battery\") == 100;\n", "out"), 1,
                    "profile placeholders keep their original types and defaults");
                Require(app.Restart(), "game variables fixture restarted");
                log.Clear();
                ValueWith(host, fallback, "out");
                Require(log.Count == 2, "chart restart resets warning deduplication");
                ThrowsWith(host.Functions,
                    "::Main::\nget_game_var_instance(\"cc\", \"currentms\", 0);\n",
                    CmpfException.Permission, "instance reads require RISK");
                app.SelectDifficulty(1);
                Require(app.Restart(), "game variables fixture loaded alternate difficulty");
                RequireEqual(ValueWith(host, risk
                    + "var out = get_game_var_global(\"ch_load\") == \"probe-shatter-id\""
                    + " && get_game_var_global(\"df_load\") == \"SHATTER\";\n", "out"),
                    1, "Shatter uses its difficulty-specific chart ID");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
