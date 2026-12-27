using System;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Object-level Draw GUI extras that happen after legacy proxy composition. These are kept
    /// outside the proxy capture, matching the original application_surface/Draw-GUI split.
    /// </summary>
    public sealed class GimmickNativeOverlayView
    {
        static readonly float[] StaticTileX = { 0f, 160f, 160f, 0f };
        static readonly float[] StaticTileY = { 0f, 0f, 90f, 90f };
        readonly SkinProvider skin;
        Font textFont;

        // Script-driven sg_endblip. NegativeInfinity means "never triggered".
        double scriptEndBlipSpawnMs = double.NegativeInfinity;
        double scriptEndBlipDestroyMs = double.NegativeInfinity;

        /// <summary>call_callback_mod("sg_endblip") — starts the closing curtain now.</summary>
        public void TriggerEndBlip(double timeMs)
        {
            if (double.IsFinite(timeMs)) scriptEndBlipSpawnMs = timeMs;
        }

        /// <summary>call_callback_mod("sg_endblip_destroy") — clears the closing curtain.</summary>
        public void TriggerEndBlipDestroy(double timeMs)
        {
            if (double.IsFinite(timeMs)) scriptEndBlipDestroyMs = timeMs;
        }

        /// <summary>Drops script state; call when a chart starts or restarts.</summary>
        public void ResetScriptTriggers()
        {
            scriptEndBlipSpawnMs = double.NegativeInfinity;
            scriptEndBlipDestroyMs = double.NegativeInfinity;
        }

        public GimmickNativeOverlayView(SkinProvider skinProvider)
        {
            skin = skinProvider;
        }

        public void Draw(VsmTimeline timeline, double timeMs, double beat,
            Play.ModValueStore store = null)
        {
            if (timeline == null || skin == null) return;
            if (string.Equals(timeline.ObjectName, "obj_ram_gimmick",
                    StringComparison.OrdinalIgnoreCase))
                DrawRam(timeline, timeMs, beat, store);
            else if (string.Equals(timeline.ObjectName, "obj_00_gimmick",
                         StringComparison.OrdinalIgnoreCase))
                DrawZero(timeline, timeMs, store);

            if (string.Equals(timeline.ObjectName, "obj_custom_gimmick",
                    StringComparison.OrdinalIgnoreCase))
            {
                float width = Screen.height * (320f / 180f);
                DrawScreenCover(timeline, timeMs, beat,
                    new Rect((Screen.width-width)*.5f, 0, width, Screen.height), store);
            }
        }

        public void DrawEndBlip(VsmTimeline timeline, double timeMs, Rect? destination = null)
        {
            if (!Play.GimmickEndBlip.TrySample(timeline, timeMs, out float heightScale,
                    scriptEndBlipSpawnMs, scriptEndBlipDestroyMs))
                return;

            float grid = Mathf.Min(Screen.width / 320f, Screen.height / 180f);
            var canvas = destination ?? new Rect((Screen.width - 320f * grid) * 0.5f,
                (Screen.height - 180f * grid) * 0.5f, 320f * grid, 180f * grid);
            grid = canvas.height / 180f;
            Color oldColor = GUI.color;
            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUI.BeginGroup(canvas);
            try
            {
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0f, 0f, canvas.width, canvas.height), Texture2D.whiteTexture);
                if (heightScale > 0f)
                    DrawCentered(skin.StargazerEndBlip(), 160f, 90f,
                        Play.GimmickEndBlip.WidthScale, heightScale, 0f, 1f, grid, 0f);
            }
            finally
            {
                GUI.EndGroup();
                GUI.color = oldColor;
                GUI.matrix = oldMatrix;
            }
        }

        public void DrawScreenCover(VsmTimeline timeline, double timeMs, double beat,
            Rect fullScreen, Play.ModValueStore store = null)
        {
            var state = Play.GimmickScreenCover.Sample(timeline, timeMs, beat, store);
            if (!state.HasVisibleEffect) return;

            float grid = fullScreen.height / 180f;
            Color oldColor = GUI.color;
            Matrix4x4 oldMatrix = GUI.matrix;
            try
            {
                GUI.matrix = Matrix4x4.identity;

                DrawCoverTexture(skin.ScreenWhiteFlash(), fullScreen,
                    state.WhiteFlash, Color.white);

                if (state.Static > 0.0001f)
                {
                    float tileWidth = Play.GimmickScreenCover.StaticTileWidth
                        * Play.GimmickScreenCover.StaticScaleX * grid;
                    float tileHeight = Play.GimmickScreenCover.StaticTileHeight
                        * Play.GimmickScreenCover.StaticScaleY * grid;
                    for (int i = 0; i < 4; i++)
                    {
                        int frame = (state.StaticFrame + i) % 4;
                        DrawCoverTexture(skin.StaticNoiseFrame(frame),
                            new Rect(fullScreen.x + StaticTileX[i] * grid,
                                fullScreen.y + StaticTileY[i] * grid,
                                tileWidth, tileHeight),
                            state.Static, Color.white);
                    }
                }

                DrawCoverTexture(skin.ScreenOutsideCover(), fullScreen,
                    state.OutsideCover, Color.black);
                DrawCoverTexture(skin.ScreenTrackCover(), fullScreen,
                    state.TrackCover, Color.black);
                DrawCoverTexture(skin.ScreenFullCover(), fullScreen,
                    state.FullCover, Color.black);
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
            }
        }

        static void DrawCoverTexture(Texture2D texture, Rect rect,
            float alpha, Color tint)
        {
            if (texture == null || alpha <= 0.0001f) return;
            GUI.color = new Color(tint.r, tint.g, tint.b,
                Mathf.Clamp01(alpha) * tint.a);
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);
        }

        void DrawRam(VsmTimeline timeline, double timeMs, double beat,
            Play.ModValueStore store)
        {
            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;

            float planeAlpha = Clamp(Play.ModRead.At(store, timeline, "planea", timeMs, 0.0));
            Texture2D plane = null;
            if (beat > 152.0 && planeAlpha > 0.001f)
            {
                double elapsed = Math.Max(0.0, timeMs - timeline.TimeAtBeat(152.0));
                int frame = Mathf.Clamp((int)Math.Floor(elapsed / (1000.0 / 18.0)), 0, 60);
                plane = skin.RamPlane(frame);
            }
            DrawCentered(plane, 160f, 90f, 0.75f, 0.75f, 0f, planeAlpha, g, ox);

            float textAlpha = Clamp(Play.ModRead.At(store, timeline, "texta", timeMs, 0.0));
            if (textAlpha > 0.001f)
            {
                DrawText("蓝色  =  左侧", 60f, 80f,
                    new Color32(0x00, 0xFF, 0xFF, (byte)(textAlpha * 255f)), g, ox);
                DrawText("红色  =  右侧", 260f, 80f,
                    new Color32(0xFF, 0x4F, 0xFF, (byte)(textAlpha * 255f)), g, ox);
            }

            for (int i = 1; i <= 7; i++)
            {
                float alpha = Clamp(Play.ModRead.At(store, timeline, "imga" + i, timeMs, 0.0));
                if (alpha <= 0.001f) continue;
                Texture2D texture = skin.RamNativeImage(i);
                if (texture == null) continue;
                float x = (float)Play.ModRead.At(store, timeline, "imgx" + i, timeMs, 0.0);
                float y = (float)Play.ModRead.At(store, timeline, "imgy" + i, timeMs, 0.0);
                float scale = (float)(Play.ModRead.At(store, timeline, "imgzm" + i, timeMs, 1.0)
                    * Play.ModRead.At(store, timeline, "imgzmb" + i, timeMs, 1.0));
                float scaleX = scale * (float)Play.ModRead.At(store, timeline, "imgzmx" + i, timeMs, 1.0);
                float scaleY = scale * (float)Play.ModRead.At(store, timeline, "imgzmy" + i, timeMs, 1.0);
                float rotation = (float)Play.ModRead.At(store, timeline, "imgrz" + i, timeMs, 0.0);
                DrawCentered(texture, x, y, scaleX, scaleY, rotation, alpha, g, ox);
            }
        }

        void DrawZero(VsmTimeline timeline, double timeMs, Play.ModValueStore store)
        {
            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            float blipAlpha = Clamp(Play.ModRead.At(store, timeline, "blipalpha", timeMs, 0.0));
            float blipZoom = (float)Play.ModRead.At(store, timeline, "blipzoom", timeMs, 0.0);
            if (blipAlpha > 0.001f && Mathf.Abs(blipZoom) > 0.001f)
                DrawCentered(skin.ZeroBlip(), 160f, 82f,
                    blipZoom * 2f, blipZoom * 2f, 0f, blipAlpha, g, ox);

            float satAlpha = Clamp(Play.ModRead.At(store, timeline, "satal", timeMs, 0.0));
            if (satAlpha > 0.001f)
            {
                float x = (float)Play.ModRead.At(store, timeline, "satx", timeMs, 0.0);
                float y = (float)Play.ModRead.At(store, timeline, "saty", timeMs, 0.0);
                DrawCentered(skin.ZeroSaturday(), x, y, 0.35f, 0.35f, 0f,
                    satAlpha, g, ox);
            }
        }

        void DrawCentered(Texture2D texture, float x, float y, float scaleX, float scaleY,
            float rotation, float alpha, float grid, float originX)
        {
            if (texture == null || alpha <= 0f) return;
            float width = texture.width * scaleX;
            float height = texture.height * scaleY;
            var oldMatrix = GUI.matrix;
            float centerX = originX + x * grid;
            float centerY = y * grid;
            GUIUtility.RotateAroundPivot(-rotation, new Vector2(centerX, centerY));
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(
                    centerX - width * grid * 0.5f,
                    centerY - height * grid * 0.5f,
                    width * grid, height * grid),
                texture, ScaleMode.StretchToFill, true);
            GUI.matrix = oldMatrix;
            GUI.color = Color.white;
        }

        void DrawText(string text, float x, float y, Color color, float grid, float originX)
        {
            if (textFont == null)
                textFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "SimHei", "Arial" },
                    Mathf.Max(8, Mathf.RoundToInt(8f * grid)));
            var style = new GUIStyle(GUI.skin.label)
            {
                font = textFont,
                fontSize = Mathf.Max(8, Mathf.RoundToInt(7f * grid)),
                alignment = TextAnchor.UpperLeft,
                wordWrap = false,
            };
            GUI.color = color;
            GUI.Label(new Rect(originX + x * grid, y * grid,
                120f * grid, 14f * grid), text, style);
            GUI.color = Color.white;
        }

        static float Clamp(double value)
            => Mathf.Clamp01((float)value);
    }
}
