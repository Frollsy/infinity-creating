namespace InfinityCreating.View
{
    /// <summary>
    /// Seam for the gimmick layer (docs/GIMMICK.md, docs/ARCHITECTURE.md A5).
    ///
    /// The original renders the playfield into a frame, then re-draws crops of that frame with a
    /// matrix + sine/clip shader (the "proxy" system). Implementing that needs a capture step, so
    /// for now this is an interface only: <see cref="NullGimmickLayer"/> reports "inactive" and the
    /// playfield draws straight to the screen exactly as before.
    ///
    /// When the gmk milestone starts, the implementation will:
    ///   1. bind a RenderTexture of the 320x180 playfield,
    ///   2. after the playfield pass, clear the layer to black and restore the margins,
    ///   3. draw one quad per proxy using <c>Crop(i)</c> + <c>Transform(i)</c>.
    /// </summary>
    public interface IGimmickLayer
    {
        /// <summary>False while no gimmick is driving the screen; the renderer can then skip the whole pass.</summary>
        bool Active { get; }

        /// <summary>Number of proxy slices currently alive (1 = a plain screen warp, N = stacked copies).</summary>
        int Count { get; }

        Play.GimmickCrop Crop(int index);

        Play.GimmickTransform Transform(int index);
    }

    /// <summary>No gimmicks: passes the checks above and never touches the screen.</summary>
    public sealed class NullGimmickLayer : IGimmickLayer
    {
        public bool Active => false;
        public int Count => 0;
        public Play.GimmickCrop Crop(int index) => Play.GimmickCrop.LaneStrip(0.0);
        public Play.GimmickTransform Transform(int index) => Play.GimmickTransform.Identity;
    }
}
