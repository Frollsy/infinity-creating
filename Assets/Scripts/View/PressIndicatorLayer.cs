using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// The original's <c>o_pressindicator</c>: one 22x144 beam per main lane, anchored at the
    /// judgement line, sitting at depth -360 (in front of the notes' -350).
    ///
    /// <para>Pressing a lane wipes the beam open: <c>image_yscale</c> goes 0 -> 1 over 1/16 s with
    /// EaseOutCubic while <c>image_xscale</c> stays at 1. Releasing collapses it horizontally:
    /// <c>image_xscale</c> goes 1 -> 0 over 0.25 s with EaseOutCubic. Both tweens scale around the
    /// sprite's bottom-centre origin, which is why the beam grows upward out of the judgement line.</para>
    ///
    /// <para>The sprite itself carries the colour, a flat cyan (lanes 0-1) or magenta (lanes 2-3)
    /// with an alpha ramp from 0 at the top to 255 at the line; the draw event only sets
    /// <c>image_alpha = 0.25 * op_lanebeamopacity * cc.mod_bgalph</c>.</para>
    /// </summary>
    public sealed class PressIndicatorLayer
    {
        /// <summary>Sprite origin y: the judgement line, where the beams start.</summary>
        public const float BeamY = 144f;
        /// <summary>cc.CreateUiTween(0, 0.0625, ..., "image_yscale", EaseOutCubic, 0, 1).</summary>
        public const double PressSeconds = 0.0625;
        /// <summary>cc.CreateUiTween(0, 0.25, ..., "image_xscale", EaseOutCubic, 1, 0).</summary>
        public const double ReleaseSeconds = 0.25;
        /// <summary>Draw event: 0.25 * global.op_lanebeamopacity * cc.mod_bgalph.</summary>
        public const float AlphaScale = 0.25f;
        /// <summary>Lane centres used by cc_Create_0: (126,149,172,195) at y = 144.</summary>
        public static readonly float[] LaneX = { 126f, 149f, 172f, 195f };
        /// <summary>cc_Create_0 gives lanes 0-1 image_index 0 (cyan) and lanes 2-3 image_index 1.</summary>
        public static int FrameForLane(int lane) => lane >= 2 ? 1 : 0;

        sealed class Beam
        {
            public SpriteRenderer Renderer;
            public bool Pressed;
            public double PressedAt = double.NegativeInfinity;
            public double ReleasedAt = double.NegativeInfinity;
            public int Frame;
        }

        readonly Beam[] beams = new Beam[4];
        readonly SkinProvider skin;
        Transform root;
        float opacity = 0.5f;

        /// <summary><c>op_lanebeamopacity</c> as 0..1. The options default is 50%.</summary>
        public float Opacity
        {
            get => opacity;
            set => opacity = Mathf.Clamp01(value);
        }

        /// <summary><c>cc.mod_bgalph</c>, shared with the lane background.</summary>
        public float BackgroundAlpha { get; set; } = 1f;

        /// <summary>When set, the Allison (green) variant of the beam replaces the iidx-style art.</summary>
        public bool LegacyUi { get; set; }
        public bool AllisonStyle { get; set; }

        public PressIndicatorLayer(Transform parent, SkinProvider skinProvider)
        {
            skin = skinProvider;
            var go = new GameObject("PressIndicators");
            go.transform.SetParent(parent, false);
            root = go.transform;

            for (int lane = 0; lane < 4; lane++)
            {
                var beamGo = new GameObject("press-lane" + lane);
                beamGo.transform.SetParent(root, false);
                var renderer = beamGo.AddComponent<SpriteRenderer>();
                renderer.sortingOrder = RenderPriority.PressIndicator;
                renderer.enabled = false;
                // GameMaker's y grows downward, so the beam anchored at GM y=144 starts at world
                // y = 180 - 144 = 36 and extends upward to the top of the 320x180 grid.
                beamGo.transform.localPosition = new Vector3(LaneX[lane], 180f - BeamY, 0f);
                beams[lane] = new Beam { Renderer = renderer, Frame = FrameForLane(lane) };
            }
        }

        public void SetVisible(bool value)
        {
            if (root == null) return;
            if (root.gameObject.activeSelf != value)
                root.gameObject.SetActive(value);
        }

        /// <summary>
        /// <c>o_pressindicator.set</c>: only a state change starts a tween. <paramref name="nowMs"/>
        /// is the visual time, so pausing the clock freezes the beams mid-tween like the original.
        /// </summary>
        public void SetPressed(int lane, bool value, double nowMs)
        {
            if (lane < 0 || lane >= beams.Length) return;
            var beam = beams[lane];
            if (beam == null || beam.Pressed == value) return;
            beam.Pressed = value;
            if (value) beam.PressedAt = nowMs;
            else beam.ReleasedAt = nowMs;
        }

        /// <summary>image_yscale: 0 -> 1 over <see cref="PressSeconds"/>, EaseOutCubic.</summary>
        public static float PressScale(double ageMs)
        {
            if (ageMs <= 0.0) return 0f;
            double t = System.Math.Min(1.0, ageMs / (PressSeconds * 1000.0));
            double eased = 1.0 - (1.0 - t) * (1.0 - t) * (1.0 - t);
            return (float)eased;
        }

        /// <summary>image_xscale: 1 -> 0 over <see cref="ReleaseSeconds"/>, EaseOutCubic.</summary>
        public static float ReleaseScale(double ageMs)
        {
            if (ageMs <= 0.0) return 1f;
            double t = System.Math.Min(1.0, ageMs / (ReleaseSeconds * 1000.0));
            double eased = 1.0 - (1.0 - t) * (1.0 - t) * (1.0 - t);
            return (float)(1.0 - eased);
        }

        /// <summary>The draw event's image_alpha for the current option and background alpha.</summary>
        public float BeamAlpha() => (LegacyUi ? Mathf.Sqrt(Mathf.Clamp01(opacity)) : AlphaScale * Mathf.Clamp01(opacity)) * Mathf.Clamp01(BackgroundAlpha);

        public void Render(double nowMs)
        {
            if (root == null) return;
            float alpha = BeamAlpha();
            for (int lane = 0; lane < beams.Length; lane++)
            {
                var beam = beams[lane];
                if (beam?.Renderer == null) continue;

                float yScale = beam.Pressed ? PressScale(nowMs - beam.PressedAt) : 1f;
                float xScale = beam.Pressed ? 1f : ReleaseScale(nowMs - beam.ReleasedAt);
                bool visible = alpha > 0.0001f && yScale > 0.0001f && xScale > 0.0001f;
                beam.Renderer.enabled = visible;
                if (!visible) continue;

                var sprite = skin != null
                    ? skin.PressIndicator(beam.Frame, AllisonStyle, LegacyUi)
                    : null;
                beam.Renderer.sortingOrder = LegacyUi ? RenderPriority.JudgmentDisplay : RenderPriority.PressIndicator;
                beam.Renderer.sprite = sprite;
                beam.Renderer.color = new Color(1f, 1f, 1f, alpha);
                beam.Renderer.transform.localScale = new Vector3(xScale, yScale, 1f);
            }
        }

        /// <summary>Diagnostic string for the -traceBeams flag.</summary>
        public string DebugState(int lane)
        {
            if (lane < 0 || lane >= beams.Length) return "lane?";
            var beam = beams[lane];
            if (beam?.Renderer == null) return "renderer=null";
            var t = beam.Renderer.transform;
            return $"enabled={beam.Renderer.enabled} sprite={(beam.Renderer.sprite != null)} "
                   + $"pos={t.localPosition.x:0}/{t.localPosition.y:0} "
                   + $"scale={t.localScale.x:0.00}/{t.localScale.y:0.00} "
                   + $"pressed={beam.Pressed}";
        }

        /// <summary>Drops every tween, used when the chart changes or the clock jumps.</summary>
        public void Clear(double nowMs)
        {
            for (int lane = 0; lane < beams.Length; lane++)
            {
                var beam = beams[lane];
                if (beam == null) continue;
                beam.Pressed = false;
                beam.PressedAt = double.NegativeInfinity;
                beam.ReleasedAt = nowMs - ReleaseSeconds * 1000.0;
                if (beam.Renderer != null) beam.Renderer.enabled = false;
            }
        }
    }
}
