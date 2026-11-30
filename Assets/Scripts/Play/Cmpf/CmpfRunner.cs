using System;
using System.Collections.Generic;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>
    /// Runs the custom mpf scripts attached to a chart's .vsm <c>mpf</c> section.
    ///
    /// <para>The scheduling matches updateMod.gml: an interval is <em>open</em>
    /// (<c>beatStart &lt; beat &lt; beatEnd</c>), <c>::Init::</c> runs on entry,
    /// <c>::Main::</c> runs every frame while inside, and <c>::Finish::</c> runs on the frame the
    /// interval is left. Scripts are keyed by name, so several intervals that reference the same
    /// script share one environment. An error disables that script until the interval is entered
    /// again.</para>
    /// </summary>
    public sealed class CmpfRunner
    {
        sealed class Runtime
        {
            public CmpfScriptLibrary.Entry Entry;
            public CmpfScript Script;
            public CmpfState State;
            public bool Initialized;
            public bool Dead;
        }

        CmpfScriptLibrary library;
        readonly CmpfScriptHost host;
        readonly Dictionary<string, Runtime> runtimes =
            new Dictionary<string, Runtime>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> missing =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> errors = new List<string>();
        readonly List<bool> inRange = new List<bool>();
        VsmTimeline timeline;

        public CmpfRunner(CmpfScriptLibrary library, CmpfScriptHost host)
        {
            this.library = library ?? CmpfScriptLibrary.Empty();
            this.host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>Receives one line per error and per first activation, for the game log.</summary>
        public Action<string> Log { get; set; }

        /// <summary>
        /// Receives one line per script error for the per-chart runtime log
        /// (<c>mpfruntime.[chart].[difficulty].log</c>), the file the reference writes in
        /// updateMod.gml. Errors also reach the on-screen message queue, like the reference's
        /// small gimmick message dialog.
        /// </summary>
        public Action<string> ErrorLog { get; set; }

        public IReadOnlyList<string> Errors => errors;

        /// <summary>Intervals whose script ran this frame.</summary>
        public int ActiveIntervals { get; private set; }

        /// <summary>Number of scripts that raised an error and are currently disabled.</summary>
        public int DisabledScripts
        {
            get
            {
                int count = 0;
                foreach (var runtime in runtimes.Values)
                    if (runtime != null && runtime.Dead) count++;
                return count;
            }
        }

        /// <summary>
        /// Drops all script state; call when a chart starts or restarts. Passing a new library
        /// swaps the registry in the same step, so nothing from the previous chart survives.
        /// </summary>
        public void Reset(CmpfScriptLibrary next = null)
        {
            if (next != null) library = next;
            runtimes.Clear();
            missing.Clear();
            errors.Clear();
            inRange.Clear();
            timeline = null;
            ActiveIntervals = 0;
        }

        /// <summary>Runs one frame of scheduling. <paramref name="timeMs"/> is the visual time.</summary>
        public void Update(VsmTimeline chartTimeline, double timeMs)
        {
            if (chartTimeline == null || chartTimeline.PerFrameEvents.Count == 0)
            {
                ActiveIntervals = 0;
                return;
            }
            if (!ReferenceEquals(timeline, chartTimeline))
            {
                // A different chart: per-interval flags belong to the previous one.
                timeline = chartTimeline;
                inRange.Clear();
            }

            double beat = chartTimeline.BeatAtTime(timeMs);
            host.Timeline = chartTimeline;
            host.TimeMs = timeMs;

            EnsureRangeSlots(chartTimeline.PerFrameEvents.Count);

            int active = 0;
            List<VsmPerFrameEvent> events = chartTimeline.PerFrameEvents;
            for (int i = 0; i < events.Count; i++)
            {
                VsmPerFrameEvent entry = events[i];
                bool inside = beat > entry.StartBeat && beat < entry.EndBeat;
                bool wasInside = inRange[i];

                if (inside)
                {
                    active++;
                    Runtime runtime = Resolve(entry.Name);
                    if (runtime?.Script != null)
                    {
                        if (!wasInside)
                        {
                            // Entering revives a script that failed on a previous pass, matching
                            // mpfRunEntry clearing env.dead before every run.
                            runtime.Dead = false;
                            if (runtime.Script.Meta.RefreshOnEachRun) ResetRuntime(runtime);
                        }
                        RunMain(runtime, entry, beat);
                    }
                }
                else if (wasInside)
                {
                    Runtime runtime = Resolve(entry.Name);
                    if (runtime != null) RunFinish(runtime, entry, beat);
                }

                inRange[i] = inside;
            }
            ActiveIntervals = active;
        }

        // --------------------------------------------------------------- internals

        void EnsureRangeSlots(int count)
        {
            while (inRange.Count < count) inRange.Add(false);
            while (inRange.Count > count) inRange.RemoveAt(inRange.Count - 1);
        }

        Runtime Resolve(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (runtimes.TryGetValue(name, out Runtime runtime)) return runtime;
            if (missing.Contains(name)) return null;

            if (!library.TryGet(name, out CmpfScriptLibrary.Entry entry))
            {
                missing.Add(name);
                if (!GimmickMpfSampler.HasBuiltIn(timeline.ObjectName, name))
                {
                    Log?.Invoke("[Infinity/Creating] cmpf: no script file for '" + name + "'");
                    ShowError(name, CmpfException.Name, 0);
                }
                return null;
            }

            runtime = new Runtime { Entry = entry, Script = entry.Script };
            if (entry.Script == null)
            {
                runtime.Dead = true;
                RecordError(name, entry.ErrorType, entry.ErrorLine,
                    entry.Error ?? "script failed to parse");
            }
            else
            {
                runtime.State = new CmpfState(entry.Script.SlotCount);
            }
            runtimes[name] = runtime;
            return runtime;
        }

        void ResetRuntime(Runtime runtime)
        {
            runtime.State?.ResetVariables();
            runtime.Initialized = false;
        }

        void RunMain(Runtime runtime, VsmPerFrameEvent entry, double beat)
        {
            if (runtime.Dead || runtime.Script == null || runtime.State == null) return;

            runtime.State.SetBuiltins(beat, entry.StartBeat, entry.EndBeat);
            if (!runtime.Initialized)
            {
                runtime.Initialized = true;
                if (runtime.Script.HasInit) Execute(runtime, runtime.Script.Init);
                if (runtime.Dead) return;
            }
            if (runtime.Script.HasMain) Execute(runtime, runtime.Script.Main);
        }

        void RunFinish(Runtime runtime, VsmPerFrameEvent entry, double beat)
        {
            if (runtime.Dead || runtime.Script == null || runtime.State == null) return;
            if (!runtime.Script.HasFinish) return;

            runtime.State.SetBuiltins(beat, entry.StartBeat, entry.EndBeat);
            Execute(runtime, runtime.Script.Finish);
        }

        void Execute(Runtime runtime, CmpfCode code)
        {
            try
            {
                CmpfInterpreter.Execute(runtime.Script, code, runtime.State, host.Functions);
            }
            catch (CmpfException error)
            {
                runtime.Dead = true;
                RecordError(runtime.Entry.Name, error.Type, error.Line, error.Message);
            }
        }

        /// <summary>
        /// Numbers errors, writes the runtime log and raises the on-screen dialog text
        /// <c>script [name]: [Type] at line N.</c> — the same string updateMod.gml pushes.
        /// </summary>
        void RecordError(string name, string type, int line, string message)
        {
            string detail = "[" + type + "] at line " + line + ". " + message;
            string entry = "script " + name + ":" + detail;
            errors.Add(entry);
            Log?.Invoke("[Infinity/Creating] cmpf " + entry);
            ErrorLog?.Invoke(entry);
            ShowError(name, type, line);
        }

        void ShowError(string name, string type, int line)
        {
            host.Messages.Add("script " + name + ": [" + type + "] at line " + line + ".",
                host.TimeMs);
        }
    }
}
