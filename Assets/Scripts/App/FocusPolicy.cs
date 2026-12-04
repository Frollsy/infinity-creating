namespace InfinityCreating.App
{
    /// <summary>
    /// What losing window focus should do. The original only pauses from cc_Step_1:
    /// <c>if (input_check_pressed(pause) || (global.op_pause_unfocus &amp;&amp; !window_has_focus()))</c>,
    /// and <c>op_pause_unfocus</c> ships disabled, so a background window keeps the chart running.
    /// </summary>
    public static class FocusPolicy
    {
        /// <summary>True when focus loss should open the pause menu.</summary>
        public static bool ShouldPause(bool pauseUnfocus, bool inPlay) => pauseUnfocus && inPlay;

        /// <summary>
        /// True when the audio listener must be muted. A running chart keeps playing with the
        /// option off; menus never keep their music while the window is in the background.
        /// </summary>
        public static bool ShouldMuteAudio(bool pauseUnfocus, bool inPlay) => !inPlay || pauseUnfocus;

        /// <summary>
        /// True when the lowered background frame rate applies. A chart that keeps running must
        /// stay on the gameplay rate or judgement timing would wobble.
        /// </summary>
        public static bool UseBackgroundFrameRate(bool pauseUnfocus, bool inPlay)
            => !inPlay || pauseUnfocus;
    }
}
