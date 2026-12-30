
namespace CornSystems.CornClean
{
    public readonly record struct scanProgress(string targetName, int targetIndex, int targetCount, int filesFound, long bytesFound);
}
