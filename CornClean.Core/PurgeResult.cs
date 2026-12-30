
namespace CornSystems.CornClean
{
    public sealed class purgeResult
    {
        public int  runs   { get; internal set; }
        public long bytes  { get; internal set; }
        public int  failed { get; internal set; }
    }
}
