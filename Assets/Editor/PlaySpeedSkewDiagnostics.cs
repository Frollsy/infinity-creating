using System;
using InfinityCreating.App;
using InfinityCreating.Play;
using UnityEditor;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    /// <summary>
    /// Checks the two Custom Gimmicks features restored in this pass:
    /// <c>playspeed</c> (multiplicative song speed shared by the clock and the audio pitch) and
    /// <c>imgskewx_</c>/<c>imgskewy_</c> (sprite shear, which needs the VspSprite shader because a
    /// Unity TRS transform cannot express it).
    /// </summary>
    public static class PlaySpeedSkewDiagnostics
    {
        public static void Run()
        {
            CheckQuantize();
            CheckCrossings();
            CheckClamp();
            CheckSongClock();
            CheckAudioClockManual();
            CheckAudioClockAudioDriven();
            CheckSkewShader();
            Debug.Log("PLAYSPEED/SKEW PASS quantize/crossings/clamp/songclock/audioclock/shader=PASS");
        }

        static void CheckQuantize()
        {
            // round(v * 100) / 100 from init_custom_global_gmk.gml
            Require(Math.Abs(PlaySpeedGimmick.Quantize(0.504) - 0.5) < 1e-9, "quantize down");
            Require(Math.Abs(PlaySpeedGimmick.Quantize(1.239) - 1.24) < 1e-9, "quantize up");
            Require(Math.Abs(PlaySpeedGimmick.Quantize(1.0) - 1.0) < 1e-9, "quantize identity");
        }

        static VsmTimeline Parse(string rows, string obj = "obj_custom_gimmick")
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            return VsmTimeline.Parse("!obj:" + obj + "\n" + rows, chart, 120);
        }

        static void CheckCrossings()
        {
            // 120 BPM: one beat = 500ms.
            var timeline = Parse("1,0,linear,_,0.5,playspeed,-1\n"
                + "2,0,linear,_,0.5,playspeed,-1\n"
                + "3,0,linear,_,_,playspeed,-1\n"
                + "4,0,linear,_,0,playspeed,-1\n"
                + "5,0,linear,0,0,playspeed,0\n");

            Require(PlaySpeedGimmick.TryFindCrossings(timeline, -100, 600, out double first, out _),
                "first crossing found");
            Require(Math.Abs(first - 0.5) < 1e-9, "single crossing factor");

            // Two callbacks in one frame must compose like two separate firings of the mod.
            Require(PlaySpeedGimmick.TryFindCrossings(timeline, -100, 1100, out double both, out _),
                "two crossings found");
            Require(Math.Abs(both - 0.25) < 1e-9, "composed factor " + both);

            // value2 '_' and a zero multiplier are skipped: a zero factor would freeze the clock.
            Require(!PlaySpeedGimmick.TryFindCrossings(timeline, 1400, 1600, out _, out _),
                "underscore skipped");
            Require(!PlaySpeedGimmick.TryFindCrossings(timeline, 1900, 2100, out _, out _),
                "zero skipped");
            // Proxy scoped events are not playspeed at all.
            Require(!PlaySpeedGimmick.TryFindCrossings(timeline, 2400, 2600, out _, out _),
                "proxy scoped skipped");
            // An empty window never fires.
            Require(!PlaySpeedGimmick.TryFindCrossings(timeline, 500, 500, out _, out _),
                "empty window");
        }

        static void CheckClamp()
        {
            Require(Math.Abs(PlaySpeedGimmick.ClampSpeed(0.001) - PlaySpeedGimmick.MinSpeed) < 1e-9,
                "clamp low");
            Require(Math.Abs(PlaySpeedGimmick.ClampSpeed(99) - PlaySpeedGimmick.MaxSpeed) < 1e-9,
                "clamp high");
            Require(Math.Abs(PlaySpeedGimmick.ClampSpeed(1.5) - 1.5) < 1e-9, "clamp pass through");
        }

        static void CheckSongClock()
        {
            var clock = new SongClock();
            clock.Start(0);
            clock.SetSpeed(2.0);
            clock.Advance(100);
            Require(Math.Abs(clock.NowMs - 200) < 1e-6, "song clock speed");
            clock.SetSpeed(0.5);
            Require(Math.Abs(clock.NowMs - 200) < 1e-6, "song clock keeps position");
            clock.Advance(100);
            Require(Math.Abs(clock.NowMs - 250) < 1e-6, "song clock half speed");
            clock.SetSpeed(-1);
            Require(Math.Abs(clock.Speed - 0.5) < 1e-9, "song clock rejects invalid speed");
        }

        static void CheckAudioClockManual()
        {
            double dsp = 0;
            var clock = new AudioClock(() => dsp) { AudioDriven = false };
            clock.Start(0);
            clock.SetSpeed(3.0);
            clock.Advance(100);
            Require(Math.Abs(clock.NowMs - 300) < 1e-6, "manual audio clock speed");
        }

        static void CheckAudioClockAudioDriven()
        {
            // The smoothed playhead only moves through Advance(); the audio device time is used as a
            // bounded correction, so the diagnostic has to drive it the way Game.Update does.
            double dsp = 0;
            const double frameMs = 1000.0 / 60.0;
            var clock = new AudioClock(() => dsp) { AudioDriven = true };
            clock.Start(0);
            clock.SetSpeed(2.0);
            _ = clock.NowMs;                   // prime the smoothing state

            for (int i = 0; i < 60; i++)
            {
                dsp += frameMs / 1000.0;       // one real second over 60 frames
                clock.Advance(frameMs);
            }
            Require(Math.Abs(clock.NowMs - 2000) < 5.0,
                "audio clock follows dsp at speed 2, got " + clock.NowMs);

            // Changing speed must not move the playhead, only the rate from then on.
            double before = clock.NowMs;
            clock.SetSpeed(0.5);
            Require(Math.Abs(clock.NowMs - before) < 1e-6, "speed change keeps playhead");
            for (int i = 0; i < 60; i++)
            {
                dsp += frameMs / 1000.0;
                clock.Advance(frameMs);
            }
            Require(Math.Abs(clock.NowMs - (before + 500)) < 5.0,
                "audio clock half speed, got " + clock.NowMs);
        }

        static void CheckSkewShader()
        {
            var shader = Shader.Find("InfinityCreating/VspSprite");
            Require(shader != null, "VspSprite shader missing");
            Require(shader.isSupported, "VspSprite shader unsupported");
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                Require(message.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,
                    "VspSprite: " + message.message);
            Require(shader.FindPropertyIndex("_ShearM") >= 0, "VspSprite._ShearM missing");
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception("PlaySpeed/skew diagnostic failed: " + message);
        }
    }
}
