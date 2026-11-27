using System;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    /// <summary>
    /// Covers the custom-mpf value store: read priority, persistence, and the rules that decide
    /// when the .vsm timeline reclaims a key a script has written.
    /// </summary>
    public static class ModStoreDiagnostics
    {
        public static void Run()
        {
            CheckFallback();
            CheckPersistence();
            CheckLiveTweenReclaims();
            CheckSettledEndpointOnFinishingFrame();
            CheckZeroDurationSetReclaims();
            CheckProxyKeysAreSeparate();
            CheckUntrackedNameSurvives();
            CheckClearOnSeek();
            CheckScriptWinsAfterRefresh();
            CheckSamplerRouting();
            CheckProxyRouting();
            CheckNoteMotionRouting();
            CheckScreenCoverRouting();
            CheckClusterRouting();
            CheckTextRouting();
            CheckSweepRouting();
            CheckBuiltinMpfRouting();
            Debug.Log("MODSTORE PASS fallback/persistence/active/settled/instant/proxy/untracked/clear/order/routing/proxyrouting/notemotion/cover/cluster/text/sweep/builtinmpf=PASS");
        }

        /// <summary>120 BPM helper: one beat is 500ms, so beat b starts at b*500ms.</summary>
        static VsmTimeline Parse(string rows)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            return VsmTimeline.Parse("!obj:obj_custom_gimmick\n" + rows, chart, 120);
        }

        /// <summary>0..1000ms ramp of bgalph from 0 to 10.</summary>
        static VsmTimeline Tween() => Parse("0,2,linear,0,10,bgalph,-1\n");

        static void CheckFallback()
        {
            var timeline = Tween();
            var store = new ModValueStore();
            Require(store.Count == 0, "store starts empty");
            Require(Math.Abs(store.Read(timeline, "bgalph", 500, -1) - 5) < 1e-9,
                "empty store falls back to the timeline");
            Require(Math.Abs(store.Read(timeline, "bgalph", 1500, -1) - 10) < 1e-9,
                "empty store uses the settled endpoint");
            Require(Math.Abs(store.Read(timeline, "nope", 500, -7) + 7) < 1e-9,
                "unknown name keeps the caller fallback");
        }

        static void CheckPersistence()
        {
            var timeline = Tween();
            var store = new ModValueStore();
            store.Write("bgalph", 99);
            store.Refresh(timeline, 1400, 1500);
            Require(Math.Abs(store.Read(timeline, "bgalph", 2000, 0) - 99) < 1e-9,
                "a value the timeline is not writing persists");
        }

        static void CheckLiveTweenReclaims()
        {
            var timeline = Tween();
            var store = new ModValueStore();
            store.Write("bgalph", 99);
            store.Refresh(timeline, 390, 400);
            Require(Math.Abs(store.Read(timeline, "bgalph", 400, 0) - 4) < 1e-9,
                "a live tween reclaims the key, got " + store.Read(timeline, "bgalph", 400, 0));

            // The script only wins the frames it actually writes on.
            store.Write("bgalph", 99);
            Require(Math.Abs(store.Read(timeline, "bgalph", 410, 0) - 99) < 1e-9,
                "script write wins immediately");
            store.Refresh(timeline, 400, 410);
            Require(Math.Abs(store.Read(timeline, "bgalph", 410, 0) - 4.1) < 1e-9,
                "next frame the tween takes it back");
        }

        static void CheckSettledEndpointOnFinishingFrame()
        {
            var timeline = Tween();
            var store = new ModValueStore();
            store.Write("bgalph", 99);          // written mid-tween, after the refresh
            store.Refresh(timeline, 900, 1000); // tween finishes inside this frame
            Require(Math.Abs(store.Read(timeline, "bgalph", 1000, 0) - 10) < 1e-9,
                "finishing frame carries the settled endpoint, got "
                + store.Read(timeline, "bgalph", 1000, 0));
        }

        static void CheckZeroDurationSetReclaims()
        {
            // A set-style event is never "active", only started, so the start-between rule is the
            // only thing that can hand the key back.
            var timeline = Parse("1,0,linear,7,7,holdoverlayalpha,-1\n");
            var store = new ModValueStore();
            store.Write("holdoverlayalpha", 99);
            Require(Math.Abs(store.Read(timeline, "holdoverlayalpha", 400, 0) - 99) < 1e-9,
                "script value visible before the set event");
            store.Refresh(timeline, 400, 600);
            Require(Math.Abs(store.Read(timeline, "holdoverlayalpha", 600, 0) - 7) < 1e-9,
                "zero-duration set event reclaims the key, got "
                + store.Read(timeline, "holdoverlayalpha", 600, 0));
        }

        static void CheckProxyKeysAreSeparate()
        {
            var timeline = Parse("!proxies:1\n0,2,linear,0,10,prx,0\n");
            var store = new ModValueStore();

            store.Write("prx", 42, 0);
            store.Write("prx", 43, 1);
            store.Write("prx", 44);
            store.Refresh(timeline, 390, 400);

            Require(Math.Abs(store.Read(timeline, "prx", 400, 0, 0) - 4) < 1e-9,
                "proxy 0 is reclaimed by its own tween");
            Require(Math.Abs(store.Read(timeline, "prx", 400, 0, 1) - 43) < 1e-9,
                "proxy 1 is untouched");
            Require(Math.Abs(store.Read(timeline, "prx", 400, 0) - 44) < 1e-9,
                "the global key is untouched");
        }

        static void CheckUntrackedNameSurvives()
        {
            var timeline = Tween();
            var store = new ModValueStore();
            store.Seed("custom_thing", 3.5);
            store.Refresh(timeline, 400, 500);
            store.Refresh(timeline, 500, 600);
            Require(Math.Abs(store.Read(timeline, "custom_thing", 600, 0) - 3.5) < 1e-9,
                "a registered name with no timeline track keeps its value");
        }

        static void CheckClearOnSeek()
        {
            var timeline = Tween();
            var store = new ModValueStore();
            store.Write("bgalph", 99);
            store.Refresh(timeline, 1400, 1500);
            Require(store.Count == 1, "one stored key");
            store.Clear();
            Require(store.Count == 0, "clear empties the store");
            Require(Math.Abs(store.Read(timeline, "bgalph", 500, 0) - 5) < 1e-9,
                "after a seek the timeline is authoritative again");
        }

        static void CheckScriptWinsAfterRefresh()
        {
            var timeline = Tween();
            var store = new ModValueStore();
            store.Refresh(timeline, 390, 400);   // nothing stored yet
            store.Write("bgalph", 77);           // the script runs after the refresh
            Require(Math.Abs(store.Read(timeline, "bgalph", 400, 0) - 77) < 1e-9,
                "the script is the last writer of the frame");
        }

        /// <summary>
        /// First R2 migration batch: the post-process chain (twirl, glow, hue, colorise) must read
        /// through the store, and must be unchanged when no store is passed.
        /// </summary>
        static void CheckSamplerRouting()
        {
            var timeline = Parse("0,2,linear,0,10,fx_twirl,-1\n"
                + "0,2,linear,0,2,fx_glow,-1\n"
                + "0,2,linear,0,1,fx_hue_hue,-1\n"
                + "0,2,linear,0,4,fx_colorise_intensity,-1\n");

            // Without a store the samplers keep their original behaviour.
            var plain = ProxyPostProcessSettings.Sample(timeline, 500);
            Require(Math.Abs(plain.TwirlAngle - 5) < 1e-4,
                "no store reads the timeline, got " + plain.TwirlAngle);
            Require(Math.Abs(GimmickGlow.SampleIntensity(timeline, 500) - 1) < 1e-4,
                "glow without a store");

            var store = new ModValueStore();
            store.Write("fx_twirl", 120);
            store.Write("fx_glow", 0.75);
            store.Write("fx_hue_hue", 0.5);
            store.Write("fx_colorise_intensity", 2.5);

            var routed = ProxyPostProcessSettings.Sample(timeline, 500, store);
            Require(Math.Abs(routed.TwirlAngle - 120) < 1e-4,
                "post-process reads through the store, got " + routed.TwirlAngle);
            Require(routed.HueEnabled && Math.Abs(routed.HueShift - 0.5) < 1e-4,
                "post-process hue reads through the store");
            Require(Math.Abs(routed.ColoriseIntensity - 2.5) < 1e-4,
                "post-process colorise reads through the store");
            Require(Math.Abs(GimmickGlow.SampleIntensity(timeline, 500, store) - 0.75) < 1e-4,
                "glow reads through the store");

            // Once the timeline animates the name again it takes the value back.
            store.Refresh(timeline, 400, 500);
            Require(Math.Abs(ProxyPostProcessSettings.Sample(timeline, 500, store).TwirlAngle - 5) < 1e-4,
                "a live tween reclaims the post-process value");
        }

        /// <summary>
        /// Second R2 batch: the proxy evaluator and the outer composition read through the store.
        /// A per-proxy write must hit exactly one proxy; a global write must hit neither.
        /// </summary>
        static void CheckProxyRouting()
        {
            var timeline = Parse("!proxies:2\n"
                + "0,2,linear,0,10,prx,0\n"
                + "0,2,linear,0,10,prx,1\n"
                + "0,2,linear,0,8,prrz,1\n");
            var buffer = new GimmickProxySnapshot[2];

            int count = GimmickProxySampler.SampleInto(timeline, 500, true, buffer, false);
            Require(count == 2, "two proxies sampled");
            Require(Math.Abs(buffer[0].Transform.OffsetX - 5) < 1e-4,
                "no store reads the proxy track, got " + buffer[0].Transform.OffsetX);

            var store = new ModValueStore();
            store.Write("prx", 100, 0);

            count = GimmickProxySampler.SampleInto(timeline, 500, true, buffer, false, store);
            Require(Math.Abs(buffer[0].Transform.OffsetX - 100) < 1e-4,
                "proxy 0 reads through the store, got " + buffer[0].Transform.OffsetX);
            Require(Math.Abs(buffer[1].Transform.OffsetX - 5) < 1e-4,
                "proxy 1 is untouched by a proxy 0 write, got "
                + buffer[1].Transform.OffsetX);

            // A global write of the same name must not leak into the proxy dimension.
            store.Write("prx", 42);
            count = GimmickProxySampler.SampleInto(timeline, 500, true, buffer, false, store);
            Require(Math.Abs(buffer[1].Transform.OffsetX - 5) < 1e-4,
                "a global write stays out of proxy fields");

            // rotdir is a global mod that scales proxy rotation.
            store.Write("rotdir", -1);
            count = GimmickProxySampler.SampleInto(timeline, 500, true, buffer, false, store);
            Require(Math.Abs(buffer[1].Transform.RotationDeg + 4) < 1e-4,
                "global rotdir reaches the proxy rotation, got "
                + buffer[1].Transform.RotationDeg);

            // The outer composition pass reads hom / uialpha / proxyblackbg globally.
            var plain = ProxyCompositionState.Sample(timeline, 500, "obj_custom_gimmick");
            Require(Math.Abs(plain.RestoreAlpha - 1) < 1e-4, "composition without a store");

            store.Write("hom", 0.25);
            var routed = ProxyCompositionState.Sample(timeline, 500, "obj_custom_gimmick", store);
            Require(Math.Abs(routed.Hom - 0.25) < 1e-4,
                "hom reads through the store, got " + routed.Hom);
            Require(Math.Abs(routed.RestoreAlpha - 0.75) < 1e-4, "restore alpha follows hom");
        }

        /// <summary>
        /// Third R2 batch: note motion. Lane-scoped mods are written as flat global names in the
        /// .vsm (<c>xoffsetind2</c>), so a script write must hit exactly that lane.
        /// </summary>
        static void CheckNoteMotionRouting()
        {
            var timeline = Parse("0,2,linear,0,10,yoffset,-1\n"
                + "0,2,linear,0,4,xoffsetind2,-1\n");

            var plain = NoteMotionSampler.Sample(timeline, 500, 5);
            Require(Math.Abs(plain.YOffset - 5) < 1e-4,
                "no store reads the timeline yoffset, got " + plain.YOffset);
            Require(Math.Abs(plain.LaneXOffset(2) - 2) < 1e-4,
                "no store reads the timeline lane offset, got " + plain.LaneXOffset(2));

            var store = new ModValueStore();
            store.Write("yoffset", 40);
            store.Write("xoffsetind2", 100);
            store.Write("scrollspeed", 3);

            var routed = NoteMotionSampler.Sample(timeline, 500, 5, store);
            Require(Math.Abs(routed.YOffset - 40) < 1e-4,
                "yoffset reads through the store, got " + routed.YOffset);
            Require(Math.Abs(routed.LaneXOffset(2) - 100) < 1e-4,
                "lane 2 offset reads through the store, got " + routed.LaneXOffset(2));
            Require(Math.Abs(routed.LaneXOffset(1)) < 1e-4,
                "a lane 2 write stays out of lane 1, got " + routed.LaneXOffset(1));
            Require(Math.Abs(routed.ScrollSpeed - 3) < 1e-4,
                "scrollspeed reads through the store, got " + routed.ScrollSpeed);
        }

        /// <summary>
        /// Fourth R2 batch: the screen cover group, which is what the cmpf documentation's first
        /// example drives with set_mod_val("cover1", 0.5).
        /// </summary>
        static void CheckScreenCoverRouting()
        {
            var timeline = Parse("0,2,linear,0,1,cover1,-1\n"
                + "0,2,linear,0,1,cover3,-1\n");

            // beat 1 at 120 BPM is 500ms, and both ramps are half way.
            var plain = GimmickScreenCover.Sample(timeline, 500, 1.0);
            Require(Math.Abs(plain.FullCover - 0.5) < 1e-4,
                "no store reads the cover1 track, got " + plain.FullCover);
            Require(Math.Abs(plain.TrackCover - 0.5) < 1e-4, "no store reads cover3");

            var store = new ModValueStore();
            store.Write("cover1", 0.25);
            store.Write("wflash", 0.8);

            var routed = GimmickScreenCover.Sample(timeline, 500, 1.0, store);
            Require(Math.Abs(routed.FullCover - 0.25) < 1e-4,
                "cover1 reads through the store, got " + routed.FullCover);
            Require(Math.Abs(routed.WhiteFlash - 0.8) < 1e-4,
                "wflash reads through the store, got " + routed.WhiteFlash);
            Require(Math.Abs(routed.TrackCover - 0.5) < 1e-4,
                "an unrelated cover keeps its timeline value");
            Require(routed.StaticFrame == plain.StaticFrame,
                "the static frame stays beat derived");
            Require(routed.HasVisibleEffect, "stored cover is visible");
        }

        /// <summary>
        /// Fifth R2 batch: distorted fate, stars and the angelstar checker.
        ///
        /// <para>The checker sampler is the part of this group that can be exercised headlessly;
        /// the df and star layers own Unity renderers, so their reads are covered by construction
        /// (an identical parameter list behind ModRead.At) plus the runtime capture.</para>
        /// </summary>
        static void CheckClusterRouting()
        {
            var timeline = Parse("0,2,linear,0,1,angelstar_checker_alpha,-1\n");

            Require(Math.Abs(GimmickChecker.Alpha(timeline, 500) - 0.5f) < 1e-4,
                "checker alpha without a store, got " + GimmickChecker.Alpha(timeline, 500));

            var store = new ModValueStore();
            store.Write("angelstar_checker_alpha", 0.2);
            Require(Math.Abs(GimmickChecker.Alpha(timeline, 500, store) - 0.2f) < 1e-4,
                "checker alpha reads through the store, got "
                + GimmickChecker.Alpha(timeline, 500, store));

            var clamped = new ModValueStore();
            clamped.Write("angelstar_checker_alpha", 5);
            Require(Math.Abs(GimmickChecker.Alpha(timeline, 500, clamped) - 1f) < 1e-4,
                "stored checker alpha is still clamped to 0..1");
        }

        /// <summary>
        /// Sixth R2 batch: subtitles. The key is assembled per track (<c>textX_&lt;id&gt;</c>,
        /// <c>textX_&lt;id&gt;b</c>, legacy <c>textX</c>), so a wrong suffix would silently read
        /// the fallback instead of failing.
        /// </summary>
        static void CheckTextRouting()
        {
            var timeline = Parse("0,2,linear,0,10,textX_2,-1\n"
                + "0,2,linear,0,4,textY_2,-1\n"
                + "0,2,linear,0,10,textX,-1\n");

            var catalog = new TextCatalog();
            catalog.Tracks.Add(TextCatalog.ParseText("0,hello\n", "2", false, 0));
            var legacyCatalog = new TextCatalog();
            legacyCatalog.Tracks.Add(TextCatalog.ParseText("0,old\n", "legacy", true, 0));
            var buffer = new TextRenderSnapshot[1];

            int count = catalog.SampleInto(timeline, 0, 500, buffer);
            Require(count == 1, "extended track samples");
            Require(Math.Abs(buffer[0].X - 5) < 1e-4,
                "no store reads textX_2, got " + buffer[0].X);

            var store = new ModValueStore();
            store.Write("textX_2", 42);
            store.Write("textX_2b", 3);
            store.Write("textY_2", 20);
            count = catalog.SampleInto(timeline, 0, 500, buffer, store);
            Require(count == 1, "extended track still samples");
            Require(Math.Abs(buffer[0].X - 45) < 1e-4,
                "textX_<id> and textX_<id>b both read through the store, got " + buffer[0].X);
            Require(Math.Abs(buffer[0].Y - 20) < 1e-4,
                "textY_<id> reads through the store, got " + buffer[0].Y);

            // A different id must not pick up track 2's values.
            var other = new TextCatalog();
            other.Tracks.Add(TextCatalog.ParseText("0,other\n", "3", false, 0));
            other.SampleInto(timeline, 0, 500, buffer, store);
            Require(Math.Abs(buffer[0].X) < 1e-4,
                "track 3 is untouched by track 2 writes, got " + buffer[0].X);

            // Legacy tracks use the unsuffixed names.
            legacyCatalog.SampleInto(timeline, 0, 500, buffer);
            Require(Math.Abs(buffer[0].X - 5) < 1e-4,
                "legacy textX without a store, got " + buffer[0].X);
            var legacyStore = new ModValueStore();
            legacyStore.Write("textX", 77);
            legacyCatalog.SampleInto(timeline, 0, 500, buffer, legacyStore);
            Require(Math.Abs(buffer[0].X - 77) < 1e-4,
                "legacy textX reads through the store, got " + buffer[0].X);

            // Alpha zero must still hide the track when it comes from the store.
            var faded = new ModValueStore();
            faded.Write("textalp_2", 0);
            Require(catalog.SampleInto(timeline, 0, 500, buffer, faded) == 0,
                "a stored zero alpha still hides the track");
        }

        /// <summary>
        /// Seventh R2 batch: the remaining scattered reads. Only the slash close-time helper is a
        /// pure function, so it carries the assertion; the rest are view layers whose reads were
        /// rewritten identically and are covered by the runtime capture.
        /// </summary>
        static void CheckSweepRouting()
        {
            var timeline = Parse("0,2,linear,0,2,slash_anycol_close_time,-1\n");

            Require(Math.Abs(SlashGimmick.CloseSeconds(
                    timeline, "slash_anycol_close_time", 500) - 1.0) < 1e-4,
                "close time without a store, got " + SlashGimmick.CloseSeconds(
                    timeline, "slash_anycol_close_time", 500));

            var store = new ModValueStore();
            store.Write("slash_anycol_close_time", 2.5);
            Require(Math.Abs(SlashGimmick.CloseSeconds(
                    timeline, "slash_anycol_close_time", 500, store) - 2.5) < 1e-4,
                "close time reads through the store");

            var zero = new ModValueStore();
            zero.Write("slash_anycol_close_time", 0);
            Require(Math.Abs(SlashGimmick.CloseSeconds(
                    timeline, "slash_anycol_close_time", 500, zero) - 0.01) < 1e-6,
                "stored close time still clamps to the 0.01s floor");
        }

        /// <summary>
        /// Last R2 batch: the built-in mpf functions read their parameters (float, spinradius,
        /// wiggly, rotdir) from the same store, so a script can retune them per frame.
        /// </summary>
        static void CheckBuiltinMpfRouting()
        {
            // 120 BPM, so beat 10 is 5000ms and sits inside the 0..64 window.
            var timeline = Parse("!proxies:2\nmpf\n0,64,wiggle\n");
            var buffer = new GimmickProxySnapshot[2];

            GimmickProxySampler.SampleInto(timeline, 5000, true, buffer, false);
            double withoutStore = buffer[0].Transform.OffsetX;

            var store = new ModValueStore();
            store.Write("float", 5);
            GimmickProxySampler.SampleInto(timeline, 5000, true, buffer, false, store);
            double withStore = buffer[0].Transform.OffsetX;

            // wiggle lane 0 uses float * (-1.5 + i); the store value replaces the timeline's 0.
            Require(Math.Abs((withStore - withoutStore) + 7.5) < 1e-3,
                "built-in mpf reads float through the store, delta=" + (withStore - withoutStore));
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception("ModValueStore diagnostic failed: " + message);
        }
    }
}
