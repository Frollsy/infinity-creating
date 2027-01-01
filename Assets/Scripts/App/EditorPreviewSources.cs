namespace InfinityCreating.App
{
    // Capture a revision for the entire test run, including restarts. Unspecified sidecars
    // continue to resolve from disk. Future image/text editors can supply their own sources.
    public sealed class EditorPreviewSources
    {
        public readonly string VsmPath, Vsm;
        public readonly CanvasFiles Assets;
        public EditorPreviewSources(GimmickDocument document)
        {
            Assets=document.Assets;
            VsmPath = document.Target;
            Vsm = document.Text.TrimStart('\uFEFF');
        }
    }
}
