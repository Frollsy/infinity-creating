using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace InfinityCreating.View
{
    /// <summary>
    /// The single entry point for skin assets (rule R3 in docs/ARCHITECTURE.md).
    ///
    /// Dev mode reads sprite sheets the user places in the game-root <c>Content/Play</c> folder
    /// (that folder is never shipped with the repository). Placeholder mode returns <c>null</c>
    /// for every asset, which
    /// makes <see cref="PlayfieldView"/> fall back to its procedural quads — that is the build we
    /// can hand to other people without shipping extracted art.
    /// </summary>
    public sealed class SkinProvider
    {
        public enum Mode
        {
            Dev = 0,
            Placeholder = 1,
            Auto = 2,
        }

        readonly Mode mode;
        readonly string contentRoot;
        readonly long jacketBudgetBytes;
        readonly long thumbnailBudgetBytes;
        readonly Sprite[] chip = new Sprite[2];
        readonly Sprite[] holdBody = new Sprite[2];
        readonly Sprite[] mine = new Sprite[1];
        readonly Sprite[][] bumper = { new Sprite[3], new Sprite[3], new Sprite[3] };
        readonly Sprite[] laneOverlay = new Sprite[1];
        /// <summary>Bottom-centre pivots (press beams), cached by asset path.</summary>
        readonly System.Collections.Generic.Dictionary<string, Sprite> bottomAnchoredCache =
            new System.Collections.Generic.Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        readonly Sprite[] holdOverlay = new Sprite[1];
        readonly Texture2D[] judge = new Texture2D[6];
        readonly Texture2D[] combo = new Texture2D[10];
        readonly Texture2D[] ramPlane = new Texture2D[61];
        readonly Texture2D[] ramNative = new Texture2D[7];
        readonly Texture2D[] angelstarChecker = new Texture2D[3];
        readonly Texture2D[] stars = new Texture2D[4];
        Texture2D fireworkStar;
        readonly Texture2D[] fireworkParticles = new Texture2D[4];
        Texture2D sidebar3;
        Texture2D sidebar4;
        readonly Texture2D[] loreleiSides = new Texture2D[2];
        Texture2D sideTrailParticle;
        Texture2D astellionSpark;
        Texture2D dfGrid;
        Texture2D dfSideLine;
        Texture2D zeroBlip;
        Texture2D zeroSaturday;
        readonly Texture2D[] staticNoise = new Texture2D[4];
        Texture2D screenWhiteFlash;
        Texture2D screenOutsideCover;
        Texture2D screenTrackCover;
        Texture2D screenFullCover;
        readonly Sprite[] dust = new Sprite[4];
        readonly Sprite[] noteParticles = new Sprite[5];
        Texture2D proxyPostProcessNoise;
        Texture2D filmNoise;
        Texture2D underwaterNoise;
        Texture2D backgroundHeatHazeNoise;
        sealed class JacketCacheEntry
        {
            public Texture2D Texture;
            public long Bytes;
        }

        const long DefaultJacketBudget = 192L * 1024 * 1024;
        const long DefaultThumbnailBudget = 32L * 1024 * 1024;
        const long DefaultChartImageBudget = 128L * 1024 * 1024;
        readonly Dictionary<string, JacketCacheEntry> chartJackets =
            new Dictionary<string, JacketCacheEntry>(StringComparer.OrdinalIgnoreCase);
        readonly LinkedList<string> jacketLru = new LinkedList<string>();
        readonly Dictionary<string, RenderTexture> chartThumbnails =
            new Dictionary<string, RenderTexture>(StringComparer.OrdinalIgnoreCase);
        readonly LinkedList<string> thumbnailLru = new LinkedList<string>();
        readonly HashSet<string> failedJackets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Texture2D> chartImages =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Texture2D> readableJackets =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        readonly LinkedList<string> chartImageLru = new LinkedList<string>();
        readonly HashSet<string> failedChartImages =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Texture2D> textureCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Sprite> spriteCache =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        long jacketBytes;
        long thumbnailBytes;
        long chartImageBytes;

        public SkinProvider(Mode mode, string contentRoot = null,
            long jacketBudget = DefaultJacketBudget, long thumbnailBudget = DefaultThumbnailBudget)
        {
            this.mode = mode;
            this.contentRoot = Path.GetFullPath(contentRoot ??
                Path.Combine(Application.dataPath, ".."));
            jacketBudgetBytes = Math.Max(1, jacketBudget);
            thumbnailBudgetBytes = Math.Max(1, thumbnailBudget);
        }

        public Mode CurrentMode => mode;
        public long CachedJacketBytes => jacketBytes;
        public long CachedThumbnailBytes => thumbnailBytes;
        public int CachedJacketCount => chartJackets.Count;
        public int CachedThumbnailCount => chartThumbnails.Count;
        public long CachedChartImageBytes => chartImageBytes;
        public int CachedChartImageCount => chartImages.Count;
        bool LoadExternalArt => mode != Mode.Placeholder;

        /// <summary>Blue (0) / pink (1) chip frame — the original picks it with <c>subimg = lane >= 2</c>.</summary>
        public Sprite Chip(int side) => LoadSprite(chip, side, "Play/sp_note_chip_normal_" + side);

        /// <summary>Blue (0) / pink (1) hold body (22x1, stretched vertically by the renderer).</summary>
        public Sprite HoldBody(int side) => LoadSprite(holdBody, side, "Play/sp_note_hold_normal_" + side);

        public Sprite Mine() => LoadSprite(mine, 0, "Play/sp_note_chip_mine_normal_0");

        public Sprite GimmickNoteSprite(string name)
        {
            if (!LoadExternalArt) return null;
            string path = (name.StartsWith("sp_lg_", StringComparison.Ordinal) || name == "sp_laneOverlay_old_0"
                ? "Play/Legacy200/" : "Play/NoteSkins/") + name;
            if (spriteCache.TryGetValue(path, out var cached)) return cached;
            var texture = LoadTexture(path);
            var sprite = texture == null ? null : Sprite.Create(texture,
                new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                1f, 0, SpriteMeshType.FullRect);
            spriteCache[path] = sprite;
            return sprite;
        }

        /// <summary>Bumper sprite; <paramref name="set"/> 0 = normal, 1 = timing, 2 = mine.</summary>
        public Sprite Bumper(int set, int index)
        {
            string[] names = { "normal", "timing_normal", "mine_normal" };
            return LoadSprite(bumper[set], index,
                "Play/sp_note_bumper_" + names[Mathf.Clamp(set, 0, 2)] + "_" + index);
        }

        /// <summary>
        /// Custom Songs Mod "wide bumper" bar: 3-wide left / 3-wide right / 4-wide, normal or
        /// strict (timing) art. Every exported frame is 107x7 with the bar painted somewhere inside
        /// that canvas, so the sprite pivot is moved onto the artwork's own bounds; the renderer can
        /// then simply place it on the centre of the covered columns. Returns null when the art is
        /// absent, which makes the playfield draw its procedural bar instead (rule 3).
        /// </summary>
        public Sprite WideBumper(int mask, bool strict)
        {
            if (!LoadExternalArt) return null;
            string path = strict
                ? "Play/sp_note_bumper_timing_normal_" + Play.WideBumper.StrictArtSuffix(mask) + "_0"
                : "Play/sp_note_bumper_" + Play.WideBumper.ArtSuffix(mask) + "_0";
            var sprite = LoadCenteredOnArt(path);
            // A chart that asks for strict art on a machine that only has the normal set still gets
            // the right shape, just without the timing frame.
            if (sprite == null && strict)
                sprite = LoadCenteredOnArt(
                    "Play/sp_note_bumper_" + Play.WideBumper.ArtSuffix(mask) + "_0");
            return sprite;
        }

        /// <summary>
        /// Wide bumper mine art (<c>_3b</c> / <c>_4b</c>). Both the reference's flat naming and the
        /// game's <c>sp_note_bumper_mine_normal_*</c> series are accepted, so a hand-placed export
        /// works either way. Returns null when neither exists (the playfield then draws a red bar).
        /// </summary>
        public Sprite WideMine(int mask)
        {
            if (!LoadExternalArt) return null;
            string suffix = Play.WideBumper.MineArtSuffix(mask);
            var sprite = LoadCenteredOnArt("Play/sp_note_bumper_mine_normal_" + suffix + "_0");
            if (sprite == null)
                sprite = LoadCenteredOnArt("Play/sp_note_bumper_" + suffix + "_0");
            return sprite;
        }

        /// <summary>
        /// Loads a sprite whose pivot sits on the centre of the <b>bar</b>, i.e. the longest opaque
        /// horizontal run — not on the bounding box. The exported wide-bumper frames carry cap
        /// decorations outside the bar (3l's cap at x=5, 3r's at x=84..87, the 4-wide dashes at
        /// x=0/106), and a bounding-box pivot shifts the bar off the covered columns by ~4 px.
        /// </summary>
        Sprite LoadCenteredOnArt(string path)
        {
            if (spriteCache.TryGetValue(path, out var cached)) return cached;
            if (!textureCache.TryGetValue(path, out var texture))
            {
                texture = LoadReadableTexture(path);
                if (texture == null)
                {
                    spriteCache[path] = null;
                    return null;
                }
            }

            var pivot = ArtPivot(texture);
            var sprite = Sprite.Create(texture,
                new Rect(0f, 0f, texture.width, texture.height), pivot,
                1f, 0, SpriteMeshType.FullRect);
            spriteCache[path] = sprite;
            return sprite;
        }

        /// <summary>
        /// Pivot of the bar: the longest opaque horizontal run's centre on X, the artwork's vertical
        /// centre on Y. Normalised for <see cref="Sprite.Create"/>.
        /// </summary>
        static Vector2 ArtPivot(Texture2D texture)
        {
            int width = texture.width, height = texture.height;
            var pixels = texture.GetPixels32();
            int minY = height, maxY = -1;
            int barStart = 0, barLength = 0;
            for (int y = 0; y < height; y++)
            {
                int rowBase = y * width;
                bool rowHasPixels = false;
                int x = 0;
                while (x < width)
                {
                    while (x < width && pixels[rowBase + x].a == 0) x++;
                    int start = x;
                    while (x < width && pixels[rowBase + x].a != 0) x++;
                    if (x == start) break;
                    rowHasPixels = true;
                    int length = x - start;
                    if (length > barLength)
                    {
                        barLength = length;
                        barStart = start;
                    }
                }
                if (!rowHasPixels) continue;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            if (barLength <= 0) return new Vector2(0.5f, 0.5f);
            float pivotX = (barStart + barLength * 0.5f) / width;
            float pivotY = maxY < minY ? 0.5f : (minY + maxY + 1) * 0.5f / height;
            return new Vector2(pivotX, pivotY);
        }

        public Sprite LaneOverlay() => LoadSprite(laneOverlay, 0, "Play/sp_laneOverlay_0");

        /// <summary>
        /// <c>o_pressindicator</c>'s beam: 22x144, bottom-centre origin so the lane press tween
        /// scales it upward out of the judgement line. Lanes 0-1 use frame 0, lanes 2-3 frame 1.
        /// </summary>
        public Sprite PressIndicator(int frame, bool allison = false, bool legacy = false)
        {
            if (!LoadExternalArt) return null;
            string path = allison
                ? "Play/sp_pressindicator_allison_" + Mathf.Clamp(frame, 0, 1)
                : legacy ? "Play/Legacy200/sp_lg_press_" + Mathf.Clamp(frame, 0, 1)
                : "Play/sp_pressindicator_" + Mathf.Clamp(frame, 0, 1);
            if (bottomAnchoredCache.TryGetValue(path, out var cached)) return cached;
            var texture = LoadTexture(path);
            Sprite sprite = null;
            if (texture != null)
                sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0f), 1f, 0, SpriteMeshType.FullRect);
            bottomAnchoredCache[path] = sprite;
            return sprite;
        }

        public Sprite HoldOverlay() => LoadSprite(holdOverlay, 0, "Play/sp_holdnote_overlay_0");

        /// <summary>Outlined judgement art, frames 1..5 (ACRITICAL / CRITICAL / GREAT / GOOD / MISS).</summary>
        public Texture2D Judgement(int frame)
        {
            if (frame < 1 || frame > 5) return null;
            if (judge[frame] == null && LoadExternalArt)
            {
                judge[frame] = LoadTexture("Play/judge2_" + frame)
                               ?? LoadTexture("Play/sp_judgements_" + frame);
            }
            return judge[frame];
        }

        /// <summary>
        /// Combo numerals, from the game's sprite font <c>sp_combofont_newer</c>
        /// (<c>font_add_sprite(sp_combofont_newer, 32, true, -7)</c>; glyph index = ASCII - 32).
        /// Only the digits (ASCII 48..57) are exported so far.
        /// </summary>
        public Texture2D ComboGlyph(char c)
        {
            int i = c - '0';
            if (i < 0 || i > 9) return null;
            if (combo[i] == null && LoadExternalArt)
            {
                combo[i] = LoadTexture("Play/sp_combofont_" + (int)c);
            }
            return combo[i];
        }

        /// <summary>sp_ram_plane animation frames 0..60.</summary>
        public Texture2D RamPlane(int frame)
        {
            frame = Mathf.Clamp(frame, 0, 60);
            if (ramPlane[frame] == null && LoadExternalArt)
                ramPlane[frame] = LoadTexture("Play/sp_ram_plane_" + frame);
            return ramPlane[frame];
        }

        /// <summary>RAM's car/cat/presidential sequence, indexed 1..7 like the GML.</summary>
        public Texture2D RamNativeImage(int index)
        {
            index = Mathf.Clamp(index, 1, 7);
            int slot = index - 1;
            if (ramNative[slot] == null && LoadExternalArt)
            {
                string[] names = { "car1", "car2", "car3", "car4", "cat",
                    "presidential", "presidential" };
                ramNative[slot] = LoadTexture("Play/sp_ram_" + names[slot] + "_0");
            }
            return ramNative[slot];
        }

        public Texture2D ZeroBlip()
        {
            if (zeroBlip == null && LoadExternalArt)
                zeroBlip = LoadTexture("Play/sp_00_blip_0");
            return zeroBlip;
        }

        public Texture2D StargazerEndBlip()
            => LoadTexture("Play/sp_sg_endblip_0", true, true);

        public Texture2D BackgroundHeatHazeNoise()
        {
            if (backgroundHeatHazeNoise != null) return backgroundHeatHazeNoise;
            backgroundHeatHazeNoise = LoadTexture("Play/_filter_heathaze_noise_sprite_0", true, true)
                ?? CreateProxyNoiseFallback(64);
            backgroundHeatHazeNoise.filterMode = FilterMode.Bilinear;
            return backgroundHeatHazeNoise;
        }

        public Texture2D ZeroSaturday()
        {
            if (zeroSaturday == null && LoadExternalArt)
                zeroSaturday = LoadTexture("Play/sp_00_saturday_0");
            return zeroSaturday;
        }

        public Texture2D DfGrid()
        {
            if (dfGrid == null && LoadExternalArt)
                dfGrid = LoadTexture("Play/sp_df_grid_0");
            if (dfGrid == null) dfGrid = CreateDfGridFallback();
            return dfGrid;
        }

        public Texture2D DfSideLine()
        {
            if (dfSideLine == null && LoadExternalArt)
                dfSideLine = LoadTexture("Play/sp_df_sideline_0");
            if (dfSideLine == null) dfSideLine = CreateDfSideLineFallback();
            return dfSideLine;
        }

        public Texture2D ScreenWhiteFlash()
        {
            if (screenWhiteFlash == null && LoadExternalArt)
                screenWhiteFlash = LoadTexture(Play.GimmickScreenCover.WhiteFlashAsset);
            if (screenWhiteFlash == null) screenWhiteFlash = CreateSolidTexture(320, 180);
            return screenWhiteFlash;
        }

        /// <summary>sp_cover2: the screen mask outside the note lanes.</summary>
        public Texture2D ScreenOutsideCover()
        {
            if (screenOutsideCover == null && LoadExternalArt)
                screenOutsideCover = LoadTexture(Play.GimmickScreenCover.Cover2Asset);
            if (screenOutsideCover == null)
                screenOutsideCover = CreateScreenCoverFallback(2);
            return screenOutsideCover;
        }

        /// <summary>sp_cover3: the note-lane screen mask.</summary>
        public Texture2D ScreenTrackCover()
        {
            if (screenTrackCover == null && LoadExternalArt)
                screenTrackCover = LoadTexture(Play.GimmickScreenCover.Cover3Asset);
            if (screenTrackCover == null)
                screenTrackCover = CreateScreenCoverFallback(3);
            return screenTrackCover;
        }

        /// <summary>cover1 deliberately uses sp_cover4, the full-screen mask.</summary>
        public Texture2D ScreenFullCover()
        {
            if (screenFullCover == null && LoadExternalArt)
                screenFullCover = LoadTexture(Play.GimmickScreenCover.Cover1Asset);
            if (screenFullCover == null)
                screenFullCover = CreateScreenCoverFallback(4);
            return screenFullCover;
        }

        public Texture2D StaticNoiseFrame(int frame)
        {
            frame = ((frame % staticNoise.Length) + staticNoise.Length)
                % staticNoise.Length;
            if (staticNoise[frame] == null && LoadExternalArt)
                staticNoise[frame] = LoadTexture("Play/sp_static_" + frame);
            if (staticNoise[frame] == null)
                staticNoise[frame] = CreateStaticNoiseFallback(frame);
            return staticNoise[frame];
        }

        public Texture2D StarFrame(int frame)
        {
            frame = Mathf.Clamp(frame, 0, stars.Length - 1);
            if (stars[frame] == null && LoadExternalArt)
                stars[frame] = LoadTexture("Play/sp_sk_star_" + frame);
            if (stars[frame] == null) stars[frame] = CreateStarFallback(frame);
            return stars[frame];
        }

        /// <summary>sc_firework's launching star. It is a separate native 14x14 sprite.</summary>
        public Texture2D FireworkStar()
        {
            if (fireworkStar == null && LoadExternalArt)
                fireworkStar = LoadReadableTexture("Play/sp_sc_firework_star_0");
            if (fireworkStar == null) fireworkStar = CreateStarFallback(0);
            return fireworkStar;
        }

        /// <summary>sc_firework's four native 9x9 fragment shapes.</summary>
        public Texture2D FireworkParticle(int frame)
        {
            frame = Mathf.Clamp(frame, 0, fireworkParticles.Length - 1);
            if (fireworkParticles[frame] == null && LoadExternalArt)
                fireworkParticles[frame] =
                    LoadReadableTexture("Play/sp_sc_firework_particle_" + frame);
            if (fireworkParticles[frame] == null)
                fireworkParticles[frame] = CreateFireworkParticleFallback(frame);
            return fireworkParticles[frame];
        }

        public Texture2D Sidebar3()
        {
            if (sidebar3 == null && LoadExternalArt)
                sidebar3 = LoadTexture("Play/sp_sidebar3_0");
            if (sidebar3 == null) sidebar3 =
                CreateSideStripFallback("Sidebar3_fallback", 255, 255, 255);
            return sidebar3;
        }

        public Texture2D Sidebar4()
        {
            if (sidebar4 == null && LoadExternalArt)
                sidebar4 = LoadTexture("Play/sp_sidebar4_0");
            if (sidebar4 == null) sidebar4 =
                CreateSideStripFallback("Sidebar4_fallback", 255, 255, 255);
            return sidebar4;
        }

        public Texture2D LoreleiSide(int frame)
        {
            frame = Mathf.Clamp(frame, 0, loreleiSides.Length - 1);
            if (loreleiSides[frame] == null && LoadExternalArt)
                loreleiSides[frame] =
                    LoadTexture("Play/sp_lorelei_sidething_" + frame);
            if (loreleiSides[frame] == null)
                loreleiSides[frame] = CreateSideStripFallback(
                    "LoreleiSide_fallback_" + frame,
                    frame == 0 ? (byte)70 : (byte)255,
                    frame == 0 ? (byte)210 : (byte)72,
                    frame == 0 ? (byte)255 : (byte)72);
            return loreleiSides[frame];
        }

        public Texture2D SideTrailParticle()
        {
            if (sideTrailParticle == null && LoadExternalArt)
                sideTrailParticle = LoadTexture("Play/sp_particle_0");
            if (sideTrailParticle == null)
                sideTrailParticle = CreateRadialFallback("SideParticle_fallback", 32, false);
            return sideTrailParticle;
        }

        public Texture2D AstellionSpark()
        {
            if (astellionSpark == null && LoadExternalArt)
                astellionSpark = LoadTexture("Play/sp_ast_particle_0");
            if (astellionSpark == null)
                astellionSpark = CreateRadialFallback("AstellionSpark_fallback", 34, true);
            return astellionSpark;
        }

        static Texture2D CreateStarFallback(int frame)
        {
            const int size = 14;
            var pixels = new Color32[size * size];
            int radius = frame switch { 0 => 2, 1 => 3, 2 => 4, _ => 2 };
            int center = size / 2;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Math.Abs(x - center);
                    int dy = Math.Abs(y - center);
                    bool on = dx + dy <= radius ||
                        dx <= 1 && dy <= radius ||
                        dy <= 1 && dx <= radius;
                    pixels[y * size + x] = on
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(0, 0, 0, 0);
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "StarFallback_" + frame,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            // Firework compositing samples this fallback on the CPU as well.
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D CreateFireworkParticleFallback(int frame)
        {
            const int size = 9;
            var pixels = new Color32[size * size];
            int center = size / 2;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Math.Abs(x - center);
                    int dy = Math.Abs(y - center);
                    bool on = frame switch
                    {
                        0 => dx == 0 || dy == 0 || dx == dy,
                        1 => dx + dy <= 3,
                        2 => (dx == 0 || dy == 0) && dx + dy <= 4,
                        _ => dx + dy == 4 || dx == 0 && dy <= 2 || dy == 0 && dx <= 2,
                    };
                    pixels[y * size + x] = on
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(0, 0, 0, 0);
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "FireworkParticleFallback_" + frame,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D CreateSideStripFallback(string name,
            byte red, byte green, byte blue)
        {
            const int width = 120;
            const int height = 180;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float vertical = 1f - Mathf.Abs(y - height * 0.5f) / (height * 0.55f);
                for (int x = 0; x < width; x++)
                {
                    float edge = 1f - Mathf.Abs(x - width * 0.72f) / (width * 0.28f);
                    float alpha = Mathf.Clamp01(vertical * edge);
                    pixels[y * width + x] = new Color32(red, green, blue,
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D CreateRadialFallback(string name, int size, bool ring)
        {
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float radius = size * 0.46f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(
                        new Vector2(x, y), new Vector2(center, center)) / radius;
                    float alpha = ring
                        ? Mathf.Clamp01(1f - Mathf.Abs(distance - 0.72f) * 7f)
                        : Mathf.Clamp01(1f - distance);
                    pixels[y * size + x] = new Color32(255, 255, 255,
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D CreateDfSideLineFallback()
        {
            var pixels = new Color32[180];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, 255);
            var texture = new Texture2D(1, 180, TextureFormat.RGBA32, false)
            {
                name = "DfSideLineFallback",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D CreateSolidTexture(int width, int height)
        {
            var pixels = new Color32[width * height];
            var white = new Color32(255, 255, 255, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = white;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "screen_white_fallback",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D CreateScreenCoverFallback(int cover)
        {
            const int width = 320;
            const int height = 180;
            var pixels = new Color32[width * height];
            var clear = new Color32(255, 255, 255, 0);
            var opaque = new Color32(255, 255, 255, 255);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool inTrack = x >= 113 && x < 239 && y < 165;
                    bool covered = cover == 4 || (cover == 3 ? inTrack : !inTrack);
                    pixels[y * width + x] = covered ? opaque : clear;
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "sp_cover" + cover + "_fallback",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D CreateStaticNoiseFallback(int frame)
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            uint state = (uint)(0x5EEDC0DEu + frame * 0x9E3779B9u);
            for (int i = 0; i < pixels.Length; i++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                byte value = (byte)((state >> 24) & 0xFF);
                pixels[i] = new Color32(value, value, value, 255);
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "sp_static_" + frame + "_fallback",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static Texture2D CreateDfGridFallback()
        {
            var pixels = new Color32[320 * 180];
            for (int y = 0; y < 180; y++)
            {
                for (int x = 0; x < 320; x++)
                {
                    bool line = (x + y) % 12 == 0 || (x - y + 1200) % 12 == 0;
                    pixels[y * 320 + x] = line
                        ? new Color32(210, 210, 210, 190)
                        : new Color32(0, 0, 0, 0);
                }
            }
            var texture = new Texture2D(320, 180, TextureFormat.RGBA32, false)
            {
                name = "DfGridFallback",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// o_angelstar_checker frames: 0 is opaque black, 1 is a filled white tile, and 2 is the
        /// hollow first-refresh tile. Placeholder builds keep the same opaque-black behavior.
        /// </summary>
        public Texture2D AngelstarCheckerFrame(int frame)
        {
            frame = Mathf.Clamp(frame, 0, angelstarChecker.Length - 1);
            if (angelstarChecker[frame] == null && LoadExternalArt)
                angelstarChecker[frame] =
                    LoadReadableTexture("Play/sp_angelstar_checker_" + frame);
            if (angelstarChecker[frame] == null)
                angelstarChecker[frame] = CreateAngelstarCheckerFallback(frame);
            return angelstarChecker[frame];
        }

        static Texture2D CreateAngelstarCheckerFallback(int frame)
        {
            const int size = 10;
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(0, 0, 0, 255);

            if (frame == 1)
            {
                for (int y = 1; y <= 8; y++)
                    for (int x = 1; x <= 8; x++)
                        pixels[y * size + x] = new Color32(255, 255, 255, 255);
            }
            else if (frame == 2)
            {
                for (int i = 1; i <= 8; i++)
                {
                    pixels[1 * size + i] = new Color32(255, 255, 255, 255);
                    pixels[8 * size + i] = new Color32(255, 255, 255, 255);
                    pixels[i * size + 1] = new Color32(255, 255, 255, 255);
                    pixels[i * size + 8] = new Color32(255, 255, 255, 255);
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "AngelstarCheckerFallback_" + frame,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            // The checker compositor copies these tile pixels into its 320x180 surface.
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>Note spark frames (sp_noteparticle 0..4); the frame itself carries the colour.</summary>
        public Sprite NoteParticle(int frame)
        {
            int f = Mathf.Clamp(frame, 0, 4);
            return LoadSprite(noteParticles, f, "Play/sp_noteparticle_" + f);
        }

        /// <summary>Diamond dust used by hit effects (pt_diamonddust shapes 0..3).</summary>
        public Sprite Dust(int shape)
        {
            int s = Mathf.Clamp(shape, 0, 3);
            return LoadSprite(dust, s, "Play/sp_dust_" + s);
        }

        /// <summary>
        /// sp_noise2_0 sampled by the Custom Gimmicks final-screen shaders. Extracted artwork is
        /// used when Content/Play contains it; public builds get the same deterministic channel
        /// layout from a generated texture.
        /// </summary>
        public Texture2D ProxyPostProcessNoise()
        {
            if (proxyPostProcessNoise != null) return proxyPostProcessNoise;
            if (LoadExternalArt)
                proxyPostProcessNoise = InfoTexture("Play/sp_noise2_0");
            if (proxyPostProcessNoise == null)
                proxyPostProcessNoise = CreateDisplacementNoise();
            proxyPostProcessNoise.wrapMode = TextureWrapMode.Repeat;
            proxyPostProcessNoise.filterMode = FilterMode.Point;
            return proxyPostProcessNoise;
        }

        public Texture2D FilmNoise()
        {
            if (filmNoise != null) return filmNoise;
            if (LoadExternalArt)
                filmNoise = InfoTexture("Play/_filter_old_film_texture_0");
            if (filmNoise == null) filmNoise = CreateProxyNoiseFallback(64);
            filmNoise.wrapMode = TextureWrapMode.Repeat;
            filmNoise.filterMode = FilterMode.Bilinear;
            return filmNoise;
        }

        public Texture2D UnderwaterNoise()
        {
            if (underwaterNoise != null) return underwaterNoise;
            // This texture is part of the algorithm, including in placeholder skin mode.
            underwaterNoise = LoadTexture("Play/_filter_underwater_noise_sprite_0", true, true)
                ?? CreateProxyNoiseFallback(256);
            underwaterNoise.wrapMode = TextureWrapMode.Repeat;
            underwaterNoise.filterMode = FilterMode.Bilinear;
            return underwaterNoise;
        }

        // uhnoise reads a vertical slice through a slowly changing grayscale field.
        // Independent RGB texels produce scanline tearing instead of coherent horizontal bands.
        public static Texture2D CreateDisplacementNoise()
        {
            const int size = 512;
            uint seed = 0x6D2B79F5;
            var field = new float[size * size];
            void Octave(int cells, float weight)
            {
                var lattice = new float[cells * cells];
                for (int i = 0; i < lattice.Length; i++)
                {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    lattice[i] = (seed & 65535) / 32767.5f - 1f;
                }
                var axis = new (int a,int b,float weight)[size];
                for (int i = 0; i < size; i++)
                {
                    float f = i * cells / (float)size;
                    axis[i] = ((int)f, ((int)f + 1) % cells, Mathf.SmoothStep(0,1,f-(int)f));
                }
                for (int y = 0; y < size; y++)
                {
                    var (row,next,v) = axis[y];
                    for (int x = 0; x < size; x++)
                    {
                        var (a,b,u) = axis[x];
                        float top = Mathf.LerpUnclamped(lattice[row*cells+a],lattice[row*cells+b],u);
                        float bottom = Mathf.LerpUnclamped(lattice[next*cells+a],lattice[next*cells+b],u);
                        field[y*size+x] += weight * Mathf.LerpUnclamped(top,bottom,v);
                    }
                }
            }
            Octave(15, 74);
            Octave(30, 27);
            Octave(60, 12);
            Octave(120, 6);
            var pixels = new Color32[field.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte n = (byte)Mathf.Clamp(Mathf.RoundToInt(126 + field[i]),0,255);
                pixels[i] = new Color32(n,n,n,255);
            }
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false,true)
                { name = "ICE Displacement Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            texture.SetPixels32(pixels);
            texture.Apply(false,false);
            return texture;
        }

        static Texture2D CreateProxyNoiseFallback(int size = 128)
        {
            var pixels = new Color32[size * size];
            uint state = 0x6D2B79F5u;
            for (int i = 0; i < pixels.Length; i++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                byte x = (byte)(state & 0xFF);
                byte y = (byte)((state >> 8) & 0xFF);
                byte z = (byte)((state >> 16) & 0xFF);
                pixels[i] = new Color32(x, y, z, 255);
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ProxyPostProcessNoiseFallback",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// Loads an external chart jacket on demand. These images are user content inside the
        /// Custom Songs folder, so they are cached here rather than copied into Resources.
        /// </summary>
        public Texture2D ChartJacket(SongEntry song)
        {
            return Jacket(song == null ? null : song.JacketPath);
        }

        /// <summary>
        /// Loads a .vsp image from an absolute chart-local path. These are user chart resources, so
        /// they remain available in placeholder skin mode. Point sampling matches sprite_add.
        /// </summary>
        public Texture2D ChartImage(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            string key = Path.GetFullPath(path);
            if (chartImages.TryGetValue(key, out var cached))
            {
                Touch(chartImageLru, key);
                return cached;
            }
            if (failedChartImages.Contains(key)) return null;

            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = "Vsp_" + Path.GetFileNameWithoutExtension(key),
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
                if (!texture.LoadImage(File.ReadAllBytes(key), true))
                {
                    DestroyTexture(texture);
                    failedChartImages.Add(key);
                    return null;
                }
                long bytes = (long)texture.width * texture.height * 4;
                chartImages[key] = texture;
                chartImageBytes += bytes;
                chartImageLru.AddLast(key);
                TrimChartImageCache(key);
                return texture;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Infinity/Creating] VSP image load failed: " + key + " (" + ex.Message + ")");
                failedChartImages.Add(key);
                return null;
            }
        }

        public void ClearChartImageCache()
        {
            foreach (var texture in chartImages.Values)
                if (texture != null) DestroyTexture(texture);
            chartImages.Clear();
            chartImageLru.Clear();
            failedChartImages.Clear();
            chartImageBytes = 0;
        }

        UnityWebRequest menuRequest;
        string loadingPath, wantedDetail, wantedRow;

        // Repaint only advertises current demand. Never read, decode or wait for a GPU
        // readback here. A thumbnail can stand in for a detail cover while it loads.
        public Texture MenuJacket(SongEntry song, bool thumbnail)
        {
            string path = song?.JacketPath;
            if (string.IsNullOrEmpty(path) || !LoadExternalArt) return null;
            path = QualifiedPath(path);
            if (chartJackets.TryGetValue(path, out var full))
            {
                Touch(jacketLru, path);
                return full.Texture;
            }
            chartThumbnails.TryGetValue(path, out var small);
            if (small != null && !small.IsCreated())
            {
                // Render textures can be lost across graphics device / display changes.
                thumbnailBytes -= (long)small.width * small.height * 4;
                chartThumbnails.Remove(path);
                thumbnailLru.Remove(path);
                DestroyTexture(small);
                small = null;
            }
            if (small != null) Touch(thumbnailLru, path);
            if (!failedJackets.Contains(path))
            {
                if (!thumbnail) wantedDetail = path;
                else if (small == null && wantedRow == null) wantedRow = path;
            }
            return small;
        }

        // One local request in flight. Rebuild demand every frame so fast scrolling
        // cannot leave a backlog of covers belonging to an earlier search.
        public void TickMenuJackets()
        {
            string detail = wantedDetail, row = wantedRow;
            wantedDetail = wantedRow = null;
            if (menuRequest != null)
            {
                if (!menuRequest.isDone) return;
                using var completed = menuRequest;
                menuRequest = null;
                if (completed.result != UnityWebRequest.Result.Success)
                {
                    failedJackets.Add(loadingPath);
                    return;
                }
                var source = DownloadHandlerTexture.GetContent(completed);
                if (source == null)
                {
                    failedJackets.Add(loadingPath);
                    return;
                }
                try
                {
                    if (!chartThumbnails.ContainsKey(loadingPath))
                        CacheThumbnail(loadingPath, source);
                    if (loadingPath == detail && !chartJackets.ContainsKey(loadingPath))
                    {
                        source.filterMode = FilterMode.Bilinear;
                        source.wrapMode = TextureWrapMode.Clamp;
                        CacheJacket(loadingPath, source);
                        source = null;
                    }
                }
                finally
                {
                    if (source != null) DestroyTexture(source);
                }
            }

            if (detail != null && chartJackets.ContainsKey(detail)) detail = null;
            if (row != null && chartThumbnails.ContainsKey(row)) row = null;
            string next = detail ?? row;
            if (next == null) return;
            loadingPath = next;
            try
            {
                menuRequest = UnityWebRequestTexture.GetTexture(new Uri(next).AbsoluteUri, true);
                menuRequest.SendWebRequest();
            }
            catch (Exception ex)
            {
                menuRequest?.Dispose();
                menuRequest = null;
                failedJackets.Add(next);
                Debug.LogWarning($"[Infinity/Creating] menu jacket failed: {next} ({ex.Message})");
            }
        }

        // Explicit synchronous load for callers outside the menu repaint path.
        public RenderTexture ChartJacketThumbnail(SongEntry song)
        {
            if (string.IsNullOrEmpty(song?.JacketPath) || !LoadExternalArt) return null;
            string path = QualifiedPath(song.JacketPath);
            if (chartThumbnails.TryGetValue(path, out var cached))
            {
                Touch(thumbnailLru, path);
                return cached;
            }
            var source = Jacket(path);
            return source == null ? null : CacheThumbnail(path, source);
        }

        RenderTexture CacheThumbnail(string path, Texture2D source)
        {
            float scale = Mathf.Min(1f, 256f / Mathf.Max(source.width, source.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
            var thumb = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB)
            {
                name = "JacketThumb_" + Path.GetFileNameWithoutExtension(path),
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, thumb);
            }
            finally
            {
                RenderTexture.active = previous;
            }
            chartThumbnails[path] = thumb;
            thumbnailBytes += (long)width * height * 4;
            thumbnailLru.AddLast(path);
            TrimThumbnailCache(path);
            return thumb;
        }

        /// <summary>
        /// Loads any song-local or custom jacket image through the shared cache. Keeping path-based
        /// lookup here also preserves the existing "restart does not reload jackets" rule.
        /// </summary>
        public Texture2D Jacket(string path)
        {
            if (string.IsNullOrEmpty(path) || !LoadExternalArt) return null;
            path = QualifiedPath(path);
            if (chartJackets.TryGetValue(path, out var cached))
            {
                Touch(jacketLru, path);
                return cached.Texture;
            }
            if (failedJackets.Contains(path) || !File.Exists(path)) return null;

            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = "Jacket_" + Path.GetFileNameWithoutExtension(path),
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                if (!texture.LoadImage(File.ReadAllBytes(path), true))
                {
                    DestroyTexture(texture);
                    failedJackets.Add(path);
                    return null;
                }
                CacheJacket(path, texture);
                return texture;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Infinity/Creating] jacket load failed: {path} ({ex.Message})");
                failedJackets.Add(path);
                return null;
            }
        }

        /// <summary>
        /// Decodes one chart jacket off the gameplay frame so rapid custom_jacket sequences do not
        /// synchronously read and decode multi-megabyte PNG files during play.
        /// </summary>
        public IEnumerator PreloadJacket(string path)
        {
            if (string.IsNullOrEmpty(path) || !LoadExternalArt) yield break;
            path = QualifiedPath(path);
            if (chartJackets.ContainsKey(path) || failedJackets.Contains(path) || !File.Exists(path))
                yield break;

            string uri = new Uri(path).AbsoluteUri;
            using (var request = UnityWebRequestTexture.GetTexture(uri, true))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    failedJackets.Add(path);
                    Debug.LogWarning($"[Infinity/Creating] jacket preload failed: {path} ({request.error})");
                    yield break;
                }

                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture == null)
                {
                    failedJackets.Add(path);
                    yield break;
                }
                texture.name = "Jacket_" + Path.GetFileNameWithoutExtension(path);
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
                CacheJacket(path, texture);
            }
        }

        void CacheJacket(string path, Texture2D texture)
        {
            var entry = new JacketCacheEntry
            {
                Texture = texture,
                Bytes = (long)texture.width * texture.height * 4,
            };
            chartJackets[path] = entry;
            jacketBytes += entry.Bytes;
            jacketLru.AddLast(path);
            TrimJacketCache(path);
        }

        static string QualifiedPath(string path)
            => Path.IsPathFullyQualified(path) ? path : Path.GetFullPath(path);

        /// <summary>The eleven built-in plaudite jacket masks bundled as dev Content.</summary>
        public Texture2D BuiltinJacket(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return InfoTexture("Play/JacketMasks/song_" + name + "_0");
        }

        public Texture2D ReadableJacket(in BackgroundJacketSelection selection)
        {
            if (!LoadExternalArt) return null;
            string key;
            string path;
            if (selection.Kind == BackgroundJacketKind.Builtin)
            {
                key = "builtin:" + selection.Builtin;
                path = Path.Combine(contentRoot, "Play", "JacketMasks",
                    "song_" + selection.Builtin + "_0.png");
            }
            else
            {
                path = selection.Path;
                key = string.IsNullOrEmpty(path) ? string.Empty :
                    Path.GetFullPath(path);
            }
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(path) ||
                !File.Exists(path))
                return null;
            if (readableJackets.TryGetValue(key, out var cached)) return cached;
            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = "MaskJacket_" + Path.GetFileNameWithoutExtension(path),
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                if (!texture.LoadImage(File.ReadAllBytes(path), false))
                {
                    DestroyTexture(texture);
                    return null;
                }
                readableJackets[key] = texture;
                return texture;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Infinity/Creating] readable jacket mask failed: "
                    + path + " (" + ex.Message + ")");
                return null;
            }
        }

        public void ClearChartJacketCache()
        {
            menuRequest?.Dispose();
            menuRequest = null;
            loadingPath = wantedDetail = wantedRow = null;
            foreach (var entry in chartJackets.Values)
                if (entry.Texture != null) DestroyTexture(entry.Texture);
            foreach (var texture in chartThumbnails.Values)
                if (texture != null) DestroyTexture(texture);
            foreach (var texture in readableJackets.Values)
                if (texture != null) DestroyTexture(texture);
            chartJackets.Clear();
            chartThumbnails.Clear();
            readableJackets.Clear();
            jacketLru.Clear();
            thumbnailLru.Clear();
            failedJackets.Clear();
            jacketBytes = 0;
            thumbnailBytes = 0;
        }

        /// <summary>
        /// The 2024 gameplay HUD frame: one 320x180 overlay that carries the PAUSE box, the score
        /// windows and the corner brackets (cc_Draw_0 draws it at 0,0).
        /// </summary>
        public Sprite[] LegacyParticles(bool diamond)
        {
            var frames = new Sprite[diamond ? 4 : 5];
            string prefix = diamond ? "sp_lg_diamonddust_" : "sp_lg_noteparticle_";
            for (int i = 0; i < frames.Length; i++) frames[i] = GimmickNoteSprite(prefix + i);
            return frames;
        }

        public Texture2D LegacyArt(string name) => InfoTexture("Play/Legacy200/sp_" + name);
        public Texture2D LegacyJudgement(int frame) => InfoTexture("Play/sp_judgements_" + frame);
        public Texture2D HudOverlay() => InfoTexture("Play/sp_hud_overlay");

        /// <summary>Score window art: 0 = main score, 1 = course, 2 = ex score.</summary>
        public Texture2D ScoreBox(int frame) => InfoTexture("Play/sp_hud_score_" + frame);

        /// <summary>Difficulty ribbon: OPENING/MIDDLE/FINALE/ENCORE/SHATTER/backstage.</summary>
        public Texture2D DifficultyBadge(int frame) => InfoTexture("Play/sp_hud_diff_" + Mathf.Clamp(frame, 0, 5));

        public Texture2D LevelLabel() => InfoTexture("Play/sp_hud_level");

        /// <summary>Level numerals ("9".."17" and the "+" variants 19..27).</summary>
        public Texture2D DifficultyNumber(int frame) => InfoTexture("Play/sp_hud_num_" + Mathf.Clamp(frame, 0, 27));

        /// <summary>FC / AC / autoplay badges (frame 0 = FC, 1 = AC, 2 = autoplay).</summary>
        public Texture2D FcBadge(int frame) => InfoTexture("Play/sp_hud_fc_" + Mathf.Clamp(frame, 0, 2));

        /// <summary>
        /// <c>o_fcac_2025</c>'s wordmark: sp_fullcombo (40x22) for a miss-free run and sp_allcrit
        /// (52x22) for an all-critical one.
        /// </summary>
        public Texture2D FcAcWordmark(bool allCritical)
            => InfoTexture(allCritical ? "Play/sp_allcrit_0" : "Play/sp_fullcombo_0");

        readonly System.Collections.Generic.Dictionary<string, Texture2D> infoCache =
            new System.Collections.Generic.Dictionary<string, Texture2D>();

        Texture2D InfoTexture(string path)
        {
            if (!LoadExternalArt) return null;
            if (infoCache.TryGetValue(path, out var cached)) return cached;
            var tex = LoadTexture(path);
            infoCache[path] = tex;
            return tex;
        }

        Sprite LoadSprite(Sprite[] cache, int index, string path)
        {
            if (!LoadExternalArt) return null;
            if (cache[index] == null)
            {
                if (spriteCache.TryGetValue(path, out var cached))
                {
                    cache[index] = cached;
                }
                else
                {
                    var texture = LoadTexture(path);
                    var sprite = texture == null ? null : Sprite.Create(texture,
                        new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                        1f, 0, SpriteMeshType.FullRect);
                    spriteCache[path] = sprite;
                    cache[index] = sprite;
                }
            }
            return cache[index];
        }

        Texture2D LoadTexture(string relativePath)
            => LoadTexture(relativePath, true);

        Texture2D LoadReadableTexture(string relativePath)
            => LoadTexture(relativePath, false);

        Texture2D LoadTexture(string relativePath, bool markNonReadable, bool requiredEffectAsset = false)
        {
            if (!LoadExternalArt && !requiredEffectAsset) return null;
            if (textureCache.TryGetValue(relativePath, out var cached)) return cached;

            string path = Path.Combine(contentRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar) + ".png");
            if (!File.Exists(path))
            {
                textureCache[relativePath] = null;
                return null;
            }

            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = Path.GetFileNameWithoutExtension(path),
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
                if (!texture.LoadImage(File.ReadAllBytes(path), markNonReadable))
                {
                    DestroyTexture(texture);
                    textureCache[relativePath] = null;
                    return null;
                }
                textureCache[relativePath] = texture;
                return texture;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Infinity/Creating] texture load failed: {path} ({ex.Message})");
                textureCache[relativePath] = null;
                return null;
            }
        }

        void Touch(LinkedList<string> lru, string key)
        {
            var node = lru.Find(key);
            if (node == null) return;
            lru.Remove(node);
            lru.AddLast(node);
        }

        void TrimJacketCache(string keep)
        {
            while (jacketBytes > jacketBudgetBytes && jacketLru.Count > 1)
            {
                var node = jacketLru.First;
                if (node != null && node.Value == keep) node = node.Next;
                if (node == null) break;
                string key = node.Value;
                jacketLru.Remove(node);
                if (!chartJackets.TryGetValue(key, out var entry)) continue;
                jacketBytes -= entry.Bytes;
                chartJackets.Remove(key);
                if (entry.Texture != null) DestroyTexture(entry.Texture);
            }
        }

        void TrimThumbnailCache(string keep)
        {
            while (thumbnailBytes > thumbnailBudgetBytes && thumbnailLru.Count > 1)
            {
                var node = thumbnailLru.First;
                if (node != null && node.Value == keep) node = node.Next;
                if (node == null) break;
                string key = node.Value;
                thumbnailLru.Remove(node);
                if (!chartThumbnails.TryGetValue(key, out var texture)) continue;
                thumbnailBytes -= (long)texture.width * texture.height * 4;
                chartThumbnails.Remove(key);
                if (texture != null) DestroyTexture(texture);
            }
        }

        void TrimChartImageCache(string keep)
        {
            while (chartImageBytes > DefaultChartImageBudget && chartImageLru.Count > 1)
            {
                var node = chartImageLru.First;
                if (node != null && node.Value == keep) node = node.Next;
                if (node == null) break;
                string key = node.Value;
                chartImageLru.Remove(node);
                if (!chartImages.TryGetValue(key, out var texture)) continue;
                chartImages.Remove(key);
                chartImageBytes -= (long)texture.width * texture.height * 4;
                if (texture != null) DestroyTexture(texture);
            }
        }

        static void DestroyTexture(UnityEngine.Object texture)
        {
            if (texture == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
