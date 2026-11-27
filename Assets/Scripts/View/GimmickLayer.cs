namespace InfinityCreating.View
{
    /// <summary>
    /// Seam for the gimmick layer (docs/GIMMICK.md, docs/ARCHITECTURE.md A5).
    ///
    /// The original renders the playfield into a frame, then re-draws crops of that frame with a
    /// matrix + sine/clip shader. <see cref="ProxyCompositeView"/> now provides the capture/crop/
    /// affine/alpha and full-surface mask implementation. Shader wave, projective transforms and
    /// full UI capture remain later proxy milestones.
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
