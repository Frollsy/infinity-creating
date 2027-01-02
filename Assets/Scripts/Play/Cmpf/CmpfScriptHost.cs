using System;
using System.Collections.Generic;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>
    /// Gives the whitelist functions access to the running chart.
    ///
    /// <para>The gimmick bridge is complete here: <c>set_mod_val</c> / <c>set_mod_val_at</c> write
    /// into <see cref="ModValueStore"/>, <c>get_mod_val</c> reads the store then the timeline, the
    /// tween calls hand their work to <see cref="Scheduler"/>, and <c>call_callback_mod</c> queues a
    /// <see cref="CmpfTrigger"/> for the chart layers.</para>
    ///
    /// <para>Ordering follows the reference mod: the host ticks its scheduler first, then the mpf
    /// scripts run, so a script write stays the last word of the frame.</para>
    /// </summary>
    public sealed class CmpfScriptHost
    {
        public const int GlobalProxy = ModValueStore.GlobalProxy;

        /// <summary>Highest per-proxy index the chart format defines (7 lanes).</summary>
        public const int MaxProxy = 6;

        /// <summary>
        /// Gimmicks the reference documents as callback types. A script may trigger any of these,
        /// plus anything it registered itself, plus any mod the chart actually writes.
        /// </summary>
        static readonly HashSet<string> CallbackGimmicks =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "recolor", "jumpto_beat", "jumpto_s", "playspeed", "changeskin", "uimode", "bgparticles200",
                "df_sideline2", "angelstar_checker_set",
                "unraveling_sidething", "astellion_sidething", "apocalypse_sidething",
                "slash_anycol", "slash_anycol_new", "lr_slash", "plaudite_pburst",
                "lr_sides_blue", "lr_sides_red", "lr_sides_rev_blue", "lr_sides_rev_red",
                "sc_firework", "sc_firework_color", "sg_endblip", "sg_endblip_destroy",
            };

        readonly CmpfFunctionTable functions = new CmpfFunctionTable();
        readonly HashSet<string> registered =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> missingGameVars =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public CmpfScriptHost(ModValueStore store)
        {
            Store = store ?? throw new ArgumentNullException(nameof(store));
            CmpfBuiltins.RegisterPure(functions);
            functions.Register("register_mod", RegisterMod, initOnly: true);
            functions.Register("set_mod_val", SetModValue);
            functions.Register("set_mod_val_at", SetModValueAt);
            functions.Register("get_mod_val", GetModValue);
            functions.Register("tween_mod_val", TweenModValue);
            functions.Register("tween_mod_val_at", TweenModValueAt);
            functions.Register("call_callback_mod", CallCallback);
            functions.Register("call_callback_mod_at", CallCallbackAt);
            functions.Register("write_log", WriteLog);
            functions.Register("input_lane_check_pressed", LanePressed);
            functions.Register("input_lane_check_released", LaneReleased);
            functions.Register("input_lane_check", LaneHeld);
            functions.Register("input_keyboard_check_key", KeyState);
            functions.Register("input_check_mouse", MouseButton);
            functions.Register("mouse_wheel_up", WheelUp);
            functions.Register("mouse_wheel_down", WheelDown);
            functions.Register("get_mouse_pos", MousePosition);
            functions.Register("add_judge_cnt", AddJudgeCount, CmpfRisk.HighRisk);
            functions.Register("get_judge_cnt", JudgeCount);
            functions.Register("get_combo", GetCombo);
            functions.Register("get_max_combo", GetMaxCombo);
            functions.Register("get_score", GetScore);
            functions.Register("get_score_ex", GetScoreEx);
            functions.Register("set_judge_timing", SetJudgeTiming, CmpfRisk.HighRisk);
            functions.Register("reset_judge_timing", ResetJudgeTiming, CmpfRisk.HighRisk);
            functions.Register("get_game_var_global", GetGameVarGlobal, CmpfRisk.Risk);
            functions.Register("get_game_var_instance", GetGameVarInstance, CmpfRisk.Risk);
            functions.Register("short_msg", ShortMsg);
        }

        public CmpfFunctionTable Functions => functions;

        public ModValueStore Store { get; }

        public CmpfScheduler Scheduler { get; } = new CmpfScheduler();

        /// <summary>On-screen dialogs raised by short_msg and script errors.</summary>
        public CmpfMessageQueue Messages { get; } = new CmpfMessageQueue();

        /// <summary>
        /// Sink for write_log. The game wires this to a file next to the build; tests can collect
        /// the lines instead.
        /// </summary>
        public Action<string> LogLine { get; set; }

        /// <summary>Game log sink for unavailable original-game variables.</summary>
        public Action<string> GameVarWarning { get; set; }

        /// <summary>Chart the script is running against; null means no timeline.</summary>
        public VsmTimeline Timeline { get; set; }

        /// <summary>Live input state; null when the host runs without a game session.</summary>
        public ICmpfInput Input { get; set; }

        /// <summary>Judge statistics and windows; null when the host runs without a session.</summary>
        public ICmpfJudge Judge { get; set; }

        /// <summary>Game globals and instance variables exposed through get_game_var_*.</summary>
        public ICmpfGameVars GameVars { get; set; }

        /// <summary>
        /// Default value of a mod that exists but has no timeline event yet, such as a track of an
        /// image declared in the .vsp. Returning null means "this gimmick does not exist".
        /// </summary>
        public Func<string, double?> ModDefault { get; set; }

        /// <summary>Song position used when a read has to fall back to the timeline.</summary>
        public double TimeMs { get; set; }

        /// <summary>Beat of <see cref="TimeMs"/>; the anchor for relative tween and callback times.</summary>
        public double CurrentBeat => Timeline != null ? Timeline.BeatAtTime(TimeMs) : TimeMs / 500.0;

        /// <summary>Ticks the scheduler. Call once per frame, before the scripts run.</summary>
        public void Update(double timeMs)
        {
            TimeMs = timeMs;
            Scheduler.Update(timeMs, Store);
            Messages.Advance(timeMs);
        }

        public void Reset()
        {
            Scheduler.Clear();
            Messages.Clear();
            registered.Clear();
            missingGameVars.Clear();
        }

        // ------------------------------------------------------------ functions

        /// <summary><c>register_mod(name, default)</c> — creates a mod with no timeline source.</summary>
        CmpfValue RegisterMod(CmpfInvocation call)
        {
            call.RequireArgs(2, "register_mod");
            string name = ReadModName(call, "register_mod");
            Store.Seed(name, call.Number(1));
            registered.Add(name);
            return CmpfValue.Undefined;
        }

        CmpfValue SetModValue(CmpfInvocation call)
        {
            call.RequireAtLeast(2, "set_mod_val");
            string name = ReadModName(call, "set_mod_val");
            double value = call.Number(1);
            int proxy = call.Args.Length >= 3
                ? ReadProxy(call.Args[2], call.Line, "set_mod_val")
                : GlobalProxy;
            Store.Write(name, value, proxy);
            return CmpfValue.Undefined;
        }

        /// <summary><c>set_mod_val_at(name, beat, value {, proxy})</c> — writes when the beat arrives.</summary>
        CmpfValue SetModValueAt(CmpfInvocation call)
        {
            call.RequireAtLeast(3, "set_mod_val_at");
            string name = ReadModName(call, "set_mod_val_at");
            double atMs = BeatToMs(call.Number(1), call.Line, "set_mod_val_at");
            double value = call.Number(2);
            int proxy = call.Args.Length >= 4
                ? ReadProxy(call.Args[3], call.Line, "set_mod_val_at")
                : GlobalProxy;
            Scheduler.ScheduleWrite(atMs, name, value, proxy);
            return CmpfValue.Undefined;
        }

        CmpfValue GetModValue(CmpfInvocation call)
        {
            call.RequireAtLeast(1, "get_mod_val");
            string name = ReadModName(call, "get_mod_val");
            int proxy = call.Args.Length >= 2
                ? ReadProxy(call.Args[1], call.Line, "get_mod_val")
                : GlobalProxy;

            if (Store.TryRead(name, out double stored, proxy)) return CmpfValue.FromNumber(stored);

            if (Timeline != null)
            {
                if (proxy == GlobalProxy)
                {
                    if (Timeline.HasTrack(name))
                        return CmpfValue.FromNumber(Timeline.ValueAt(name, TimeMs, 0.0));
                }
                else if (Timeline.HasProxyTrack(name, proxy))
                {
                    return CmpfValue.FromNumber(
                        Timeline.ProxyValueAt(name, TimeMs, 0.0, proxy));
                }
            }

            if (proxy != GlobalProxy && VsmProxyDefaults.Known(name))
                return CmpfValue.FromNumber(VsmProxyDefaults.Value(name));

            // Image tracks, text tracks and other mods that exist without a timeline event.
            double? fallback = ModDefault?.Invoke(name);
            if (fallback.HasValue) return CmpfValue.FromNumber(fallback.Value);

            throw CmpfException.FuncError(
                "get_mod_val: unknown gimmick '" + name + "'", call.Line);
        }

        /// <summary>
        /// <c>tween_mod_val(name, durationBeats, easing, from, to, proxy)</c> — starts at the current
        /// beat. The proxy argument is required here, the reference does not default it.
        /// </summary>
        CmpfValue TweenModValue(CmpfInvocation call)
        {
            call.RequireArgs(6, "tween_mod_val");
            string name = ReadModName(call, "tween_mod_val");
            double durationBeats = call.Number(1);
            string easing = ReadEasing(call, 2, "tween_mod_val");
            double from = call.Number(3);
            double to = call.Number(4);
            int proxy = ReadProxy(call.Args[5], call.Line, "tween_mod_val");

            double startBeat = CurrentBeat;
            double startMs = BeatToMs(startBeat, call.Line, "tween_mod_val");
            Scheduler.ScheduleTween(startMs, BeatSpanToMs(startBeat, durationBeats, call.Line,
                "tween_mod_val"), easing, name, from, to, proxy);
            return CmpfValue.Undefined;
        }

        /// <summary><c>tween_mod_val_at(name, startBeat, durationBeats, easing, from, to, proxy)</c>.</summary>
        CmpfValue TweenModValueAt(CmpfInvocation call)
        {
            call.RequireArgs(7, "tween_mod_val_at");
            string name = ReadModName(call, "tween_mod_val_at");
            double startBeat = call.Number(1);
            double durationBeats = call.Number(2);
            string easing = ReadEasing(call, 3, "tween_mod_val_at");
            double from = call.Number(4);
            double to = call.Number(5);
            int proxy = ReadProxy(call.Args[6], call.Line, "tween_mod_val_at");

            Scheduler.ScheduleTween(BeatToMs(startBeat, call.Line, "tween_mod_val_at"),
                BeatSpanToMs(startBeat, durationBeats, call.Line, "tween_mod_val_at"),
                easing, name, from, to, proxy);
            return CmpfValue.Undefined;
        }

        /// <summary><c>call_callback_mod(name, durationBeats, val1, val2)</c> — fires now.</summary>
        CmpfValue CallCallback(CmpfInvocation call)
        {
            call.RequireArgs(4, "call_callback_mod");
            string name = ReadCallbackName(call, 0, "call_callback_mod");
            double durationBeats = call.Number(1);
            double val1 = call.Number(2);
            double val2 = call.Number(3);

            double startBeat = CurrentBeat;
            double startMs = BeatToMs(startBeat, call.Line, "call_callback_mod");
            QueueTrigger(name, startMs,
                BeatSpanToMs(startBeat, durationBeats, call.Line, "call_callback_mod"), val1, val2);
            return CmpfValue.Undefined;
        }

        /// <summary><c>call_callback_mod_at(name, beat, durationBeats, val1, val2)</c>.</summary>
        CmpfValue CallCallbackAt(CmpfInvocation call)
        {
            call.RequireArgs(5, "call_callback_mod_at");
            string name = ReadCallbackName(call, 0, "call_callback_mod_at");
            double startBeat = call.Number(1);
            double durationBeats = call.Number(2);
            double val1 = call.Number(3);
            double val2 = call.Number(4);

            QueueTrigger(name, BeatToMs(startBeat, call.Line, "call_callback_mod_at"),
                BeatSpanToMs(startBeat, durationBeats, call.Line, "call_callback_mod_at"),
                val1, val2);
            return CmpfValue.Undefined;
        }

        /// <summary><c>write_log(text)</c> — one debug line through the host's sink.</summary>
        CmpfValue WriteLog(CmpfInvocation call)
        {
            call.RequireArgs(1, "write_log");
            LogLine?.Invoke(call.Args[0].Display());
            return CmpfValue.Undefined;
        }

        // --------------------------------------------------------------- input

        CmpfValue LanePressed(CmpfInvocation call) => LaneCall(call, "input_lane_check_pressed", 0);
        CmpfValue LaneReleased(CmpfInvocation call) => LaneCall(call, "input_lane_check_released", 1);
        CmpfValue LaneHeld(CmpfInvocation call) => LaneCall(call, "input_lane_check", 2);

        CmpfValue LaneCall(CmpfInvocation call, string name, int kind)
        {
            call.RequireArgs(1, name);
            ICmpfInput input = RequireInput(name, call.Line);
            int lane = (int)Math.Round(call.Number(0), MidpointRounding.AwayFromZero);
            if (lane < 0 || lane > 3)
                throw CmpfException.FuncError(name + ": lane must be 0..3, got " + lane, call.Line);
            return CmpfValue.FromBool(kind == 0 ? input.LanePressed(lane)
                : kind == 1 ? input.LaneReleased(lane) : input.LaneHeld(lane));
        }

        CmpfValue KeyState(CmpfInvocation call)
        {
            call.RequireArgs(2, "input_keyboard_check_key");
            ICmpfInput input = RequireInput("input_keyboard_check_key", call.Line);
            int state = ReadState(call, 0, "input_keyboard_check_key");
            int key = (int)Math.Round(call.Number(1), MidpointRounding.AwayFromZero);
            return CmpfValue.FromBool(input.KeyState(key, state));
        }

        CmpfValue MouseButton(CmpfInvocation call)
        {
            call.RequireArgs(2, "input_check_mouse");
            ICmpfInput input = RequireInput("input_check_mouse", call.Line);
            int state = ReadState(call, 0, "input_check_mouse");
            int button = (int)Math.Round(call.Number(1), MidpointRounding.AwayFromZero);
            if (button < 0 || button > 3)
                throw CmpfException.FuncError("input_check_mouse: button must be 0..3", call.Line);
            return CmpfValue.FromBool(input.MouseButton(button, state));
        }

        CmpfValue WheelUp(CmpfInvocation call)
        {
            call.RequireArgs(0, "mouse_wheel_up");
            return CmpfValue.FromBool(RequireInput("mouse_wheel_up", call.Line).WheelUp());
        }

        CmpfValue WheelDown(CmpfInvocation call)
        {
            call.RequireArgs(0, "mouse_wheel_down");
            return CmpfValue.FromBool(RequireInput("mouse_wheel_down", call.Line).WheelDown());
        }

        CmpfValue MousePosition(CmpfInvocation call)
        {
            call.RequireArgs(0, "get_mouse_pos");
            ICmpfInput input = RequireInput("get_mouse_pos", call.Line);
            input.MousePosition(out double x, out double y);
            var position = new CmpfArray(2);
            position.Items.Add(CmpfValue.FromNumber(x));
            position.Items.Add(CmpfValue.FromNumber(y));
            return CmpfValue.FromArray(position);
        }

        static int ReadState(CmpfInvocation call, int index, string name)
        {
            int state = (int)Math.Round(call.Number(index), MidpointRounding.AwayFromZero);
            if (state < 0 || state > 2)
                throw CmpfException.FuncError(name + ": state must be 0..2, got " + state,
                    call.Line);
            return state;
        }

        ICmpfInput RequireInput(string name, int line)
        {
            if (Input == null)
                throw CmpfException.FuncError(name + ": no input available", line);
            return Input;
        }

        // --------------------------------------------------------------- judge

        CmpfValue AddJudgeCount(CmpfInvocation call)
        {
            call.RequireAtLeast(2, "add_judge_cnt");
            ICmpfJudge judge = RequireJudge("add_judge_cnt", call.Line);
            int type = ReadJudgeType(call, 0, "add_judge_cnt");
            int count = (int)Math.Round(call.Number(1), MidpointRounding.AwayFromZero);
            bool early = call.Args.Length >= 3 && call.Number(2) != 0.0;
            judge.AddJudgeCount(type, count, early);
            return CmpfValue.Undefined;
        }

        CmpfValue JudgeCount(CmpfInvocation call)
        {
            call.RequireArgs(1, "get_judge_cnt");
            ICmpfJudge judge = RequireJudge("get_judge_cnt", call.Line);
            return CmpfValue.FromNumber(judge.JudgeCount(ReadJudgeType(call, 0, "get_judge_cnt")));
        }

        CmpfValue GetCombo(CmpfInvocation call)
        {
            call.RequireArgs(0, "get_combo");
            return CmpfValue.FromNumber(RequireJudge("get_combo", call.Line).Combo);
        }

        CmpfValue GetMaxCombo(CmpfInvocation call)
        {
            call.RequireArgs(0, "get_max_combo");
            return CmpfValue.FromNumber(RequireJudge("get_max_combo", call.Line).MaxCombo);
        }

        CmpfValue GetScore(CmpfInvocation call)
        {
            ICmpfJudge judge = RequireJudge("get_score", call.Line);
            bool minus = call.Args.Length >= 1 && call.Number(0) != 0.0;
            return CmpfValue.FromNumber(judge.Score(minus));
        }

        CmpfValue GetScoreEx(CmpfInvocation call)
        {
            call.RequireArgs(0, "get_score_ex");
            return CmpfValue.FromNumber(RequireJudge("get_score_ex", call.Line).ScoreEx);
        }

        CmpfValue SetJudgeTiming(CmpfInvocation call)
        {
            call.RequireArgs(2, "set_judge_timing");
            ICmpfJudge judge = RequireJudge("set_judge_timing", call.Line);
            double slot = Math.Truncate(call.Number(0));
            if (!double.IsFinite(slot) || slot < 0 || slot > int.MaxValue)
                throw CmpfException.FuncError("set_judge_timing: invalid array index", call.Line);
            double milliseconds = call.Number(1);
            // GML can extend cc.timings, but judgement only reads its first five entries.
            if (slot < 5) judge.SetJudgeWindow((int)slot, milliseconds);
            return CmpfValue.Undefined;
        }

        CmpfValue ResetJudgeTiming(CmpfInvocation call)
        {
            call.RequireArgs(0, "reset_judge_timing");
            RequireJudge("reset_judge_timing", call.Line).ResetJudgeWindows();
            return CmpfValue.Undefined;
        }

        static int ReadJudgeType(CmpfInvocation call, int index, string name)
        {
            int type = (int)Math.Round(call.Number(index), MidpointRounding.AwayFromZero);
            if (type < 0 || type > 4)
                throw CmpfException.FuncError(name + ": judgement type must be 0..4, got " + type,
                    call.Line);
            return type;
        }

        // ------------------------------------------------------- game variables

        CmpfValue GetGameVarGlobal(CmpfInvocation call)
        {
            call.RequireArgs(1, "get_game_var_global");
            string name = call.Text(0);
            CmpfValue value = CmpfValue.Undefined;
            if (GameVars != null && GameVars.TryReadGlobal(name, out value)) return value;
            return UnavailableGameVar("global." + name, value);
        }

        CmpfValue GetGameVarInstance(CmpfInvocation call)
        {
            call.RequireArgs(3, "get_game_var_instance");
            string objectName = call.Text(0);
            string name = call.Text(1);
            double index = call.Number(2);
            CmpfValue value = CmpfValue.Undefined;
            if (GameVars != null && index >= 0 && index <= int.MaxValue &&
                GameVars.TryReadInstance(objectName, name, (int)index, out value))
                return value;
            return UnavailableGameVar(objectName + "[" +
                index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]." + name,
                value);
        }

        CmpfValue UnavailableGameVar(string name, CmpfValue fallback)
        {
            if (fallback.Kind == CmpfKind.Undefined) fallback = CmpfValue.FromNumber(0);
            if (GameVarWarning != null && missingGameVars.Add(name))
            {
                string display = fallback.Display();
                if (fallback.Kind == CmpfKind.String) display = "\"" + display + "\"";
                GameVarWarning("[Infinity/Creating] cmpf: unavailable game variable '" + name
                    + "', using " + display);
            }
            return fallback;
        }
        ICmpfJudge RequireJudge(string name, int line)
        {
            if (Judge == null)
                throw CmpfException.FuncError(name + ": no judge state available", line);
            return Judge;
        }

        /// <summary><c>short_msg(text)</c> — one on-screen debug message.</summary>
        CmpfValue ShortMsg(CmpfInvocation call)
        {
            call.RequireArgs(1, "short_msg");
            Messages.Add(call.Args[0].Display(), TimeMs);
            return CmpfValue.Undefined;
        }
        void QueueTrigger(string name, double startMs, double durationMs, double val1,
            double val2)
        {
            Scheduler.ScheduleTrigger(new CmpfTrigger(name, CmpfTriggerPhase.Start, startMs,
                durationMs, val1, val2));
            if (durationMs > 0)
                Scheduler.ScheduleTrigger(new CmpfTrigger(name, CmpfTriggerPhase.End,
                    startMs + durationMs, durationMs, val1, val2));
        }

        // -------------------------------------------------------------- helpers

        static string ReadModName(CmpfInvocation call, string function)
        {
            string name = call.Text(0);
            if (string.IsNullOrEmpty(name))
                throw CmpfException.FuncError(function + ": empty gimmick name", call.Line);
            return name;
        }

        static string ReadEasing(CmpfInvocation call, int index, string function)
        {
            string easing = call.Text(index);
            if (!ModEasing.Known(easing))
                throw CmpfException.Name_(
                    function + ": unknown easing '" + easing + "'", call.Line);
            return easing;
        }

        string ReadCallbackName(CmpfInvocation call, int index, string function)
        {
            string name = call.Args[index].AsString(call.Line);
            if (string.IsNullOrEmpty(name))
                throw CmpfException.FuncError(function + ": empty gimmick name", call.Line);
            bool known = registered.Contains(name)
                || CallbackGimmicks.Contains(name)
                || Timeline != null && Timeline.HasTrack(name);
            if (!known)
                throw CmpfException.Name_(function + ": unknown mod '" + name + "'", call.Line);
            return name;
        }

        static int ReadProxy(CmpfValue value, int line, string function)
        {
            double raw = value.AsNumber(line);
            if (!double.IsFinite(raw))
                throw CmpfException.FuncError(function + ": invalid proxy index", line);
            int proxy = (int)Math.Round(raw, MidpointRounding.AwayFromZero);
            if (proxy < GlobalProxy || proxy > MaxProxy)
                throw CmpfException.FuncError(
                    function + ": proxy must be -1.." + MaxProxy + ", got " + proxy, line);
            return proxy;
        }

        double BeatToMs(double beat, int line, string function)
        {
            if (!double.IsFinite(beat))
                throw CmpfException.FuncError(function + ": invalid beat", line);
            if (Timeline == null) return beat * 500.0;
            return Timeline.TimeAtBeat(beat);
        }

        /// <summary>Beats to milliseconds using the BPM at the start beat, like the reference.</summary>
        double BeatSpanToMs(double startBeat, double durationBeats, int line, string function)
        {
            if (!double.IsFinite(durationBeats) || durationBeats < 0)
                throw CmpfException.FuncError(function + ": invalid duration", line);
            double bpm = Timeline != null ? Timeline.BpmAtBeat(startBeat) : 120.0;
            if (!double.IsFinite(bpm) || bpm <= 0) bpm = 120.0;
            return durationBeats * (60000.0 / bpm);
        }
    }
}
