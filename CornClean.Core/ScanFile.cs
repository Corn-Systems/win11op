
namespace CornSystems.CornClean
{
    // One file the scan found. Root is the target root it was found under, which Cleaner uses to
    // re-check containment before touching it.
    public readonly record struct scanFile(string path, long size, string root);
}
