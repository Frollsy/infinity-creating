namespace InfinityCreating.Play.Cmpf
{
    /// <summary>
    /// Per-frame input the scripts may observe. The game supplies an implementation backed by
    /// Unity input; the language core stays free of engine types.
    /// </summary>
    public interface ICmpfInput
    {
        /// <summary>Lane key just went down this frame (lane 0..3).</summary>
        bool LanePressed(int lane);

        /// <summary>Lane key just went up this frame (lane 0..3).</summary>
        bool LaneReleased(int lane);

        /// <summary>Lane key currently held (lane 0..3).</summary>
        bool LaneHeld(int lane);

        /// <summary>Raw keyboard state ignoring the player's key bindings. state: 0 down, 1 up, 2 held.</summary>
        bool KeyState(int keyCode, int state);

        /// <summary>Mouse button state. button: 0 left, 1 middle, 2 right, 3 any; state as above.</summary>
        bool MouseButton(int button, int state);

        bool WheelUp();
        bool WheelDown();

        /// <summary>Mouse position in the chart's 320x180 room space.</summary>
        void MousePosition(out double x, out double y);
    }

    /// <summary>
    /// Escape hatch for the RISK-level read functions get_game_var_global / get_game_var_instance.
    /// False means the original value is unavailable. The provider can supply a typed fallback;
    /// an undefined fallback lets the host use numeric zero and log the lookup.
    /// </summary>
    public interface ICmpfGameVars
    {
        bool TryReadGlobal(string name, out CmpfValue value);
        bool TryReadInstance(string objectName, string name, int index, out CmpfValue value);
    }
    /// <summary>
    /// Judge statistics and windows the scripts may read or modify. The game supplies an
    /// implementation backed by the running session.
    /// </summary>
    public interface ICmpfJudge
    {
        /// <summary>Count of one judgement type: 0 acrit, 1 crit, 2 great, 3 good, 4 miss.</summary>
        double JudgeCount(int type);

        /// <summary>Adds (or, with a negative count, removes) judgements and resyncs the tallies.</summary>
        void AddJudgeCount(int type, int count, bool early);

        double Combo { get; }
        double MaxCombo { get; }

        /// <summary>Current score; <c>minus</c> mirrors get_score(1) meaning the deducted score.</summary>
        double Score(bool minus);

        /// <summary>3 * acrit + 2 * crit + great.</summary>
        double ScoreEx { get; }

        /// <summary>Window slot 0..3 in milliseconds; slot 4 is an alias of the miss boundary.</summary>
        void SetJudgeWindow(int slot, double milliseconds);

        void ResetJudgeWindows();
    }
}
