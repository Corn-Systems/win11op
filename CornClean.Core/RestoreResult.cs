
namespace CornSystems.CornClean
{
    public sealed class restoreResult
    {
        public int  restored  { get; internal set; }
        public long bytes     { get; internal set; }
        public int  conflicts { get; internal set; }   // a newer copy is already there; the held one stays until purge
        public int  missing   { get; internal set; }
        public int  refused   { get; internal set; }
        public int  failed    { get; internal set; }
    }
}
