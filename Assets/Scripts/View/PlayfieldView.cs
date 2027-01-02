using System;
using System.Collections.Generic;
using UnityEngine;
using SkinPart = InfinityCreating.View.NoteSkinView.Part;

namespace InfinityCreating.View
{
    /// <summary>
    /// Playfield drawn on the game's original 320x180 pixel grid (1 world unit = 1 original pixel,
    /// camera orthographic size 90), so art assets can be authored at their native sprite sizes.
    ///
    /// Layout (matches the GML lane table):
    ///   key lanes   x = 126, 149, 172, 195   (spacing 23)
    ///   bumpers     x = 137, 160, 183  (original integer centers; L is hit by lane 1 or 2,
    ///                                     R by lane 3 or 4)
    ///   judge line  y = 144
    /// </summary>
    public sealed class PlayfieldView
    {
        // ---- original-grid constants ------------------------------------
        // GameMaker's canvas is 320x180 with Y growing downward (judge line at y=144).
        // Unity's Y grows upward, so the field is mirrored: judge at 36, top of field at 180.
        public const double JudgeY = Play.NoteFieldLayout.JudgeY;
        public const double TopY = Play.NoteFieldLayout.FieldHeight;
        public const double LaneWidth = Play.NoteFieldLayout.LaneWidth;
        public const double NoteHeight = Play.NoteFieldLayout.NoteHeight;
        public const double HoldBodyWidth = Play.NoteFieldLayout.HoldBodyWidth;
        public const double JudgeLineHalfWidth = Play.NoteFieldLayout.JudgeLineHalfWidth;
        public const double NoteAlignmentOffset = Play.NoteFieldLayout.NoteAlignmentOffset;
        const float HoldBodyCapOverlap = 1f;

        // ---- scroll mods (gmlNoteModsY) ---------------------------------
        // Note speed is a player option in the original (1..20); scrollspeed = speed/5 + 1,
        // so the default speed 1 gives 1.2 and 0.12 px/ms (144 px = 1200 ms of lookahead).
        public double NoteSpeed = 1;
        public double VisualOffsetMs;
        public double YOffset;
        public double Driven;
        public double BeatsPerSecond;
        public double Wave;

        const int PoolSize = 400;

        Transform root;
        public GameplayCamera CameraView { get; set; }
        float cameraPadding;
        SkinProvider skin;

        /// <summary>Gimmick layer seam (A5). Null implementation until the gmk milestone.</summary>
        public IGimmickLayer Gimmicks { get; set; } = new NullGimmickLayer();

        /// <summary>Hit indicator (expanding rectangle). Null until created by the Game shell.</summary>
        public HitBoxLayer HitBoxes { get; set; }

        /// <summary>Deterministic hit particles (sparks + dust). Created by the Game shell.</summary>
        public HitParticles HitFx { get; set; }

        /// <summary>Particle seam (A5). Null implementation until the particle milestone.</summary>
        public IParticleLayer Particles { get; set; } = new NullParticleLayer();

        /// <summary>Hides the whole playfield (song select / results do not render it).</summary>
        public void SetVisible(bool visible)
        {
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }


        Sprite whiteSprite;
        readonly Sprite[] chipSprites = new Sprite[2];    // sp_note_chip_normal_0/1  (blue / pink, 22x7)
        Sprite mineSprite;       // sp_note_chip_mine_normal_0
        readonly Sprite[] holdBodySprites = new Sprite[2];  // sp_note_hold_normal_0/1 (blue / pink, 22x1)
        // 0 = normal, 1 = timing, 2 = mine; each holds the L/M/R frames
        readonly Sprite[][] bumperSets = { new Sprite[3], new Sprite[3], new Sprite[3] };
        // Custom Songs Mod wide bumpers (.vsc type 9..12): normal + strict per shape (3l / 3r / 4)
        readonly Sprite[] wideBumperSprites = new Sprite[6];
        // wide bumper mines (.vsc type 13/14): 3-wide (_3b) and 4-wide (_4b)
        readonly Sprite[] wideMineSprites = new Sprite[2];
        Sprite laneOverlaySprite;   // sp_noteLaneOverlay   (16x20)
        Sprite holdOverlaySprite;   // sp_holdnote_overlay  (93x36)
        SpriteRenderer laneOverlayRenderer;
        SpriteRenderer greenLaneOverlay;
        readonly NoteSkinView noteSkins = new NoteSkinView();

        /// <summary>
        /// Values written outside the .vsm timeline (custom mpf scripts). Forwards to the note
        /// skin sampler, which reads the chorus overlay mod.
        /// </summary>
        public Play.ModValueStore Mods
        {
            get => mods;
            set
            {
                mods = value;
                noteSkins.Mods = value;
            }
        }
        Play.ModValueStore mods;
        /// <summary><c>mod_chorus_greenleft_overlay</c>, read by the press beams for their skin swap.</summary>
        public float GreenOverlay => noteSkins.Green;
        readonly MaterialPropertyBlock skinProperties = new MaterialPropertyBlock();
        Material skinBlendMaterial;
        Material defaultNoteMaterial;
        SpriteRenderer holdOverlayRenderer;
        SpriteRenderer judgeLineRenderer;
        readonly List<SpriteRenderer> laneFallbackRenderers = new List<SpriteRenderer>();
        readonly List<Color> laneFallbackColors = new List<Color>();
        SpriteRenderer drivenLine;
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        int used, previousUsed;

        sealed class RenderNote
        {
            public double Ms;
            public double End;
            public int Lane;
            public Play.NoteKind Kind;
            public int IndexInLane;
            public int GroupId;
            public Play.LaneNote Source;
        }

        readonly List<RenderNote> notes = new List<RenderNote>();
        readonly List<RenderNote> visualNotes = new List<RenderNote>();
        Play.PlaySession session;
        int firstVisibleNote;
        double[] previewEnds;

        // Random access without simulating judgements. Prefix maxima keep a hold that
        // started before the seek in the visible range, even across intervening chips.
        public void SetPreviewChart(Play.PlaySession preview)
        {
            SetChart(preview);
            previewEnds = new double[notes.Count];
            double end = double.NegativeInfinity;
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                previewEnds[i] = end = Math.Max(end, n.Kind == Play.NoteKind.Hold ? n.End : n.Ms);
            }
        }

        void SeekPreview(double ms)
        {
            int lo = 0, hi = previewEnds.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (previewEnds[mid] < ms) lo = mid + 1;
                else hi = mid;
            }
            firstVisibleNote = lo;
        }
        int stableLane;
        int stableNoteIndex;
        int stablePart;

        // fieldrot (IC extension): clockwise degrees applied to the drawn note sprites around the
        // judgement line midpoint. The active value is refreshed per note (global + fieldrotindN +
        // fieldrotgroupN); the lane background, judge line and overlays are written directly, so
        // they stay upright.
        double fieldRotationActive;
        double fieldPivotX = Play.NoteFieldRotation.DefaultPivotX;
        double fieldPivotY = Play.NoteFieldRotation.DefaultPivotY;

        // ------------------------------------------------------------------ init
        GameObject NewChild(string name)
        {
            var child = new GameObject(name) { layer = root.gameObject.layer };
            child.transform.SetParent(root, false);
            return child;
        }

        public void Init(Transform parent, SkinProvider skinProvider)
        {
            skin = skinProvider ?? new SkinProvider(SkinProvider.Mode.Placeholder);
            root = new GameObject("Playfield").transform;
            root.SetParent(parent, false);
            if (parent != null) root.gameObject.layer = parent.gameObject.layer;

            whiteSprite = MakeWhiteSprite();

            // every asset comes from SkinProvider (rule R3); in placeholder mode it returns null
            // and the draw calls below fall back to procedural quads
            chipSprites[0] = skin.Chip(0);
            chipSprites[1] = skin.Chip(1);
            mineSprite = skin.Mine();
            holdBodySprites[0] = skin.HoldBody(0);
            holdBodySprites[1] = skin.HoldBody(1);
            for (int b = 0; b < 3; b++)
            {
                bumperSets[0][b] = skin.Bumper(0, b);
                bumperSets[1][b] = skin.Bumper(1, b);
                bumperSets[2][b] = skin.Bumper(2, b);
            }
            for (int s = 0; s < wideBumperSprites.Length; s++)
            {
                int shape = s / 2;
                int mask = shape == 1 ? Play.WideBumper.Right3
                    : shape == 2 ? Play.WideBumper.Full4
                    : Play.WideBumper.Left3;
                wideBumperSprites[s] = skin.WideBumper(mask, strict: (s % 2) == 1);
            }
            wideMineSprites[0] = skin.WideMine(Play.WideBumper.Left3);
            wideMineSprites[1] = skin.WideMine(Play.WideBumper.Full4);
            laneOverlaySprite = skin.LaneOverlay();
            holdOverlaySprite = skin.HoldOverlay();
            if (skin.CurrentMode == SkinProvider.Mode.Dev && chipSprites[0] == null)
                Debug.LogWarning("[Infinity/Creating] note sprites missing under Content/Play - falling back to procedural quads");

            for (int i = 0; i < PoolSize; i++) AddNoteRenderer();
            BuildDecor();
        }

        void BuildDecor()
        {
            var line = new Color(0.09f, 0.09f, 0.09f, 1f);
            float height = (float)(TopY - JudgeY);
            float midY = (float)((TopY + JudgeY) * 0.5);

            // Lane background: original sp_laneOverlay (93x180 content inside a 320x180 canvas,
            // left pair blue / right pair red, separators baked in). Drawn 1:1 over the canvas.
            if (laneOverlaySprite != null)
            {
                var go = NewChild("lanebg");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = laneOverlaySprite;
                sr.color = Color.white;
                sr.sortingOrder = RenderPriority.Track;
                sr.transform.localPosition = new Vector3((float)(Play.NoteFieldLayout.CanvasWidth * 0.5),
                    (float)(TopY * 0.5), 0);
                laneOverlayRenderer = sr;
            }

            // Judgement zone: original sp_holdnote_overlay (93x36) joins the bottom of the
            // lane overlay, i.e. the band below the judge line.
            if (holdOverlaySprite != null)
            {
                var go = NewChild("holdoverlay");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = holdOverlaySprite;
                sr.color = Color.white;
                sr.sortingOrder = RenderPriority.HoldOverlay;
                sr.transform.localPosition = new Vector3(160.5f, holdOverlaySprite.rect.height * 0.5f, 0);
                holdOverlayRenderer = sr;
            }

            // lane separators: only needed when the original overlay art is missing
            for (int i = 0; i <= 4 && laneOverlaySprite == null; i++)
            {
                float x = (float)(126 - LaneWidth * 0.5 + i * LaneWidth);
                var go = NewChild("sep" + i);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = whiteSprite;
                sr.color = line;
                sr.sortingOrder = RenderPriority.Track;
                sr.transform.localPosition = new Vector3(x, midY, 0);
                sr.transform.localScale = new Vector3(1f, height, 1f);
                AddLaneFallback(sr, line);
            }

            // bumper seams (slightly brighter, they are playable tracks)
            for (int b = 0; b < 3 && laneOverlaySprite == null; b++)
            {
                var go = NewChild("seam" + b);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = whiteSprite;
                sr.color = new Color(0.14f, 0.14f, 0.14f, 1f);
                sr.sortingOrder = RenderPriority.Track;
                sr.transform.localPosition = new Vector3((float)XOf(4 + b), midY, 0);
                sr.transform.localScale = new Vector3(1.5f, height, 1f);
                AddLaneFallback(sr, new Color(0.14f, 0.14f, 0.14f, 1f));
            }

            // judge line: the original is the top white row of sp_holdnote_overlay, which is
            // already drawn above, so only add a fallback line when the band sprite is missing.
            if (holdOverlaySprite == null)
            {
                var jl = NewChild("judgeline");
                var jlSr = jl.AddComponent<SpriteRenderer>();
                jlSr.sprite = whiteSprite;
                jlSr.color = new Color(0.95f, 0.95f, 0.95f, 1f);
                jlSr.sortingOrder = RenderPriority.HoldOverlay;
                jl.transform.localPosition = new Vector3(160.5f, (float)JudgeY, 0);
                jl.transform.localScale = new Vector3((float)(JudgeLineHalfWidth * 2), 1f, 1f);
                judgeLineRenderer = jlSr;
            }

            // obj_laneoverlay_Draw_0: when driven is nonzero the original draws an additional
            // 93px white line at TARGET_Y_POS on top of the baked lane overlay.
            var driven = NewChild("driven-line");
            drivenLine = driven.AddComponent<SpriteRenderer>();
            drivenLine.sprite = whiteSprite;
            drivenLine.color = Color.white;
            // obj_laneoverlay_Draw_0 draws this after draw_self(), so it must not share
            // the exact same sorting order as the lane overlay.
            drivenLine.sortingOrder = RenderPriority.DrivenLine;
            drivenLine.transform.localPosition = new Vector3(160.5f, (float)JudgeY, 0);
            drivenLine.transform.localScale = new Vector3((float)(JudgeLineHalfWidth * 2 - 11), 1f, 1f);
            driven.gameObject.SetActive(false);
        }

        void AddLaneFallback(SpriteRenderer renderer, Color color)
        {
            laneFallbackRenderers.Add(renderer);
            laneFallbackColors.Add(color);
        }

        static Sprite MakeWhiteSprite()
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            tex.filterMode = FilterMode.Point;
            return Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        // ----------------------------------------------------------------- chart
        public void SetChart(Play.PlaySession session)
        {
            this.session = session;
            notes.Clear();
            previewEnds = null;
            firstVisibleNote = 0;
            for (int lane = 0; lane < 7; lane++)
            {
                int index = 0;
                // Draw identical stacks once, retaining the last pending index.
                // Holds have individual tracked states and must remain independent.
                var stack = new Dictionary<(Play.NoteKind, int), RenderNote>();
                double at = double.NaN;
                foreach (var n in session.LaneNotes(lane))
                {
                    if (at != n.Ms) { stack.Clear(); at = n.Ms; }
                    if (n.Kind != Play.NoteKind.Hold && stack.TryGetValue((n.Kind, n.GroupId), out var existing))
                    {
                        existing.IndexInLane = index++;
                        existing.Source = n;
                        continue;
                    }
                    notes.Add(new RenderNote
                    {
                        Ms = n.Ms,
                        End = n.End,
                        Lane = lane,
                        Kind = n.Kind,
                        IndexInLane = index++,
                        GroupId = n.GroupId,
                        Source = n,
                    });
                    if (n.Kind != Play.NoteKind.Hold) stack[(n.Kind, n.GroupId)] = notes[notes.Count - 1];
                }
            }
            notes.Sort((a, b) => a.Ms.CompareTo(b.Ms));

            visualNotes.Clear();
            for (int lane = 0; lane < 7; lane++)
            {
                int index = 0;
                foreach (var n in session.VisualLaneNotes(lane))
                {
                    visualNotes.Add(new RenderNote
                    {
                        Ms = n.Ms,
                        End = n.End,
                        Lane = lane,
                        Kind = n.Kind,
                        IndexInLane = index++,
                        GroupId = n.GroupId,
                        Source = n,
                    });
                }
            }
            visualNotes.Sort((a, b) => a.Ms.CompareTo(b.Ms));
        }

        /// <summary>
        /// Original cc_Create_0 lane positions: keys 126/149/172/195 and bumpers 137/160/183.
        /// Bumper positions are integer pixels, not half-pixel seam coordinates.
        /// </summary>
        public static double BaseLaneX(int lane)
            => Play.NoteFieldLayout.BaseLaneX(lane);

        double XOf(int lane) => BaseLaneX(lane);

        /// <summary>Rotates an unrotated playfield point for this note's lane/group (fieldrot).</summary>
        static void RotateAnchor(Play.NoteMotionSnapshot motion, int lane, int groupId,
            float x, float y, out float rotatedX, out float rotatedY)
        {
            Play.NoteFieldGeometry.Rotate(motion, x, y, lane, groupId,
                out double rx, out double ry);
            rotatedX = (float)rx;
            rotatedY = (float)ry;
        }

        /// <summary>Same rotation for a wide bar, which also carries <c>fieldrotind7</c>.</summary>
        static void RotateWideAnchor(Play.NoteMotionSnapshot motion, int lane, int groupId,
            int mask, float x, float y, out float rotatedX, out float rotatedY)
        {
            Play.NoteFieldGeometry.RotateWide(motion, x, y, lane, groupId, mask,
                out double rx, out double ry);
            rotatedX = (float)rx;
            rotatedY = (float)ry;
        }

        /// <summary>Lane centre in playfield x, for callers that emit effects (e.g. hit particles).</summary>
        public float LaneX(int lane) => (float)XOf(lane);

        /// <summary>
        /// Original Y mapping (gmlNoteModsY): y = 144 - distance*0.1*scroll, in the game's
        /// downward Y. Unity is upward, so the result is mirrored: unityY = 180 - y.
        /// </summary>
        float YOf(double distance, int lane, Play.NoteMotionSnapshot snapshot)
            => YOf(distance, lane, 0, snapshot);

        float YOf(double distance, int lane, int group, Play.NoteMotionSnapshot snapshot)
        {
            double yGm = snapshot.Y(distance, lane, group);
            return (float)(180.0 - (NoteAlignmentOffset + yGm));
        }

        // ---------------------------------------------------------------- render
        /// <summary>
        /// Compatibility overload for callers that do not have a VSM timeline. Gameplay uses the
        /// snapshot overload below so every note and hit effect shares the same per-frame values.
        /// </summary>
        public void Render(double nowMs)
        {
            Render(nowMs, Play.NoteMotionSampler.Legacy(
                nowMs, NoteSpeed, YOffset, Driven, BeatsPerSecond, Wave));
        }

        public void Render(double nowMs, Play.NoteMotionSnapshot motion)
        {
            if (motion == null) motion = Play.NoteMotionSampler.Legacy(
                nowMs, NoteSpeed, YOffset, Driven, BeatsPerSecond, Wave);
            if (root == null) return;
            previousUsed = used;
            used = 0;
            if (previewEnds != null) SeekPreview(nowMs);
            else AdvanceVisibleWindow();
            UpdateOverlayAlpha(motion);
            UpdateDrivenLine(motion);
            float judgeLineY = (float)(180.0 - motion.JudgementLineY);
            // fieldrot pivot: the middle of the judgement line, which is where notes are judged
            fieldPivotX = Play.NoteFieldRotation.DefaultPivotX;
            fieldPivotY = Play.NoteFieldRotation.PivotYOf(motion.JudgementLineY);
            fieldRotationActive = motion.FieldRotation;

            cameraPadding = CameraView?.PrepareCulling((float)fieldPivotY) ?? 0;
            UpdateLaneExtent();
            double futureDistance = 0.0;
            for (int lane = 0; lane < Play.NoteMotion.LaneCount; lane++)
                for (int index = 0; index < motion.GroupCount; index++)
                {
                    int groupId = motion.GroupIdAt(index);
                    futureDistance = Math.Max(futureDistance, motion.FutureDistance(lane, groupId, cameraPadding));
                }
            double scrollTimeMs = motion.ScrollTimeMs;
            // The list is sorted by timestamp, not by timing-group velocity.
            futureDistance += Math.Max(0, VisualOffsetMs);

            for (int i = firstVisibleNote; i < notes.Count; i++)
            {
                var n = notes[i];
                if (previewEnds != null)
                {
                    if ((n.Kind == Play.NoteKind.Hold ? n.End : n.Ms) < nowMs) continue;
                }
                else if (!IsRenderable(session, n.Lane, n.IndexInLane, n.Kind, n.Source)) continue;
                if (n.Ms > motion.DrawUntilMs) break;
                stableLane = n.Lane;
                stableNoteIndex = n.IndexInLane;
                stablePart = 0;

                double distance = n.Ms - scrollTimeMs;
                if (distance > futureDistance) break;
                double lead = motion.CalibrationLeadMs(n.GroupId, VisualOffsetMs);
                distance -= lead;
                float y = YOf(distance, n.Lane, n.GroupId, motion);
                // Position is not a lifetime signal. Negative velocity can legitimately park a
                // future note below the field before it rises toward the judgement line.
                // The original pressed-hold drawer has no viewport rejection, so active holds
                // must not be discarded merely because a mod moved the sampled body off screen.
                if (n.Kind != Play.NoteKind.Hold && y < -50f - cameraPadding) continue;

                float x = (float)(XOf(n.Lane) + motion.X(distance, n.Lane, n.GroupId));
                float noteAlpha = Mathf.Clamp01((float)motion.Alpha(n.Lane, n.GroupId));
                float rotation = (float)motion.Rotation(n.GroupId);
                fieldRotationActive = motion.FieldRotationFor(n.Lane, n.GroupId);
                float rotOffsetX = (((rotation % 360f) + 450f) % 360f) >= 180f ? 1f : 0f;
                float rotOffsetY = (((rotation % 360f) + 360f) % 360f) >= 180f ? 1f : 0f;
                // The original picks frame 0/1 with `subimg = i >= 2`: blue on lanes 0-1,
                // pink on lanes 2-3 (obj_note_rendering_Draw_0).
                int side = n.Lane >= 2 ? 1 : 0;
                var chipArt = chipSprites[side];
                var holdArt = holdBodySprites[side];
                float green = side == 0 ? noteSkins.AllisonMix : 0f;

                if (n.Kind == Play.NoteKind.Hold && n.End > n.Ms)
                {
                    // obj_pressed_holds_Draw_0: once held becomes false, alpha stays at 0.5.
                    // Re-pressing does not restore held, so the hold never becomes bright again.
                    float alpha = noteAlpha * (session != null && session.IsHoldDimmed(n.Source) ? 0.5f : 1f);
                    Color holdTint = new Color(1f, 1f, 1f, alpha);
                    bool headConsumed = session != null &&
                                        !session.IsNotePending(n.Lane, n.IndexInLane);
                    bool activeHold = previewEnds != null ? nowMs > n.Ms :
                        session != null && session.IsHoldTracked(n.Source);
                    if (previewEnds != null) headConsumed = activeHold;
                    int holdOrder = RenderPriority.Hold(activeHold);

                    float headGm = (float)(NoteAlignmentOffset + motion.Y(distance, n.Lane, n.GroupId));
                    float tailGm = (float)(NoteAlignmentOffset + 6.0
                        + motion.Y(n.End - scrollTimeMs - lead, n.Lane, n.GroupId));
                    float tailAnchorY = 180f - tailGm;
                    bool hasBody = TryGetHoldBodyBounds(
                        headGm, tailGm, activeHold || headConsumed,
                        out float bodyTop, out float bodyBottom);
                    if (hasBody)
                    {
                        ExtendLegacyBody(ref bodyTop, ref bodyBottom, green, activeHold || headConsumed);
                        hasBody = ClipHoldBodyToJudgeLine(
                            ref bodyTop, ref bodyBottom, judgeLineY);
                    }
                    if (hasBody)
                    {
                        float h = bodyTop - bodyBottom;
                        float mid = (bodyTop + bodyBottom) * 0.5f;
                        RotateAnchor(motion, n.Lane, n.GroupId, x, mid,
                            out float bodyX, out float bodyY);
                        if (holdArt != null)
                            DrawSkinned(SkinPart.Body, side, holdArt, green, bodyX, bodyY,
                                1f, h, holdOrder, holdTint);
                        else
                            DrawQuad(bodyX, bodyY, (float)HoldBodyWidth, h,
                                new Color(0.93f, 0.93f, 0.93f, 0.16f * alpha), holdOrder);
                    }

                    RotateAnchor(motion, n.Lane, n.GroupId, x, 180f - headGm,
                        out float headX, out float headY);
                    RotateAnchor(motion, n.Lane, n.GroupId, x, tailAnchorY,
                        out float tailX, out float tailY);
                    if (!activeHold && !headConsumed &&
                        IsHoldEndCapAboveJudgeLine(180f - headGm, judgeLineY))
                        DrawHeadTail(headX, headY, RenderPriority.Note, side, alpha, SkinPart.Head);
                    if (IsHoldEndCapAboveJudgeLine(tailAnchorY, judgeLineY))
                        DrawHeadTail(tailX, tailY, holdOrder, side, alpha, SkinPart.Tail);
                    continue;
                }

                switch (n.Kind)
                {
                    case Play.NoteKind.Chip:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x, y - rotOffsetY,
                            out float ax, out float ay);
                        if (chipArt != null)
                            DrawSkinned(SkinPart.Chip, side, chipArt, green,
                                ax, ay, 1f, 1f, RenderPriority.Note,
                                new Color(1f, 1f, 1f, noteAlpha), rotation);
                        else
                            DrawQuad(ax, ay, (float)LaneWidth, (float)NoteHeight,
                                new Color(0.93f, 0.93f, 0.93f, noteAlpha),
                                RenderPriority.Note, rotation);
                        break;
                    }
                    case Play.NoteKind.BumperWide:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x + rotOffsetX, y - rotOffsetY,
                            out float ax, out float ay);
                        DrawBumper(0, n.Lane - 4, ax, ay,
                            RenderPriority.Note,
                            new Color(1f, 1f, 1f, noteAlpha), rotation);
                        break;
                    }
                    case Play.NoteKind.BumperChip:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x + rotOffsetX, y - rotOffsetY,
                            out float ax, out float ay);
                        DrawBumper(1, n.Lane - 4, ax, ay,
                            RenderPriority.Note,
                            new Color(1f, 1f, 1f, noteAlpha), rotation);   // type 8 = bumper timing
                        break;
                    }
                    case Play.NoteKind.MineKey:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x, y - rotOffsetY,
                            out float ax, out float ay);
                        if (mineSprite != null)
                            DrawSkinned(SkinPart.Mine, 0, mineSprite, green,
                                ax, ay, 1f, 1f,
                                RenderPriority.Note,
                                new Color(1f, 1f, 1f, noteAlpha), rotation);
                        else
                            DrawQuad(ax, ay, (float)NoteHeight, (float)NoteHeight,
                                new Color(1f, 0.30f, 0.34f, 0.95f * noteAlpha),
                                RenderPriority.Note, rotation);
                        break;
                    }
                    case Play.NoteKind.MineBumper:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x + rotOffsetX, y - rotOffsetY,
                            out float ax, out float ay);
                        DrawBumper(2, n.Lane - 4, ax, ay,
                            RenderPriority.Note,
                            new Color(1f, 1f, 1f, noteAlpha), rotation);   // type 7 = bumper mine
                        break;
                    }
                }
            }

            RenderVisualNotes(motion, futureDistance, scrollTimeMs, judgeLineY);
            RenderWideNotes(motion, futureDistance, scrollTimeMs, nowMs);
        }

        /// <summary>
        /// Wide bumpers (Custom Songs Mod types 9..12). A bar is judged from its first covered
        /// column, so its motion, alpha and fieldrot sample that lane, and the drawing x adds the
        /// distance from there to the middle of the covered span.
        /// </summary>
        void RenderWideNotes(Play.NoteMotionSnapshot motion, double futureDistance,
            double scrollTimeMs, double nowMs)
        {
            if (session == null) return;
            DrawWideNotes(motion, futureDistance, scrollTimeMs, session.WideLaneNotes, judged: true, nowMs);
            DrawWideNotes(motion, futureDistance, scrollTimeMs, session.VisualWideLaneNotes,
                judged: false);
        }

        readonly HashSet<(Play.NoteKind, int, int)> wideStack = new HashSet<(Play.NoteKind, int, int)>();

        void DrawWideNotes(Play.NoteMotionSnapshot motion, double futureDistance,
            double scrollTimeMs, IReadOnlyList<Play.LaneNote> list, bool judged, double nowMs = 0)
        {
            if (list == null || list.Count == 0) return;
            int start = judged ? session.NextWideIndex : 0;
            if (!judged || previewEnds != null)
            {
                double cutoff = judged ? nowMs : scrollTimeMs - VisualFadeMs;
                int hi = list.Count;
                start = 0;
                while (start < hi)
                {
                    int mid = (start + hi) / 2;
                    if (list[mid].Ms < cutoff) start = mid + 1;
                    else hi = mid;
                }
            }
            double at = double.NaN;
            for (int i = start; i < list.Count; i++)
            {
                var n = list[i];
                if (at != n.Ms) { at = n.Ms; wideStack.Clear(); }
                if (!wideStack.Add((n.Kind, n.GroupId, n.Covered))) continue;
                if (n.Ms > motion.DrawUntilMs) break;
                double distance = n.Ms - scrollTimeMs;
                // The wide channel can scroll faster than the lanes, so the bar has its own horizon.
                if (distance > Math.Max(futureDistance,
                        motion.FutureDistanceWide(Play.WideBumper.First(n.Covered), n.GroupId,
                            n.Covered, cameraPadding) + Math.Max(0, VisualOffsetMs)))
                {
                    // A later bar can belong to a slower group or mask.
                    if (CameraView != null) continue;
                    break;
                }
                if (!judged && distance < -VisualFadeMs) continue;

                if (judged) distance -= motion.CalibrationLeadMs(n.GroupId, VisualOffsetMs);
                int anchor = Play.WideBumper.First(n.Covered);
                float y = (float)(180.0 - (NoteAlignmentOffset
                    + motion.YWide(distance, anchor, n.GroupId, n.Covered)));
                if (y < -50f - cameraPadding) continue;

                float fade = judged || distance >= 0
                    ? 1f
                    : Mathf.Clamp01((float)(1.0 + distance / VisualFadeMs));
                float noteAlpha = Mathf.Clamp01((float)motion.AlphaWide(anchor, n.GroupId,
                    n.Covered)) * fade;
                float x = (float)(XOf(anchor) + Play.WideBumper.CenterOffset(n.Covered)
                    + motion.XWide(distance, anchor, n.GroupId, n.Covered));
                float rotation = (float)motion.Rotation(n.GroupId);
                fieldRotationActive = motion.FieldRotationWide(anchor, n.GroupId, n.Covered);
                float rotOffsetX = (((rotation % 360f) + 450f) % 360f) >= 180f ? 1f : 0f;
                float rotOffsetY = (((rotation % 360f) + 360f) % 360f) >= 180f ? 1f : 0f;

                RotateWideAnchor(motion, anchor, n.GroupId, n.Covered,
                    x + rotOffsetX, y - rotOffsetY,
                    out float ax, out float ay);
                bool mine = n.Kind == Play.NoteKind.WideMine;
                var art = mine
                    ? wideMineSprites[WideMineSpriteIndex(n.Covered)]
                    : wideBumperSprites[WideSpriteIndex(n.Covered,
                        n.Kind == Play.NoteKind.WideStrict)];
                if (art != null)
                    DrawArt(art, ax, ay, 1f, 1f, RenderPriority.Note,
                        new Color(1f, 1f, 1f, noteAlpha), rotation);
                else if (mine)
                    DrawQuad(ax, ay, (float)(Play.WideBumper.Width(n.Covered) - 1.0),
                        (float)NoteHeight, new Color(0.95f, 0.10f, 0.16f, 0.95f * noteAlpha),
                        RenderPriority.Note, rotation);
                else
                    DrawQuad(ax, ay, (float)Play.WideBumper.Width(n.Covered), (float)NoteHeight,
                        WideBumperColor(n.Covered, noteAlpha), RenderPriority.Note, rotation);
            }
        }

        static int WideMineSpriteIndex(int mask)
            => mask == Play.WideBumper.Full4 ? 1 : 0;

        static int WideSpriteIndex(int mask, bool strict)
        {
            int shape = mask == Play.WideBumper.Right3 ? 1
                : mask == Play.WideBumper.Full4 ? 2
                : 0;
            return shape * 2 + (strict ? 1 : 0);
        }

        /// <summary>Placeholder bar colours sampled from the mod's own 3l / 3r / 4 sprites.</summary>
        internal static Color WideBumperColor(int mask, float alpha)
        {
            Color rgb;
            if (mask == Play.WideBumper.Right3) rgb = new Color(0.824f, 0.773f, 0.012f);   // yellow
            else if (mask == Play.WideBumper.Full4) rgb = new Color(0.012f, 0.824f, 0.012f); // green
            else rgb = new Color(0.012f, 0.820f, 0.820f);                                   // cyan
            rgb.a = alpha;
            return rgb;
        }

        /// <summary>How long a noinput note keeps drawing after it passes the judgement line.</summary>
        const double VisualFadeMs = 200.0;

        /// <summary>
        /// Draws noinput-group notes. They follow the same group motion as real notes but never
        /// touch the judgement cursors; the head keeps travelling after the line and fades out
        /// (aff's noinput notes behave the same way).
        /// </summary>
        void RenderVisualNotes(Play.NoteMotionSnapshot motion, double futureDistance,
            double scrollTimeMs, float judgeLineY)
        {
            if (visualNotes.Count == 0) return;
            for (int i = 0; i < visualNotes.Count; i++)
            {
                var n = visualNotes[i];
                if (n.Ms > motion.DrawUntilMs) break;
                double distance = n.Ms - scrollTimeMs;
                if (distance > futureDistance) break;

                bool hold = n.Kind == Play.NoteKind.Hold && n.End > n.Ms;
                double tailDistance = hold ? n.End - scrollTimeMs : distance;
                if (tailDistance < -VisualFadeMs) continue;

                stableLane = n.Lane;
                stableNoteIndex = n.IndexInLane;
                stablePart = 0;

                float fade = tailDistance >= 0
                    ? 1f
                    : Mathf.Clamp01((float)(1.0 + tailDistance / VisualFadeMs));
                float noteAlpha = Mathf.Clamp01((float)motion.Alpha(n.Lane, n.GroupId)) * fade;
                  float x = (float)(XOf(n.Lane) + motion.X(distance, n.Lane, n.GroupId));
                  float rotation = (float)motion.Rotation(n.GroupId);
                  fieldRotationActive = motion.FieldRotationFor(n.Lane, n.GroupId);
                  float rotOffsetX = (((rotation % 360f) + 450f) % 360f) >= 180f ? 1f : 0f;
                float rotOffsetY = (((rotation % 360f) + 360f) % 360f) >= 180f ? 1f : 0f;
                int side = n.Lane >= 2 ? 1 : 0;
                var chipArt = chipSprites[side];
                float green = side == 0 ? noteSkins.AllisonMix : 0f;

                if (hold)
                {
                    float headGm = (float)(NoteAlignmentOffset + motion.Y(distance, n.Lane, n.GroupId));
                    float tailGm = (float)(NoteAlignmentOffset + 6.0
                        + motion.Y(tailDistance, n.Lane, n.GroupId));
                    Color tint = new Color(1f, 1f, 1f, noteAlpha);
                    var holdArt = holdBodySprites[side];
                    if (TryGetHoldBodyBounds(headGm, tailGm, false,
                            out float bodyTop, out float bodyBottom))
                    {
                        ExtendLegacyBody(ref bodyTop, ref bodyBottom, green, false);
                        float h = bodyTop - bodyBottom;
                        float mid = (bodyTop + bodyBottom) * 0.5f;
                        RotateAnchor(motion, n.Lane, n.GroupId, x, mid,
                            out float bodyX, out float bodyY);
                        if (holdArt != null)
                            DrawSkinned(SkinPart.Body, side, holdArt, green, bodyX, bodyY,
                                1f, h, RenderPriority.Hold(false), tint);
                        else
                            DrawQuad(bodyX, bodyY, (float)HoldBodyWidth, h,
                                new Color(0.93f, 0.93f, 0.93f, 0.16f * noteAlpha),
                                RenderPriority.Hold(false));
                    }
                    RotateAnchor(motion, n.Lane, n.GroupId, x, 180f - headGm,
                        out float headX, out float headY);
                    RotateAnchor(motion, n.Lane, n.GroupId, x, 180f - tailGm,
                        out float tailX, out float tailY);
                    DrawHeadTail(headX, headY, RenderPriority.Note, side, noteAlpha, SkinPart.Head);
                    DrawHeadTail(tailX, tailY, RenderPriority.Hold(false), side,
                        noteAlpha, SkinPart.Tail);
                    continue;
                }

                float y = YOf(distance, n.Lane, n.GroupId, motion);
                switch (n.Kind)
                {
                    case Play.NoteKind.Chip:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x, y - rotOffsetY,
                            out float ax, out float ay);
                        if (chipArt != null)
                            DrawSkinned(SkinPart.Chip, side, chipArt, green,
                                ax, ay, 1f, 1f, RenderPriority.Note,
                                new Color(1f, 1f, 1f, noteAlpha), rotation);
                        else
                            DrawQuad(ax, ay, (float)LaneWidth, (float)NoteHeight,
                                new Color(0.93f, 0.93f, 0.93f, noteAlpha),
                                RenderPriority.Note, rotation);
                        break;
                    }
                    case Play.NoteKind.BumperWide:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x + rotOffsetX, y - rotOffsetY,
                            out float ax, out float ay);
                        DrawBumper(0, n.Lane - 4, ax, ay,
                            RenderPriority.Note,
                            new Color(1f, 1f, 1f, noteAlpha), rotation);
                        break;
                    }
                    case Play.NoteKind.BumperChip:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x + rotOffsetX, y - rotOffsetY,
                            out float ax, out float ay);
                        DrawBumper(1, n.Lane - 4, ax, ay,
                            RenderPriority.Note,
                            new Color(1f, 1f, 1f, noteAlpha), rotation);
                        break;
                    }
                    case Play.NoteKind.MineKey:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x, y - rotOffsetY,
                            out float ax, out float ay);
                        if (mineSprite != null)
                            DrawSkinned(SkinPart.Mine, 0, mineSprite, green,
                                ax, ay, 1f, 1f, RenderPriority.Note,
                                new Color(1f, 1f, 1f, noteAlpha), rotation);
                        else
                            DrawQuad(ax, ay, (float)NoteHeight, (float)NoteHeight,
                                new Color(1f, 0.30f, 0.34f, 0.95f * noteAlpha),
                                RenderPriority.Note, rotation);
                        break;
                    }
                    case Play.NoteKind.MineBumper:
                    {
                        RotateAnchor(motion, n.Lane, n.GroupId, x + rotOffsetX, y - rotOffsetY,
                            out float ax, out float ay);
                        DrawBumper(2, n.Lane - 4, ax, ay,
                            RenderPriority.Note,
                            new Color(1f, 1f, 1f, noteAlpha), rotation);
                        break;
                    }
                }
            }
        }

        void AdvanceVisibleWindow()
        {
            while (firstVisibleNote < notes.Count)
            {
                var n = notes[firstVisibleNote];
                if (IsRenderable(session, n.Lane, n.IndexInLane, n.Kind, n.Source)) break;
                firstVisibleNote++;
            }
        }

        /// <summary>
        /// A note remains renderable until the judgement lane has consumed it. Holds get an
        /// additional lifetime after their head advances nextNote. This mirrors the original
        /// renderer starting at lane.nextNote plus the separate obj_pressed_holds instance.
        /// </summary>
        public static bool IsRenderable(Play.PlaySession session, int lane, int indexInLane,
            Play.NoteKind kind, Play.LaneNote source)
        {
            if (session == null) return false;
            if (kind == Play.NoteKind.Hold && session.IsHoldTracked(source)) return true;
            return session.IsNotePending(lane, indexInLane);
        }

        /// <summary>
        /// Calculates the visible body interval in Unity space. For an active hold, only the head
        /// anchor is clamped to the original y=140 point; the tail keeps its projected endpoint.
        /// Collapsing both anchors to 140 makes the body vanish when a velocity/yoffset event throws
        /// the future tail below the line, which is the failure this compatibility guard prevents.
        /// </summary>
        public static bool TryGetHoldBodyBounds(float headGm, float tailGm, bool active,
            out float bodyTop, out float bodyBottom)
        {
            if (active)
            {
                headGm = Mathf.Min(headGm, 140f);
            }
            else if (tailGm > headGm)
            {
                float tmp = headGm;
                headGm = tailGm;
                tailGm = tmp;
            }

            float upperGm = Mathf.Min(headGm, tailGm);
            float lowerGm = Mathf.Max(headGm, tailGm);
            float bodyTopGm = upperGm + 4f - HoldBodyCapOverlap;
            float bodyBottomGm = active ? lowerGm + 4f : lowerGm - 3f;
            bodyTop = 180f - bodyTopGm;
            bodyBottom = 180f - bodyBottomGm;
            return bodyTop > bodyBottom;
        }

        /// <summary>
        /// The end sprite is seven pixels tall. Hide it before any part crosses the judgement line,
        /// not only when its center has already crossed.
        /// </summary>
        public static bool IsHoldEndCapAboveJudgeLine(float centerY, float judgeLineY)
            => centerY - (float)NoteHeight * 0.5f >= judgeLineY;

        public static bool ClipHoldBodyToJudgeLine(ref float top, ref float bottom, float judgeLineY)
        {
            bottom = Mathf.Max(bottom, judgeLineY);
            return top > bottom;
        }

        void UpdateDrivenLine(Play.NoteMotionSnapshot motion)
        {
            if (drivenLine == null) return;
            bool active = Math.Abs(motion.Driven) > 1e-9;
            if (drivenLine.gameObject.activeSelf != active)
                drivenLine.gameObject.SetActive(active);
            if (active)
                drivenLine.transform.localPosition = new Vector3(
                    160.5f, (float)(180.0 - motion.JudgementLineY), 0f);
        }

        float previousLaneTop = (float)TopY;
        SpriteRenderer extendedGreen;

        // The built-in lane art repeats one row. Extend its far end without moving the
        // hold overlay, judgement line or particle origins when the camera reveals more track.
        void UpdateLaneExtent()
        {
            float top = (float)TopY + cameraPadding;
            if (top == previousLaneTop && extendedGreen == greenLaneOverlay) return;
            previousLaneTop = top;
            extendedGreen = greenLaneOverlay;
            SetHeight(laneOverlayRenderer);
            SetHeight(greenLaneOverlay);
            SetHeight(legacyUpper);
            foreach (var line in laneFallbackRenderers)
            {
                var t = line.transform;
                t.localScale = new Vector3(t.localScale.x, top - (float)JudgeY, 1);
                t.localPosition = new Vector3(t.localPosition.x, (top + (float)JudgeY) / 2, 0);
            }

            void SetHeight(SpriteRenderer lane)
            {
                if (lane == null) return;
                lane.transform.localScale = new Vector3(1, top / (float)TopY, 1);
                lane.transform.localPosition = new Vector3(160, top / 2, 0);
            }
        }

        void UpdateOverlayAlpha(Play.NoteMotionSnapshot motion)
        {
            float backgroundAlpha = Mathf.Clamp01((float)motion.BackgroundAlpha);
            float holdOverlayAlpha = Mathf.Clamp01((float)motion.HoldOverlayAlpha);

            if (legacyUpper != null) legacyUpper.color = new Color(1,1,1,backgroundAlpha);
            if (laneOverlayRenderer != null)
                laneOverlayRenderer.color = new Color(1f, 1f, 1f, backgroundAlpha);
            for (int i = 0; i < laneFallbackRenderers.Count; i++)
            {
                Color color = laneFallbackColors[i];
                color.a *= backgroundAlpha;
                laneFallbackRenderers[i].color = color;
            }

            if (holdOverlayRenderer != null)
                holdOverlayRenderer.color = new Color(1f, 1f, 1f, holdOverlayAlpha);
            if (judgeLineRenderer != null)
                judgeLineRenderer.color = new Color(0.95f, 0.95f, 0.95f, holdOverlayAlpha);

            if (greenLaneOverlay == null && noteSkins.Green > 0f)
            {
                var art = skin.GimmickNoteSprite("sp_laneOverlay_allison_0");
                if (art != null)
                {
                    greenLaneOverlay = NewChild("Allison Lane Overlay").AddComponent<SpriteRenderer>();
                    greenLaneOverlay.transform.localPosition = new Vector3(160f, 90f, 0f);
                    greenLaneOverlay.sortingOrder = RenderPriority.DrivenLine + 1;
                    greenLaneOverlay.sprite = art;
                }
            }
            if (greenLaneOverlay != null)
            {
                greenLaneOverlay.enabled = noteSkins.Green > 0f;
                greenLaneOverlay.color = new Color(1f, 1f, 1f, noteSkins.Green);
            }
        }

        /// <summary>
        /// Draws a bumper note. <paramref name="set"/> selects the original sprite set:
        /// 0 = sp_note_bumper_normal, 1 = sp_note_bumper_timing_normal, 2 = sp_note_bumper_mine_normal.
        /// Each set holds the L/M/R frames (0/1/2) that the game picks with subimg = lane-4.
        /// </summary>
        void DrawBumper(int set, int index, float x, float y, int order,
            Color? tint = null, float rotationDeg = 0f)
        {
            index = Mathf.Clamp(index, 0, 2);
            set = Mathf.Clamp(set, 0, 2);
            var frame = bumperSets[set][index];
            if (frame != null)
            {
                float offset = BumperSpriteCenterOffset(frame, set);
                var part = set == 0 ? SkinPart.Bumper : set == 1 ? SkinPart.Timing : SkinPart.BumperMine;
                DrawSkinned(part, index, frame, index == 0 ? noteSkins.AllisonMix : 0f,
                    x + offset, y, 1f, 1f, order, tint ?? Color.white, rotationDeg);
                return;
            }

            var col = tint ?? BumperColor(index);
            float w = (float)(LaneWidth * 2 - 1);
            DrawQuad(x, y, w, (float)NoteHeight, col, order, rotationDeg);
        }

        // The original origin is 53 in the 107px normal/timing frames and 22 in the 45px mines.
        internal static float BumperSpriteCenterOffset(Sprite frame, int set)
            => frame.rect.width * 0.5f - (set == 2 ? 22f : 53f);

        /// <summary>Colors sampled from the game's own sp_note_bumper_normal_0/1/2 sprites.</summary>
        internal static Color BumperColor(int index)
        {
            switch (index)
            {
                case 0: return new Color(0.016f, 0.117f, 1f);       // L →blue  #041EFF
                case 1: return new Color(0.816f, 0f, 1f);           // M →magenta #D000FF
                default: return new Color(0.949f, 0.051f, 0.153f);  // R →red   #F20D27
            }
        }

        void DrawQuad(float x, float y, float w, float h, Color color, int order, float rotationDeg = 0f)
        {
            if (CameraView != null && !CameraView.Visible(x, y, Mathf.Abs(w) + Mathf.Abs(h))) return;
            var sr = Take();
            if (sr == null) return;
            sr.sprite = whiteSprite;
            sr.color = color;
            // callers pass the already field-rotated anchor (NoteFieldGeometry / RotateAnchor)
            sr.transform.localPosition = new Vector3(x, y, NextStableDepth());
            sr.transform.localScale = new Vector3(w, h, 1f);
            sr.transform.localRotation = Quaternion.Euler(0, 0,
                rotationDeg + Play.NoteFieldRotation.SpriteAngle(fieldRotationActive));
            sr.sortingOrder = order;
        }

        /// <summary>Draws a sprite at its native size (PPU=1 →1 unit per pixel) with an optional tint.</summary>
        SpriteRenderer DrawArt(Sprite sp, float x, float y, float scaleX, float scaleY, int order,
            Color? tint = null, float rotationDeg = 0f)
        {
            if (CameraView != null && sp != null &&
                !CameraView.Visible(x, y, sp.bounds.size.x * Mathf.Abs(scaleX) +
                    sp.bounds.size.y * Mathf.Abs(scaleY))) return null;
            var sr = Take();
            if (sr == null) return null;
            sr.sprite = sp;
            sr.color = tint ?? Color.white;
            sr.transform.localPosition = new Vector3(x, y, NextStableDepth());
            sr.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            sr.transform.localRotation = Quaternion.Euler(0, 0,
                rotationDeg + Play.NoteFieldRotation.SpriteAngle(fieldRotationActive));
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>call_callback_mod("changeskin") — forwards to the note skin sampler.</summary>
        public bool TriggerSkinChange(double skinId, double timeMs, bool enabled)
            => noteSkins.TriggerSkinChange(skinId, timeMs, enabled);

        /// <summary>Drops script-side skin state on chart load.</summary>
        public void ResetScriptSkin() => noteSkins.ResetScriptTriggers();
        public void SetSkinFrame(VsmTimeline timeline, double timeMs, bool enabled)
        {
            noteSkins.Sample(timeline, timeMs, enabled);
            if (HitFx != null) HitFx.LegacyUi = LegacyUi;
            if (HitBoxes != null) HitBoxes.LegacyUi = LegacyUi;
            if (laneOverlayRenderer == null || holdOverlayRenderer == null) return;
            if (LegacyUi && legacyUpper == null)
            {
                legacyUpper = NewChild("Legacy frame").AddComponent<SpriteRenderer>();
                legacyUpper.sprite = skin.GimmickNoteSprite("sp_lg_frame_upper_0");
                legacyUpper.sortingOrder = RenderPriority.Track + 1;
                legacyUpper.transform.localPosition = new Vector3(160,90,0);
            }
            if (legacyUpper != null) legacyUpper.enabled = LegacyUi;
            laneOverlayRenderer.sprite = LegacyUi
                ? skin.GimmickNoteSprite("sp_laneOverlay_old_0") ?? laneOverlaySprite : laneOverlaySprite;
            holdOverlayRenderer.sprite = LegacyUi
                ? skin.GimmickNoteSprite("sp_lg_asset_receptors_0") ?? holdOverlaySprite : holdOverlaySprite;
            holdOverlayRenderer.transform.localPosition = holdOverlayRenderer.sprite == holdOverlaySprite
                ? new Vector3(160.5f, holdOverlaySprite.rect.height * .5f, 0) : new Vector3(160,90,0);
        }

        SpriteRenderer legacyUpper;
        public bool LegacyUi => noteSkins.LegacyUi;

        public void DisposeSkins()
        {
            if (skinBlendMaterial != null) UnityEngine.Object.Destroy(skinBlendMaterial);
            if (whiteSprite != null)
            {
                UnityEngine.Object.Destroy(whiteSprite.texture);
                UnityEngine.Object.Destroy(whiteSprite);
            }
        }

        void ExtendLegacyBody(ref float top, ref float bottom, float green, bool held)
        {
            if (noteSkins.Skin != 4) return;
            top += 6 * (1 - green);
            if (!held) bottom -= 7 * (1 - green);
        }

        void DrawSkinned(SkinPart part, int frame, Sprite normal, float green, float x, float y,
            float scaleX, float scaleY, int order, Color tint, float rotation = 0f)
        {
            // Legacy bodies extend behind both caps. The sub-pixel depth offset can
            // round away in camera space, so keep opaque bodies in a lower draw order.
            if (noteSkins.Skin == 4 && part == SkinPart.Body) order--;
            var source = noteSkins.Select(skin, noteSkins.Skin, part, frame, normal);
            var target = green > 0f ? noteSkins.Select(skin, NoteSkinView.Allison, part, frame, null) : null;
            if (target == null)
            {
                DrawArt(source, x, y, scaleX, scaleY, order, tint, rotation);
                return;
            }
            if (green >= 1f || part == SkinPart.Mine || part == SkinPart.BumperMine)
            {
                DrawArt(target, x, y, scaleX, scaleY, order, tint, rotation);
                return;
            }

            if (skinBlendMaterial == null)
            {
                var shader = Shader.Find("InfinityCreating/NoteSkinBlend");
                if (shader == null || !shader.isSupported)
                {
                    DrawArt(source, x, y, scaleX, scaleY, order, tint, rotation);
                    return;
                }
                skinBlendMaterial = new Material(shader);
            }

            // Blend from the selected base, even when the overlay alpha stays constant.
            float width = source.rect.width;
            float height = source.rect.height;
            var renderer = DrawArt(whiteSprite, x, y, width * scaleX, height * scaleY, order, tint, rotation);
            if (renderer == null) return;
            renderer.sharedMaterial = skinBlendMaterial;
            skinProperties.SetTexture("_SourceSkin", source.texture);
            skinProperties.SetTexture("_TargetSkin", target.texture);
            skinProperties.SetVector("_TargetScale", new Vector4(width / target.rect.width, height / target.rect.height));
            skinProperties.SetFloat("_SkinMix", green);
            renderer.SetPropertyBlock(skinProperties);
        }

        /// <summary>Hold head/tail: the normal skin reuses the chip sprite for both (GML: lane_sprites[1]/[3]).</summary>
        void DrawHeadTail(float x, float y, int order, int side, float alpha, SkinPart part)
        {
            var art = chipSprites[side];
            Color tint = new Color(1f, 1f, 1f, alpha);
            if (art != null)
                DrawSkinned(part, side, art, side == 0 ? noteSkins.AllisonMix : 0f, x, y, 1f, 1f, order, tint);
            else DrawQuad(x, y, (float)LaneWidth, (float)NoteHeight, tint, order);
        }

        void AddNoteRenderer()
        {
            var go = NewChild("n" + pool.Count);
            var sr = go.AddComponent<SpriteRenderer>();
            if (pool.Count == 0) defaultNoteMaterial = sr.sharedMaterial;
            sr.sortingOrder = RenderPriority.Note;
            go.SetActive(false);
            pool.Add(sr);
        }

        SpriteRenderer Take()
        {
            if (used >= pool.Count) AddNoteRenderer();
            var sr = pool[used++];
            if (skinBlendMaterial != null && sr.sharedMaterial == skinBlendMaterial)
            {
                sr.sharedMaterial = defaultNoteMaterial;
                sr.SetPropertyBlock(null);
            }
            if (!sr.gameObject.activeSelf) sr.gameObject.SetActive(true);
            sr.transform.localRotation = Quaternion.identity;
            return sr;
        }

        float NextStableDepth()
            => RenderPriority.StableNoteDepth(stableLane, stableNoteIndex, stablePart++);

        /// <summary>Hides sprites that were not used this frame.</summary>
        public void EndFrame()
        {
            for (int i = used; i < previousUsed; i++)
                if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }
    }
}
