using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Factory defaults for the gimmicks that exist without any .vsm event: the reference
    /// initialises every cc.mod_* in cc Create, so a script may read them before the chart
    /// ever touches them. The values mirror the fallbacks the samplers already use.
    /// </summary>
    public static class ModDefaults
    {
        static readonly Dictionary<string, double> Values =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                { "abx", 0.0 },
                { "aby", 0.0 },
                { "active_starchgcol", 0.0 },
                { "active_startrans", 0.0 },
                { "angelstar_checker_alpha", 0.0 },
                { "angelstar_checker_col", 16711680.0 },
                { "angelstar_checker_mode", 0.0 },
                { "angelstar_checker_set", 0.0 },
                { "barrel", 0.0 },
                { "barrel2", 0.0 },
                { "barrelabx", 0.0 },
                { "barrelaby", 0.0 },
                { "beat", 0.0 },
                { "bgalph", 1.0 },
                { "blipalpha", 0.0 },
                { "blipzoom", 0.0 },
                { "bloom", 0.0 },
                { "boost_distance", 0.0 },
                { "boost_time", 300.0 },
                { "cam3d", 0 },
                { "camx", 0 },
                { "camy", 0 },
                { "camz", 0 },
                { "camrotx", 0 },
                { "camroty", 0 },
                { "camrotz", 0 },
                { "campivotx", 160 },
                { "campivoty", 90 },
                { "campivotz", 0 },
                { "camzoom", 1 },
                { "camfov", CameraGimmick.DefaultFov },
                { "bgparticles200", 0.0 },
                { "uimode", 0.0 },
                { "changeskin", 0.0 },
                { "chord", 0.0 },
                { "col_convertion", 0.0 },
                { "cosa", 0.0 },
                { "coso", 0.0 },
                { "cosp", 1.0 },
                { "cover1", 0.0 },
                { "cover2", 0.0 },
                { "cover3", 0.0 },
                { "custom_jacket", 0 },
                { "df_grid_alpha", 0.0 },
                { "df_grid_bottom", 0.0 },
                { "df_grid_col", 16777215.0 },
                { "df_grid_top", 0.0 },
                { "df_sideline", 0.0 },
                { "df_sideline_alpha", 1.0 },
                { "df_whitebg", 0.0 },
                { "drawuntil", 1e18 },
                { "driven", 0.0 },
                { "fieldrot", 0.0 },
                { "fish", 0.0 },
                { "freeze", 0.0 },
                { "fx_chroma_distort", 0.01 },
                { "fx_contrast", 1.0 },
                { "fx_edge", 0.0 },
                { "fx_film", 0.0 },
                { "fx_crt", 0 },
                { "fx_crt_tube", 0.2 },
                { "fx_crt_scanline", 0.75 },
                { "fx_crt_noise", 0 },
                { "fx_crt_chromatic", 0.1 },
                { "fx_crt_distortion", 0.07 },
                { "fx_crt_bleeding", 0.1 },
                { "fx_crt_sharpness", 0 },
                { "fx_crt_dirt", 0 },
                { "fx_inv", 0.0 },
                { "fx_glow", 0.0 },
                { "fx_posterize", 32.0 },
                { "fx_posterize_vis", 0.0 },
                { "fx_red", 0.0 },
                { "fx_red_intensity", 1.0 },
                { "fx_twirl", 0.0 },
                { "fx_underwater", 0.01 },
                { "fx_zoom", 0.0 },
                { "glitchamp", 0.0 },
                { "glitchoffset", 0.0 },
                { "gray", 0.0 },
                { "hdistort", 0.0 },
                { "holdoverlayalpha", 1.0 },
                { "hom", 0.0 },
                { "lr_slash_close_time", 1.0 },
                { "lr_slash_col", 16777215.0 },
                { "notealp", 1.0 },
                { "noterot", 0.0 },
                { "particle_alpha", 1.0 },
                { "particlexpower", 0.0 },
                { "particleypower", 0.0 },
                { "pburstleft", 0.0 },
                { "pburstright", 0.0 },
                { "pburstspeed", 1.0 },
                { "planea", 0.0 },
                { "plaudite_jacket", 11 },
                { "plaudite_pburst", 0.0 },
                { "posx", 0.0 },
                { "posy", 0.0 },
                { "proxyblackbg", 1.0 },
                { "rainbow", 0.0 },
                { "rotdir", 1.0 },
                { "satal", 0.0 },
                { "satx", 0.0 },
                { "saty", 0.0 },
                { "sc_firework_color", 16777215.0 },
                { "set_resolution", 1.0 },
                { "set_slash_col", 16777215.0 },
                { "sina", 0.0 },
                { "sino", 0.0 },
                { "sinp", 1.0 },
                { SlashGimmick.AnyColorFlag, 0.0 },
                { "slash_anycol_close_time", 1.0 },
                { "starchgcol_alpha", 1.0 },
                { "starchgcol_down_rgb", 16777215.0 },
                { "starchgcol_up_rgb", 16777215.0 },
                { "starspawner_timer", 0.0 },
                { "starspd_high", 0.0 },
                { "starspd_low", 0.0 },
                { "starspd_multiplier", 1.0 },
                { "startrans_alpha", 1.0 },
                { "static", 0.0 },
                { "tana", 0.0 },
                { "tano", 0.0 },
                { "tanp", 1.0 },
                { "texta", 0.0 },
                { "textalp", 1.0 },
                { "textcolhex", 16777215.0 },
                { "textrot", 0.0 },
                { "textscale", 1.0 },
                { "textsep", 10.0 },
                { "twa1", 0.0 },
                { "twa2", 0.0 },
                { "twa3", 0.0 },
                { "twa4", 0.0 },
                { "twr1", 0.4 },
                { "twr2", 0.4 },
                { "twr3", 0.4 },
                { "twr4", 0.4 },
                { "twx1", 0.0 },
                { "twx2", 0.0 },
                { "twx3", 0.0 },
                { "twx4", 0.0 },
                { "twy1", 0.0 },
                { "twy2", 0.0 },
                { "twy3", 0.0 },
                { "twy4", 0.0 },
                { "uhnoise", 0.0 },
                { "uialpha", 1.0 },
                { "vdistort", 0.0 },
                { "velocity", 1.0 },
                { "vig", 0.0 },
                { "wave", 0.0 },
                { "wflash", 0.0 },
                { "xoffset", 0.0 },
                { "xoffsetb", 0.0 },
                { "yoffset", 0.0 },
                { "yoffsetb", 0.0 },
            };

        public static IEnumerable<string> Names => Values.Keys;

        /// <summary>True when the name is a standard gimmick, with its factory default.</summary>
        public static bool TryGet(string name, out double value)
        {
            if (string.IsNullOrEmpty(name)) { value = 0.0; return false; }
            if (Values.TryGetValue(name, out value)) return true;
            return TryLaneScoped(name, out value);
        }

        /// <summary>Lane-scoped mods share one default per family (scrollind0..6 etc.).</summary>
        static bool TryLaneScoped(string name, out double value)
        {
            value = 0.0;
            string[] one = { "scrollind", "notealpind" };
            foreach (string family in one)
                if (IsLaneScoped(name, family)) { value = 1.0; return true; }
            string[] threeHundred = { "boost_timeind" };
            foreach (string family in threeHundred)
                if (IsLaneScoped(name, family)) { value = 300.0; return true; }
            string[] zero =
            {
                "xoffsetind", "yoffsetind", "yoffsetindb", "xoffsetindb",
                "boost_distanceind", "fieldrotind",
            };
            foreach (string family in zero)
                if (IsLaneScoped(name, family)) { value = 0.0; return true; }
            return false;
        }

        static bool IsLaneScoped(string name, string family)
        {
            if (name.Length != family.Length + 1) return false;
            if (!name.StartsWith(family, StringComparison.OrdinalIgnoreCase)) return false;
            char lane = name[name.Length - 1];
            // 0..6 are the playfield lanes; 7..9 are the wide-bumper channels, one per shape
            // (docs/VSC-WIDE-BUMPER.md).
            return lane >= (char)48 && lane <= (char)57;
        }
    }
}
