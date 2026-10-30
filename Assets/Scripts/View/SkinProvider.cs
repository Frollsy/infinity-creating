using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// The single entry point for skin assets (rule R3 in docs/ARCHITECTURE.md).
    ///
    /// Dev mode reads the sprites exported from the game's data.win in the game-root
    /// <c>Content/Play</c> folder. Placeholder mode returns <c>null</c> for every asset, which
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
        readonly Sprite[] holdOverlay = new Sprite[1];
        readonly Texture2D[] judge = new Texture2D[6];
        readonly Texture2D[] combo = new Texture2D[10];
        readonly Sprite[] dust = new Sprite[4];
        readonly Sprite[] noteParticles = new Sprite[5];
        sealed class JacketCacheEntry
        {
            public Texture2D Texture;
            public long Bytes;
        }

        const long DefaultJacketBudget = 128L * 1024 * 1024;
        const long DefaultThumbnailBudget = 32L * 1024 * 1024;
        const long DefaultChartImageBudget = 128L * 1024 * 1024;
        readonly Dictionary<string, JacketCacheEntry> chartJackets =
            new Dictionary<string, JacketCacheEntry>(StringComparer.OrdinalIgnoreCase);
        readonly LinkedList<string> jacketLru = new LinkedList<string>();
        readonly Dictionary<string, Texture2D> chartThumbnails =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        readonly LinkedList<string> thumbnailLru = new LinkedList<string>();
        readonly HashSet<string> failedJackets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Texture2D> chartImages =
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

        /// <summary>Bumper sprite; <paramref name="set"/> 0 = normal, 1 = timing, 2 = mine.</summary>
        public Sprite Bumper(int set, int index)
        {
            string[] names = { "normal", "timing_normal", "mine_normal" };
            return LoadSprite(bumper[set], index,
                "Play/sp_note_bumper_" + names[Mathf.Clamp(set, 0, 2)] + "_" + index);
        }

        public Sprite LaneOverlay() => LoadSprite(laneOverlay, 0, "Play/sp_laneOverlay_0");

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

        /// <summary>Small cached cover for song-list rows; avoids retaining many full-resolution jackets.</summary>
        public Texture2D ChartJacketThumbnail(SongEntry song)
        {
            string path = song == null ? null : song.JacketPath;
            if (string.IsNullOrEmpty(path) || !LoadExternalArt) return null;
            if (chartThumbnails.TryGetValue(path, out var cached))
            {
                Touch(thumbnailLru, path);
                return cached;
            }
            if (failedJackets.Contains(path) || !File.Exists(path)) return null;

            Texture2D source = null;
            try
            {
                source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!source.LoadImage(File.ReadAllBytes(path), true))
                {
                    failedJackets.Add(path);
                    return null;
                }
                int width = Mathf.Min(256, source.width);
                int height = Mathf.Max(1, Mathf.RoundToInt(source.height * (width / (float)source.width)));
                if (height > 256)
                {
                    height = 256;
                    width = Mathf.Max(1, Mathf.RoundToInt(source.width * (height / (float)source.height)));
                }

                var thumb = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "JacketThumb_" + Path.GetFileNameWithoutExtension(path),
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                var previous = RenderTexture.active;
                var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                try
                {
                    Graphics.Blit(source, rt);
                    RenderTexture.active = rt;
                    thumb.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    thumb.Apply(false, true);
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(rt);
                }

                chartThumbnails[path] = thumb;
                thumbnailBytes += (long)width * height * 4;
                thumbnailLru.AddLast(path);
                TrimThumbnailCache(path);
                return thumb;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Infinity/Creating] jacket thumbnail failed: {path} ({ex.Message})");
                failedJackets.Add(path);
                return null;
            }
            finally
            {
                // Temporary decode buffer is not shown anywhere; free it before the next thumbnail
                // to avoid retaining several full-resolution covers until end of frame.
                if (source != null) UnityEngine.Object.DestroyImmediate(source);
            }
        }

        /// <summary>
        /// Loads any song-local or custom jacket image through the shared cache. Keeping path-based
        /// lookup here also preserves the existing "restart does not reload jackets" rule.
        /// </summary>
        public Texture2D Jacket(string path)
        {
            if (string.IsNullOrEmpty(path) || !LoadExternalArt) return null;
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
                var entry = new JacketCacheEntry
                {
                    Texture = texture,
                    Bytes = (long)texture.width * texture.height * 4,
                };
                chartJackets[path] = entry;
                jacketBytes += entry.Bytes;
                jacketLru.AddLast(path);
                TrimJacketCache(path);
                return texture;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Infinity/Creating] jacket load failed: {path} ({ex.Message})");
                failedJackets.Add(path);
                return null;
            }
        }

        /// <summary>The eleven built-in plaudite jacket masks bundled as dev Content.</summary>
        public Texture2D BuiltinJacket(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return InfoTexture("Play/JacketMasks/song_" + name + "_0");
        }

        public void ClearChartJacketCache()
        {
            foreach (var entry in chartJackets.Values)
                if (entry.Texture != null) DestroyTexture(entry.Texture);
            foreach (var texture in chartThumbnails.Values)
                if (texture != null) DestroyTexture(texture);
            chartJackets.Clear();
            chartThumbnails.Clear();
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
        {
            if (!LoadExternalArt) return null;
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
                if (!texture.LoadImage(File.ReadAllBytes(path), true))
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
